using ReqPipeline.Core.Validation;

namespace ReqPipeline.UnitTests;

public class DiagnosticDisplayClassifierTests
{
    [Fact]
    public void Classify_SeparatesErrorsSpecToDoAndOtherWarnings()
    {
        var diagnostics = new List<LintDiagnostic>
        {
            new(LintSeverity.Error, GraphLinter.RuleMissingReference, "REQ-001", "Missing reference"),
            new(LintSeverity.Error, GraphLinter.RuleAcMissingRationale, "AC-001", "Missing rationale"),
            new(LintSeverity.Warning, GraphLinter.RuleAcNoLinkedComposite, "AC-001", "AC has no linked composite"),
            new(LintSeverity.Warning, GraphLinter.RuleFsmCompleteness, "TERM-LC-001", "Unreachable state"),
            new(LintSeverity.Warning, GraphLinter.RuleUnusedGlossaryTerm, "TERM-EVT-001", "Unused term"),
            new(LintSeverity.Warning, GraphLinter.RuleAcNoVerification, "AC-002", "AC has no verification"),
            new(LintSeverity.Warning, GraphLinter.RuleDeprecatedLabelUsage, "REQ-002", "Deprecated label used")
        };

        var classified = DiagnosticDisplayClassifier.Classify(diagnostics);

        Assert.Equal(7, classified.TotalCount);

        Assert.Equal(2, classified.Errors.Count);
        Assert.All(classified.Errors, d => Assert.Equal(LintSeverity.Error, d.Severity));

        Assert.Equal(3, classified.SpecToDo.Count);
        Assert.Contains(classified.SpecToDo, d => d.RuleId == GraphLinter.RuleAcNoLinkedComposite);
        Assert.Contains(classified.SpecToDo, d => d.RuleId == GraphLinter.RuleFsmCompleteness);
        Assert.Contains(classified.SpecToDo, d => d.RuleId == GraphLinter.RuleUnusedGlossaryTerm);

        Assert.Equal(2, classified.OtherWarnings.Count);
        Assert.Contains(classified.OtherWarnings, d => d.RuleId == GraphLinter.RuleAcNoVerification);
        Assert.Contains(classified.OtherWarnings, d => d.RuleId == GraphLinter.RuleDeprecatedLabelUsage);
    }

    [Fact]
    public void Classify_EmptyList_ReturnsEmptyBuckets()
    {
        var classified = DiagnosticDisplayClassifier.Classify([]);

        Assert.Equal(0, classified.TotalCount);
        Assert.Empty(classified.Errors);
        Assert.Empty(classified.SpecToDo);
        Assert.Empty(classified.OtherWarnings);
    }
}
