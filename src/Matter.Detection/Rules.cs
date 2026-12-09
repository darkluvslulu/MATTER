using System;
using System.Collections.Generic;
using Matter.Contracts;
using Matter.ProcessIntelligence;
using Matter.Detection.Validation;

namespace Matter.Detection;

/// <summary>Read-only access to process intelligence for rules. Lookups spend work units.</summary>
public interface IProcessContextSource
{
    ProcessView? GetProcess(ProcessIdentity identity);

    ProcessAncestry? GetAncestry(ProcessIdentity identity);

    IReadOnlyList<ProcessView> GetChildren(ProcessIdentity identity);

    RelationshipContext? Describe(ProcessIdentity identity);

    ImageLocationClass ClassifyLocation(string? path);
}

/// <summary>Adapts the process intelligence engine. Reads only; nothing here can act on a process.</summary>
public sealed class ProcessEngineContextSource : IProcessContextSource
{
    private readonly ProcessIntelligenceEngine _engine;
    private readonly RelationshipDescriber _describer;
    private readonly ImageLocationClassifier _locations;

    public ProcessEngineContextSource(ProcessIntelligenceEngine engine, RelationshipDescriber? describer = null, ImageLocationClassifier? locations = null)
    {
        ArgumentNullException.ThrowIfNull(engine);
        _engine = engine;
        _locations = locations ?? new ImageLocationClassifier();
        _describer = describer ?? new RelationshipDescriber(locations: _locations);
    }

    public ProcessView? GetProcess(ProcessIdentity identity) => _engine.TryGet(identity);

    public ProcessAncestry? GetAncestry(ProcessIdentity identity) => _engine.GetAncestry(identity);

    public IReadOnlyList<ProcessView> GetChildren(ProcessIdentity identity) => _engine.GetChildren(identity);

    public RelationshipContext? Describe(ProcessIdentity identity) => _describer.Describe(_engine, identity);

    public ImageLocationClass ClassifyLocation(string? path) => _locations.Classify(path);
}

/// <summary>Thrown inside a rule when it overspends its budget. The engine catches it, discards the evaluation and counts it.</summary>
public sealed class DetectionBudgetExceededException : Exception
{
    public DetectionBudgetExceededException()
        : base("The rule exceeded its work budget for this evaluation.")
    {
    }

    public DetectionBudgetExceededException(string message)
        : base(message)
    {
    }

    public DetectionBudgetExceededException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// What a rule sees during one evaluation. Every lookup and state operation spends work units. Budgets are
/// cooperative: the engine cannot pre-empt a rule that loops without calling the context, so slow rules are also
/// detected after the fact by elapsed time and quarantined.
/// </summary>
public sealed class RuleContext
{
    private readonly IProcessContextSource _processes;
    private readonly List<Finding> _findings = [];
    private readonly int _maxFindings;
    private int _remaining;

    internal RuleContext(DetectionInput input, RuleStateStore state, IProcessContextSource processes, int budget, int maxFindings)
    {
        Input = input;
        State = state;
        _processes = processes;
        _remaining = budget;
        Budget = budget;
        _maxFindings = maxFindings;
    }

    public DetectionInput Input { get; }

    public DateTimeOffset Time => Input.Time;

    public RuleStateStore State { get; }

    public int Budget { get; }

    public int WorkUnitsUsed => Budget - _remaining;

    internal IReadOnlyList<Finding> Findings => _findings;

    internal long FindingsOverLimit { get; private set; }

    public void Charge(int units = 1)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(units);
        if (units > _remaining)
        {
            _remaining = 0;
            throw new DetectionBudgetExceededException();
        }

        _remaining -= units;
    }

    public void Emit(Finding finding)
    {
        ArgumentNullException.ThrowIfNull(finding);
        Charge();
        if (_findings.Count >= _maxFindings)
        {
            FindingsOverLimit++;
            return;
        }

        _findings.Add(finding);
    }

    public ProcessView? GetProcess(ProcessIdentity identity)
    {
        Charge();
        return _processes.GetProcess(identity);
    }

    public ProcessAncestry? GetAncestry(ProcessIdentity identity)
    {
        Charge(5);
        return _processes.GetAncestry(identity);
    }

    public IReadOnlyList<ProcessView> GetChildren(ProcessIdentity identity)
    {
        Charge(5);
        return _processes.GetChildren(identity);
    }

    public RelationshipContext? Describe(ProcessIdentity identity)
    {
        Charge(5);
        return _processes.Describe(identity);
    }

    public ImageLocationClass ClassifyLocation(string? path)
    {
        Charge();
        return _processes.ClassifyLocation(path);
    }
}

/// <summary>A detection rule. Rules read inputs and emit findings. They cannot act on the system.</summary>
public interface IDetectionRule
{
    RuleManifest Manifest { get; }

    /// <summary>Test cases and expectations that prove the rule. Required for registration.</summary>
    RuleValidationPack Validation { get; }

    void Evaluate(RuleContext context, DetectionInput input);
}

/// <summary>Base for rules that read several kinds of input.</summary>
public abstract class DetectionRuleBase : IDetectionRule
{
    public abstract RuleManifest Manifest { get; }

    public abstract RuleValidationPack Validation { get; }

    public abstract void Evaluate(RuleContext context, DetectionInput input);
}

/// <summary>Base for rules that read one kind of input, so the rule body is typed.</summary>
public abstract class TypedDetectionRule<TInput> : DetectionRuleBase
    where TInput : DetectionInput
{
    public sealed override void Evaluate(RuleContext context, DetectionInput input)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (input is TInput typed)
        {
            EvaluateTyped(context, typed);
        }
    }

    protected abstract void EvaluateTyped(RuleContext context, TInput input);
}
