using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class FeatureDependencyGraphTests
    {
        [Test]
        public void Definition_ActualGraph_ContainsEveryRegisteredFeatureAndThirtyRelations()
        {
            FeatureCatalog catalog = Catalog();
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.FromDefinition(Definition(), catalog);
            Assert.That(result.IsValid, Is.True);
            Assert.That(result.Value.FeatureIds.Count, Is.EqualTo(30));
            Assert.That(result.Value.Dependencies.Count, Is.EqualTo(30));
            Assert.That(result.Value.Revision, Is.EqualTo(1));
            int parents = 0;
            int additional = 0;
            int foundations = 0;
            foreach (FeatureDependency edge in result.Value.Dependencies)
            {
                Assert.That(catalog.Definitions.ContainsKey(edge.FeatureId), Is.True);
                Assert.That(catalog.Definitions.ContainsKey(edge.RequiredFeatureId), Is.True);
                Assert.That(IndexOf(result.Value.EvaluationOrder, edge.RequiredFeatureId), Is.LessThan(IndexOf(result.Value.EvaluationOrder, edge.FeatureId)));
                if (edge.Kind == FeatureRequirementKind.Parent)
                {
                    parents++;
                }

                if (edge.Kind == FeatureRequirementKind.Additional)
                {
                    additional++;
                }

                if (edge.Kind == FeatureRequirementKind.Foundation)
                {
                    foundations++;
                }
            }

            Assert.That(parents, Is.EqualTo(22));
            Assert.That(additional, Is.EqualTo(4));
            Assert.That(foundations, Is.EqualTo(4));
            Assert.That(PathStrings(result.Value.FindPaths("feature-0003", "feature-0005").Value), Is.EqualTo(new[]{"feature-0003>feature-0007>feature-0005"}));
            Assert.That(PathStrings(result.Value.FindPaths("feature-0003", "feature-0030").Value), Is.EqualTo(new[]{"feature-0003>feature-0030"}));
            Assert.That(PathStrings(result.Value.FindPaths("feature-0014", "feature-0027").Value), Is.EqualTo(new[]{"feature-0014>feature-0027"}));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(64)]
        [TestCase(83)]
        public void Graph_EmptySingleOrLongChain_HasPrerequisitesFirstAndExactStructuralCost(int length)
        {
            FeatureDependencyGraph graph = Valid(Nodes(length), Chain(length));
            Assert.That(graph.EvaluationOrder, Is.EqualTo(Nodes(length)));
            // Sum of all chain-path lengths, including each node's self path.
            Assert.That(graph.StructuralPathTokens, Is.EqualTo(length * (length + 1) * (length + 2) / 6));
            if (length > 0)
            {
                FeaturePathSet paths = graph.FindPaths(Id(length), Id(1)).Value;
                Assert.That(paths.Paths.Count, Is.EqualTo(1));
                Assert.That(paths.Paths[0].Count, Is.EqualTo(length));
            }
        }

        [Test]
        public void Graph_IndependentNodes_AreOrderedOrdinallyWithNoInventedPath()
        {
            FeatureDependencyGraph graph = Valid(new[]{Id(3), Id(1), Id(2)}, new FeatureDependency[0]);
            Assert.That(graph.EvaluationOrder, Is.EqualTo(Nodes(3)));
            Assert.That(graph.FindPaths(Id(3), Id(1)).Value.Paths, Is.Empty);
            Assert.That(PathStrings(graph.FindPaths(Id(1), Id(1)).Value), Is.EqualTo(new[]{Id(1)}));
        }

        [Test]
        public void Graph_DiamondWithMultipleParents_PreservesBothPathsToSharedAncestor()
        {
            FeatureDependencyGraph graph = Valid(Nodes(4), Diamond());
            Assert.That(graph.StructuralPathTokens, Is.EqualTo(18));
            Assert.That(graph.EvaluationOrder, Is.EqualTo(Nodes(4)));
            Assert.That(PathStrings(graph.FindPaths(Id(4), Id(1)).Value), Is.EqualTo(new[]{"feature-0004>feature-0002>feature-0001", "feature-0004>feature-0003>feature-0001"}));
            Assert.That(graph.RequirementsFor(Id(4)).Count, Is.EqualTo(2));
        }

        [Test]
        public void Graph_PermutedInputAndTurkishCulture_KeepOrderAndPaths()
        {
            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                string[] nodes = Nodes(4);
                FeatureDependency[] edges = Diamond();
                Array.Reverse(nodes);
                Array.Reverse(edges);
                FeatureDependencyGraph graph = Valid(nodes, edges);
                Assert.That(graph.EvaluationOrder, Is.EqualTo(new[]{Id(1), Id(2), Id(3), Id(4)}));
                Assert.That(PathStrings(graph.FindPaths(Id(4), Id(1)).Value), Is.EqualTo(new[]{"feature-0004>feature-0002>feature-0001", "feature-0004>feature-0003>feature-0001"}));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Graph_UnknownEndpoint_FailsWithOriginalPositionAndBothIds(bool unknownTarget)
        {
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.Validate(new[]{Id(1)}, new[]{Edge(unknownTarget ? 2 : 1, unknownTarget ? 1 : 2)}, 1);
            Error(result, "UnknownFeature", "graph.dependencies[0]." + (unknownTarget ? "featureId" : "requiredFeatureId"));
            Assert.That(result.Error.TargetId, Is.EqualTo(Id(unknownTarget ? 2 : 1)));
            Assert.That(result.Error.CauseId, Is.EqualTo(Id(unknownTarget ? 1 : 2)));
        }

        [Test]
        public void Graph_SelfDependency_FailsWithClosedPath()
        {
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.Validate(Nodes(1), new[]{Edge(1, 1)}, 1);
            Error(result, "SelfDependency", "graph.dependencies[0]");
            Assert.That(result.Error.DependencyPath, Is.EqualTo(new[]{Id(1), Id(1)}));
        }

        [TestCase(FeatureRequirementKind.Parent)]
        [TestCase(FeatureRequirementKind.Additional)]
        public void Graph_DuplicatePairEvenWithDifferentKind_IsRejected(FeatureRequirementKind kind)
        {
            Error(FeatureDependencyGraph.Validate(Nodes(2), new[]{Edge(2, 1), new FeatureDependency(Id(2), Id(1), kind)}, 1), "DuplicateDependency", "graph.dependencies[1]");
        }

        [TestCase(0)]
        [TestCase(4)]
        [TestCase(-1)]
        public void Graph_InvalidRequirementEnum_IsRejected(int kind)
        {
            Error(FeatureDependencyGraph.Validate(Nodes(2), new[]{new FeatureDependency(Id(2), Id(1), (FeatureRequirementKind)kind)}, 1), "InvalidRequirementKind", "graph.dependencies[0].kind");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Graph_CycleInConnectedOrDisconnectedComponent_IsRejected(bool disconnected)
        {
            FeatureDependency[] edges = disconnected ? new[]{Edge(3, 4), Edge(4, 3)} : new[]{Edge(1, 2), Edge(2, 3), Edge(3, 1)};
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.Validate(Nodes(4), edges, 1);
            Error(result, "DependencyCycle", disconnected ? "graph.dependencies[1]" : "graph.dependencies[2]");
            Assert.That(result.Error.DependencyPath, Is.EqualTo(disconnected ? new[]{Id(3), Id(4), Id(3)} : new[]{Id(1), Id(2), Id(3), Id(1)}));
        }

        [Test]
        public void Graph_CycleInputPermutation_KeepsClosedPathAndReportsNewSourcePosition()
        {
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.Validate(new[]{Id(3), Id(2), Id(1)}, new[]{Edge(3, 1), Edge(2, 3), Edge(1, 2)}, 1);
            Error(result, "DependencyCycle", "graph.dependencies[0]");
            Assert.That(result.Error.DependencyPath, Is.EqualTo(new[]{Id(1), Id(2), Id(3), Id(1)}));
        }

        [Test]
        public void Definition_AllGameplayFlagsOff_DoesNotHideCycleInAuthoredGraph()
        {
            FeatureCatalog catalog = Catalog();
            Dictionary<string, object> configuration = new Dictionary<string, object>{{"definitionSchema", 1}, {"gameId", "game-0001"}, {"contentRevision", 1}, {"themeId", "theme-0001"}, {"featureFlags", new object[0]}, {"contents", new object[0]}};
            FeatureValidationResult<FeatureConfigurationSnapshot> selection = new FeatureConfigurationValidator(catalog).Validate(configuration, ImplementedFeatureRegistry.CreateProductSupport(), new FeatureItemRequirement[0], 1, 1);
            Assert.That(selection.IsValid, Is.True);
            Assert.That(selection.Value.Features["feature-0005"].Requested, Is.False);
            Assert.That(selection.Value.Features["feature-0006"].Requested, Is.False);
            Dictionary<string, object> graph = Definition();
            List<object> edges = new List<object>((object[])graph["dependencies"]);
            edges.Add(new Dictionary<string, object>{{"featureId", "feature-0005"}, {"requiredFeatureId", "feature-0006"}, {"kind", "Additional"}});
            graph["dependencies"] = edges.ToArray();
            // Graph validation deliberately takes no selection filter.
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.FromDefinition(graph, catalog);
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo("DependencyCycle"));
            Assert.That(result.Error.DependencyPath, Is.EqualTo(new[]{"feature-0005", "feature-0006", "feature-0005"}));
        }

        [TestCase(256, true)]
        [TestCase(257, false)]
        public void Budget_NodeBoundary_AcceptsLimitAndRejectsLimitPlusOne(int count, bool valid)
        {
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.Validate(Nodes(count), new FeatureDependency[0], 1);
            Assert.That(result.IsValid, Is.EqualTo(valid));
            if (!valid)
            {
                Error(result, "FeatureEvaluationBudgetExceeded", "graph.nodes");
            }
        }

        [TestCase(2048, true)]
        [TestCase(2049, false)]
        public void Budget_EdgeBoundary_AcceptsLimitAndRejectsLimitPlusOne(int count, bool valid)
        {
            List<FeatureDependency> edges = new List<FeatureDependency>();
            for (int target = 33; target <= 97 && edges.Count < count; target++)
            {
                for (int required = 1; required <= 32 && edges.Count < count; required++)
                {
                    edges.Add(Edge(target, required));
                }
            }

            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.Validate(Nodes(97), edges, 1);
            Assert.That(result.IsValid, Is.EqualTo(valid));
            if (!valid)
            {
                Error(result, "FeatureEvaluationBudgetExceeded", "graph.dependencies");
            }
        }

        [TestCase(89, true)]
        [TestCase(90, false)]
        public void Budget_ExactHundredThousandTokens_RejectsOneMoreWithoutPartialGraph(int nodes, bool valid)
        {
            List<FeatureDependency> edges = new List<FeatureDependency>(Chain(83));
            edges.Add(Edge(84, 48));
            // Chain83=98770; new node84=1225; five independent nodes=5.
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.Validate(Nodes(nodes), edges, 1);
            Assert.That(result.IsValid, Is.EqualTo(valid));
            if (valid)
            {
                Assert.That(result.Value.StructuralPathTokens, Is.EqualTo(100000));
            }
            else
            {
                Error(result, "FeatureEvaluationBudgetExceeded", "graph.paths");
            }
        }

        [Test]
        public void Budget_ExponentialSharedPaths_FailsBeforePathMaterialization()
        {
            List<FeatureDependency> edges = new List<FeatureDependency>();
            for (int target = 2; target <= 24; target++)
            {
                edges.Add(Edge(target, target - 1));
                if (target > 2)
                {
                    edges.Add(Edge(target, target - 2));
                }
            }

            Error(FeatureDependencyGraph.Validate(Nodes(24), edges, 1), "FeatureEvaluationBudgetExceeded", "graph.paths");
        }

        [TestCase("graphSchema")]
        [TestCase("graphRevision")]
        [TestCase("dependencies")]
        public void Definition_MissingRequiredField_IsRejected(string field)
        {
            Dictionary<string, object> definition = Definition();
            definition.Remove(field);
            Error(FeatureDependencyGraph.FromDefinition(definition, Catalog()), "MissingField", "graph." + field);
        }

        [TestCase("graphSchema", 2, "UnsupportedFeatureGraphSchema")]
        [TestCase("graphSchema", true, "InvalidVersion")]
        [TestCase("graphRevision", 0, "InvalidVersion")]
        [TestCase("graphRevision", "1", "InvalidVersion")]
        [TestCase("graphRevision", 2147483648L, "InvalidVersion")]
        [TestCase("dependencies", null, "InvalidShape")]
        [TestCase("dependencies", "[]", "InvalidShape")]
        public void Definition_InvalidRootValue_IsRejected(string field, object value, string code)
        {
            Dictionary<string, object> definition = Definition();
            definition[field] = value;
            Error(FeatureDependencyGraph.FromDefinition(definition, Catalog()), code, "graph." + field);
        }

        [TestCase("parent")]
        [TestCase("Unknown")]
        [TestCase("1")]
        [TestCase(1)]
        [TestCase(null)]
        public void Definition_NonExactRequirementKind_IsRejected(object value)
        {
            Dictionary<string, object> definition = Definition();
            ((Dictionary<string, object>)((object[])definition["dependencies"])[0])["kind"] = value;
            Error(FeatureDependencyGraph.FromDefinition(definition, Catalog()), "InvalidRequirementKind", "graph.dependencies[0].kind");
        }

        [TestCase("featureId")]
        [TestCase("requiredFeatureId")]
        [TestCase("kind")]
        public void Definition_MissingEdgeField_IsRejected(string field)
        {
            Dictionary<string, object> definition = Definition();
            ((Dictionary<string, object>)((object[])definition["dependencies"])[0]).Remove(field);
            Error(FeatureDependencyGraph.FromDefinition(definition, Catalog()), "MissingField", "graph.dependencies[0]." + field);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Definition_UnknownRootOrEdgeField_IsRejected(bool edge)
        {
            Dictionary<string, object> definition = Definition();
            Dictionary<string, object> target = edge ? (Dictionary<string, object>)((object[])definition["dependencies"])[0] : definition;
            target.Add("extra", true);
            Error(FeatureDependencyGraph.FromDefinition(definition, Catalog()), "UnknownConfigurationField", edge ? "graph.dependencies[0].extra" : "graph.extra");
        }

        [Test]
        public void Definition_MissingCatalogAndNullRoot_AreRejected()
        {
            Error(FeatureDependencyGraph.FromDefinition(Definition(), null), "MissingFeatureCatalog", "catalog");
            Error(FeatureDependencyGraph.FromDefinition(null, Catalog()), "InvalidShape", "graph");
        }

        [TestCase(null)]
        [TestCase("feature-0000")]
        [TestCase("Feature-0001")]
        [TestCase(" feature-0001")]
        public void Graph_NonCanonicalNodeId_IsRejected(string id)
        {
            Error(FeatureDependencyGraph.Validate(new[]{id}, new FeatureDependency[0], 1), "InvalidIdentifier", "graph.nodes[0]");
        }

        [Test]
        public void Graph_DuplicateNode_IsRejected()
        {
            Error(FeatureDependencyGraph.Validate(new[]{Id(1), Id(1)}, new FeatureDependency[0], 1), "DuplicateFeatureNode", "graph.nodes[1]");
        }

        [TestCase("nodes", "graph.nodes")]
        [TestCase("edges", "graph.dependencies")]
        [TestCase("edge", "graph.dependencies[0]")]
        public void Graph_NullInput_IsRejected(string kind, string field)
        {
            Error(FeatureDependencyGraph.Validate(kind == "nodes" ? null : Nodes(1), kind == "edges" ? null : kind == "edge" ? new FeatureDependency[]{null} : new FeatureDependency[0], 1), "InvalidShape", field);
        }

        [TestCase(0)]
        [TestCase(null)]
        [TestCase(true)]
        public void Graph_InvalidRevision_IsRejected(object revision)
        {
            Error(FeatureDependencyGraph.Validate(Nodes(1), new FeatureDependency[0], revision), "InvalidVersion", "graph.graphRevision");
        }

        [TestCase("node")]
        [TestCase("cause")]
        public void Paths_UnknownEndpoint_IsAnErrorInsteadOfEmptySuccess(string kind)
        {
            FeatureValidationResult<FeaturePathSet> result = Valid(Nodes(1), new FeatureDependency[0]).FindPaths(kind == "node" ? Id(2) : Id(1), kind == "cause" ? Id(2) : Id(1));
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo("UnknownFeature"));
        }

        [Test]
        public void Graph_SourceMutationAndAttemptedWrite_DoNotChangeTopologyOrPaths()
        {
            List<string> nodes = new List<string>(Nodes(4));
            List<FeatureDependency> edges = new List<FeatureDependency>(Diamond());
            FeatureDependencyGraph graph = Valid(nodes, edges);
            nodes.Clear();
            edges.Clear();
            FeaturePathSet paths = graph.FindPaths(Id(4), Id(1)).Value;
            Assert.That(graph.FeatureIds.Count, Is.EqualTo(4));
            Assert.That(graph.Dependencies.Count, Is.EqualTo(4));
            Assert.That(paths.Paths.Count, Is.EqualTo(2));
            Assert.Throws<NotSupportedException>(() => ((IList<FeatureDependency>)graph.Dependencies).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<FeatureDependency>)graph.RequirementsFor(Id(4))).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<string>)paths.Paths[0]).Clear());
        }

        [Test]
        public void Definition_ValidationAndSubsequentSourceMutation_KeepInputAndGraphSeparate()
        {
            Dictionary<string, object> definition = Definition();
            string before = FixtureJson.Snapshot(definition);
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.FromDefinition(definition, Catalog());
            Assert.That(result.IsValid, Is.True);
            Assert.That(FixtureJson.Snapshot(definition), Is.EqualTo(before));
            ((Dictionary<string, object>)((object[])definition["dependencies"])[0])["kind"] = "Unknown";
            definition.Clear();
            Assert.That(result.Value.Dependencies.Count, Is.EqualTo(30));
            Assert.That(result.Value.Dependencies[0].Kind, Is.EqualTo(FeatureRequirementKind.Parent));
        }

        private static void Error(FeatureValidationResult<FeatureDependencyGraph> result, string code, string field)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }

        private static FeatureDependencyGraph Valid(IEnumerable<string> nodes, IEnumerable<FeatureDependency> edges)
        {
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.Validate(nodes, edges, 1);
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private static FeatureCatalog Catalog()
        {
            FeatureValidationResult<FeatureCatalog> result = FeatureCatalog.FromIdentifierProfile(PolicyCases.Read("AI/00_Project/IDENTIFIER_POLICY.json"));
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private static Dictionary<string, object> Definition()
        {
            return PolicyCases.Read("Assets/MorakMorak/Configuration/FeatureDependencies.json");
        }

        private static string Id(int number)
        {
            return "feature-" + number.ToString("D4", CultureInfo.InvariantCulture);
        }

        private static string[] Nodes(int count)
        {
            string[] nodes = new string[count];
            for (int index = 0; index < count; index++)
            {
                nodes[index] = Id(index + 1);
            }

            return nodes;
        }

        private static FeatureDependency Edge(int target, int required)
        {
            return new FeatureDependency(Id(target), Id(required), FeatureRequirementKind.Parent);
        }

        private static FeatureDependency[] Chain(int length)
        {
            List<FeatureDependency> edges = new List<FeatureDependency>();
            for (int index = 2; index <= length; index++)
            {
                edges.Add(Edge(index, index - 1));
            }

            return edges.ToArray();
        }

        private static FeatureDependency[] Diamond()
        {
            return new[]{Edge(2, 1), Edge(3, 1), Edge(4, 2), Edge(4, 3)};
        }

        private static string[] PathStrings(FeaturePathSet value)
        {
            List<string> result = new List<string>();
            foreach (IReadOnlyList<string> path in value.Paths)
            {
                result.Add(string.Join(">", path));
            }

            return result.ToArray();
        }

        private static int IndexOf(IReadOnlyList<string> values, string value)
        {
            for (int index = 0; index < values.Count; index++)
            {
                if (values[index] == value)
                {
                    return index;
                }
            }

            return -1;
        }
    }
}
