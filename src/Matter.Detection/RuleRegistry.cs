using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Matter.Detection.Validation;

namespace Matter.Detection;

public enum CompatibilityIssueCode
{
    InvalidId = 1,
    ExperimentalNotLabelled = 2,
    MaturityNotPermitted = 3,
    EngineApiOutOfRange = 4,
    NoInputs = 5,
    UnsupportedInput = 6,
    MissingDocumentation = 7,
    InvalidBudget = 8,
    LimitsTooHighForExperimental = 9,
    InvalidVersion = 10,
    DuplicateVersion = 11,
    ValidationPackIncomplete = 12,
    ValidationFailed = 13,
}

public sealed record CompatibilityIssue(CompatibilityIssueCode Code, string Detail);

public sealed record RegistrationResult(bool Accepted, IReadOnlyList<CompatibilityIssue> Issues);

public enum EnableOutcome
{
    Enabled = 0,
    NotFound = 1,
    VersionNotFound = 2,
}

public sealed record RegistryOptions
{
    /// <summary>
    /// Run each rule's validation pack at registration and refuse the rule if it fails. On by default. Turning it off
    /// is for the validation runner itself, which would otherwise recurse.
    /// </summary>
    public bool ValidateOnRegister { get; init; } = true;
}

public sealed record RuleEntry(RuleManifest Manifest, bool Enabled, bool Faulted);

/// <summary>Mutable per-rule runtime data. Only touched while the registry gate is held.</summary>
internal sealed class RuleSlot
{
    public RuleSlot(IDetectionRule rule)
    {
        Rule = rule;
        var m = rule.Manifest;
        State = new RuleStateStore(m.Budget.MaxStateEntries);
        InputMask = m.Inputs.Aggregate(0u, (mask, kind) => mask | (1u << (int)kind));
        Fingerprint = m.Fingerprint();
    }

    public IDetectionRule Rule { get; }

    public RuleStateStore State { get; private set; }

    public uint InputMask { get; }

    public string Fingerprint { get; }

    public bool Enabled { get; set; }

    public bool Faulted { get; set; }

    public int ConsecutiveFaults { get; set; }

    public long Evaluations { get; set; }

    public long FindingsEmitted { get; set; }

    public long FindingsAccepted { get; set; }

    public long BudgetExceeded { get; set; }

    public long Faults { get; set; }

    public long SlowEvaluations { get; set; }

    public long WorkUnitsTotal { get; set; }

    public int MaxWorkUnits { get; set; }

    public TimeSpan ElapsedTotal { get; set; }

    public TimeSpan MaxElapsed { get; set; }

    public string? LastFault { get; set; }

    public void ResetState() => State = new RuleStateStore(Rule.Manifest.Budget.MaxStateEntries);
}

/// <summary>
/// Holds rules, checks that each is compatible and complete before accepting it, and controls which are enabled.
/// Rules are registered disabled. Enabling is always an explicit act. At most one version of a rule is enabled.
/// </summary>
public sealed partial class RuleRegistry
{
    private static readonly Regex IdPattern = IdRegex();

    private readonly Dictionary<string, List<RuleSlot>> _rules = new(StringComparer.Ordinal);
    private readonly RegistryOptions _options;
    private RuleSlot[] _active = [];

    public RuleRegistry(RegistryOptions? options = null) => _options = options ?? new RegistryOptions();

    internal object Gate { get; } = new();

    internal RuleSlot[] ActiveSlots => _active;

    public RegistrationResult Register(IDetectionRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var issues = Check(rule);
        lock (Gate)
        {
            if (_rules.TryGetValue(rule.Manifest.Id, out var existing) && existing.Any(s => s.Rule.Manifest.Version == rule.Manifest.Version))
            {
                issues.Add(new CompatibilityIssue(CompatibilityIssueCode.DuplicateVersion, $"{rule.Manifest.Id} {rule.Manifest.Version} is already registered."));
            }

            if (issues.Count > 0)
            {
                return new RegistrationResult(false, issues);
            }

            if (!_rules.TryGetValue(rule.Manifest.Id, out var list))
            {
                list = [];
                _rules[rule.Manifest.Id] = list;
            }

            list.Add(new RuleSlot(rule));
            return new RegistrationResult(true, []);
        }
    }

    public EnableOutcome Enable(string ruleId, Version? version = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(ruleId);
        lock (Gate)
        {
            if (!_rules.TryGetValue(ruleId, out var list))
            {
                return EnableOutcome.NotFound;
            }

            var target = version is null
                ? list.OrderByDescending(s => s.Rule.Manifest.Version).First()
                : list.FirstOrDefault(s => s.Rule.Manifest.Version == version);
            if (target is null)
            {
                return EnableOutcome.VersionNotFound;
            }

            foreach (var other in list.Where(s => !ReferenceEquals(s, target) && s.Enabled))
            {
                other.Enabled = false;
                other.ResetState();
            }

            if (target.Faulted || !target.Enabled)
            {
                target.ResetState();
            }

            target.Enabled = true;
            target.Faulted = false;
            target.ConsecutiveFaults = 0;
            Rebuild();
            return EnableOutcome.Enabled;
        }
    }

