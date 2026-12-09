namespace Matter.Detection.Experimental;

/// <summary>Synthetic paths and names shared by the experimental rules, their validation cases and the benign corpus.</summary>
internal static class Paths
{
    public const string Word = @"C:\Program Files\Microsoft Office\root\Office16\WINWORD.EXE";
    public const string Excel = @"C:\Program Files\Microsoft Office\root\Office16\EXCEL.EXE";
    public const string PowerShell = @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe";
    public const string Cmd = @"C:\Windows\System32\cmd.exe";
    public const string CScript = @"C:\Windows\System32\cscript.exe";
    public const string Explorer = @"C:\Windows\explorer.exe";
    public const string Services = @"C:\Windows\System32\services.exe";
    public const string Spooler = @"C:\Windows\System32\splwow64.exe";
    public const string TempWScript = @"C:\Users\synthetic\AppData\Local\Temp\wscript.exe";
    public const string TempTool = @"C:\Users\synthetic\AppData\Local\Temp\tool.exe";
    public const string DotNet = @"C:\Program Files\dotnet\dotnet.exe";
    public const string AppDataService = @"C:\Users\synthetic\AppData\Roaming\Vendor\svc.exe";
    public const string ProgramFilesService = @"C:\Program Files\Vendor\agent.exe";
    public const string Chrome = @"C:\Program Files\Google\Chrome\Application\chrome.exe";
}

/// <summary>Names of benign scenarios that rules declare as known false positives. Defined once so a rename cannot silently orphan a declaration.</summary>
public static class ScenarioNames
{
    public const string BuildSystemSpawnsManyShells = "build-system-spawns-many-shells";
    public const string PerUserUpdaterService = "per-user-updater-service-from-appdata";
    public const string AdminMacroRunsCScript = "admin-macro-runs-cscript-from-excel";
}
