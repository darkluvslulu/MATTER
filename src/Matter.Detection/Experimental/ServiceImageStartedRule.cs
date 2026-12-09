using System;
using System.Collections.Generic;
using System.Globalization;
using Matter.Contracts;
using Matter.Detection.Validation;
using Matter.ProcessIntelligence;

namespace Matter.Detection.Experimental;

/// <summary>
/// EXPERIMENTAL. Correlates a service installation whose image is in a user-writable location with a process started
/// from that same image shortly afterwards, in either delivery order. Per-user software that installs a service from
/// the user profile does the same thing.
/// </summary>
public sealed class ServiceImageStartedRule : DetectionRuleBase
{
    public const string RuleId = "MATTER.EXP.PERSIST.0003";
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    public static readonly RuleManifest Definition = new()
    {
        Id = RuleId,
        Version = new Version(0, 1, 0),
        Title = $"{DetectionText.ExperimentalLabel} Service image in a user-writable location was started",
        Description = $"A service was installed whose executable is in a user-writable or remote location, and a process started from that executable within {Window.TotalMinutes:0} minutes after the installation.",
        Rationale = "Services that run from locations any user can modify can be replaced without administrator rights. Installing one and running it is recorded as context; some per-user software does this legitimately.",
        Author = "MATTER contributors (synthetic validation only)",
        Maturity = RuleMaturity.Experimental,
        Inputs = [DetectionInputKind.ServiceInstalled, DetectionInputKind.ProcessStarted],
        MaxSeverity = DetectionSeverity.High,
        MaxConfidence = DetectionConfidence.Medium,
        KnownLimitations =
        [
            "Matches by executable path text only. Different spellings of one file (short names, links, relative forms) will not match.",
            "Paths with unexpanded environment variables or without a recognisable .exe are ignored rather than guessed.",
            "A process started before its service installation event is not matched, because the order is the evidence.",
            "Installation events come from the Windows event log and can be missing, delayed or cleared by someone with administrator rights.",
            "Locations are classified by path prefix, not by actual permissions, which can be changed.",
            "Per-user updaters, portable tools installed as services and developer builds trigger it.",
            "State is bounded; under heavy churn older installations are forgotten and a match can be missed.",
        ],
        Budget = new RuleBudget { MaxWorkUnitsPerEvaluation = 60, MaxStateEntries = 256 + 512 },
    };

    private static readonly Lazy<RuleValidationPack> Pack = new(BuildPack);

    public override RuleManifest Manifest => Definition;

    public override RuleValidationPack Validation => Pack.Value;

    public override void Evaluate(RuleContext context, DetectionInput input)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(input);
        var services = context.State.Store<ServiceRecord>("installed-services", Window, maxKeys: 256);
        var starts = context.State.Store<StartRecord>("started-processes", Window, maxKeys: 512);
        context.Charge(2);

