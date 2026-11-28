using System;
using System.Collections.Generic;
using System.Globalization;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    public sealed class FeatureAvailabilityEvaluator
    {
        public FeatureValidationResult<FeatureAvailabilitySnapshot> Evaluate(FeatureConfigurationSnapshot configuration, FeatureDependencyGraph graph, FeatureEvaluationStamp.Scope owner, int evaluationRevision)
        {
            try
            {
                ValidateInputs(configuration, graph, owner, evaluationRevision);
                List<IndexedItem> items = ValidateItems(configuration);
                Dictionary<string, FeatureAvailabilityState> states = new Dictionary<string, FeatureAvailabilityState>(StringComparer.Ordinal);
                PathBudget budget = new PathBudget();
                foreach (string id in graph.EvaluationOrder)
                {
                    FeatureSelection selection = configuration.Features[id];
                    SortedDictionary<string, ReasonBuilder> reasons = new SortedDictionary<string, ReasonBuilder>(StringComparer.Ordinal);
                    if (!selection.Requested)
                    {
                        AddPath(reasons, id, FeatureBlockReasonKind.RequestedOff, id, null, budget);
                    }

                    if (!selection.IsImplementationSupported)
                    {
                        AddPath(reasons, id, FeatureBlockReasonKind.NotImplemented, id, null, budget);
                    }

                    foreach (FeatureDependency requirement in graph.RequirementsFor(id))
                    {
                        foreach (FeatureBlockReason cause in states[requirement.RequiredFeatureId].BlockReasons)
                        {
                            foreach (IReadOnlyList<string> path in cause.Paths)
                            {
                                AddPath(reasons, cause.CauseFeatureId, cause.Kind, id, path, budget);
                            }
                        }
                    }

                    List<FeatureBlockReason> completed = new List<FeatureBlockReason>();
                    foreach (ReasonBuilder reason in reasons.Values)
                    {
                        reason.Paths.Sort(ComparePaths);
                        completed.Add(new FeatureBlockReason(reason.CauseId, reason.Kind, reason.Paths));
                    }

                    states.Add(id, new FeatureAvailabilityState(selection, completed));
                }

                List<FeatureItemAvailabilityState> itemStates = EvaluateItems(items, states, budget);
                FeatureEvaluationStamp stamp = new FeatureEvaluationStamp(configuration.Revision, owner, evaluationRevision);
                return FeatureValidationResult<FeatureAvailabilitySnapshot>.Success(new FeatureAvailabilitySnapshot(stamp, configuration.IsTestSupport, states, budget.Used, itemStates));
            }
            catch (FeatureInputReader.InputError error)
            {
                FeatureDiagnostic diagnostic = error.Diagnostic;
                return FeatureValidationResult<FeatureAvailabilitySnapshot>.Failure(new FeatureDiagnostic(diagnostic.Code, diagnostic.Field, diagnostic.TargetId, diagnostic.CauseId, diagnostic.DependencyPath, configuration == null ? null : configuration.Revision));
            }
        }

        private static void ValidateInputs(FeatureConfigurationSnapshot configuration, FeatureDependencyGraph graph, FeatureEvaluationStamp.Scope owner, int evaluationRevision)
        {
            if (configuration == null)
            {
                FeatureInputReader.Fail("MissingFeatureConfiguration", "configuration");
            }

            if (graph == null)
            {
                FeatureInputReader.Fail("MissingFeatureGraph", "graph");
            }

            if (owner == null)
            {
                FeatureInputReader.Fail("MissingEvaluationScope", "evaluation.owner");
            }

            if (evaluationRevision < 1)
            {
                FeatureInputReader.Fail("InvalidEvaluationRevision", "evaluation.revision");
            }

            if (configuration.Revision.DefinitionSchema != 1)
            {
                FeatureInputReader.Fail("UnsupportedDefinitionSchema", "configuration.revision.definitionSchema");
            }

            IdentifierPolicy identifiers = new IdentifierPolicy(new IdentifierCatalog(new Dictionary<string, string>(), new string[0], new string[0]));
            FeatureInputReader.Identifier(configuration.Revision.GameId, "game", "configuration.revision.gameId", identifiers);
            if (configuration.Revision.GraphRevision != graph.Revision)
            {
                FeatureInputReader.Fail("FeatureGraphRevisionMismatch", "configuration.revision.graphRevision");
            }

            if (configuration.Features.Count != graph.FeatureIds.Count)
            {
                FeatureInputReader.Fail("FeatureGraphNodeMismatch", "configuration.features");
            }

            HashSet<string> supported = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < configuration.Support.Count; index++)
            {
                FeatureSupportInput.Registration entry = configuration.Support[index];
                string field = "configuration.support[" + index + "]";
                if (entry == null || entry.FeatureId == null || !configuration.Features.ContainsKey(entry.FeatureId))
                {
                    FeatureInputReader.Fail("InvalidFeatureSupport", field);
                }

                if (string.IsNullOrWhiteSpace(entry.ImplementationKey) || entry.ImplementationKey != entry.ImplementationKey.Trim())
                {
                    FeatureInputReader.Fail("MissingImplementationKey", field + ".implementationKey", entry.FeatureId);
                }

                if (!supported.Add(entry.FeatureId))
                {
                    FeatureInputReader.Fail("DuplicateFeatureSupport", field, entry.FeatureId);
                }
            }

            foreach (string id in graph.FeatureIds)
            {
                FeatureSelection selection;
                if (!configuration.Features.TryGetValue(id, out selection))
                {
                    FeatureInputReader.Fail("FeatureGraphNodeMismatch", "configuration.features", id);
                }

                if (selection == null || !string.Equals(selection.FeatureId, id, StringComparison.Ordinal))
                {
                    FeatureInputReader.Fail("InvalidFeatureSelection", "configuration.features[" + id + "]", id);
                }

                if (selection.IsImplementationSupported != supported.Contains(id))
                {
                    FeatureInputReader.Fail("FeatureSupportMismatch", "configuration.features[" + id + "].implementationSupported", id);
                }
            }
        }

        private static void AddPath(SortedDictionary<string, ReasonBuilder> reasons, string causeId, FeatureBlockReasonKind kind, string targetId, IReadOnlyList<string> inherited, PathBudget budget, bool prependTarget = true, string field = "evaluation.paths")
        {
            string key = causeId + "|" + ((int)kind).ToString(CultureInfo.InvariantCulture);
            ReasonBuilder reason;
            if (!reasons.TryGetValue(key, out reason))
            {
                reason = new ReasonBuilder(causeId, kind);
                reasons.Add(key, reason);
            }

            string pathKey = inherited == null ? targetId : (prependTarget ? targetId + ">" : "") + string.Join(">", inherited);
            if (!reason.PathKeys.Add(pathKey))
            {
                return;
            }

            int length = inherited == null ? 1 : inherited.Count + (prependTarget ? 1 : 0);
            budget.Add(length, targetId, field);
            List<string> path = new List<string>(length);
            if (inherited == null || prependTarget)
            {
                path.Add(targetId);
            }

            if (inherited != null)
            {
                path.AddRange(inherited);
            }

            reason.Paths.Add(path);
        }

        private static List<IndexedItem> ValidateItems(FeatureConfigurationSnapshot configuration)
        {
            if (configuration.Items.Count > FeatureInputReader.MaximumItems)
            {
                FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", "items");
            }

            HashSet<string> contents = new HashSet<string>(StringComparer.Ordinal);
            foreach (FeatureConfigurationSnapshot.Content content in configuration.Contents)
            {
                if (content == null)
                {
                    FeatureInputReader.Fail("InvalidShape", "configuration.contents");
                }

                contents.Add(content.Id);
            }

            List<IndexedItem> result = new List<IndexedItem>();
            HashSet<string> keys = new HashSet<string>(StringComparer.Ordinal);
            for (int index = 0; index < configuration.Items.Count; index++)
            {
                FeatureItemRequirement item = configuration.Items[index];
                string field = "items[" + index + "]";
                if (item == null || item.AdditionalFeatureIds == null)
                {
                    FeatureInputReader.Fail("InvalidShape", field);
                }

                if (item.OwnerFeatureId == null || !configuration.Features.ContainsKey(item.OwnerFeatureId))
                {
                    FeatureInputReader.Fail("UnknownFeature", field + ".ownerFeatureId", item.OwnerFeatureId);
                }

                if ((item.ContentId == null) == (item.AreaKey == null))
                {
                    FeatureInputReader.Fail("InvalidItemKey", field, item.OwnerFeatureId);
                }

                if (item.ContentId != null && !contents.Contains(item.ContentId))
                {
                    FeatureInputReader.Fail("UnknownContentReference", field + ".contentId", item.OwnerFeatureId, item.ContentId);
                }

                if (item.AreaKey != null && Array.IndexOf(new[]{"overall", "tap", "automation"}, item.AreaKey) < 0)
                {
                    FeatureInputReader.Fail("InvalidItemKey", field + ".areaKey", item.OwnerFeatureId);
                }

                if (!keys.Add(item.OwnerFeatureId + "|" + item.ContentId + "|" + item.AreaKey))
                {
                    FeatureInputReader.Fail("DuplicateItemRequirement", field, item.OwnerFeatureId, item.ContentId);
                }

                if (item.AdditionalFeatureIds.Count > FeatureInputReader.MaximumItemRequirements)
                {
                    FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", field + ".additionalFeatureIds", item.OwnerFeatureId);
                }

                HashSet<string> required = new HashSet<string>(StringComparer.Ordinal);
                for (int requiredIndex = 0; requiredIndex < item.AdditionalFeatureIds.Count; requiredIndex++)
                {
                    string id = item.AdditionalFeatureIds[requiredIndex];
                    string location = field + ".additionalFeatureIds[" + requiredIndex + "]";
                    if (id == null || !configuration.Features.ContainsKey(id))
                    {
                        FeatureInputReader.Fail("UnknownFeature", location, item.OwnerFeatureId, id);
                    }

                    if (!required.Add(id))
                    {
                        FeatureInputReader.Fail("DuplicateItemFeatureRequirement", location, item.OwnerFeatureId, id);
                    }
                }

                result.Add(new IndexedItem(item, index));
            }

            result.Sort((left, right) =>
            {
                int order = StringComparer.Ordinal.Compare(left.Item.OwnerFeatureId, right.Item.OwnerFeatureId);
                if (order == 0)
                {
                    order = StringComparer.Ordinal.Compare(left.Item.ContentId, right.Item.ContentId);
                }

                return order != 0 ? order : StringComparer.Ordinal.Compare(left.Item.AreaKey, right.Item.AreaKey);
            }

            );
            return result;
        }

        private static List<FeatureItemAvailabilityState> EvaluateItems(List<IndexedItem> items, Dictionary<string, FeatureAvailabilityState> features, PathBudget budget)
        {
            List<FeatureItemAvailabilityState> result = new List<FeatureItemAvailabilityState>();
            foreach (IndexedItem entry in items)
            {
                FeatureItemRequirement item = entry.Item;
                SortedSet<string> required = new SortedSet<string>(item.AdditionalFeatureIds, StringComparer.Ordinal)
                {item.OwnerFeatureId};
                SortedDictionary<string, ReasonBuilder> reasons = new SortedDictionary<string, ReasonBuilder>(StringComparer.Ordinal);
                foreach (string id in required)
                {
                    foreach (FeatureBlockReason cause in features[id].BlockReasons)
                    {
                        foreach (IReadOnlyList<string> path in cause.Paths)
                        {
                            AddPath(reasons, cause.CauseFeatureId, cause.Kind, item.OwnerFeatureId, path, budget, false, "items[" + entry.Position + "].paths");
                        }
                    }
                }

                List<FeatureBlockReason> completed = new List<FeatureBlockReason>();
                foreach (ReasonBuilder cause in reasons.Values)
                {
                    cause.Paths.Sort(ComparePaths);
                    completed.Add(new FeatureBlockReason(cause.CauseId, cause.Kind, cause.Paths));
                }

                result.Add(new FeatureItemAvailabilityState(item, completed));
            }

            return result;
        }

        private sealed class IndexedItem
        {
            internal readonly FeatureItemRequirement Item;
            internal readonly int Position;
            internal IndexedItem(FeatureItemRequirement item, int position)
            {
                Item = item;
                Position = position;
            }
        }

        private static int ComparePaths(List<string> left, List<string> right)
        {
            int common = Math.Min(left.Count, right.Count);
            for (int index = 0; index < common; index++)
            {
                int result = StringComparer.Ordinal.Compare(left[index], right[index]);
                if (result != 0)
                {
                    return result;
                }
            }

            return left.Count.CompareTo(right.Count);
        }

        private sealed class ReasonBuilder
        {
            internal readonly string CauseId;
            internal readonly FeatureBlockReasonKind Kind;
            internal readonly List<List<string>> Paths = new List<List<string>>();
            internal readonly HashSet<string> PathKeys = new HashSet<string>(StringComparer.Ordinal);
            internal ReasonBuilder(string causeId, FeatureBlockReasonKind kind)
            {
                CauseId = causeId;
                Kind = kind;
            }
        }

        private sealed class PathBudget
        {
            internal int Used
            {
                get;
                private set;
            }

            internal void Add(int tokens, string targetId, string field)
            {
                if (tokens > FeatureGraphLimits.MaximumPathTokens - Used)
                {
                    FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", field, targetId);
                }

                Used += tokens;
            }
        }
    }
}
