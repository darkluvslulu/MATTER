using System.Collections.Generic;

namespace Matter.Detection.Experimental;

/// <summary>
/// The rules shipped for research. All are experimental: written by the project's authors, tested only on synthetic
/// telemetry, and not independently validated. None is enabled by default.
/// </summary>
public static class ExperimentalRules
{
    public static IReadOnlyList<IDetectionRule> All { get; } =
    [
        new OfficeSpawnsScriptInterpreterRule(),
        new InterpreterBurstRule(),
        new ServiceImageStartedRule(),
    ];
}
