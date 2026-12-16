using CsCheck;
using ReqPipeline.Core.Domain;

namespace ReqPipeline.UnitTests;

internal static class DocumentGenerators
{
    private static readonly string DoorLockBaseJson = ChangeImpactAnalyzerTests.LoadDoorLockSample().ToJson();

    public static KnowledgeGraphDocument CloneDoorLock() =>
        KnowledgeGraphDocument.FromJson(DoorLockBaseJson);

    public static KnowledgeGraphDocument DeepClone(KnowledgeGraphDocument doc) =>
        KnowledgeGraphDocument.FromJson(doc.ToJson());

    /// <summary>
    /// Generates a deterministic Fisher-Yates permutation of a list using a seed.
    /// </summary>
    public static List<T> ShuffleList<T>(IReadOnlyList<T> source, int seed)
    {
        var list = new List<T>(source);
        var rng = new Random(seed);
        for (var i = list.Count - 1; i > 0; i--)
        {
            var j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    /// <summary>
    /// Returns a cloned document with all top-level collection arrays shuffled.
    /// </summary>
    public static KnowledgeGraphDocument ShuffleAllCollections(KnowledgeGraphDocument source, int seed)
    {
        var clone = DeepClone(source);
        var rng = new Random(seed);
        clone.Rationales = ShuffleList(clone.Rationales, rng.Next());
        clone.Glossary = ShuffleList(clone.Glossary, rng.Next());
        clone.BehaviorCatalog = ShuffleList(clone.BehaviorCatalog, rng.Next());
        clone.Requirements = ShuffleList(clone.Requirements, rng.Next());
        clone.EscapeRecords = ShuffleList(clone.EscapeRecords, rng.Next());
        clone.Journeys = ShuffleList(clone.Journeys, rng.Next());
        clone.AchievementCriteria = ShuffleList(clone.AchievementCriteria, rng.Next());
        return clone;
    }

    /// <summary>
    /// CsCheck generator for a perturbed KnowledgeGraphDocument derived from the DoorLock base model.
    /// Applies random additions, deletions, modifications, and optional special characters.
    /// </summary>
    public static Gen<KnowledgeGraphDocument> PerturbedDocumentGen(bool allowSpecialChars = false) =>
        Gen.Int.Select(seed => ApplyRandomPerturbations(CloneDoorLock(), seed, allowSpecialChars));

    /// <summary>
    /// CsCheck generator for a pair of related documents (Baseline, Current) with random perturbations.
    /// </summary>
    public static Gen<(KnowledgeGraphDocument Baseline, KnowledgeGraphDocument Current)> DocumentPairGen() =>
        Gen.Select(Gen.Int, Gen.Int, (seedA, seedB) =>
        {
            var baseDoc = ApplyRandomPerturbations(CloneDoorLock(), seedA, allowSpecialChars: false);
            var currDoc = ApplyRandomPerturbations(DeepClone(baseDoc), seedB, allowSpecialChars: false);
            return (baseDoc, currDoc);
        });

    /// <summary>
    /// CsCheck generator for a pair where Current is guaranteed to have at least one AC modification.
    /// </summary>
    public static Gen<(KnowledgeGraphDocument Baseline, KnowledgeGraphDocument Current, string ModifiedAcId)> ModifiedAcPairGen() =>
        Gen.Select(Gen.Int, Gen.Int, (seedA, seedB) =>
        {
            var baseDoc = ApplyRandomPerturbations(CloneDoorLock(), seedA, allowSpecialChars: false);
            var currDoc = ApplyRandomPerturbations(DeepClone(baseDoc), seedB, allowSpecialChars: false);

            var rng = new Random(seedB ^ 0x5A5A5A);
            string targetAcId;
            if (currDoc.AchievementCriteria.Count > 0)
            {
                var ac = currDoc.AchievementCriteria[rng.Next(currDoc.AchievementCriteria.Count)];
                ac.Title = $"{ac.Title} [rev-{rng.Next(1000, 9999)}]";
                targetAcId = ac.Id;
            }
            else
            {
                targetAcId = $"AC-ADDED-{rng.Next(100, 999)}";
                currDoc.AchievementCriteria.Add(new AchievementCriterion
                {
                    Id = targetAcId,
                    Title = "Added AC",
                    Description = "Perturbed AC"
                });
            }

            return (baseDoc, currDoc, targetAcId);
        });

    private static KnowledgeGraphDocument ApplyRandomPerturbations(
        KnowledgeGraphDocument doc,
        int seed,
        bool allowSpecialChars)
    {
        var rng = new Random(seed);
        var opCount = rng.Next(1, 6);

        string MaybeSpecial(string text)
        {
            if (!allowSpecialChars || rng.Next(3) != 0)
            {
                return text;
            }

            return rng.Next(4) switch
            {
                0 => $"{text}|pipe",
                1 => $"{text}\nline2",
                2 => $"{text}`tick`",
                _ => $"{text} 日本語"
            };
        }

        for (var i = 0; i < opCount; i++)
        {
            var op = rng.Next(10);
            switch (op)
            {
                case 0: // Modify a glossary term description/displayName
                    if (doc.Glossary.Count > 0)
                    {
                        var term = doc.Glossary[rng.Next(doc.Glossary.Count)];
                        term.Description = MaybeSpecial($"Updated desc {rng.Next(1000)}");
                        term.DisplayName = MaybeSpecial($"{term.CanonicalName} v{rng.Next(1, 9)}");
                    }
                    break;

                case 1: // Add a new Observed StateVariable
                    {
                        var svId = $"TERM-SV-P{rng.Next(100, 999)}";
                        if (doc.Glossary.All(g => g.Id != svId))
                        {
                            doc.Glossary.Add(new ApprovedGlossaryTerm
                            {
                                Id = svId,
                                CanonicalName = $"SensorState{rng.Next(10, 99)}",
                                DisplayName = MaybeSpecial("Sensor State"),
                                ConceptType = ConceptType.StateVariable,
                                LogicalType = new LogicalTypeDefinition
                                {
                                    Kind = LogicalTypeKind.Enum,
                                    AllowedValues = ["Off", "On"]
                                }
                            });
                        }
                    }
                    break;

                case 2: // Add a new Event
                    {
                        var evId = $"TERM-EVT-P{rng.Next(100, 999)}";
                        if (doc.Glossary.All(g => g.Id != evId))
                        {
                            doc.Glossary.Add(new ApprovedGlossaryTerm
                            {
                                Id = evId,
                                CanonicalName = $"PerturbEvent{rng.Next(10, 99)}",
                                DisplayName = MaybeSpecial("Perturb Event"),
                                ConceptType = ConceptType.Event
                            });
                        }
                    }
                    break;

                case 3: // Modify an existing Requirement title/summary
                    if (doc.Requirements.Count > 0)
                    {
                        var req = doc.Requirements[rng.Next(doc.Requirements.Count)];
                        req.Title = MaybeSpecial($"{req.Title} #{rng.Next(1, 50)}");
                        req.Summary = MaybeSpecial($"Summary {rng.Next(1000)}");
                    }
                    break;

                case 4: // Delete a random non-essential Requirement (if more than 2 exist)
                    if (doc.Requirements.Count > 2)
                    {
                        var idx = rng.Next(doc.Requirements.Count);
                        doc.Requirements.RemoveAt(idx);
                    }
                    break;

                case 5: // Add a new Atomic Requirement targeting existing Controlled state
                    {
                        var reqId = $"REQ-P-{rng.Next(100, 999)}";
                        var stateTerm = doc.Glossary.FirstOrDefault(g =>
                            g.ConceptType is ConceptType.LifecycleState or ConceptType.StateVariable
                            && g.LogicalType.AllowedValues.Count >= 2);
                        var evTerm = doc.Glossary.FirstOrDefault(g => g.ConceptType == ConceptType.Event);
                        var behDef = doc.BehaviorCatalog.FirstOrDefault(b => b.Effect == SemanticEffect.MutateState);

                        if (doc.Requirements.All(r => r.Id != reqId) && stateTerm is not null && evTerm is not null && behDef is not null)
                        {
                            doc.Requirements.Add(new CanonicalRequirementNode
                            {
                                Id = reqId,
                                Title = MaybeSpecial($"Perturbed Transition {reqId}"),
                                NodeKind = RequirementNodeKind.Atomic,
                                EarsPattern = EarsEntryPattern.EventDriven,
                                SubjectSystemRef = "TERM-SYS-001",
                                TriggerEventRef = evTerm.Id,
                                Behavior = new BehaviorNode
                                {
                                    BehaviorDefRef = behDef.BehaviorDefId,
                                    TargetTermRef = stateTerm.Id,
                                    FromValue = stateTerm.LogicalType.AllowedValues[0],
                                    ToValue = stateTerm.LogicalType.AllowedValues[1],
                                    Timing = TimingKind.IMMEDIATE
                                }
                            });
                        }
                    }
                    break;

                case 6: // Modify an existing AC
                    if (doc.AchievementCriteria.Count > 0)
                    {
                        var ac = doc.AchievementCriteria[rng.Next(doc.AchievementCriteria.Count)];
                        ac.Description = MaybeSpecial($"AC desc {rng.Next(1000)}");
                    }
                    break;

                case 7: // Add a new AC
                    {
                        var acId = $"AC-P-{rng.Next(100, 999)}";
                        if (doc.AchievementCriteria.All(a => a.Id != acId))
                        {
                            var comp = doc.Requirements.FirstOrDefault(r => r.NodeKind == RequirementNodeKind.Composite);
                            doc.AchievementCriteria.Add(new AchievementCriterion
                            {
                                Id = acId,
                                Title = MaybeSpecial($"Perturbed AC {acId}"),
                                Description = MaybeSpecial("Generated AC"),
                                LinkedCompositeIds = comp is not null ? [comp.Id] : []
                            });
                        }
                    }
                    break;

                case 8: // Delete a random AC (if more than 1 exist)
                    if (doc.AchievementCriteria.Count > 1)
                    {
                        doc.AchievementCriteria.RemoveAt(rng.Next(doc.AchievementCriteria.Count));
                    }
                    break;

                case 9: // Modify or add a Rationale
                    if (doc.Rationales.Count > 0 && rng.Next(2) == 0)
                    {
                        var rat = doc.Rationales[rng.Next(doc.Rationales.Count)];
                        rat.Description = MaybeSpecial($"Rationale update {rng.Next(1000)}");
                    }
                    else
                    {
                        var ratId = $"RAT-P-{rng.Next(100, 999)}";
                        if (doc.Rationales.All(r => r.Id != ratId))
                        {
                            doc.Rationales.Add(new RationaleNode
                            {
                                Id = ratId,
                                Title = MaybeSpecial($"Rationale {ratId}"),
                                Description = MaybeSpecial("Generated rationale"),
                                Stakeholder = "QA"
                            });
                        }
                    }
                    break;
            }
        }

        return doc;
    }
}
