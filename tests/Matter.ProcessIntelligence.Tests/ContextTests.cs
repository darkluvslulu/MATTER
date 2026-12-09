using System;
using System.Linq;
using Matter.Contracts;
using Matter.ProcessIntelligence;
using Xunit;

namespace Matter.ProcessIntelligence.Tests;

public sealed class ImageLocationTests
{
    private static readonly ImageLocationClassifier C = new();

    [Theory]
    [InlineData(@"C:\Windows\System32\cmd.exe", ImageLocationClass.SystemDirectory)]
    [InlineData(@"c:\windows\syswow64\cmd.exe", ImageLocationClass.SystemDirectory)]
    [InlineData(@"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe", ImageLocationClass.SystemDirectory)]
    [InlineData(@"C:\Windows\explorer.exe", ImageLocationClass.WindowsDirectory)]
    [InlineData(@"C:\Windows\Temp\x.exe", ImageLocationClass.Temporary)]
    [InlineData(@"C:\Windows\Tasks\x.exe", ImageLocationClass.Temporary)]
    [InlineData(@"C:\Program Files\App\a.exe", ImageLocationClass.ProgramFiles)]
    [InlineData(@"C:\Program Files (x86)\App\a.exe", ImageLocationClass.ProgramFiles)]
    [InlineData(@"C:\ProgramData\x\a.exe", ImageLocationClass.ProgramData)]
    [InlineData(@"C:\Users\bob\Downloads\a.exe", ImageLocationClass.UserProfile)]
    [InlineData(@"C:\Users\bob\AppData\Local\Programs\a.exe", ImageLocationClass.UserProfile)]
    [InlineData(@"C:\Users\bob\AppData\Local\Temp\a.exe", ImageLocationClass.Temporary)]
    [InlineData(@"D:\tools\a.exe", ImageLocationClass.OtherLocal)]
    [InlineData(@"\\server\share\a.exe", ImageLocationClass.Network)]
    [InlineData(@"\\?\UNC\server\share\a.exe", ImageLocationClass.Network)]
    [InlineData(@"\\?\C:\Windows\System32\cmd.exe", ImageLocationClass.SystemDirectory)]
    [InlineData(@"relative\a.exe", ImageLocationClass.Unknown)]
    [InlineData(@"C:\Windows\System32\..\Temp\a.exe", ImageLocationClass.Unknown)]
    [InlineData("", ImageLocationClass.Unknown)]
    public void Paths_are_classified(string path, ImageLocationClass expected) => Assert.Equal(expected, C.Classify(path));

    [Fact]
    public void A_look_alike_system_folder_on_another_drive_is_not_the_system_directory()
    {
        Assert.Equal(ImageLocationClass.OtherLocal, C.Classify(@"D:\Windows\System32\svchost.exe"));
    }

    [Fact]
    public void A_look_alike_sibling_folder_is_not_the_system_directory()
    {
        Assert.Equal(ImageLocationClass.OtherLocal, C.Classify(@"C:\Windows.old\System32\svchost.exe"));
    }

