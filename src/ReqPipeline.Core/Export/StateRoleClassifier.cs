using System.Text.Json.Serialization;
using ReqPipeline.Core.Domain;

namespace ReqPipeline.Core.Export;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum StateRole
{
    Controlled,
    Observed
}

public sealed record StateRoleInfo(
    string TermId,
    string CanonicalName,
    string DisplayName,
    ConceptType ConceptType,
    StateRole Role,
    IReadOnlyList<string> AllowedValues,
    string? DefaultValue,
    IReadOnlyList<string> MutatingRequirementIds,
    IReadOnlyList<string> ReferencingRequirementIds);

/// <summary>
/// Automatically classifies state terms (LifecycleState / StateVariable) into:
/// - Controlled: mutated as a target state in one or more MutateState requirements.
/// - Observed: referenced only in preconditions, initial states, or external observations (never mutated by FSM transitions).
/// </summary>
public static class StateRoleClassifier
{
    public static IReadOnlyList<StateRoleInfo> Classify(
        KnowledgeGraphDocument document,
        ISet<string>? scopedTermIds = null)
    {
        ArgumentNullException.ThrowIfNull(document);

        var behaviorById = new Dictionary<string, BehaviorDefinition>(StringComparer.Ordinal);
        foreach (var def in document.BehaviorCatalog)
        {
            if (!string.IsNullOrWhiteSpace(def.BehaviorDefId))
            {
                behaviorById.TryAdd(def.BehaviorDefId, def);
            }
        }

        var mutatingReqsByTerm = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        var referencingReqsByTerm = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);

        foreach (var req in document.Requirements)
        {
            if (req.NodeKind != RequirementNodeKind.Atomic || string.IsNullOrWhiteSpace(req.Id))
            {
                continue;
            }

            foreach (var pre in req.Preconditions)
            {
                if (!string.IsNullOrWhiteSpace(pre.StateTermRef))
                {
                    AddToMap(referencingReqsByTerm, pre.StateTermRef, req.Id);
                }
            }

            if (req.Behavior is not null && !string.IsNullOrWhiteSpace(req.Behavior.TargetTermRef))
            {
                var targetId = req.Behavior.TargetTermRef;
                AddToMap(referencingReqsByTerm, targetId, req.Id);

                if (!string.IsNullOrWhiteSpace(req.Behavior.BehaviorDefRef)
                    && behaviorById.TryGetValue(req.Behavior.BehaviorDefRef, out var def)
                    && def.Effect == SemanticEffect.MutateState)
                {
                    AddToMap(mutatingReqsByTerm, targetId, req.Id);
                }
            }
        }

        var results = new List<StateRoleInfo>();
        var seenTermIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (var term in document.Glossary.OrderBy(t => t.Id, StringComparer.Ordinal))
        {
            if (term.ConceptType is not (ConceptType.LifecycleState or ConceptType.StateVariable))
            {
                continue;
            }

            if (string.IsNullOrWhiteSpace(term.Id) || !seenTermIds.Add(term.Id))
            {
                continue;
            }

            if (scopedTermIds is not null && !scopedTermIds.Contains(term.Id))
            {
                continue;
            }

            var allowedValues = GetDomainValues(term.LogicalType);
            var defaultValue = allowedValues.Count > 0 ? allowedValues[0] : null;

            mutatingReqsByTerm.TryGetValue(term.Id, out var mutating);
            referencingReqsByTerm.TryGetValue(term.Id, out var referencing);

            var role = mutating is { Count: > 0 } ? StateRole.Controlled : StateRole.Observed;

            results.Add(new StateRoleInfo(
                term.Id,
                term.CanonicalName,
                term.GetDisplayName(),
                term.ConceptType,
                role,
                allowedValues,
                defaultValue,
                mutating?.ToList() ?? [],
                referencing?.ToList() ?? []));
        }

        results.Sort((a, b) =>
        {
            var roleCmp = a.Role.CompareTo(b.Role);
            return roleCmp != 0 ? roleCmp : string.Compare(a.TermId, b.TermId, StringComparison.Ordinal);
        });

        return results;
    }

    public static IReadOnlyList<string> GetDomainValues(LogicalTypeDefinition logicalType) => logicalType.Kind switch
    {
        LogicalTypeKind.Boolean => ["false", "true"],
        LogicalTypeKind.Enum => logicalType.AllowedValues
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.Ordinal)
            .ToList(),
        _ => []
    };

    private static void AddToMap(Dictionary<string, SortedSet<string>> map, string key, string value)
    {
        if (!map.TryGetValue(key, out var set))
        {
            set = new SortedSet<string>(StringComparer.Ordinal);
            map[key] = set;
        }

        set.Add(value);
    }
}
