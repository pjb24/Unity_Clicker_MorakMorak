using System.Collections.Generic;
using System.Collections.ObjectModel;
using MorakMorak.Contracts;

namespace MorakMorak.Core
{
    // Private construction ensures only a completely validated graph reaches consumers.
    public sealed class FeatureDependencyGraph
    {
        private readonly IReadOnlyDictionary<string, IReadOnlyList<FeatureDependency>> _requirements;
        public int Revision
        {
            get;
        }

        public IReadOnlyList<string> FeatureIds
        {
            get;
        }

        public IReadOnlyList<FeatureDependency> Dependencies
        {
            get;
        }

        public IReadOnlyList<string> EvaluationOrder
        {
            get;
        }

        public int StructuralPathTokens
        {
            get;
        }

        private FeatureDependencyGraph(int revision, List<string> featureIds, List<FeatureDependency> dependencies, Dictionary<string, IReadOnlyList<FeatureDependency>> requirements, List<string> order, int tokens)
        {
            Revision = revision;
            FeatureIds = featureIds.AsReadOnly();
            Dependencies = dependencies.AsReadOnly();
            _requirements = new ReadOnlyDictionary<string, IReadOnlyList<FeatureDependency>>(requirements);
            EvaluationOrder = order.AsReadOnly();
            StructuralPathTokens = tokens;
        }

        public IReadOnlyList<FeatureDependency> RequirementsFor(string featureId)
        {
            // A missing ID is a caller contract error, never an empty dependency list.
            return _requirements[featureId];
        }

        public FeatureValidationResult<FeaturePathSet> FindPaths(string featureId, string causeFeatureId)
        {
            if (featureId == null || !_requirements.ContainsKey(featureId))
            {
                return FeatureValidationResult<FeaturePathSet>.Failure(new FeatureDiagnostic("UnknownFeature", "path.featureId", featureId));
            }

            if (causeFeatureId == null || !_requirements.ContainsKey(causeFeatureId))
            {
                return FeatureValidationResult<FeaturePathSet>.Failure(new FeatureDiagnostic("UnknownFeature", "path.causeFeatureId", featureId, causeFeatureId));
            }

            List<IEnumerable<string>> paths = new List<IEnumerable<string>>();
            CollectPaths(featureId, causeFeatureId, new List<string>(), paths);
            return FeatureValidationResult<FeaturePathSet>.Success(new FeaturePathSet(featureId, causeFeatureId, paths));
        }

        private void CollectPaths(string current, string cause, List<string> path, List<IEnumerable<string>> paths)
        {
            path.Add(current);
            if (current == cause)
            {
                paths.Add(path.ToArray());
            }
            else
            {
                foreach (FeatureDependency dependency in _requirements[current])
                {
                    CollectPaths(dependency.RequiredFeatureId, cause, path, paths);
                }
            }

            path.RemoveAt(path.Count - 1);
        }

        public static FeatureValidationResult<FeatureDependencyGraph> FromDefinition(object value, FeatureCatalog catalog)
        {
            if (catalog == null)
            {
                return FeatureValidationResult<FeatureDependencyGraph>.Failure(new FeatureDiagnostic("MissingFeatureCatalog", "catalog"));
            }

            try
            {
                Dictionary<string, object> definition = FeatureInputReader.Object(value, "graph", false, "graphSchema", "graphRevision", "dependencies");
                if (FeatureInputReader.Version(definition["graphSchema"], "graph.graphSchema") != 1)
                {
                    FeatureInputReader.Fail("UnsupportedFeatureGraphSchema", "graph.graphSchema");
                }

                int revision = FeatureInputReader.Version(definition["graphRevision"], "graph.graphRevision");
                object[] rows = FeatureInputReader.ArrayValue(definition["dependencies"], "graph.dependencies");
                if (rows.Length > FeatureGraphLimits.MaximumDependencies)
                {
                    FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", "graph.dependencies");
                }

                List<FeatureDependency> dependencies = new List<FeatureDependency>();
                for (int index = 0; index < rows.Length; index++)
                {
                    string field = "graph.dependencies[" + index + "]";
                    Dictionary<string, object> row = FeatureInputReader.Object(rows[index], field, false, "featureId", "requiredFeatureId", "kind");
                    FeatureRequirementKind kind;
                    switch (row["kind"] as string)
                    {
                        case "Parent":
                            kind = FeatureRequirementKind.Parent;
                            break;
                        case "Additional":
                            kind = FeatureRequirementKind.Additional;
                            break;
                        case "Foundation":
                            kind = FeatureRequirementKind.Foundation;
                            break;
                        default:
                            throw new FeatureInputReader.InputError(new FeatureDiagnostic("InvalidRequirementKind", field + ".kind", row["featureId"] as string, row["requiredFeatureId"] as string));
                    }

                    dependencies.Add(new FeatureDependency(row["featureId"] as string, row["requiredFeatureId"] as string, kind));
                }

                return Validate(catalog.Definitions.Keys, dependencies, revision);
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<FeatureDependencyGraph>.Failure(error.Diagnostic);
            }
        }

