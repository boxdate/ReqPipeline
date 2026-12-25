namespace ReqPipeline.Core.Validation;

public sealed record ClassifiedDiagnostics(
    IReadOnlyList<LintDiagnostic> Errors,
    IReadOnlyList<LintDiagnostic> SpecToDo,
    IReadOnlyList<LintDiagnostic> OtherWarnings)
{
    public int TotalCount => Errors.Count + SpecToDo.Count + OtherWarnings.Count;
}

public static class DiagnosticDisplayClassifier
{
    private static readonly HashSet<string> SpecToDoRuleIds = new(StringComparer.Ordinal)
    {
        GraphLinter.RuleAcNoLinkedComposite,
        GraphLinter.RuleUnusedGlossaryTerm,
        GraphLinter.RuleFsmCompleteness
    };

    public static bool IsSpecToDoRule(string? ruleId) =>
        !string.IsNullOrWhiteSpace(ruleId) && SpecToDoRuleIds.Contains(ruleId);

    public static ClassifiedDiagnostics Classify(IReadOnlyList<LintDiagnostic> diagnostics)
    {
        ArgumentNullException.ThrowIfNull(diagnostics);

        var errors = new List<LintDiagnostic>();
        var specToDo = new List<LintDiagnostic>();
        var otherWarnings = new List<LintDiagnostic>();

        foreach (var diagnostic in diagnostics)
        {
            if (diagnostic.Severity == LintSeverity.Error)
            {
                errors.Add(diagnostic);
            }
            else if (IsSpecToDoRule(diagnostic.RuleId))
            {
                specToDo.Add(diagnostic);
            }
            else
            {
                otherWarnings.Add(diagnostic);
            }
        }

        return new ClassifiedDiagnostics(errors, specToDo, otherWarnings);
    }
}