    public bool Disable(string ruleId)
    {
        ArgumentException.ThrowIfNullOrEmpty(ruleId);
        lock (Gate)
        {
            if (!_rules.TryGetValue(ruleId, out var list))
            {
                return false;
            }

            foreach (var slot in list)
            {
                slot.Enabled = false;
                slot.ResetState();
            }

            Rebuild();
            return true;
        }
    }

    public IReadOnlyList<RuleEntry> List()
    {
        lock (Gate)
        {
            return [.. _rules.Values.SelectMany(l => l).OrderBy(s => s.Rule.Manifest.Id, StringComparer.Ordinal).ThenBy(s => s.Rule.Manifest.Version)
                .Select(s => new RuleEntry(s.Rule.Manifest, s.Enabled, s.Faulted))];
        }
    }

    internal IReadOnlyList<RuleSlot> AllSlots() => [.. _rules.Values.SelectMany(l => l).OrderBy(s => s.Rule.Manifest.Id, StringComparer.Ordinal).ThenBy(s => s.Rule.Manifest.Version)];

    internal void Quarantine(RuleSlot slot)
    {
        slot.Faulted = true;
        slot.ResetState();
        Rebuild();
    }

    private void Rebuild() =>
        _active = [.. _rules.Values.SelectMany(l => l).Where(s => s.Enabled && !s.Faulted)
            .OrderBy(s => s.Rule.Manifest.Id, StringComparer.Ordinal).ThenBy(s => s.Rule.Manifest.Version)];

    private List<CompatibilityIssue> Check(IDetectionRule rule)
    {
        var m = rule.Manifest;
        var issues = new List<CompatibilityIssue>();
        void Add(CompatibilityIssueCode code, string detail) => issues.Add(new CompatibilityIssue(code, detail));

        if (string.IsNullOrWhiteSpace(m.Id) || !IdPattern.IsMatch(m.Id))
        {
            Add(CompatibilityIssueCode.InvalidId, "The id must look like MATTER.EXP.CATEGORY.0001.");
        }

        if (m.Version is null || m.Version.Build < 0)
        {
            Add(CompatibilityIssueCode.InvalidVersion, "The version needs major, minor and build parts.");
        }

        if (m.Maturity != RuleMaturity.Experimental)
        {
            Add(CompatibilityIssueCode.MaturityNotPermitted, "No independent validation process exists, so only experimental rules are accepted.");
        }
        else
        {
            if (m.Id is null || !m.Id.Contains(".EXP.", StringComparison.Ordinal) || m.Title is null || !m.Title.StartsWith(DetectionText.ExperimentalLabel, StringComparison.Ordinal))
            {
                Add(CompatibilityIssueCode.ExperimentalNotLabelled, $"Experimental rules need an EXP id segment and a title starting with {DetectionText.ExperimentalLabel}.");
            }

            if (m.MaxSeverity > DetectionSeverity.High || m.MaxConfidence > DetectionConfidence.Medium)
            {
                Add(CompatibilityIssueCode.LimitsTooHighForExperimental, "Experimental rules may not claim critical severity or high confidence.");
            }
        }

        if (m.MinEngineApi > DetectionEngine.ApiVersion || m.MaxEngineApi < DetectionEngine.ApiVersion)
        {
            Add(CompatibilityIssueCode.EngineApiOutOfRange, $"The engine API is {DetectionEngine.ApiVersion}; the rule supports {m.MinEngineApi} to {m.MaxEngineApi}.");
        }

        if (m.Inputs is null || m.Inputs.Count == 0)
        {
            Add(CompatibilityIssueCode.NoInputs, "The rule subscribes to no inputs.");
        }
        else if (m.Inputs.Any(i => !Enum.IsDefined(i)))
        {
            Add(CompatibilityIssueCode.UnsupportedInput, "The rule subscribes to an input this engine does not provide.");
        }

        if (string.IsNullOrWhiteSpace(m.Title) || string.IsNullOrWhiteSpace(m.Description) || string.IsNullOrWhiteSpace(m.Rationale) || string.IsNullOrWhiteSpace(m.Author))
        {
            Add(CompatibilityIssueCode.MissingDocumentation, "Title, description, rationale and author are required.");
        }

        var b = m.Budget;
        if (b is null || b.MaxWorkUnitsPerEvaluation is < 1 or > DetectionOptions.HardMaxRuleWorkUnits
            || b.MaxStateEntries is < 0 or > DetectionOptions.HardMaxRuleStateEntries
            || b.MaxElapsedPerEvaluation <= TimeSpan.Zero || b.MaxElapsedPerEvaluation > TimeSpan.FromSeconds(1))
        {
            Add(CompatibilityIssueCode.InvalidBudget, "The budget is missing or outside the engine's hard limits.");
        }

        if (issues.Count > 0)
        {
            return issues;
        }

        var structure = ValidationPackStructure.Check(m, rule.Validation);
        foreach (var s in structure)
        {
            Add(CompatibilityIssueCode.ValidationPackIncomplete, s);
        }

        if (structure.Count == 0 && _options.ValidateOnRegister)
        {
            var report = ValidationRunner.Run(rule);
            if (!report.Passed)
            {
                Add(CompatibilityIssueCode.ValidationFailed, string.Join("; ", report.Failures));
            }
        }

        return issues;
    }

    [GeneratedRegex(@"^MATTER\.(EXP|STD)\.[A-Z0-9]{2,12}\.[0-9]{4}$", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex IdRegex();
}