        // This generic entry supports fixed small graphs without a second feature registry.
        public static FeatureValidationResult<FeatureDependencyGraph> Validate(IEnumerable<string> nodes, IEnumerable<FeatureDependency> dependencies, object revision)
        {
            try
            {
                return FeatureValidationResult<FeatureDependencyGraph>.Success(new Builder().Build(nodes, dependencies, revision));
            }
            catch (FeatureInputReader.InputError error)
            {
                return FeatureValidationResult<FeatureDependencyGraph>.Failure(error.Diagnostic);
            }
        }

        private sealed class Builder
        {
            private readonly SortedDictionary<string, List<FeatureDependency>> _requirements = new SortedDictionary<string, List<FeatureDependency>>(System.StringComparer.Ordinal);
            private readonly Dictionary<FeatureDependency, int> _positions = new Dictionary<FeatureDependency, int>();
            private readonly Dictionary<string, int> _colors = new Dictionary<string, int>(System.StringComparer.Ordinal);
            private readonly List<string> _active = new List<string>();
            internal FeatureDependencyGraph Build(IEnumerable<string> nodes, IEnumerable<FeatureDependency> input, object revisionValue)
            {
                int revision = FeatureInputReader.Version(revisionValue, "graph.graphRevision");
                if (nodes == null || input == null)
                {
                    FeatureInputReader.Fail("InvalidShape", nodes == null ? "graph.nodes" : "graph.dependencies");
                }

                IdentifierPolicy syntax = new IdentifierPolicy(new IdentifierCatalog(new Dictionary<string, string>(), new string[0], new string[0]));
                int nodeIndex = 0;
                foreach (string node in nodes)
                {
                    if (nodeIndex >= FeatureGraphLimits.MaximumFeatures)
                    {
                        FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", "graph.nodes");
                    }

                    string field = "graph.nodes[" + nodeIndex + "]";
                    FeatureInputReader.Identifier(node, "feature", field, syntax);
                    if (_requirements.ContainsKey(node))
                    {
                        FeatureInputReader.Fail("DuplicateFeatureNode", field, node);
                    }

                    _requirements.Add(node, new List<FeatureDependency>());
                    _colors.Add(node, 0);
                    nodeIndex++;
                }

                HashSet<string> pairs = new HashSet<string>(System.StringComparer.Ordinal);
                List<FeatureDependency> copied = new List<FeatureDependency>();
                foreach (FeatureDependency edge in input)
                {
                    int position = copied.Count;
                    string field = "graph.dependencies[" + position + "]";
                    if (position >= FeatureGraphLimits.MaximumDependencies)
                    {
                        FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", "graph.dependencies");
                    }

                    if (edge == null)
                    {
                        FeatureInputReader.Fail("InvalidShape", field);
                    }

                    FeatureInputReader.Identifier(edge.FeatureId, "feature", field + ".featureId", syntax);
                    FeatureInputReader.Identifier(edge.RequiredFeatureId, "feature", field + ".requiredFeatureId", syntax);
                    if (edge.Kind != FeatureRequirementKind.Parent && edge.Kind != FeatureRequirementKind.Additional && edge.Kind != FeatureRequirementKind.Foundation)
                    {
                        FeatureInputReader.Fail("InvalidRequirementKind", field + ".kind", edge.FeatureId, edge.RequiredFeatureId);
                    }

                    if (!_requirements.ContainsKey(edge.FeatureId) || !_requirements.ContainsKey(edge.RequiredFeatureId))
                    {
                        FeatureInputReader.Fail("UnknownFeature", field + (!_requirements.ContainsKey(edge.FeatureId) ? ".featureId" : ".requiredFeatureId"), edge.FeatureId, edge.RequiredFeatureId);
                    }

                    if (edge.FeatureId == edge.RequiredFeatureId)
                    {
                        throw new FeatureInputReader.InputError(new FeatureDiagnostic("SelfDependency", field, edge.FeatureId, edge.RequiredFeatureId, new[]{edge.FeatureId, edge.FeatureId}));
                    }

                    if (!pairs.Add(edge.FeatureId + "|" + edge.RequiredFeatureId))
                    {
                        FeatureInputReader.Fail("DuplicateDependency", field, edge.FeatureId, edge.RequiredFeatureId);
                    }

                    copied.Add(edge);
                    _positions.Add(edge, position);
                    _requirements[edge.FeatureId].Add(edge);
                }

                foreach (List<FeatureDependency> list in _requirements.Values)
                {
                    list.Sort((left, right) => System.StringComparer.Ordinal.Compare(left.RequiredFeatureId, right.RequiredFeatureId));
                }

                foreach (string node in _requirements.Keys)
                {
                    if (_colors[node] == 0)
                    {
                        CheckCycles(node);
                    }
                }

                List<string> order = Order();
                if (order.Count != _requirements.Count)
                {
                    throw new System.InvalidOperationException("A validated graph must have a complete evaluation order.");
                }

                int tokens = CountPathTokens(order);
                copied.Sort((left, right) =>
                {
                    int result = System.StringComparer.Ordinal.Compare(left.FeatureId, right.FeatureId);
                    return result != 0 ? result : System.StringComparer.Ordinal.Compare(left.RequiredFeatureId, right.RequiredFeatureId);
                }

                );
                Dictionary<string, IReadOnlyList<FeatureDependency>> frozen = new Dictionary<string, IReadOnlyList<FeatureDependency>>(System.StringComparer.Ordinal);
                foreach (KeyValuePair<string, List<FeatureDependency>> node in _requirements)
                {
                    frozen.Add(node.Key, node.Value.AsReadOnly());
                }

                return new FeatureDependencyGraph(revision, new List<string>(_requirements.Keys), copied, frozen, order, tokens);
            }

