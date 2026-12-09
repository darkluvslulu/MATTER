using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Matter.Detection.Validation;

/// <summary>Renders validation reports as Markdown for review. Measured values describe one run on one machine.</summary>
public static class ValidationReportWriter
{
    public static string ToMarkdown(IEnumerable<(IDetectionRule Rule, ValidationReport Report)> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var sb = new StringBuilder();
        sb.AppendLine("# Experimental rule validation report");
        sb.AppendLine();
        sb.AppendLine("Generated from synthetic telemetry only. Every rule here is experimental and has not been independently validated. A passing report shows that a rule behaves as its authors specified on invented scenarios. It does not show that the rule detects anything on a real endpoint, and the false positive counts say nothing about real-world rates.");
        foreach (var (rule, r) in items)
        {
            var m = rule.Manifest;
            sb.AppendLine();
            sb.Append("## ").Append(m.Id).Append(' ').Append(m.Version.ToString(3)).AppendLine();
            sb.AppendLine();
            sb.AppendLine(m.Title);
            sb.AppendLine();
            sb.Append("Result: ").AppendLine(r.Passed ? "all checks passed" : "FAILED");
            sb.AppendLine();
            sb.AppendLine("| Case | Kind | Result |");
            sb.AppendLine("|---|---|---|");
            foreach (var c in r.Cases)
            {
                sb.Append("| ").Append(c.Name).Append(" | ").Append(c.Kind).Append(" | ").Append(c.Passed ? "pass" : "fail").AppendLine(" |");
            }

            sb.AppendLine();
            sb.AppendLine("| Benign scenario | Alerts | Declared known false positive |");
            sb.AppendLine("|---|---|---|");
            foreach (var f in r.FalsePositives)
            {
                sb.Append("| ").Append(f.Scenario).Append(" | ").Append(f.AlertsRaised.ToString(CultureInfo.InvariantCulture)).Append(" | ").Append(f.Declared ? "yes" : "no").AppendLine(" |");
            }

            var p = r.Performance;
            sb.AppendLine();
            sb.Append("Evaluations: ").Append(p.Evaluations.ToString(CultureInfo.InvariantCulture))
                .Append(". Work units per evaluation: mean ").Append(p.MeanWorkUnitsPerEvaluation.ToString("0.0", CultureInfo.InvariantCulture))
                .Append(", max ").Append(p.MaxWorkUnitsPerEvaluation.ToString(CultureInfo.InvariantCulture))
                .Append(" (budget ").Append(m.Budget.MaxWorkUnitsPerEvaluation.ToString(CultureInfo.InvariantCulture))
                .Append("). Peak state entries: ").Append(p.PeakStateEntries.ToString(CultureInfo.InvariantCulture))
                .Append(" (capacity ").Append(m.Budget.MaxStateEntries.ToString(CultureInfo.InvariantCulture))
                .Append("). Elapsed per evaluation on this run: mean ").Append(p.MeanMicrosecondsPerEvaluation.ToString("0.0", CultureInfo.InvariantCulture))
                .Append(" microseconds, max ").Append(p.MaxMicrosecondsPerEvaluation.ToString("0.0", CultureInfo.InvariantCulture)).AppendLine(" microseconds.");
            sb.AppendLine();
            sb.AppendLine("Known limitations:");
            foreach (var l in m.KnownLimitations)
            {
                sb.Append("- ").AppendLine(l);
            }

            if (rule.Validation.KnownFalsePositives.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Declared false positives:");
                foreach (var k in rule.Validation.KnownFalsePositives)
                {
                    sb.Append("- ").Append(k.ScenarioName).Append(": ").AppendLine(k.Reason);
                }
            }
        }

        return sb.ToString();
    }
}
