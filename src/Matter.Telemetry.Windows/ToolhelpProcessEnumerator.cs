using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.CompilerServices;
using Microsoft.Win32.SafeHandles;

[assembly: DisableRuntimeMarshalling]

namespace Matter.Telemetry.Windows;

/// <summary>
/// Process snapshot using the Toolhelp API (parent process id) plus GetProcessTimes and QueryFullProcessImageName
/// (start time, image path). Uses only PROCESS_QUERY_LIMITED_INFORMATION so it works without elevation for most
/// processes. Processes that cannot be opened are omitted and counted as unreadable; their identity is never invented.
/// </summary>
public static partial class ToolhelpProcessEnumeratorNative
{
    internal const uint Th32csSnapProcess = 0x00000002;
    internal const uint ProcessQueryLimitedInformation = 0x1000;

    [StructLayout(LayoutKind.Sequential)]
    internal unsafe struct ProcessEntry32
    {
        public uint Size;
        public uint Usage;
        public uint ProcessId;
        public UIntPtr DefaultHeapId;
        public uint ModuleId;
        public uint Threads;
        public uint ParentProcessId;
        public int PriorityClassBase;
        public uint Flags;
        public fixed char ExeFile[260];
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct FileTime
    {
        public uint Low;
        public uint High;

        public readonly long ToInt64() => ((long)High << 32) | Low;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial SafeFileHandle CreateToolhelp32Snapshot(uint flags, uint processId);

    [LibraryImport("kernel32.dll", EntryPoint = "Process32FirstW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool Process32First(SafeFileHandle snapshot, ref ProcessEntry32 entry);

    [LibraryImport("kernel32.dll", EntryPoint = "Process32NextW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool Process32Next(SafeFileHandle snapshot, ref ProcessEntry32 entry);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    internal static partial SafeProcessHandle OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, uint processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool GetProcessTimes(SafeProcessHandle process, out FileTime creation, out FileTime exit, out FileTime kernel, out FileTime user);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, [Out] char[] exeName, ref uint size);
}

public sealed class ToolhelpProcessEnumerator : IProcessEnumerator
{
    private const int MaxPath = 32768;

    public ProcessSnapshot Capture()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The Toolhelp process enumerator requires Windows.");
        }

        using var snapshot = ToolhelpProcessEnumeratorNative.CreateToolhelp32Snapshot(ToolhelpProcessEnumeratorNative.Th32csSnapProcess, 0);
        if (snapshot.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        var list = new List<ProcessSnapshotEntry>();
        var unreadable = 0;
        var entry = default(ToolhelpProcessEnumeratorNative.ProcessEntry32);
        unsafe
        {
            entry.Size = (uint)sizeof(ToolhelpProcessEnumeratorNative.ProcessEntry32);
        }

        var more = ToolhelpProcessEnumeratorNative.Process32First(snapshot, ref entry);
        while (more)
        {
            var pid = (int)entry.ProcessId;
            var parent = (int)entry.ParentProcessId;
            if (pid != 0 && TryDescribe(pid, parent, out var described))
            {
                list.Add(described);
            }
            else if (pid != 0)
            {
                unreadable++;
            }

            more = ToolhelpProcessEnumeratorNative.Process32Next(snapshot, ref entry);
        }

        return new ProcessSnapshot(list, unreadable);
    }

    private static bool TryDescribe(int pid, int parent, out ProcessSnapshotEntry entry)
    {
        entry = null!;
        using var handle = ToolhelpProcessEnumeratorNative.OpenProcess(ToolhelpProcessEnumeratorNative.ProcessQueryLimitedInformation, false, (uint)pid);
        if (handle.IsInvalid)
        {
            return false;
        }

        if (!ToolhelpProcessEnumeratorNative.GetProcessTimes(handle, out var creation, out _, out _, out _))
        {
            return false;
        }

        var ticks = creation.ToInt64();
        if (ticks <= 0)
        {
            return false;
        }

        var start = DateTimeOffset.FromFileTime(ticks).ToUniversalTime();
        string? path = null;
        var buffer = new char[1024];
        var size = (uint)buffer.Length;
        if (ToolhelpProcessEnumeratorNative.QueryFullProcessImageName(handle, 0, buffer, ref size) && size <= MaxPath)
        {
            path = new string(buffer, 0, (int)size);
        }

        entry = new ProcessSnapshotEntry(pid, start, parent == 0 ? null : parent, path);
        return true;
    }
}
