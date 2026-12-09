using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Matter.Detection;

/// <summary>Resource limits a rule declares and the engine enforces. The engine also applies hard caps.</summary>
public sealed record RuleBudget
{
    /// <summary>Work units one evaluation may spend. Each state operation and each process lookup costs units.</summary>
    public int MaxWorkUnitsPerEvaluation { get; init; } = 500;

    /// <summary>Total capacity, in entries, of all state the rule may create.</summary>
    public int MaxStateEntries { get; init; } = 2048;

    /// <summary>Elapsed time above which one evaluation counts as a fault. Measured after the fact, never pre-emptive.</summary>
    public TimeSpan MaxElapsedPerEvaluation { get; init; } = TimeSpan.FromMilliseconds(50);
}

/// <summary>Everything a reviewer needs to know about a rule without reading its code.</summary>
public sealed record RuleManifest
{
    /// <summary>Form MATTER.EXP.CATEGORY.0001. Experimental rules must carry the EXP segment.</summary>
    public required string Id { get; init; }

    public required Version Version { get; init; }

    /// <summary>Experimental rules must start with the experimental label.</summary>
    public required string Title { get; init; }

    public required string Description { get; init; }

    /// <summary>Why the behaviour is worth recording, in plain terms, without claiming it is malicious.</summary>
    public required string Rationale { get; init; }

    public required string Author { get; init; }

    public RuleMaturity Maturity { get; init; } = RuleMaturity.Experimental;

    public required IReadOnlyCollection<DetectionInputKind> Inputs { get; init; }

    public int MinEngineApi { get; init; } = 1;

    public int MaxEngineApi { get; init; } = 1;

    public DetectionSeverity MaxSeverity { get; init; } = DetectionSeverity.Medium;

    public DetectionConfidence MaxConfidence { get; init; } = DetectionConfidence.Medium;

    /// <summary>Where the rule is known to be wrong or blind. Required and non-empty.</summary>
    public required IReadOnlyList<string> KnownLimitations { get; init; }

    public RuleBudget Budget { get; init; } = new();

    /// <summary>
    /// A SHA-256 over the fields that determine behaviour and claims. Recorded in every alert so an alert can be tied
    /// to the exact rule definition that produced it. It does not cover the rule's code, only its declared contract.
    /// </summary>
    public string Fingerprint()
    {
        var sb = new StringBuilder();
        sb.Append(Id).Append('|').Append(Version.ToString(3)).Append('|').Append(Title).Append('|').Append((int)Maturity)
            .Append('|').Append(string.Join(',', Inputs.Select(i => (int)i).Order()))
            .Append('|').Append(MinEngineApi.ToString(CultureInfo.InvariantCulture)).Append('-').Append(MaxEngineApi.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append((int)MaxSeverity).Append('|').Append((int)MaxConfidence)
            .Append('|').Append(Budget.MaxWorkUnitsPerEvaluation.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(Budget.MaxStateEntries.ToString(CultureInfo.InvariantCulture))
            .Append('|').Append(string.Join('\n', KnownLimitations));
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString())));
    }
}
