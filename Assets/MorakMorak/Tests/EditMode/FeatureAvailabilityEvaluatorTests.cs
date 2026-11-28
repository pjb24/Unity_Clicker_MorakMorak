using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class FeatureAvailabilityEvaluatorTests
    {
        // All six request/support bits on a fixed three-node chain: a bounded truth table.
        public static IEnumerable<TestCaseData> ChainTruthCases
        {
            get
            {
                for (int mask = 0; mask < 64; mask++)
                {
                    yield return new TestCaseData(mask).SetName("Availability_ChainTruth_" + mask.ToString("D2", CultureInfo.InvariantCulture));
                }
            }
        }

        [TestCaseSource(nameof(ChainTruthCases))]
        public void Evaluation_ThreeNodeChain_MatchesIndependentTruthAndCauseTable(int mask)
        {
            FeatureDependencyGraph graph = Graph(3, new[]{Edge(2, 1), Edge(3, 2)});
            bool[] requested = new bool[3];
            bool[] implemented = new bool[3];
            for (int index = 0; index < 3; index++)
            {
                requested[index] = (mask & (1 << index)) != 0;
                implemented[index] = (mask & (1 << (index + 3))) != 0;
            }

            FeatureConfigurationSnapshot configuration = Configuration(graph.FeatureIds, requested, implemented);
            FeatureAvailabilitySnapshot result = Valid(configuration, graph);
            Assert.That(result.Features[Id(1)].IsAvailable, Is.EqualTo(requested[0] && implemented[0]));
            Assert.That(result.Features[Id(2)].IsAvailable, Is.EqualTo(requested[0] && implemented[0] && requested[1] && implemented[1]));
            Assert.That(result.Features[Id(3)].IsAvailable, Is.EqualTo(requested[0] && implemented[0] && requested[1] && implemented[1] && requested[2] && implemented[2]));
            List<string> expected = new List<string>();
            for (int cause = 1; cause <= 3; cause++)
            {
                string path = cause == 1 ? "feature-0003>feature-0002>feature-0001" : cause == 2 ? "feature-0003>feature-0002" : "feature-0003";
                if (!requested[cause - 1])
                {
                    expected.Add(Id(cause) + "|RequestedOff|" + path);
                }

                if (!implemented[cause - 1])
                {
                    expected.Add(Id(cause) + "|NotImplemented|" + path);
                }
            }

            Assert.That(Describe(result.Features[Id(3)]), Is.EqualTo(expected));
            Assert.That(configuration.Features[Id(3)].Requested, Is.EqualTo(requested[2]));
            Assert.That(result.Features[Id(3)].Requested, Is.EqualTo(requested[2]));
            Assert.That(result.Features[Id(3)].IsImplementationSupported, Is.EqualTo(implemented[2]));
            Assert.That(CountTokens(result), Is.EqualTo(result.PathTokens));
        }

        [Test]
        public void Evaluation_ActualOfflineDependencies_ReportsResourceAndLocalSaveWithoutRenamingOnIntermediate()
        {
            FeatureCatalog catalog = Catalog();
            FeatureDependencyGraph graph = ActualGraph(catalog);
            FeatureConfigurationSnapshot configuration = ActualConfiguration(catalog, new Dictionary<string, bool>{{"feature-0005", false}, {"feature-0030", false}});
            FeatureAvailabilitySnapshot result = Valid(configuration, graph);
            FeatureAvailabilityState offline = result.Features["feature-0003"];
            Assert.That(offline.Requested, Is.True);
            Assert.That(offline.IsAvailable, Is.False);
            Assert.That(result.Features["feature-0007"].Requested, Is.True);
            Assert.That(result.Features["feature-0007"].IsAvailable, Is.False);
            Assert.That(Describe(offline), Is.EqualTo(new[]{"feature-0005|RequestedOff|feature-0003>feature-0007>feature-0005", "feature-0030|RequestedOff|feature-0003>feature-0030"}));
            Assert.That(configuration.Features["feature-0003"].Requested, Is.True);
        }

        [Test]
        public void Evaluation_ParentRecoveryAndOwnOff_PreserveChildChoicesAndPriorResults()
        {
            FeatureDependencyGraph graph = Graph(3, new[]{Edge(2, 1), Edge(3, 2)});
            FeatureEvaluationStamp.Scope owner = new FeatureEvaluationStamp.Scope();
            FeatureConfigurationSnapshot off = Configuration(graph.FeatureIds, new[]{false, true, false}, All(3, true), 1);
            FeatureConfigurationSnapshot restored = Configuration(graph.FeatureIds, new[]{true, true, false}, All(3, true), 2);
            FeatureAvailabilitySnapshot first = Evaluate(off, graph, owner, 1).Value;
            FeatureAvailabilitySnapshot second = Evaluate(restored, graph, owner, 2).Value;
            Assert.That(first.Features[Id(2)].Requested, Is.True);
            Assert.That(first.Features[Id(2)].IsAvailable, Is.False);
            Assert.That(second.Features[Id(2)].IsAvailable, Is.True);
            Assert.That(second.Features[Id(3)].Requested, Is.False);
            Assert.That(second.Features[Id(3)].IsAvailable, Is.False);
            Assert.That(Describe(first.Features[Id(3)]), Is.EqualTo(new[]{"feature-0001|RequestedOff|feature-0003>feature-0002>feature-0001", "feature-0003|RequestedOff|feature-0003"}));
            Assert.That(Describe(second.Features[Id(3)]), Is.EqualTo(new[]{"feature-0003|RequestedOff|feature-0003"}));
            Assert.That(off.Features[Id(1)].Requested, Is.False);
            Assert.That(first.Stamp.Configuration.ContentRevision, Is.EqualTo(1));
            Assert.That(second.Stamp.Configuration.ContentRevision, Is.EqualTo(2));
        }

        [Test]
        public void Evaluation_Diamond_DeduplicatesCauseAndRetainsBothPathsForBothKinds()
        {
            FeatureDependencyGraph graph = Graph(4, new[]{Edge(2, 1), Edge(3, 1), Edge(4, 2), Edge(4, 3)});
            FeatureAvailabilitySnapshot result = Valid(Configuration(graph.FeatureIds, new[]{false, true, true, true}, new[]{false, true, true, true}), graph);
            Assert.That(result.Features[Id(4)].BlockReasons.Count, Is.EqualTo(2));
            Assert.That(Describe(result.Features[Id(4)]), Is.EqualTo(new[]{"feature-0001|RequestedOff|feature-0004>feature-0002>feature-0001,feature-0004>feature-0003>feature-0001", "feature-0001|NotImplemented|feature-0004>feature-0002>feature-0001,feature-0004>feature-0003>feature-0001"}));
            Assert.That(result.Features[Id(2)].Requested, Is.True);
            Assert.That(result.Features[Id(3)].Requested, Is.True);
            Assert.That(result.Features[Id(4)].IsAvailable, Is.False);
        }

        [Test]
        public void Evaluation_SelfOffAndUnsupportedAncestor_PreserveEveryIndependentCause()
        {
            FeatureDependencyGraph graph = Graph(2, new[]{Edge(2, 1)});
            FeatureAvailabilitySnapshot result = Valid(Configuration(graph.FeatureIds, new[]{true, false}, new[]{false, false}), graph);
            Assert.That(Describe(result.Features[Id(2)]), Is.EqualTo(new[]{"feature-0001|NotImplemented|feature-0002>feature-0001", "feature-0002|RequestedOff|feature-0002", "feature-0002|NotImplemented|feature-0002"}));
        }

        [Test]
        public void Evaluation_AllOnWithCurrentEmptyProductSupport_IsValidButEveryFeatureUnavailable()
        {
            FeatureCatalog catalog = Catalog();
            FeatureConfigurationSnapshot configuration = ActualConfiguration(catalog, new Dictionary<string, bool>(), true);
            FeatureAvailabilitySnapshot result = Valid(configuration, ActualGraph(catalog));
            Assert.That(result.IsTestSupport, Is.False);
            foreach (FeatureAvailabilityState state in result.Features.Values)
            {
                Assert.That(state.Requested, Is.True);
                Assert.That(state.IsImplementationSupported, Is.False);
                Assert.That(state.IsAvailable, Is.False);
                foreach (FeatureBlockReason reason in state.BlockReasons)
                {
                    Assert.That(reason.Kind, Is.EqualTo(FeatureBlockReasonKind.NotImplemented));
                }
            }

            Assert.That(Describe(result.Features["feature-0003"]), Is.EqualTo(new[]{"feature-0003|NotImplemented|feature-0003", "feature-0005|NotImplemented|feature-0003>feature-0007>feature-0005", "feature-0007|NotImplemented|feature-0003>feature-0007", "feature-0030|NotImplemented|feature-0003>feature-0030"}));
            Assert.That(ImplementedFeatureRegistry.CreateProductSupport().Registrations, Is.Empty);
        }

        [Test]
        public void Evaluation_MissingConditionImplementation_BlocksOnlyItsConsumers()
        {
            FeatureCatalog catalog = Catalog();
            FeatureConfigurationSnapshot configuration = ActualConfiguration(catalog, new Dictionary<string, bool>(), false, new[]{"feature-0027"});
            FeatureAvailabilitySnapshot result = Valid(configuration, ActualGraph(catalog));
            Assert.That(result.Features["feature-0005"].IsAvailable, Is.True);
            Assert.That(result.Features["feature-0025"].IsAvailable, Is.False);
            Assert.That(result.Features["feature-0016"].IsAvailable, Is.False);
            Assert.That(Describe(result.Features["feature-0016"]), Is.EqualTo(new[]{"feature-0027|NotImplemented|feature-0016>feature-0027"}));
        }

        [Test]
        public void Evaluation_IndependentNode_RemainsAvailableWhenOtherComponentIsBlocked()
        {
            FeatureDependencyGraph graph = Graph(3, new[]{Edge(2, 1)});
            FeatureAvailabilitySnapshot result = Valid(Configuration(graph.FeatureIds, new[]{false, true, true}, All(3, true)), graph);
            Assert.That(result.Features[Id(2)].IsAvailable, Is.False);
            Assert.That(result.Features[Id(3)].IsAvailable, Is.True);
            Assert.That(result.Features[Id(3)].BlockReasons, Is.Empty);
        }

        [Test]
        public void Evaluation_DefaultAndExplicitOff_KeepDifferentSelectionProvenance()
        {
            FeatureDependencyGraph graph = Graph(2, new FeatureDependency[0]);
            Dictionary<string, FeatureSelection> features = new Dictionary<string, FeatureSelection>{{Id(1), new FeatureSelection(Id(1), false, false, false)}, {Id(2), new FeatureSelection(Id(2), false, true, false)}};
            FeatureAvailabilitySnapshot result = Valid(Snapshot(features), graph);
            Assert.That(result.Features[Id(1)].IsExplicit, Is.False);
            Assert.That(result.Features[Id(2)].IsExplicit, Is.True);
            Assert.That(result.Features[Id(1)].IsAvailable, Is.False);
            Assert.That(result.Features[Id(2)].IsAvailable, Is.False);
        }

        [Test]
        public void Evaluation_ReversedInputsAndTurkishCulture_PreserveOrdinalCausesPathsAndFeatureOrder()
        {
            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
                FeatureDependencyGraph graph = Graph(4, new[]{Edge(4, 3), Edge(4, 2), Edge(3, 1), Edge(2, 1)});
                FeatureConfigurationSnapshot source = Configuration(graph.FeatureIds, new[]{false, true, false, true}, All(4, true));
                Dictionary<string, FeatureSelection> reversed = new Dictionary<string, FeatureSelection>();
                for (int index = 4; index > 0; index--)
                {
                    reversed.Add(Id(index), source.Features[Id(index)]);
                }

                FeatureAvailabilitySnapshot result = Valid(Snapshot(reversed, source.Support), graph);
                Assert.That(new List<string>(result.Features.Keys), Is.EqualTo(new[]{Id(1), Id(2), Id(3), Id(4)}));
                Assert.That(Describe(result.Features[Id(4)]), Is.EqualTo(new[]{"feature-0001|RequestedOff|feature-0004>feature-0002>feature-0001,feature-0004>feature-0003>feature-0001", "feature-0003|RequestedOff|feature-0004>feature-0003"}));
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        [TestCase(81, true)]
        [TestCase(82, false)]
        public void Evaluation_SharedActualPathBudget_CountsOffAndUnimplementedSeparately(int nodes, bool valid)
        {
            List<FeatureDependency> edges = new List<FeatureDependency>();
            for (int index = 2; index <= 65; index++)
            {
                edges.Add(Edge(index, index - 1));
            }

            edges.Add(Edge(66, 63));
            // Chain65=47905, new node66=2080, fifteen independent nodes=15: 50000.
            FeatureDependencyGraph graph = Graph(nodes, edges);
            FeatureConfigurationSnapshot configuration = Configuration(graph.FeatureIds, All(nodes, false), All(nodes, false));
            FeatureValidationResult<FeatureAvailabilitySnapshot> result = Evaluate(configuration, graph);
            Assert.That(result.IsValid, Is.EqualTo(valid));
            if (valid)
            {
                Assert.That(graph.StructuralPathTokens, Is.EqualTo(50000));
                Assert.That(result.Value.PathTokens, Is.EqualTo(100000));
                Assert.That(CountTokens(result.Value), Is.EqualTo(100000));
            }
            else
            {
                Error(result, "FeatureEvaluationBudgetExceeded", "evaluation.paths");
                Assert.That(configuration.Features[Id(1)].Requested, Is.False);
            }
        }

        [Test]
        public void Evaluation_BudgetFailure_DoesNotChangePreviouslySuccessfulResultOrInput()
        {
            FeatureDependencyGraph graph = Graph(66, Chain(66));
            FeatureConfigurationSnapshot requested = Configuration(graph.FeatureIds, All(66, true), All(66, true));
            FeatureAvailabilitySnapshot first = Valid(requested, graph);
            FeatureConfigurationSnapshot blocked = Configuration(graph.FeatureIds, All(66, false), All(66, false), 2);
            Error(Evaluate(blocked, graph), "FeatureEvaluationBudgetExceeded", "evaluation.paths");
            Assert.That(first.Features[Id(66)].IsAvailable, Is.True);
            Assert.That(first.PathTokens, Is.Zero);
            Assert.That(requested.Features[Id(66)].Requested, Is.True);
        }

        [TestCase("configuration", "MissingFeatureConfiguration", "configuration")]
        [TestCase("graph", "MissingFeatureGraph", "graph")]
        [TestCase("scope", "MissingEvaluationScope", "evaluation.owner")]
        public void Evaluation_MissingInput_IsAnErrorNotOrdinaryUnavailability(string kind, string code, string field)
        {
            FeatureDependencyGraph graph = Graph(1, new FeatureDependency[0]);
            FeatureConfigurationSnapshot configuration = Configuration(graph.FeatureIds, All(1, true), All(1, true));
            FeatureValidationResult<FeatureAvailabilitySnapshot> result = new FeatureAvailabilityEvaluator().Evaluate(kind == "configuration" ? null : configuration, kind == "graph" ? null : graph, kind == "scope" ? null : new FeatureEvaluationStamp.Scope(), 1);
            Error(result, code, field);
        }

        [TestCase(0)]
        [TestCase(-1)]
        public void Evaluation_InvalidEvaluationRevision_IsRejected(int revision)
        {
            FeatureDependencyGraph graph = Graph(1, new FeatureDependency[0]);
            Error(Evaluate(Configuration(graph.FeatureIds, All(1, true), All(1, true)), graph, new FeatureEvaluationStamp.Scope(), revision), "InvalidEvaluationRevision", "evaluation.revision");
        }

        [Test]
        public void Evaluation_GraphRevisionMismatch_IsRejectedWithConfigurationContext()
        {
            FeatureDependencyGraph graph = Graph(1, new FeatureDependency[0]);
            FeatureConfigurationSnapshot configuration = Snapshot(new Dictionary<string, FeatureSelection>{{Id(1), new FeatureSelection(Id(1), true, true, false)}}, null, new FeatureRevisionStamp("game-0001", 1, 7, 2, 3, 4));
            FeatureValidationResult<FeatureAvailabilitySnapshot> result = Evaluate(configuration, graph);
            Error(result, "FeatureGraphRevisionMismatch", "configuration.revision.graphRevision");
            Assert.That(result.Error.Revision.ContentRevision, Is.EqualTo(7));
            Assert.That(result.Error.Revision.SupportRevision, Is.EqualTo(3));
        }

        [TestCase("game", "InvalidIdentifier", "configuration.revision.gameId")]
        [TestCase("schema", "UnsupportedDefinitionSchema", "configuration.revision.definitionSchema")]
        public void Evaluation_InvalidDefinitionIdentity_IsRejected(string kind, string code, string field)
        {
            FeatureDependencyGraph graph = Graph(1, new FeatureDependency[0]);
            FeatureRevisionStamp stamp = new FeatureRevisionStamp(kind == "game" ? " Game-0001" : "game-0001", kind == "schema" ? 2 : 1, 1, 1, 1, 1);
            Dictionary<string, FeatureSelection> features = new Dictionary<string, FeatureSelection>
            {
                { Id(1), new FeatureSelection(Id(1), false, true, false) }
            };
            Error(Evaluate(Snapshot(features, null, stamp), graph), code, field);
        }

        [Test]
        public void Evaluation_ParentOnRestoration_KeepsUnimplementedCauseAndChildRequest()
        {
            FeatureDependencyGraph graph = Graph(2, new[] { Edge(2, 1) });
            FeatureAvailabilitySnapshot first = Valid(Configuration(graph.FeatureIds, new[] { false, true }, new[] { false, true }), graph);
            FeatureAvailabilitySnapshot restored = Valid(Configuration(graph.FeatureIds, new[] { true, true }, new[] { false, true }, 2), graph);
            Assert.That(first.Features[Id(2)].BlockReasons.Count, Is.EqualTo(2));
            Assert.That(restored.Features[Id(2)].Requested, Is.True);
            Assert.That(restored.Features[Id(2)].IsAvailable, Is.False);
            Assert.That(Describe(restored.Features[Id(2)]), Is.EqualTo(new[] { "feature-0001|NotImplemented|feature-0002>feature-0001" }));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Evaluation_SubsetOrSameSizeDifferentNodeSet_IsRejected(bool sameSize)
        {
            FeatureDependencyGraph graph = Graph(2, new FeatureDependency[0]);
            Dictionary<string, FeatureSelection> features = new Dictionary<string, FeatureSelection>{{Id(1), new FeatureSelection(Id(1), true, true, false)}};
            if (sameSize)
            {
                features.Add(Id(3), new FeatureSelection(Id(3), true, true, false));
            }

            FeatureValidationResult<FeatureAvailabilitySnapshot> result = Evaluate(Snapshot(features), graph);
            Error(result, "FeatureGraphNodeMismatch", "configuration.features");
        }

        [TestCase("null")]
        [TestCase("id")]
        [TestCase("support")]
        public void Evaluation_InconsistentSelectionSnapshot_IsRejected(string kind)
        {
            FeatureDependencyGraph graph = Graph(1, new FeatureDependency[0]);
            Dictionary<string, FeatureSelection> features = new Dictionary<string, FeatureSelection>{{Id(1), kind == "null" ? null : new FeatureSelection(kind == "id" ? Id(2) : Id(1), true, true, kind == "support")}};
            Error(Evaluate(Snapshot(features), graph), kind == "support" ? "FeatureSupportMismatch" : "InvalidFeatureSelection", "configuration.features[feature-0001]" + (kind == "support" ? ".implementationSupported" : ""));
        }

        [TestCase("null", "InvalidFeatureSupport", "configuration.support[0]")]
        [TestCase("unknown", "InvalidFeatureSupport", "configuration.support[0]")]
        [TestCase("key", "MissingImplementationKey", "configuration.support[0].implementationKey")]
        [TestCase("duplicate", "DuplicateFeatureSupport", "configuration.support[1]")]
        public void Evaluation_InconsistentSupportSnapshot_IsRejected(string kind, string code, string field)
        {
            FeatureDependencyGraph graph = Graph(1, new FeatureDependency[0]);
            FeatureSupportInput.Registration entry = new FeatureSupportInput.Registration(kind == "unknown" ? Id(2) : Id(1), kind == "key" ? " " : "Test.Handler");
            FeatureSupportInput.Registration[] support = kind == "duplicate" ? new[]{entry, entry} : new[]{kind == "null" ? null : entry};
            Dictionary<string, FeatureSelection> features = new Dictionary<string, FeatureSelection>{{Id(1), new FeatureSelection(Id(1), true, true, true)}};
            Error(Evaluate(Snapshot(features, support), graph), code, field);
        }

        [Test]
        public void Evaluation_EmptyGraph_IsValidAndResultRetainsFullRevisionAndScope()
        {
            FeatureDependencyGraph graph = Graph(0, new FeatureDependency[0]);
            FeatureConfigurationSnapshot configuration = Configuration(graph.FeatureIds, new bool[0], new bool[0]);
            FeatureEvaluationStamp.Scope scope = new FeatureEvaluationStamp.Scope();
            FeatureAvailabilitySnapshot result = Evaluate(configuration, graph, scope, int.MaxValue).Value;
            Assert.That(result.Features, Is.Empty);
            Assert.That(result.PathTokens, Is.Zero);
            Assert.That(result.Stamp.Owner, Is.SameAs(scope));
            Assert.That(result.Stamp.EvaluationRevision, Is.EqualTo(int.MaxValue));
            Assert.That(result.Stamp.Configuration, Is.SameAs(configuration.Revision));
            Assert.That(result.IsTestSupport, Is.True);
        }

        [Test]
        public void Evaluation_SourceChangesAndAttemptedWrites_CannotChangeCapturedChoicesOrPaths()
        {
            FeatureDependencyGraph graph = Graph(2, new[]{Edge(2, 1)});
            Dictionary<string, FeatureSelection> features = new Dictionary<string, FeatureSelection>{{Id(1), new FeatureSelection(Id(1), false, true, false)}, {Id(2), new FeatureSelection(Id(2), true, true, false)}};
            FeatureConfigurationSnapshot configuration = Snapshot(features);
            FeatureAvailabilitySnapshot result = Valid(configuration, graph);
            features.Clear();
            Assert.That(result.Features[Id(2)].Requested, Is.True);
            Assert.That(result.Features[Id(2)].BlockReasons.Count, Is.EqualTo(3));
            Assert.That(configuration.Features[Id(2)].Requested, Is.True);
            Assert.Throws<NotSupportedException>(() => ((IDictionary<string, FeatureAvailabilityState>)result.Features).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<FeatureBlockReason>)result.Features[Id(2)].BlockReasons).Clear());
            Assert.Throws<NotSupportedException>(() => ((IList<string>)result.Features[Id(2)].BlockReasons[0].Paths[0]).Clear());
        }

        private static FeatureValidationResult<FeatureAvailabilitySnapshot> Evaluate(FeatureConfigurationSnapshot configuration, FeatureDependencyGraph graph, FeatureEvaluationStamp.Scope scope = null, int revision = 1)
        {
            return new FeatureAvailabilityEvaluator().Evaluate(configuration, graph, scope ?? new FeatureEvaluationStamp.Scope(), revision);
        }

        private static FeatureAvailabilitySnapshot Valid(FeatureConfigurationSnapshot configuration, FeatureDependencyGraph graph)
        {
            FeatureValidationResult<FeatureAvailabilitySnapshot> result = Evaluate(configuration, graph);
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private static void Error(FeatureValidationResult<FeatureAvailabilitySnapshot> result, string code, string field)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Value, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }

        private static FeatureDependencyGraph Graph(int nodes, IEnumerable<FeatureDependency> edges)
        {
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.Validate(Nodes(nodes), edges, 1);
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private static FeatureConfigurationSnapshot Configuration(IReadOnlyList<string> ids, bool[] requested, bool[] implemented, int contentRevision = 1)
        {
            Dictionary<string, FeatureSelection> features = new Dictionary<string, FeatureSelection>(StringComparer.Ordinal);
            List<FeatureSupportInput.Registration> support = new List<FeatureSupportInput.Registration>();
            for (int index = 0; index < ids.Count; index++)
            {
                features.Add(ids[index], new FeatureSelection(ids[index], requested[index], true, implemented[index]));
                if (implemented[index])
                {
                    support.Add(new FeatureSupportInput.Registration(ids[index], "Test.Handler"));
                }
            }

            return Snapshot(features, support, new FeatureRevisionStamp("game-0001", 1, contentRevision, 1, 1, 1));
        }

        private static FeatureConfigurationSnapshot Snapshot(IDictionary<string, FeatureSelection> features, IEnumerable<FeatureSupportInput.Registration> support = null, FeatureRevisionStamp stamp = null)
        {
            return new FeatureConfigurationSnapshot(stamp ?? new FeatureRevisionStamp("game-0001", 1, 1, 1, 1, 1), "theme-0001", true, features, support ?? new FeatureSupportInput.Registration[0], new FeatureItemRequirement[0], new FeatureConfigurationSnapshot.Content[0]);
        }

        private static FeatureCatalog Catalog()
        {
            return FeatureCatalog.FromIdentifierProfile(PolicyCases.Read("AI/00_Project/IDENTIFIER_POLICY.json")).Value;
        }

        private static FeatureDependencyGraph ActualGraph(FeatureCatalog catalog)
        {
            FeatureValidationResult<FeatureDependencyGraph> result = FeatureDependencyGraph.FromDefinition(PolicyCases.Read("Assets/MorakMorak/Configuration/FeatureDependencies.json"), catalog);
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private static FeatureConfigurationSnapshot ActualConfiguration(FeatureCatalog catalog, IDictionary<string, bool> changes, bool product = false, IEnumerable<string> unsupported = null)
        {
            HashSet<string> missing = new HashSet<string>(unsupported ?? new string[0], StringComparer.Ordinal);
            List<object> flags = new List<object>();
            List<FeatureSupportInput.Registration> support = new List<FeatureSupportInput.Registration>();
            foreach (string id in catalog.Definitions.Keys)
            {
                bool requested;
                if (!changes.TryGetValue(id, out requested))
                {
                    requested = true;
                }

                flags.Add(new Dictionary<string, object>{{"id", id}, {"requested", requested}});
                if (!missing.Contains(id))
                {
                    support.Add(new FeatureSupportInput.Registration(id, "Test.Handler"));
                }
            }

            Dictionary<string, object> definition = new Dictionary<string, object>{{"definitionSchema", 1}, {"gameId", "game-0001"}, {"contentRevision", 1}, {"themeId", "theme-0001"}, {"featureFlags", flags.ToArray()}, {"contents", new object[0]}};
            FeatureValidationResult<FeatureConfigurationSnapshot> result = new FeatureConfigurationValidator(catalog).Validate(definition, product ? ImplementedFeatureRegistry.CreateProductSupport() : new FeatureSupportInput(1, true, support), new FeatureItemRequirement[0], 1, 1);
            Assert.That(result.IsValid, Is.True);
            return result.Value;
        }

        private static List<string> Describe(FeatureAvailabilityState state)
        {
            List<string> result = new List<string>();
            foreach (FeatureBlockReason reason in state.BlockReasons)
            {
                List<string> paths = new List<string>();
                foreach (IReadOnlyList<string> path in reason.Paths)
                {
                    paths.Add(string.Join(">", path));
                }

                result.Add(reason.CauseFeatureId + "|" + reason.Kind + "|" + string.Join(",", paths));
            }

            return result;
        }

        private static int CountTokens(FeatureAvailabilitySnapshot snapshot)
        {
            int result = 0;
            foreach (FeatureAvailabilityState state in snapshot.Features.Values)
            {
                foreach (FeatureBlockReason reason in state.BlockReasons)
                {
                    foreach (IReadOnlyList<string> path in reason.Paths)
                    {
                        result += path.Count;
                    }
                }
            }

            return result;
        }

        private static bool[] All(int count, bool value)
        {
            bool[] result = new bool[count];
            for (int index = 0; index < count; index++)
            {
                result[index] = value;
            }

            return result;
        }

        private static string Id(int value)
        {
            return "feature-" + value.ToString("D4", CultureInfo.InvariantCulture);
        }

        private static string[] Nodes(int count)
        {
            string[] result = new string[count];
            for (int index = 0; index < count; index++)
            {
                result[index] = Id(index + 1);
            }

            return result;
        }

        private static FeatureDependency Edge(int target, int required)
        {
            return new FeatureDependency(Id(target), Id(required), FeatureRequirementKind.Parent);
        }

        private static List<FeatureDependency> Chain(int count)
        {
            List<FeatureDependency> result = new List<FeatureDependency>();
            for (int index = 2; index <= count; index++)
            {
                result.Add(Edge(index, index - 1));
            }

            return result;
        }
    }
}
