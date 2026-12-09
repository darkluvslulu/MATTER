using System;
using System.Collections.Generic;

namespace Matter.ProcessIntelligence;

/// <summary>What a process is, going by its file name. A coarse descriptive label, never a verdict.</summary>
public enum ProcessRole
{
    Unknown = 0,
    OfficeApplication = 1,
    ScriptInterpreter = 2,
    Browser = 3,

    /// <summary>A built-in Windows binary commonly used for administration or by other programs (rundll32, regsvr32, certutil and so on).</summary>
    SystemUtility = 4,

    ServiceControlManager = 5,
    ServiceHost = 6,
}

/// <summary>
/// Maps executable file names to roles. The mapping is by name only and a name can be copied by anyone, so a role is
/// a hint to be combined with location and parentage, never an identification.
/// </summary>
public sealed class ProcessRoleCatalog
{
    private readonly Dictionary<string, ProcessRole> _roles;

    public ProcessRoleCatalog(IReadOnlyDictionary<string, ProcessRole>? roles = null)
    {
        _roles = new Dictionary<string, ProcessRole>(roles ?? DefaultRoles, StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Dictionary<string, ProcessRole> DefaultRoles = BuildDefaults();

    public static ProcessRoleCatalog Default { get; } = new();

    public ProcessRole RoleOf(string? imagePath)
    {
        var name = FileNameOf(imagePath);
        return name is not null && _roles.TryGetValue(name, out var role) ? role : ProcessRole.Unknown;
    }

    /// <summary>Last path segment, accepting either separator. Null if empty or implausibly long.</summary>
    public static string? FileNameOf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || path.Length > 2048)
        {
            return null;
        }

        var i = path.LastIndexOfAny(['\\', '/']);
        var name = i >= 0 ? path[(i + 1)..] : path;
        return name.Length is > 0 and <= 255 ? name : null;
    }

    private static Dictionary<string, ProcessRole> BuildDefaults()
    {
        var d = new Dictionary<string, ProcessRole>(StringComparer.OrdinalIgnoreCase);
        foreach (var n in new[] { "winword.exe", "excel.exe", "powerpnt.exe", "outlook.exe", "onenote.exe", "msaccess.exe", "mspub.exe", "visio.exe" })
        {
            d[n] = ProcessRole.OfficeApplication;
        }

        foreach (var n in new[] { "powershell.exe", "pwsh.exe", "cmd.exe", "wscript.exe", "cscript.exe", "mshta.exe", "python.exe", "pythonw.exe" })
        {
            d[n] = ProcessRole.ScriptInterpreter;
        }

        foreach (var n in new[] { "chrome.exe", "msedge.exe", "firefox.exe", "brave.exe", "opera.exe", "iexplore.exe" })
        {
            d[n] = ProcessRole.Browser;
        }

        foreach (var n in new[] { "rundll32.exe", "regsvr32.exe", "certutil.exe", "bitsadmin.exe", "wmic.exe", "msiexec.exe", "schtasks.exe", "sc.exe", "net.exe", "net1.exe", "reg.exe", "cmstp.exe", "forfiles.exe", "wevtutil.exe" })
        {
            d[n] = ProcessRole.SystemUtility;
        }

        d["services.exe"] = ProcessRole.ServiceControlManager;
        d["svchost.exe"] = ProcessRole.ServiceHost;
        return d;
    }
}
