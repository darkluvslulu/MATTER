using System;
using System.Collections.Generic;
using Matter.Contracts;
using Matter.Detection.Experimental;

namespace Matter.Detection.Validation;

/// <summary>A synthetic scenario of ordinary behaviour, used to look for false positives.</summary>
public sealed record BenignScenario(string Name, string Description, IReadOnlyList<ProcessedTelemetry> Events);

/// <summary>
/// Synthetic benign scenarios every rule is run against. It is small and invented by the rule authors. A rule that
/// stays quiet here has shown only that it stays quiet here: this is a regression net for known cases and says
/// nothing about the false positive rate on real systems.
/// </summary>
public static class BenignCorpus
{
    private static readonly Lazy<IReadOnlyList<BenignScenario>> Scenarios = new(Build);

    public static IReadOnlyList<BenignScenario> All => Scenarios.Value;

    private static List<BenignScenario> Build()
    {
        var list = new List<BenignScenario>();

        var t = new SyntheticTelemetry();
        list.Add(new BenignScenario("word-starts-print-helper", "Word starts a print helper.",
            [t.Start(100, 0, 4, Paths.Word), t.Start(200, 10, 100, Paths.Spooler)]));

        t = new SyntheticTelemetry();
        list.Add(new BenignScenario("interactive-shell-from-explorer", "A user opens a command prompt and PowerShell from the shell.",
            [t.Start(100, 0, 4, Paths.Explorer), t.Start(200, 10, 100, Paths.Cmd), t.Start(201, 40, 100, Paths.PowerShell)]));

        t = new SyntheticTelemetry();
        list.Add(new BenignScenario("installer-service-in-program-files", "A vendor service is installed and started from Program Files.",
            [t.Start(600, -100, 4, Paths.Services), t.ServiceInstalled("VendorAgent", Paths.ProgramFilesService, 0), t.Start(700, 20, 600, Paths.ProgramFilesService)]));

        t = new SyntheticTelemetry();
        var browser = new List<ProcessedTelemetry> { t.Start(100, 0, 4, Paths.Chrome) };
        for (var i = 0; i < 20; i++)
        {
            browser.Add(t.Start(200 + i, 5 + i, 100, Paths.Chrome));
        }

        list.Add(new BenignScenario("browser-with-helper-processes", "A browser starts twenty helper processes of its own.", browser));

        t = new SyntheticTelemetry();
        list.Add(new BenignScenario("baseline-office-and-shell", "Office and a shell were already running when collection began.",
            [t.Start(100, -500, 4, Paths.Word, baseline: true, atSeconds: 0), t.Start(200, -400, 100, Paths.PowerShell, baseline: true, atSeconds: 0)]));

        t = new SyntheticTelemetry();
        var sparse = new List<ProcessedTelemetry> { t.Start(100, 0, 4, Paths.Explorer) };
        for (var i = 0; i < 5; i++)
        {
            sparse.Add(t.Start(200 + i, 10 + (i * 120), 100, Paths.Cmd));
        }

        list.Add(new BenignScenario("sparse-shell-activity", "Five shells over ten minutes from the shell.", sparse));

        t = new SyntheticTelemetry();
        list.Add(new BenignScenario("service-start-long-after-install", "A per-user service installed two hours before it is first started.",
            [t.ServiceInstalled("VendorSvc", Paths.AppDataService, 0), t.Start(700, 7200, null, Paths.AppDataService)]));

        t = new SyntheticTelemetry();
        var build = new List<ProcessedTelemetry> { t.Start(100, 0, 4, Paths.DotNet) };
        for (var i = 0; i < 12; i++)
        {
            build.Add(t.Start(200 + i, 10 + (i * 3), 100, Paths.Cmd));
        }

        list.Add(new BenignScenario(ScenarioNames.BuildSystemSpawnsManyShells, "A build tool runs twelve command shells in 33 seconds. Known to trigger the burst rule.", build));

        t = new SyntheticTelemetry();
        list.Add(new BenignScenario(ScenarioNames.PerUserUpdaterService, "A per-user application installs a service from the user profile and starts it. Known to trigger the service rule.",
            [t.Start(600, -100, 4, Paths.Services), t.ServiceInstalled("VendorUpdater", Paths.AppDataService, 0), t.Start(700, 20, 600, Paths.AppDataService)]));

        t = new SyntheticTelemetry();
        list.Add(new BenignScenario(ScenarioNames.AdminMacroRunsCScript, "An administrator's Excel macro runs the system script host. Known to trigger the Office rule.",
            [t.Start(100, 0, 4, Paths.Excel), t.Start(200, 10, 100, Paths.CScript)]));

        return list;
    }
}