            private void CheckCycles(string node)
            {
                _colors[node] = 1;
                _active.Add(node);
                foreach (FeatureDependency edge in _requirements[node])
                {
                    if (_colors[edge.RequiredFeatureId] == 1)
                    {
                        List<string> cycle = _active.GetRange(_active.IndexOf(edge.RequiredFeatureId), _active.Count - _active.IndexOf(edge.RequiredFeatureId));
                        cycle.Add(edge.RequiredFeatureId);
                        throw new FeatureInputReader.InputError(new FeatureDiagnostic("DependencyCycle", "graph.dependencies[" + _positions[edge] + "]", edge.FeatureId, edge.RequiredFeatureId, cycle));
                    }

                    if (_colors[edge.RequiredFeatureId] == 0)
                    {
                        CheckCycles(edge.RequiredFeatureId);
                    }
                }

                _active.RemoveAt(_active.Count - 1);
                _colors[node] = 2;
            }

            private List<string> Order()
            {
                Dictionary<string, int> pending = new Dictionary<string, int>(System.StringComparer.Ordinal);
                Dictionary<string, List<string>> dependents = new Dictionary<string, List<string>>(System.StringComparer.Ordinal);
                SortedSet<string> ready = new SortedSet<string>(System.StringComparer.Ordinal);
                foreach (string node in _requirements.Keys)
                {
                    pending.Add(node, _requirements[node].Count);
                    dependents.Add(node, new List<string>());
                    if (pending[node] == 0)
                    {
                        ready.Add(node);
                    }
                }

                foreach (KeyValuePair<string, List<FeatureDependency>> node in _requirements)
                {
                    foreach (FeatureDependency edge in node.Value)
                    {
                        dependents[edge.RequiredFeatureId].Add(node.Key);
                    }
                }

                List<string> order = new List<string>();
                while (ready.Count > 0)
                {
                    string node = ready.Min;
                    ready.Remove(node);
                    order.Add(node);
                    foreach (string dependent in dependents[node])
                    {
                        pending[dependent]--;
                        if (pending[dependent] == 0)
                        {
                            ready.Add(dependent);
                        }
                    }
                }

                return order;
            }

            private int CountPathTokens(List<string> order)
            {
                Dictionary<string, int> counts = new Dictionary<string, int>(System.StringComparer.Ordinal);
                Dictionary<string, int> tokens = new Dictionary<string, int>(System.StringComparer.Ordinal);
                int total = 0;
                foreach (string node in order)
                {
                    int count = 1;
                    int cost = 1;
                    foreach (FeatureDependency edge in _requirements[node])
                    {
                        int contribution = tokens[edge.RequiredFeatureId] + counts[edge.RequiredFeatureId];
                        if (contribution > FeatureGraphLimits.MaximumPathTokens - cost)
                        {
                            FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", "graph.paths", node);
                        }

                        cost += contribution;
                        count += counts[edge.RequiredFeatureId];
                    }

                    if (cost > FeatureGraphLimits.MaximumPathTokens - total)
                    {
                        FeatureInputReader.Fail("FeatureEvaluationBudgetExceeded", "graph.paths", node);
                    }

                    counts.Add(node, count);
                    tokens.Add(node, cost);
                    total += cost;
                }

                return total;
            }
        }
    }
}
