using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Matter.Detection.Experimental;
using Xunit;

namespace Matter.Detection.Tests;

/// <summary>Structural guarantees: the detection library has no way to act on a detection, no network path and no model path.</summary>
public sealed class SafetyTests
{
    private static readonly Regex ActionVerbs = new("terminate|kill|quarantine(?!d)|delete|remediate|block|suspend|isolate|execute|launch|shutdown|stop(?!watch)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));

    private static readonly Assembly Library = typeof(DetectionEngine).Assembly;

    [Fact]
    public void No_public_type_or_member_can_express_a_response_action()
    {
        var offenders = new System.Collections.Generic.List<string>();
        foreach (var type in Library.GetExportedTypes())
        {
            // RuleRegistry.Quarantine is the one deliberate exception: it disables a faulty rule inside this library and touches nothing else.
            Check(type.Name, type.FullName!, offenders);
            foreach (var m in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
            {
                if (m.Name.StartsWith("get_", StringComparison.Ordinal) || m.Name.StartsWith("set_", StringComparison.Ordinal))
                {
                    continue;
                }

                Check(m.Name, type.Name + "." + m.Name, offenders);
            }
        }

        Assert.Empty(offenders);

        static void Check(string name, string full, System.Collections.Generic.List<string> sink)
        {
            if (ActionVerbs.IsMatch(name))
            {
                sink.Add(full);
            }
        }
    }

    [Fact]
    public void The_only_detection_method_is_a_deterministic_rule()
    {
        Assert.Equal([DetectionMethod.DeterministicRule], Enum.GetValues<DetectionMethod>());
    }

    [Fact]
    public void The_library_references_no_network_or_process_launching_assembly()
    {
        var banned = new[] { "System.Net.Http", "System.Net.Sockets", "System.Net.Requests", "System.Net.WebClient", "System.Diagnostics.Process", "System.Net.Security" };
        var referenced = Library.GetReferencedAssemblies().Select(a => a.Name).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(referenced.Intersect(banned, StringComparer.Ordinal));

        foreach (var dependency in new[] { "Matter.Contracts", "Matter.Core", "Matter.Telemetry", "Matter.ProcessIntelligence" })
        {
            var assembly = Assembly.Load(dependency);
            // Matter.Telemetry legitimately uses System.Diagnostics.Process for read-only process enumeration (M3), so only network assemblies are banned for dependencies.
            Assert.DoesNotContain(assembly.GetReferencedAssemblies(), a => a.Name!.StartsWith("System.Net", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Rules_are_handed_a_context_that_exposes_no_way_to_act()
    {
        var methods = typeof(RuleContext).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Select(m => m.Name);
        Assert.DoesNotContain(methods, n => ActionVerbs.IsMatch(n));
    }

    [Fact]
    public void Every_shipped_rule_is_experimental_and_independent_validation_cannot_be_claimed()
    {
        Assert.All(ExperimentalRules.All, r => Assert.Equal(RuleMaturity.Experimental, r.Manifest.Maturity));
        var registry = new RuleRegistry(new RegistryOptions { ValidateOnRegister = false });
        var claimed = new TestRule(manifest: m => m with { Maturity = RuleMaturity.IndependentlyValidated });
        var result = registry.Register(claimed);
        Assert.False(result.Accepted);
        Assert.Contains(result.Issues, i => i.Code == CompatibilityIssueCode.MaturityNotPermitted);
    }

    [Fact]
    public void Shipped_rules_are_not_enabled_until_someone_enables_them()
    {
        var registry = new RuleRegistry();
        foreach (var r in ExperimentalRules.All)
        {
            Assert.True(registry.Register(r).Accepted);
        }

        Assert.All(registry.List(), e => Assert.False(e.Enabled));
    }

    [Fact]
    public void Alert_text_always_states_that_a_detection_is_not_proof()
    {
        Assert.Contains("not proof", Alert.Interpretation, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("not proof", DetectionText.Interpretation, StringComparison.OrdinalIgnoreCase);
    }
}
