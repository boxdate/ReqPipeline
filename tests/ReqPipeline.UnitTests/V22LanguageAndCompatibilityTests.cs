using System.Text.RegularExpressions;
using ReqPipeline.Core.Domain;
using ReqPipeline.Core.Rendering;
using ReqPipeline.Core.Validation;

namespace ReqPipeline.UnitTests;

[Trait("Category", "Requirement")]
public class V22LanguageAndCompatibilityTests
{
    private static readonly Regex JapaneseCharRegex = new(@"[\u3040-\u30FF\u4E00-\u9FFF]", RegexOptions.Compiled);

    private static string GetSamplePath(string fileName)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "samples", fileName);
            if (File.Exists(candidate))
            {
                return candidate;
            }
            dir = dir.Parent;
        }

        throw new FileNotFoundException($"Could not locate samples/{fileName} from test output directory.");
    }

    [Theory]
    [Trait("REQ", "REQ-CORE-001")]
    [Trait("REQ", "REQ-CORE-060")]
    [InlineData("2.0", null, "ja")]
    [InlineData("2.1", null, "ja")]
    [InlineData("2.1", "", "ja")]
    [InlineData("2.2", null, "en")]
    [InlineData("2.2", "", "en")]
    [InlineData("2.1", "en", "en")]
    [InlineData("2.2", "ja", "ja")]
    [InlineData("2.2", "JA", "ja")]
    [InlineData("2.2", "fr", "en")]
    public void FromJson_ResolvesLanguageWithBackwardCompatibility(
        string schemaVersion,
        string? rawLanguage,
        string expectedLanguage)
    {
        var languageJson = rawLanguage is null ? string.Empty : $",\n  \"language\": \"{rawLanguage}\"";
        var json = $$"""
        {
          "schemaVersion": "{{schemaVersion}}",
          "documentId": "DOC-LANG-TEST",
          "title": "Language Fallback Test"{{languageJson}}
        }
        """;

        var doc = KnowledgeGraphDocument.FromJson(json);

        Assert.Equal(schemaVersion, doc.SchemaVersion);
        Assert.Equal(expectedLanguage, doc.Language);
        Assert.Equal(expectedLanguage == "ja", doc.IsJapanese);
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-001")]
    [Trait("REQ", "REQ-CORE-060")]
    [Trait("REQ", "REQ-CORE-064")]
    public void LegacyV21JapaneseDocument_LoadsAsJapaneseAndPreservesJapaneseEarsAndSysmlV2()
    {
        const string legacyV21Json = """
        {
          "schemaVersion": "2.1",
          "documentId": "DOC-V21-JA",
          "title": "旧V2.1日本語プロジェクト",
          "rationales": [
            { "id": "RAT-1", "title": "安全確保", "description": "安全性を維持する" }
          ],
          "glossary": [
            { "id": "SYS-1", "canonicalName": "Controller", "displayName": "制御器", "conceptType": "System" },
            { "id": "OBJ-1", "canonicalName": "Alarm", "displayName": "警報", "conceptType": "DomainObject" }
          ],
          "behaviorCatalog": [
            {
              "behaviorDefId": "BEH-DISPLAY",
              "canonicalLabel": "display",
              "japaneseLabel": "表示",
              "effect": "EmitAction",
              "allowedTargetTypes": ["DomainObject"],
              "japaneseTemplate": "{target}を表示すること",
              "englishTemplate": "display {target}"
            }
          ],
          "requirements": [
            {
              "id": "REQ-1",
              "title": "警報表示",
              "nodeKind": "Composite",
              "rationaleRefs": ["RAT-1"],
              "subjectSystemRef": "SYS-1"
            },
            {
              "id": "REQ-1-1",
              "title": "警報の出力",
              "nodeKind": "Atomic",
              "parentRequirementId": "REQ-1",
              "rationaleRefs": ["RAT-1"],
              "earsPattern": "Ubiquitous",
              "subjectSystemRef": "SYS-1",
              "behavior": {
                "behaviorDefRef": "BEH-DISPLAY",
                "targetTermRef": "OBJ-1"
              }
            }
          ]
        }
        """;

        var doc = KnowledgeGraphDocument.FromJson(legacyV21Json);

        Assert.Equal("ja", doc.Language);
        Assert.Empty(GraphLinter.Lint(doc));

        var atomic = doc.Requirements.Single(r => r.Id == "REQ-1-1");
        Assert.Equal("制御器は、警報を表示すること。", RequirementRenderer.Render(doc, atomic));

        var sysmlJa = SysmlV2Exporter.Export(doc, SysmlV2ExportScope.Full);
        Assert.Contains("[Normal] 制御器は、警報を表示すること。", sysmlJa);

        // Switching Language to "en" switches EARS & SysML v2 output to English
        doc.Language = "en";
        Assert.Equal("The Controller shall display Alarm.", RequirementRenderer.Render(doc, atomic));

        var sysmlEn = SysmlV2Exporter.Export(doc, SysmlV2ExportScope.Full);
        Assert.Contains("[Normal] The Controller shall display Alarm.", sysmlEn);
    }

    [Theory]
    [Trait("REQ", "REQ-CORE-001")]
    [Trait("REQ", "REQ-CORE-060")]
    [Trait("REQ", "REQ-CORE-064")]
    [InlineData("doorlock-sample.v2.json")]
    [InlineData("crud-sample.v2.json")]
    public void EnglishSamples_HaveNoJapaneseCharactersInJsonOrSysmlV2Output(string sampleFile)
    {
        var rawJson = File.ReadAllText(GetSamplePath(sampleFile));
        Assert.False(JapaneseCharRegex.IsMatch(rawJson), $"{sampleFile} should not contain Japanese characters.");

        var doc = KnowledgeGraphDocument.FromJson(rawJson);
        Assert.Equal("2.2", doc.SchemaVersion);
        Assert.Equal("en", doc.Language);
        Assert.Empty(GraphLinter.Lint(doc));

        var sysml = SysmlV2Exporter.Export(doc, SysmlV2ExportScope.Full);
        Assert.False(JapaneseCharRegex.IsMatch(sysml), $"SysML v2 output for {sampleFile} should not contain Japanese characters.");

        var md = UsdmMarkdownRenderer.Render(doc);
        Assert.False(JapaneseCharRegex.IsMatch(md), $"Spec Markdown output for {sampleFile} should not contain Japanese characters.");
    }

    [Fact]
    [Trait("REQ", "REQ-CORE-011")]
    public void GraphLinter_AcWarnings_UseUnifiedV22EnglishTerminology()
    {
        var doc = KnowledgeGraphDocument.CreateEmpty("AC Linter Terminology Test", includeDefaultCrudBehaviors: true);
        doc.Rationales.Add(new RationaleNode { Id = "RAT-1", Title = "Safety", Description = "Ensure safety" });
        doc.Glossary.Add(new ApprovedGlossaryTerm { Id = "SYS-1", CanonicalName = "Ctrl", ConceptType = ConceptType.System });
        doc.Glossary.Add(new ApprovedGlossaryTerm { Id = "OBJ-1", CanonicalName = "Item", ConceptType = ConceptType.DomainObject });
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-1",
            Title = "Unassigned Composite",
            NodeKind = RequirementNodeKind.Composite,
            RationaleRefs = ["RAT-1"],
            SubjectSystemRef = "SYS-1"
        });
        doc.Requirements.Add(new CanonicalRequirementNode
        {
            Id = "REQ-1-1",
            Title = "Create Item",
            NodeKind = RequirementNodeKind.Atomic,
            ParentRequirementId = "REQ-1",
            RationaleRefs = ["RAT-1"],
            SubjectSystemRef = "SYS-1",
            Behavior = new BehaviorNode { BehaviorDefRef = "BEH-CREATE", TargetTermRef = "OBJ-1" }
        });
        doc.AchievementCriteria.Add(new AchievementCriterion
        {
            Id = "AC-1",
            RationaleId = "RAT-1",
            Title = "Empty AC",
            LinkedCompositeIds = [],
            LinkedJourneyIds = []
        });

        var diagnostics = GraphLinter.Lint(doc);

        Assert.Contains(diagnostics, d =>
            d.RuleId == GraphLinter.RuleAcNoLinkedComposite
            && d.Message.Contains("Unrealized AC:"));
        Assert.Contains(diagnostics, d =>
            d.RuleId == GraphLinter.RuleAcNoVerification
            && d.Message.Contains("Unverified AC:"));
        Assert.Contains(diagnostics, d =>
            d.RuleId == GraphLinter.RuleCompositeUnassignedToAc
            && d.Message.Contains("Unassigned Composite:"));
    }
}
