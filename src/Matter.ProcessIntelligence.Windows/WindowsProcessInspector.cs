using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using Matter.Contracts;
using Microsoft.Win32.SafeHandles;

[assembly: DisableRuntimeMarshalling]

namespace Matter.ProcessIntelligence.Windows;

internal static partial class InspectorNative
{
    internal const uint ProcessQueryLimitedInformation = 0x1000;
    internal const uint TokenQuery = 0x0008;
    internal const int ErrorAccessDenied = 5;
    internal const int ErrorInvalidParameter = 87;
    internal const int TokenUserClass = 1;
    internal const int TokenSessionIdClass = 12;
    internal const int TokenElevationClass = 20;
    internal const int TokenIntegrityLevelClass = 25;

    [StructLayout(LayoutKind.Sequential)]
    internal struct FileTime
    {
        public uint Low;
        public uint High;

        public readonly long ToInt64() => ((long)High << 32) | Low;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial SafeProcessHandle OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetProcessTimes(SafeProcessHandle process, out FileTime creation, out FileTime exit, out FileTime kernel, out FileTime user);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, [Out] char[] exeName, ref uint size);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool OpenProcessToken(SafeProcessHandle process, uint desiredAccess, out SafeAccessTokenHandle token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetTokenInformation(SafeAccessTokenHandle token, int informationClass, nint buffer, uint bufferLength, out uint returnLength);
}

/// <summary>
/// Opens a process with PROCESS_QUERY_LIMITED_INFORMATION only (no memory read, no debug privilege) and reads its
/// creation time, image path and token properties through that single handle. If the creation time differs from the
/// identity's, the process id has been reused and nothing is reported about the new process.
///
/// Requirements: Windows Vista or later; no elevation for processes of the same user; processes of other accounts,
/// protected processes and some system processes deny access, which is reported as AccessDenied, never worked around.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class WindowsProcessInspector : IProcessInspector
{
    private const int MaxPath = 32768;

    public ProcessProbe Probe(ProcessIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The Windows process inspector requires Windows.");
        }

        using var handle = InspectorNative.OpenProcess(InspectorNative.ProcessQueryLimitedInformation, false, (uint)identity.ProcessId);
        if (handle.IsInvalid)
        {
            var error = Marshal.GetLastPInvokeError();
            return new ProcessProbe
            {
                State = error switch
                {
                    InspectorNative.ErrorAccessDenied => MetadataState.AccessDenied,
                    InspectorNative.ErrorInvalidParameter => MetadataState.ProcessExited,
                    _ => MetadataState.Failed,
                },
            };
        }

        if (!InspectorNative.GetProcessTimes(handle, out var creation, out var exit, out _, out _) || creation.ToInt64() <= 0)
        {
            return new ProcessProbe { State = MetadataState.Failed };
        }

        if (exit.ToInt64() > 0)
        {
            return new ProcessProbe { State = MetadataState.ProcessExited };
        }

        var start = DateTimeOffset.FromFileTime(creation.ToInt64()).ToUniversalTime();
        if (start != identity.StartTimeUtc)
        {
            return new ProcessProbe { State = MetadataState.IdentityMismatch };
        }

        string? path = null;
        var buffer = new char[1024];
        var size = (uint)buffer.Length;
        if (InspectorNative.QueryFullProcessImageName(handle, 0, buffer, ref size) && size <= MaxPath)
        {
            path = new string(buffer, 0, (int)size);
        }

        return new ProcessProbe { State = MetadataState.Available, ImagePath = path, Security = ReadSecurity(handle) };
    }

    internal static IntegrityLevel IntegrityFromRid(uint rid) => rid switch
    {
        < 0x1000 => IntegrityLevel.Untrusted,
        < 0x2000 => IntegrityLevel.Low,
        < 0x2100 => IntegrityLevel.Medium,
        < 0x3000 => IntegrityLevel.MediumPlus,
        < 0x4000 => IntegrityLevel.High,
        < 0x5000 => IntegrityLevel.System,
        _ => IntegrityLevel.Protected,
    };

    private static SecurityContextInfo ReadSecurity(SafeProcessHandle process)
    {
        if (!InspectorNative.OpenProcessToken(process, InspectorNative.TokenQuery, out var token))
        {
            var error = Marshal.GetLastPInvokeError();
            return new SecurityContextInfo { State = error == InspectorNative.ErrorAccessDenied ? MetadataState.AccessDenied : MetadataState.Failed };
        }

        using (token)
        {
            var sid = ReadSidString(token, InspectorNative.TokenUserClass, out _);
            var integrity = IntegrityLevel.Unknown;
            var labelSid = ReadSidString(token, InspectorNative.TokenIntegrityLevelClass, out _);
            if (labelSid is not null)
            {
                var last = labelSid[(labelSid.LastIndexOf('-') + 1)..];
                if (uint.TryParse(last, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var rid))
                {
                    integrity = IntegrityFromRid(rid);
                }
            }

            bool? elevated = TryReadUInt(token, InspectorNative.TokenElevationClass) is { } e ? e != 0 : null;
            int? session = TryReadUInt(token, InspectorNative.TokenSessionIdClass) is { } s && s <= int.MaxValue ? (int)s : null;
            return new SecurityContextInfo
            {
                State = sid is null ? MetadataState.Failed : MetadataState.Available,
                UserSid = sid,
                Integrity = integrity,
                IsElevated = elevated,
                SessionId = session,
            };
        }
    }

    // The SID returned by GetTokenInformation points inside the buffer, so the buffer must not move: use unmanaged memory.
    private static unsafe string? ReadSidString(SafeAccessTokenHandle token, int informationClass, out uint needed)
    {
        InspectorNative.GetTokenInformation(token, informationClass, 0, 0, out needed);
        if (needed is 0 or > 4096)
        {
            return null;
        }

        var memory = (nint)NativeMemory.Alloc(needed);
        try
        {
            if (!InspectorNative.GetTokenInformation(token, informationClass, memory, needed, out _))
            {
                return null;
            }

            var sidPointer = *(nint*)memory;
            return sidPointer == 0 ? null : new SecurityIdentifier(sidPointer).Value;
        }
        finally
        {
            NativeMemory.Free((void*)memory);
        }
    }

    private static unsafe uint? TryReadUInt(SafeAccessTokenHandle token, int informationClass)
    {
        uint value = 0;
        if (InspectorNative.GetTokenInformation(token, informationClass, (nint)(&value), sizeof(uint), out _))
        {
            return value;
        }

        return null;
    }
}