        switch (input)
        {
            case ServiceInstalledInput installed:
                {
                    var path = ServiceImagePath.Extract(installed.Service.ImagePath);
                    if (path is null || !context.ClassifyLocation(path).IsUserWritableOrRemote())
                    {
                        return;
                    }

                    var key = ServiceImagePath.Key(path);
                    var record = new ServiceRecord(installed.Event, installed.Service.ServiceName, path);
                    services.Put(key, input.Time, record);
                    if (starts.TryGetLater(key, input.Time, out var start, out _))
                    {
                        Emit(context, record, start, input.Time, start.Time);
                    }

                    break;
                }

            case ProcessStartInput started when !started.IsBaseline:
                {
                    var path = started.Process.ImagePath;
                    if (path is null || !context.ClassifyLocation(path).IsUserWritableOrRemote())
                    {
                        return;
                    }

                    var key = ServiceImagePath.Key(path);
                    var record = new StartRecord(started.Event, started.Process.Identity, started.Relationship?.ParentRole == ProcessRole.ServiceControlManager, input.Time);
                    starts.Put(key, input.Time, record);
                    if (services.TryGetEarlier(key, input.Time, out var service, out var installedAt))
                    {
                        Emit(context, service, record, installedAt, input.Time);
                    }

                    break;
                }

            default:
                break;
        }
    }

    private static void Emit(RuleContext context, ServiceRecord service, StartRecord start, DateTimeOffset installedAt, DateTimeOffset startedAt)
    {
        var gap = (startedAt - installedAt).TotalSeconds;
        var evidence = new List<EvidenceItem>
        {
            new()
            {
                Code = "SERVICE_IMAGE_USER_WRITABLE",
                Description = "A service was installed whose executable is in a user-writable or remote location.",
                Points = 25,
                Facts = [new EvidenceFact("service_name", service.Name), new EvidenceFact("image_path", service.Path)],
            },
            new()
            {
                Code = "PROCESS_STARTED_FROM_SERVICE_IMAGE",
                Description = "A process started from that executable after the installation.",
                Points = 25,
                Facts = [new EvidenceFact("seconds_after_install", gap.ToString("0", CultureInfo.InvariantCulture))],
            },
        };

        if (start.ParentIsServiceControlManager)
        {
            evidence.Add(new EvidenceItem
            {
                Code = "STARTED_BY_SERVICE_CONTROL_MANAGER",
                Description = "The process was started by the service control manager, as a running service would be.",
                Points = 10,
            });
        }

        context.Emit(new Finding
        {
            DedupKey = $"image:{ServiceImagePath.Key(service.Path)}",
            Summary = "A service image in a user-writable location was installed and then started.",
            Severity = DetectionSeverity.High,
            Confidence = start.ParentIsServiceControlManager ? DetectionConfidence.Medium : DetectionConfidence.Low,
            Evidence = evidence,
            Subject = start.Identity,
            RelatedEvents = [service.Event, start.Event],
            DataQualityNotes = start.ParentIsServiceControlManager ? [] : ["The process's parent was not seen to be the service control manager, so it may not be the service itself."],
        });
    }

    private sealed record ServiceRecord(TelemetryEvent Event, string Name, string Path);

    private sealed record StartRecord(TelemetryEvent Event, ProcessIdentity Identity, bool ParentIsServiceControlManager, DateTimeOffset Time);

    private static RuleValidationPack BuildPack()
    {
        var cases = new List<DetectionCase>();
        var t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "install-then-start-by-scm",
            Kind = CaseKind.Positive,
            Description = "A service is installed from the user profile and the service control manager starts it.",
            Events =
            [
                t.Start(600, -100, 4, Paths.Services),
                t.ServiceInstalled("VendorSvc", Paths.AppDataService, 0),
                t.Start(700, 30, 600, Paths.AppDataService),
            ],
            Expected =
            [
                new ExpectedAlert
                {
                    EvidenceCodes = ["SERVICE_IMAGE_USER_WRITABLE", "PROCESS_STARTED_FROM_SERVICE_IMAGE", "STARTED_BY_SERVICE_CONTROL_MANAGER"],
                    Severity = DetectionSeverity.High,
                    Confidence = DetectionConfidence.Medium,
                    MinScore = 60,
                    MaxScore = 60,
                    Occurrences = 1,
                },
            ],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "start-delivered-before-install-event",
            Kind = CaseKind.Positive,
            Description = "The start event reaches the engine before the installation event, although the installation happened first. Correlation must not depend on delivery order.",
            Events =
            [
                t.Start(700, 30, null, Paths.AppDataService),
                t.ServiceInstalled("VendorSvc", Paths.AppDataService, 0),
            ],
            Expected =
            [
                new ExpectedAlert
                {
                    EvidenceCodes = ["SERVICE_IMAGE_USER_WRITABLE", "PROCESS_STARTED_FROM_SERVICE_IMAGE"],
                    AbsentEvidenceCodes = ["STARTED_BY_SERVICE_CONTROL_MANAGER"],
                    Severity = DetectionSeverity.High,
                    Confidence = DetectionConfidence.Low,
                    MinScore = 50,
                    MaxScore = 50,
                    Occurrences = 1,
                },
            ],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "quoted-path-with-arguments",
            Kind = CaseKind.Regression,
            Description = "The service image path is a quoted executable followed by arguments. The executable must still be matched.",
            RegressionReference = "Service image paths carry arguments; extraction must not compare the whole string.",
            Events =
            [
                t.ServiceInstalled("VendorSvc", "\"" + Paths.AppDataService + "\" --run --quiet", 0),
                t.Start(700, 20, null, Paths.AppDataService.ToUpperInvariant()),
            ],
            Expected =
            [
                new ExpectedAlert
                {
                    EvidenceCodes = ["SERVICE_IMAGE_USER_WRITABLE", "PROCESS_STARTED_FROM_SERVICE_IMAGE"],
                    Severity = DetectionSeverity.High,
                    Confidence = DetectionConfidence.Low,
                    Occurrences = 1,
                },
            ],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "service-in-program-files",
            Kind = CaseKind.Negative,
            Description = "An ordinary installation under Program Files.",
            Events =
            [
                t.Start(600, -100, 4, Paths.Services),
                t.ServiceInstalled("VendorAgent", Paths.ProgramFilesService, 0),
                t.Start(700, 30, 600, Paths.ProgramFilesService),
            ],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "process-started-before-installation",
            Kind = CaseKind.Negative,
            Description = "The program ran before the service was installed. The order is the evidence, so this is not a match.",
            Events = [t.Start(700, 0, null, Paths.AppDataService), t.ServiceInstalled("VendorSvc", Paths.AppDataService, 60)],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "start-long-after-installation",
            Kind = CaseKind.Negative,
            Description = "The start is twenty minutes after the installation, outside the window.",
            Events = [t.ServiceInstalled("VendorSvc", Paths.AppDataService, 0), t.Start(700, 1200, null, Paths.AppDataService)],
        });

        t = new SyntheticTelemetry();
        cases.Add(new DetectionCase
        {
            Name = "unexpanded-environment-variable-is-not-guessed",
            Kind = CaseKind.Regression,
            Description = "A service path with an unexpanded variable cannot be compared reliably, so no match is claimed.",
            RegressionReference = "Documented limitation: paths with environment variables are ignored rather than guessed.",
            Events = [t.ServiceInstalled("VendorSvc", @"%APPDATA%\Vendor\svc.exe", 0), t.Start(700, 20, null, Paths.AppDataService)],
        });

        return new RuleValidationPack
        {
            Cases = cases,
            KnownFalsePositives =
            [
                new KnownFalsePositive(ScenarioNames.PerUserUpdaterService, "Some per-user software installs and runs a service from the user profile."),
            ],
        };
    }
}
