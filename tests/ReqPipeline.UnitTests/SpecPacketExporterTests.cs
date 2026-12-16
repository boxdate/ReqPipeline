using System.Text.Json;
using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Export;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
public class SpecPacketExporterTests
{
    [Fact]
    [Trait("REQ", "REQ-CORE-050")]
    [Trait("REQ", "REQ-CORE-051")]
    [Trait("REQ", "REQ-CORE-052")]
    [Trait("REQ", "REQ-CORE-053")]
    public void ExportCreate_DoorLockFullAndScoped_EmitsCanonicalMarkdownAndSubgraphJson()
    {
        var doc = ChangeImpactAnalyzerTests.LoadDoorLockSample();

        var artifact = SpecPacketExporter.ExportCreate(doc, new SpecPacketOptions
        {
            Mode = SpecPacketMode.Create,
            TargetAcIds = ["AC-001"]
        });

        Assert.Equal(SpecPacketMode.Create, artifact.Mode);
        Assert.Equal(0, artifact.LintErrorCount);
        Assert.Equal(0, artifact.LintWarningCount);
        Assert.Equal(["AC-001"], artifact.TargetAcIds);
        Assert.Equal(["AC-002"], artifact.LateralAcIds);

        // Header & Agent Execution Rules
        Assert.Contains("# Implementation Spec Packet (Mode: Create)", artifact.Markdown);
        Assert.Contains("**Lint Status:** 0 Errors, 0 Warnings", artifact.Markdown);
        Assert.Contains("AC=DEFENSE", artifact.Markdown);
        Assert.Contains("Centralized Safety Invariants (DRY)", artifact.Markdown);

        // Vocabulary with Controlled vs Observed & defaults
        Assert.Contains("`DoorLockState` (TERM-LC-001): `Unlocked` (default) | `Locked`", artifact.Markdown);
        Assert.Contains("`DoorAjarState` (TERM-SV-001): `Closed` (default) | `Ajar`", artifact.Markdown);
        Assert.Contains("`DrivingState` (TERM-SV-002): `Parked` (default) | `Driving`", artifact.Markdown);

        // PROHIBIT separation + Lateral Guardrail inclusion
        Assert.Contains("### Prohibit / Safety Invariants", artifact.Markdown);
        Assert.Contains("`REQ-002-1`", artifact.Markdown);
        Assert.Contains("[Lateral Guardrail]", artifact.Markdown);

        // Exhaustive Truth Table
        Assert.Contains("Exhaustive Cartesian truth table: 16 / 16 cells", artifact.Markdown);

        // Automation Boundaries (AC-002 is in lateral scope and has ManualVerificationNote)
        Assert.Contains("[OUT OF SCOPE FOR AUTOMATION]", artifact.Markdown);
        Assert.Contains("Physical:Bounce", artifact.Markdown);

        // Implementation Discretion
        Assert.Contains("## 7. Implementation Discretion", artifact.Markdown);

        // Subgraph JSON is valid and pruned
        using var parsed = JsonDocument.Parse(artifact.SubgraphJson);
        Assert.Equal("Create", parsed.RootElement.GetProperty("mode").GetString());
        Assert.Equal(0, parsed.RootElement.GetProperty("lintStatus").GetProperty("errorCount").GetInt32());
        Assert.False(parsed.RootElement.TryGetProperty("diff", out _));
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-050")]
    [Trait("REQ", "REQ-CORE-051")]
    public void ExportDelta_DoorLockV10ToV11AutoLock_EmitsChangeSummaryFilterAndSubgraphJson()
    {
        var baseline = ChangeImpactAnalyzerTests.LoadDoorLockSample();
        baseline.DocumentVersion = "1.0.0";
        var current = ChangeImpactAnalyzerTests.CreateDoorLockV11WithAutoLock(baseline);

        var artifact = SpecPacketExporter.ExportDelta(baseline, current);

        Assert.Equal(SpecPacketMode.Delta, artifact.Mode);
        Assert.Equal(0, artifact.LintErrorCount);
        Assert.Equal(["AC-004"], artifact.TargetAcIds);
        Assert.Equal(["AC-001", "AC-002"], artifact.LateralAcIds);

        Assert.Contains("# Implementation Spec Packet (Mode: Delta)", artifact.Markdown);
        Assert.Contains("## 0. Change Summary & Regression Filter", artifact.Markdown);
        Assert.Contains("`1.0.0` → `1.1.0`", artifact.Markdown);
        Assert.Contains("[ADDED]", artifact.Markdown);
        Assert.Contains("dotnet test --filter \"AC=AC-001|AC=AC-002|AC=AC-004\"", artifact.Markdown);
        Assert.Contains("## 5. Lateral Impact Guardrails", artifact.Markdown);
        Assert.Contains("`AC-001`", artifact.Markdown);
        Assert.Contains("`AC-002`", artifact.Markdown);

        using var parsed = JsonDocument.Parse(artifact.SubgraphJson);
        Assert.Equal("Delta", parsed.RootElement.GetProperty("mode").GetString());
        Assert.True(parsed.RootElement.TryGetProperty("diff", out var diffProp));
        Assert.Equal("1.0.0", diffProp.GetProperty("baselineLabel").GetString());
        Assert.Equal("1.1.0", diffProp.GetProperty("currentLabel").GetString());
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-051")]
    public void ExportCreate_WithBlockingLint008Conflict_EmitsWarningCalloutAndErrorCount()
    {
        var doc = ChangeImpactAnalyzerTests.LoadDoorLockSample();
        // Introduce a LINT-008 conflict: prohibit BEH-LOCK when DoorAjarState == Closed (conflicts with REQ-001-1)
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-CONFLICT",
            Title = "Conflicting Lock Prohibit",
            NodeKind = RequirementNodeKind.Atomic,
            ParentRequirementId = "REQ-002",
            RationaleRefs = ["RAT-002"],
            EarsPattern = EarsEntryPattern.StateDriven,
            SubjectSystemRef = "TERM-SYS-001",
            Preconditions =
            [
                new PreconditionClause
                {
                    StateTermRef = "TERM-SV-001",
                    Operator = ComparisonOperator.EQ,
                    ExpectedValues = ["Closed"]
                }
            ],
            Behavior = new BehaviorNode
            {
                BehaviorDefRef = "BEH-INTERLOCK",
                TargetTermRef = "TERM-LC-001",
                ProhibitedBehaviorDefRef = "BEH-LOCK",
                Timing = TimingKind.IMMEDIATE
            }
        });

        var artifact = SpecPacketExporter.ExportCreate(doc);

        Assert.True(artifact.LintErrorCount >= 2);
        Assert.Contains(artifact.LintDiagnostics, d => d.RuleId == GraphLinter.RuleRequirementConflict);
        Assert.Contains("> [!WARNING]", artifact.Markdown);
        Assert.Contains("LINT-008", artifact.Markdown);
    }

