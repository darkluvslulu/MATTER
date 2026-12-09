using System;

namespace Matter.ProcessIntelligence;

/// <summary>Where an executable lives, described coarsely. A description, not a judgement.</summary>
public enum ImageLocationClass
{
    Unknown = 0,

    /// <summary>System32, SysWOW64 or WinSxS under the Windows directory.</summary>
    SystemDirectory = 1,

    /// <summary>Elsewhere under the Windows directory, excluding writable subfolders.</summary>
    WindowsDirectory = 2,

    ProgramFiles = 3,

    ProgramData = 4,

    /// <summary>Under a user profile (including AppData and Downloads). Writable by an ordinary user without elevation.</summary>
    UserProfile = 5,

    /// <summary>A temporary directory (a path segment named temp or tmp) or Windows\Temp, Tasks, Tracing.</summary>
    Temporary = 6,

    /// <summary>A UNC or other network path.</summary>
    Network = 7,

    /// <summary>A local path that matches none of the above.</summary>
    OtherLocal = 8,
}

public static class ImageLocationExtensions
{
    /// <summary>True for locations an unprivileged user can usually write to, or that are not local.</summary>
    public static bool IsUserWritableOrRemote(this ImageLocationClass location) =>
        location is ImageLocationClass.UserProfile or ImageLocationClass.Temporary or ImageLocationClass.Network;
}

/// <summary>
/// Classifies a Windows image path. Pure string logic with no file-system access, so it is deterministic and can
/// run anywhere. The Windows directory is configurable and compared by full prefix, so a look-alike folder such as
/// D:\Windows\System32 on another drive is not treated as the system directory.
/// </summary>
public sealed class ImageLocationClassifier
{
    private const int MaxPathLength = 2048;
    private static readonly string[] WritableWindowsSubfolders = ["temp", "tasks", "tracing"];
    private static readonly string[] SystemSubfolders = ["system32", "syswow64", "winsxs"];

    private readonly string _windowsDir;
    private readonly string[] _programFilesDirs;

    public ImageLocationClassifier(string windowsDirectory = @"C:\Windows", params string[] programFilesDirectories)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(windowsDirectory);
        _windowsDir = Normalise(windowsDirectory).TrimEnd('\\');
        _programFilesDirs = programFilesDirectories is { Length: > 0 }
            ? [.. Array.ConvertAll(programFilesDirectories, d => Normalise(d).TrimEnd('\\'))]
            : [@"C:\Program Files", @"C:\Program Files (x86)"];
    }

    public ImageLocationClass Classify(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > MaxPathLength || ContainsControl(path))
        {
            return ImageLocationClass.Unknown;
        }

        var p = Normalise(path);
        if (p.StartsWith(@"\\", StringComparison.Ordinal))
        {
            return ImageLocationClass.Network;
        }

        if (p.Length < 3 || !char.IsAsciiLetter(p[0]) || p[1] != ':' || p[2] != '\\')
        {
            return ImageLocationClass.Unknown;
        }

        var segments = p[3..].Split('\\', StringSplitOptions.RemoveEmptyEntries);
        foreach (var s in segments)
        {
            if (s is "." or "..")
            {
                // A non-canonical path from the operating system is unexpected; do not guess.
                return ImageLocationClass.Unknown;
            }
        }

        if (UnderPrefix(p, _windowsDir))
        {
            var rest = p[_windowsDir.Length..].TrimStart('\\').Split('\\', StringSplitOptions.RemoveEmptyEntries);
            if (rest.Length > 0)
            {
                if (Array.Exists(WritableWindowsSubfolders, w => string.Equals(w, rest[0], StringComparison.OrdinalIgnoreCase)))
                {
                    return ImageLocationClass.Temporary;
                }

                if (Array.Exists(SystemSubfolders, w => string.Equals(w, rest[0], StringComparison.OrdinalIgnoreCase)))
                {
                    return ImageLocationClass.SystemDirectory;
                }
            }

            return ImageLocationClass.WindowsDirectory;
        }

        foreach (var pf in _programFilesDirs)
        {
            if (UnderPrefix(p, pf))
            {
                return ImageLocationClass.ProgramFiles;
            }
        }

        if (segments.Length > 0 && string.Equals(segments[0], "programdata", StringComparison.OrdinalIgnoreCase))
        {
            return ImageLocationClass.ProgramData;
        }

        var underUsers = segments.Length > 1 && string.Equals(segments[0], "users", StringComparison.OrdinalIgnoreCase);
        if (Array.Exists(segments[..Math.Max(0, segments.Length - 1)], s => s.Equals("temp", StringComparison.OrdinalIgnoreCase) || s.Equals("tmp", StringComparison.OrdinalIgnoreCase)))
        {
            return ImageLocationClass.Temporary;
        }

        return underUsers ? ImageLocationClass.UserProfile : ImageLocationClass.OtherLocal;
    }

    private static string Normalise(string path)
    {
        var p = path.Replace('/', '\\');
        if (p.StartsWith(@"\\?\UNC\", StringComparison.OrdinalIgnoreCase))
        {
            return @"\\" + p[8..];
        }

        if (p.StartsWith(@"\\?\", StringComparison.Ordinal) || p.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            return p[4..];
        }

        return p;
    }

    private static bool UnderPrefix(string path, string prefix) =>
        path.Length > prefix.Length
        && path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
        && path[prefix.Length] == '\\';

    private static bool ContainsControl(string value)
    {
        foreach (var ch in value)
        {
            if (char.IsControl(ch))
            {
                return true;
            }
        }

        return false;
    }
}
