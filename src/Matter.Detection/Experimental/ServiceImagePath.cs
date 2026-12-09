using System;

namespace Matter.Detection.Experimental;

/// <summary>Extracts an executable path from a service image path without guessing.</summary>
public static class ServiceImagePath
{
    /// <summary>
    /// Handles a quoted path with arguments and an unquoted path ending in .exe. Returns null for anything else,
    /// including paths that contain unexpanded environment variables, rather than guess.
    /// </summary>
    public static string? Extract(string? imagePath)
    {
        if (string.IsNullOrWhiteSpace(imagePath) || imagePath.Length > 2048)
        {
            return null;
        }

        var s = imagePath.Trim();
        string? path;
        if (s[0] == '"')
        {
            var close = s.IndexOf('"', 1);
            path = close > 1 ? s[1..close] : null;
        }
        else
        {
            var exe = s.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            path = exe >= 0 ? s[..(exe + 4)] : null;
        }

        return path is null || path.Contains('%', StringComparison.Ordinal) ? null : path;
    }

    /// <summary>A case-insensitive comparison key. Windows paths are case-insensitive; this does not resolve links or short names.</summary>
    public static string Key(string path) => path.Replace('/', '\\').Trim().ToLowerInvariant();
}