    [Fact]
    [Trait("REQ", "REQ-INFRA-001")]
    public void WebAssets_LocalJsBundlesExistAndAppRazorHasNoExternalCdnLinks()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        string? repoRoot = null;
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ReqPipeline.slnx")))
            {
                repoRoot = dir.FullName;
                break;
            }
            dir = dir.Parent;
        }

        Assert.NotNull(repoRoot);

        var libRoot = Path.Combine(repoRoot!, "src", "ReqPipeline.Web", "wwwroot", "lib");
        Assert.True(File.Exists(Path.Combine(libRoot, "mermaid", "mermaid.min.js")));
        Assert.True(File.Exists(Path.Combine(libRoot, "cytoscape", "cytoscape.min.js")));
        Assert.True(File.Exists(Path.Combine(libRoot, "cytoscape", "dagre.min.js")));
        Assert.True(File.Exists(Path.Combine(libRoot, "cytoscape", "cytoscape-dagre.js")));
        Assert.True(File.Exists(Path.Combine(libRoot, "VERSIONS.md")));

        var appRazor = File.ReadAllText(Path.Combine(repoRoot!, "src", "ReqPipeline.Web", "Components", "App.razor"));
        Assert.DoesNotContain("cdn.jsdelivr.net", appRazor, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("unpkg.com", appRazor, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("lib/mermaid/mermaid.min.js", appRazor, StringComparison.Ordinal);
        Assert.Contains("lib/cytoscape/cytoscape.min.js", appRazor, StringComparison.Ordinal);
    }
}