    [Fact]
    public void Null_control_characters_and_oversized_paths_are_unknown()
    {
        Assert.Equal(ImageLocationClass.Unknown, C.Classify(null));
        Assert.Equal(ImageLocationClass.Unknown, C.Classify("C:\\a\u0000b.exe"));
        Assert.Equal(ImageLocationClass.Unknown, C.Classify(@"C:\" + new string('a', 3000)));
    }

    [Fact]
    public void The_windows_directory_is_configurable()
    {
        var c = new ImageLocationClassifier(@"D:\WinNT");
        Assert.Equal(ImageLocationClass.SystemDirectory, c.Classify(@"D:\WinNT\System32\a.exe"));
        Assert.Equal(ImageLocationClass.OtherLocal, c.Classify(@"C:\Windows\System32\a.exe"));
    }
}

public sealed class RoleTests
{
    [Theory]
    [InlineData(@"C:\Program Files\Microsoft Office\root\Office16\WINWORD.EXE", ProcessRole.OfficeApplication)]
    [InlineData(@"C:\Windows\System32\cmd.exe", ProcessRole.ScriptInterpreter)]
    [InlineData("C:/x/chrome.exe", ProcessRole.Browser)]
    [InlineData(@"C:\Windows\System32\certutil.exe", ProcessRole.SystemUtility)]
    [InlineData(@"C:\Windows\System32\services.exe", ProcessRole.ServiceControlManager)]
    [InlineData(@"C:\Windows\System32\svchost.exe", ProcessRole.ServiceHost)]
    [InlineData(@"C:\x\notepad.exe", ProcessRole.Unknown)]
    [InlineData(null, ProcessRole.Unknown)]
    public void Roles_follow_the_file_name(string? path, ProcessRole expected) =>
        Assert.Equal(expected, ProcessRoleCatalog.Default.RoleOf(path));

    [Fact]
    public void The_catalog_can_be_replaced()
    {
        var c = new ProcessRoleCatalog(new System.Collections.Generic.Dictionary<string, ProcessRole> { ["mytool.exe"] = ProcessRole.SystemUtility });
        Assert.Equal(ProcessRole.SystemUtility, c.RoleOf(@"C:\a\MyTool.exe"));
        Assert.Equal(ProcessRole.Unknown, c.RoleOf(@"C:\a\cmd.exe"));
    }
}

public sealed class DescriberTests
{
    private const string Sys = @"C:\Windows\System32\";
    private static readonly RelationshipDescriber D = new();

    private static (ProcessIntelligenceEngine E, RelationshipContext? Ctx) Run(
        (int Pid, int Start, int? Ppid, string Path)[] processes,
        ProcessIdentity target,
        Action<ProcessIntelligenceEngine>? extra = null)
    {
        var e = new ProcessIntelligenceEngine();
        foreach (var p in processes)
        {
            e.Apply(T.Start(p.Pid, p.Start, p.Ppid, p.Path));
        }

        extra?.Invoke(e);
        return (e, D.Describe(e, target));
    }

    [Fact]
    public void Office_starting_a_script_interpreter_is_tagged_as_a_relationship_not_a_verdict()
    {
        var (_, ctx) = Run(
            [(1, 0, null, @"C:\Program Files\Microsoft Office\WINWORD.EXE"), (2, 5, 1, Sys + @"WindowsPowerShell\v1.0\powershell.exe")],
            T.Id(2, 5));
        Assert.Contains(RelationshipTag.OfficeApplicationStartedScriptInterpreter, ctx!.Tags);
        Assert.Equal([ProcessRole.ScriptInterpreter, ProcessRole.OfficeApplication], ctx.RoleChain);
    }

    [Fact]
    public void Browser_children_are_tagged_unless_they_are_browsers()
    {
        var procs = new (int, int, int?, string)[]
        {
            (1, 0, null, @"C:\Program Files\Google\Chrome\chrome.exe"),
            (2, 1, 1, @"C:\Program Files\Google\Chrome\chrome.exe"),
            (3, 2, 1, Sys + "cmd.exe"),
        };
        var (e, helper) = Run(procs, T.Id(2, 1));
        Assert.DoesNotContain(RelationshipTag.BrowserStartedNonBrowser, helper!.Tags);
        Assert.Contains(RelationshipTag.BrowserStartedNonBrowser, D.Describe(e, T.Id(3, 2))!.Tags);
    }

    [Fact]
    public void A_system_binary_name_outside_the_system_directory_is_tagged()
    {
        var (_, ctx) = Run([(1, 0, null, @"C:\Users\bob\AppData\Local\Temp\svchost.exe")], T.Id(1, 0));
        Assert.Contains(RelationshipTag.SystemBinaryNameOutsideSystemDirectory, ctx!.Tags);
        Assert.Contains(RelationshipTag.ImageInUserWritableLocation, ctx.Tags);
    }

    [Fact]
    public void A_genuine_system_binary_is_not_tagged()
    {
        var (_, ctx) = Run([(1, 0, null, Sys + "svchost.exe")], T.Id(1, 0));
        Assert.Empty(ctx!.Tags);
    }

    [Fact]
    public void A_user_installed_python_is_not_tagged_as_masquerading()
    {
        var (_, ctx) = Run([(1, 0, null, @"C:\Users\bob\AppData\Local\Programs\Python\python.exe")], T.Id(1, 0));
        Assert.DoesNotContain(RelationshipTag.SystemBinaryNameOutsideSystemDirectory, ctx!.Tags);
    }

    [Fact]
    public void A_service_starting_an_image_in_a_user_writable_location_is_tagged()
    {
        var (_, ctx) = Run(
            [(1, 0, null, Sys + "services.exe"), (2, 5, 1, @"C:\Users\bob\Downloads\svc.exe")],
            T.Id(2, 5));
        Assert.Contains(RelationshipTag.ServiceStartedImageInUserWritableLocation, ctx!.Tags);
    }

    [Fact]
    public void A_service_starting_a_program_files_image_is_not_tagged()
    {
        var (_, ctx) = Run(
            [(1, 0, null, Sys + "services.exe"), (2, 5, 1, @"C:\Program Files\App\svc.exe")],
            T.Id(2, 5));
        Assert.Empty(ctx!.Tags);
    }

    [Fact]
    public void Higher_integrity_and_a_different_account_are_described_from_security_context()
    {
        var (_, ctx) = Run(
            [(1, 0, null, @"C:\Windows\explorer.exe"), (2, 5, 1, @"C:\Program Files\App\a.exe")],
            T.Id(2, 5),
            e =>
            {
                e.Apply(T.Enriched(1, 0, T.Meta(sid: "S-1-5-21-1-2-3-1001", integrity: IntegrityLevel.Medium)));
                e.Apply(T.Enriched(2, 5, T.Meta(sid: "S-1-5-18", integrity: IntegrityLevel.System)));
            });
        Assert.Equal(PrivilegeRelation.ChildHigherIntegrity, ctx!.Privilege);
        Assert.True(ctx.AccountDiffersFromParent);
        Assert.Contains(RelationshipTag.IntegrityRaisedOverParent, ctx.Tags);
        Assert.Contains(RelationshipTag.AccountDiffersFromParent, ctx.Tags);
    }

    [Fact]
    public void Privilege_is_unknown_when_security_context_is_unavailable()
    {
        var (_, ctx) = Run(
            [(1, 0, null, @"C:\Windows\explorer.exe"), (2, 5, 1, @"C:\Program Files\App\a.exe")],
            T.Id(2, 5),
            e => e.Apply(T.Enriched(2, 5, T.Meta(sid: "S-1-5-18", integrity: IntegrityLevel.System))));
        Assert.Equal(PrivilegeRelation.Unknown, ctx!.Privilege);
        Assert.DoesNotContain(RelationshipTag.IntegrityRaisedOverParent, ctx.Tags);
    }

    [Fact]
    public void Inaccessible_security_context_is_not_treated_as_a_difference()
    {
        var (_, ctx) = Run(
            [(1, 0, null, @"C:\Windows\explorer.exe"), (2, 5, 1, @"C:\Program Files\App\a.exe")],
            T.Id(2, 5),
            e =>
            {
                e.Apply(T.Enriched(1, 0, T.Meta(security: MetadataState.AccessDenied)));
                e.Apply(T.Enriched(2, 5, T.Meta(sid: "S-1-5-18", integrity: IntegrityLevel.System)));
            });
        Assert.False(ctx!.AccountDiffersFromParent);
    }

    [Fact]
    public void Unresolved_parentage_and_image_conflicts_are_tagged()
    {
        var (_, orphan) = Run([(2, 5, 99, @"C:\Program Files\App\a.exe")], T.Id(2, 5));
        Assert.Contains(RelationshipTag.ParentNotObserved, orphan!.Tags);

        var (_, conflict) = Run(
            [(2, 5, null, @"C:\Program Files\App\a.exe")],
            T.Id(2, 5),
            e => e.Apply(T.Enriched(2, 5, T.Meta(path: @"C:\Other\b.exe"))));
        Assert.Contains(RelationshipTag.ImageIdentityConflict, conflict!.Tags);
    }

    [Fact]
    public void A_reused_parent_id_is_tagged()
    {
        var (_, ctx) = Run(
            [(10, 0, null, @"C:.exe")],
            T.Id(30, 150),
            e =>
            {
                e.Apply(T.Exit(10, 0, 100));
                e.Apply(T.Start(10, 200));
                e.Apply(T.Start(30, 150, 10, @"C:.exe"));
            });
        Assert.Contains(RelationshipTag.ParentIdReused, ctx!.Tags);
    }

    [Fact]
    public void Describing_an_unknown_process_returns_nothing()
    {
        Assert.Null(D.Describe(new ProcessIntelligenceEngine(), T.Id(1, 1)));
    }

    [Fact]
    public void Description_is_deterministic()
    {
        var (e, a) = Run([(1, 0, null, @"C:\Users\bob\x.exe")], T.Id(1, 0));
        var b = D.Describe(e, T.Id(1, 0))!;
        Assert.Equal(a!.Tags, b.Tags);
        Assert.Equal(a.Location, b.Location);
    }

    [Fact]
    public void The_context_type_carries_no_verdict_score_or_action()
    {
        var banned = new[] { "score", "severity", "verdict", "malicious", "suspicious", "action", "risk", "block", "kill", "terminate" };
        var names = typeof(RelationshipContext).GetProperties().Select(p => p.Name.ToUpperInvariant()).ToList();
        foreach (var word in banned)
        {
            Assert.DoesNotContain(names, n => n.Contains(word.ToUpperInvariant(), StringComparison.Ordinal));
        }
    }
}
