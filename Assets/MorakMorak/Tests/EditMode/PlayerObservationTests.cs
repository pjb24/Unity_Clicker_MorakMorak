using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using MorakMorak.Presentation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PlayerObservationTests
    {
        [Test]
        public void InitialRead_UsesIndependentExactValuesAndActualAuthoredText()
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                view.Render(run.Read(), true);
                view.Root.Q<Label>("player-balance").text = "actual \"label\"\n한글 😀";
                var packet = Format(Read(run, view));
                Assert.That(packet.Status, Is.EqualTo("Valid")); Assert.That(packet.Lines.Count, Is.EqualTo(5));
                var header = Parse(packet.Lines[0]); var totals = Parse(packet.Lines[1]);
                Assert.That(totals["balance"], Is.EqualTo("0/1")); Assert.That(totals["tapCount"], Is.EqualTo("0"));
                Assert.That(totals["uiBalance"], Is.EqualTo("actual \"label\"\n한글 😀"));
                Assert.That(totals["lastResult"], Is.EqualTo("NoInput")); Assert.That(totals["inputPublished"], Is.Null);
                Assert.That(header["pending"], Is.EqualTo("NotExposed")); Assert.That(header["excludedWallDuration"], Is.Null);
                for (int i = 0; i < 3; i++)
                {
                    var row = Parse(packet.Lines[i + 2]);
                    Assert.That(row["price"], Is.EqualTo(new[] { "10/1", "100/1", "1000/1" }[i]));
                    Assert.That(row["owned"], Is.EqualTo("0")); Assert.That(row["groupStatus"], Is.EqualTo("NoGroup"));
                    Assert.That(row["groupProgress"], Is.Null); Assert.That(row["completedUnitCycles"], Is.EqualTo("0"));
                }
                AssertBounds(packet);
            }
        }
        [Test]
        public void PartialCycle_ReadPreservesExactProgressAndPublishedFacts()
        {
            using (var run = new ProductDomainTestData(initialKind: 0))
            using (var view = View(run))
            {
                GameSessionTestData.Success(run.TickAt(400)); view.Render(run.Read(), true);
                var packet = Format(Read(run, view)); Assert.That(packet.Status, Is.EqualTo("Valid"));
                var row = Parse(packet.Lines[2]);
                Assert.That(row["groupProgress"], Is.EqualTo("2/5")); Assert.That(row["groupQuantity"], Is.EqualTo("1"));
                Assert.That(row["produced"], Is.EqualTo("0/1")); Assert.That(row["completedUnitCycles"], Is.EqualTo("0"));
                Assert.That(Parse(packet.Lines[0])["simulation"], Is.EqualTo("2/5"));
            }
        }
        [TestCase("feature-0007", "0/1", false)]
        [TestCase("feature-0008", "1/1", true)]
        public void DisabledProduction_IsDistinctFromFailedOrAbsentValue(string off, string rate, bool productionAllowed)
        {
            using (var run = new ProductDomainTestData(initialKind: 0, off: off))
            using (var view = View(run))
            {
                view.Render(run.Read(), true); var packet = Format(Read(run, view));
                Assert.That(packet.Status, Is.EqualTo("Valid"));
                Assert.That(Parse(packet.Lines[1])["allowedRate"], Is.EqualTo(rate));
                Assert.That(Parse(packet.Lines[1])["allowedRateError"], Is.Null);
                Assert.That(Parse(packet.Lines[2])["productionAllowed"], Is.EqualTo(productionAllowed));
            }
        }
        [Test]
        public void ReadAndFormatRepeatedly_DoNotReadClocksPublishOrConsumeSequence()
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                view.Render(run.Read(), true); var root = run.Current;
                int reads = run.Inputs.Clock.Reads, utc = run.Inputs.Clock.UtcReads;
                for (int i = 0; i < 20; i++) { Assert.That(Format(Read(run, view)).Status, Is.EqualTo("Valid")); }
                Assert.That(run.Current, Is.SameAs(root));
                Assert.That(run.Inputs.Clock.Reads, Is.EqualTo(reads)); Assert.That(run.Inputs.Clock.UtcReads, Is.EqualTo(utc));
                GameSessionTestData.Success(ProductCompositionTestData.Tap(run.Product, 0));
                Assert.That(run.Current.Gameplay.State.Balance, Is.EqualTo(ExactValue.One));
            }
        }
        [Test]
        public void SameNumericRevisionFromAnotherExecution_IsStale()
        {
            using (var run = new ProductDomainTestData())
            using (var other = new ProductDomainTestData())
            using (var view = View(run))
            {
                Assert.That(run.Current.Gameplay.State.Stamp.Revision, Is.EqualTo(other.Current.Gameplay.State.Stamp.Revision));
                view.Render(other.Read(), true); Status(Read(run, view), "StaleView");
            }
        }
        [Test]
        public void UnrenderedFailedRenderAndClosedView_NeverProduceValidData()
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                Status(Read(run, view), "ViewNotRendered"); view.Render(run.Read(), true);
                Assert.Throws<NullReferenceException>(() => view.Render(null, true));
                Status(Read(run, view), "ViewNotRendered");
                view.Dispose(); Status(Read(run, view), "Unbound");
                Status(PlayerObservationCapture.Read(null, null, 1, true, false, () => true), "Unbound");
            }
        }
        [TestCase("lease")]
        [TestCase("root")]
        [TestCase("render")]
        [TestCase("throw")]
        public void ChangedBracket_FailsWithoutRetry(string change)
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                var query = run.Read(); view.Render(query, true); int calls = 0;
                var observation = PlayerObservationCapture.Read(run.Product.Binding, view, 7, true, false, () =>
                {
                    if (++calls == 1) { return true; }
                    if (change == "throw") { throw new InvalidOperationException(); }
                    if (change == "root") { GameSessionTestData.Success(run.TickAt(400)); }
                    if (change == "render") { view.Render(query, true); }
                    return change != "lease";
                });
                Status(observation, "SourceChanged"); Assert.That(calls, Is.EqualTo(2));
            }
        }
        [Test]
        public void NativeUp_CachesActualResultAndKeepsOlderInputRevisionSeparate()
        {
            using (var run = new ProductDomainTestData())
            using (var panel = new PlayerGameplayControllerTests.InputPanel(run))
            {
                var tap = panel.Element<VisualElement>("player-tap"); var point = tap.worldBound.center;
                panel.Send(EventType.MouseDown, tap, point); panel.Send(EventType.MouseUp, tap, point);
                var result = panel.View.ReadObservationDisplay().LastResult;
                Assert.That(result, Is.Not.Null); Assert.That(result.InputPublished, Is.True);
                GameSessionTestData.Success(run.TickAt(400));
                var packet = Format(Read(run, panel.View)); Assert.That(packet.Status, Is.EqualTo("Valid"));
                var totals = Parse(packet.Lines[1]);
                Assert.That(totals["lastResult"], Is.EqualTo("Published")); Assert.That(totals["resultRelation"], Is.EqualTo("OlderRevision"));
                Assert.That(totals["resultRevision"], Is.EqualTo(result.Current.Gameplay.State.Stamp.Revision.ToString()));
                Assert.That(panel.View.ReadObservationDisplay().LastResult, Is.SameAs(result));
                panel.Send(EventType.MouseUp, tap, point);
                var duplicate = Parse(Format(Read(run, panel.View)).Lines[1]);
                Assert.That(duplicate["lastResult"], Is.EqualTo("NoCommand")); Assert.That(duplicate["lastInputGeneration"], Is.Null);
                Assert.That(run.Current.Gameplay.Facts.TapCount.ToString(), Is.EqualTo("1"));
            }
        }
        [TestCase(512, false)]
        [TestCase(513, true)]
        [TestCase(170, false)]
        [TestCase(171, true)]
        public void FieldLimit_CountsUtf8WithoutTruncation(int count, bool oversize)
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                view.Render(run.Read(), true); view.Root.Q<Label>("player-diagnostic").text = new string(count < 200 ? '한' : 'a', count);
                var packet = Format(Read(run, view));
                Assert.That(packet.Status, Is.EqualTo(oversize ? "Oversize" : "Valid"));
                Assert.That(packet.Lines.Count, Is.EqualTo(oversize ? 1 : 5)); AssertBounds(packet);
                if (!oversize) { Assert.That(Parse(packet.Lines[1])["uiDiagnostic"], Is.EqualTo(view.Root.Q<Label>("player-diagnostic").text)); }
            }
        }
        [Test]
        public void EscapingLimit_RejectsWholeFrameBeforeFirstPart()
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                view.Render(run.Read(), true);
                view.Root.Q<Label>("player-diagnostic").text = new string('\n', 512);
                var packet = Format(Read(run, view));
                Assert.That(packet.Status, Is.EqualTo("Oversize")); Assert.That(packet.Lines.Count, Is.EqualTo(1));
                Assert.That(Parse(packet.Lines[0]).ContainsKey("balance"), Is.False); AssertBounds(packet);
            }
        }
        [Test]
        public void FieldErrors_RemainNullWithCodesRatherThanZero()
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                var query = run.Read(); var row = query.Automations[0];
                var failed = FeatureValidationResult<ExactValue>.Failure(new FeatureDiagnostic("NumericLimitExceeded", "fixture"));
                var rows = query.Automations.ToArray();
                rows[0] = new AutomationQuery(row.ContentId, row.Owned, row.PurchaseIndex, row.Production, row.Period,
                    failed, failed, row.PurchaseAccess, row.ProductionAccess);
                view.Render(new GameplayQuerySnapshot(query.Source, query.Availability, rows, failed, failed), true);
                var packet = Format(Read(run, view)); Assert.That(packet.Status, Is.EqualTo("Valid"));
                Assert.That(Parse(packet.Lines[1])["allowedRate"], Is.Null);
                Assert.That(Parse(packet.Lines[1])["allowedRateError"], Is.EqualTo("NumericLimitExceeded"));
                Assert.That(Parse(packet.Lines[2])["price"], Is.Null);
                Assert.That(Parse(packet.Lines[2])["priceError"], Is.EqualTo("NumericLimitExceeded"));
                Assert.That(Parse(packet.Lines[2])["definitionRate"], Is.Null);
            }
        }
        [TestCase(510, "Valid")]
        [TestCase(511, "Oversize")]
        public void ExactNumericString_IncludesDenominatorInFieldLimit(int digits, string status)
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                var query = run.Read(); var row = query.Automations[0]; var rows = query.Automations.ToArray();
                var production = ExactValue.Create(System.Numerics.BigInteger.Pow(10, digits - 1), 1);
                rows[0] = new AutomationQuery(row.ContentId, row.Owned, row.PurchaseIndex, production, row.Period,
                    row.Price, row.ProductionRate, row.PurchaseAccess, row.ProductionAccess);
                view.Render(new GameplayQuerySnapshot(query.Source, query.Availability, rows, query.DefinitionProductionRate, query.AllowedProductionRate), true);
                var packet = Format(Read(run, view)); Assert.That(packet.Status, Is.EqualTo(status)); AssertBounds(packet);
                if (status == "Valid") { Assert.That(Parse(packet.Lines[2])["production"], Is.EqualTo(production.ToString())); }
                else { Assert.That(packet.Lines.Count, Is.EqualTo(1)); }
            }
        }
        [Test]
        public void UnsupportedRowCount_ReturnsPartialWithoutInventingMissingRows()
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                var query = run.Read();
                view.Render(new GameplayQuerySnapshot(query.Source, query.Availability, query.Automations.Take(2), query.DefinitionProductionRate, query.AllowedProductionRate), true);
                var packet = Format(Read(run, view)); Assert.That(packet.Status, Is.EqualTo("Partial")); Assert.That(packet.Lines.Count, Is.EqualTo(1));
            }
        }
        [Test]
        public void IndividuallyBoundedParts_StillRespectWholeObservationLimit()
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                var query = run.Read(); var wide = query.Automations.ToArray();
                var exact = ExactValue.Create(System.Numerics.BigInteger.Pow(10, 499), 1); // 502-byte exact strings.
                var rate = FeatureValidationResult<ExactValue>.Success(exact);
                view.Root.Q<Label>("player-diagnostic").text = new string('a', 512);
                for (int i = 0; i < 3; i++)
                {
                    var row = query.Automations[i];
                    wide[i] = new AutomationQuery(row.ContentId, row.Owned, row.PurchaseIndex, exact, exact,
                        row.Price, rate, row.PurchaseAccess, row.ProductionAccess);
                    var oneWide = query.Automations.ToArray(); oneWide[i] = wide[i];
                    view.Render(new GameplayQuerySnapshot(query.Source, query.Availability, oneWide, query.DefinitionProductionRate, query.AllowedProductionRate), true);
                    var packet = Format(Read(run, view));
                    Assert.That(packet.Status, Is.EqualTo("Valid")); AssertBounds(packet); // Every future part individually fits.
                }
                view.Render(new GameplayQuerySnapshot(query.Source, query.Availability, wide, query.DefinitionProductionRate, query.AllowedProductionRate), true);
                var aggregate = Format(Read(run, view));
                Assert.That(aggregate.Status, Is.EqualTo("Oversize")); Assert.That(aggregate.Lines.Count, Is.EqualTo(1)); AssertBounds(aggregate);
            }
        }
        [Test]
        public void InvalidUnicode_ReturnsFormatFailureInsteadOfInvalidJson()
        {
            using (var run = new ProductDomainTestData())
            using (var view = View(run))
            {
                view.Render(run.Read(), true); view.Root.Q<Label>("player-diagnostic").text = "\uD800";
                var packet = Format(Read(run, view)); Assert.That(packet.Status, Is.EqualTo("FormatFailed")); AssertBounds(packet);
            }
        }
        [TestCase(null)]
        [TestCase("bad\nidentity")]
        public void InvalidDiagnosticId_ReturnsBoundedFailure(string id)
        {
            var packet = PlayerObservationFormatter.Format(null, id, "s", "o", "e");
            Assert.That(packet.Status, Is.EqualTo("FormatFailed")); Assert.That(packet.Lines.Count, Is.EqualTo(1)); AssertBounds(packet);
        }
        private static PlayerGameplayView View(ProductDomainTestData run)
        {
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/MorakMorak/UI/PlayerGameplay.uxml");
            return new PlayerGameplayView(asset.CloneTree(), run.Product.Definition.Policy);
        }
        private static PlayerObservation Read(ProductDomainTestData run, PlayerGameplayView view)
        { return PlayerObservationCapture.Read(run.Product.Binding, view, 7, true, false, () => true); }
        private static PlayerObservationFormatter.Packet Format(PlayerObservation observation)
        { return PlayerObservationFormatter.Format(observation, "capture", "segment", "observation", "execution"); }
        private static IDictionary<string, object> Parse(string line)
        {
            Assert.That(line.StartsWith(PlayerObservationFormatter.Prefix, StringComparison.Ordinal), Is.True);
            var parsed = new ConfigurationJsonCodec().Parse(line.Substring(PlayerObservationFormatter.Prefix.Length));
            Assert.That(parsed.IsValid, Is.True, parsed.Error == null ? null : parsed.Error.Code);
            return (IDictionary<string, object>)parsed.Value;
        }
        private static void Status(PlayerObservation observation, string expected)
        {
            Assert.That(observation.Status, Is.EqualTo(expected)); var packet = Format(observation);
            Assert.That(packet.Status, Is.EqualTo(expected)); Assert.That(packet.Lines.Count, Is.EqualTo(1));
            Assert.That(Parse(packet.Lines[0])["status"], Is.EqualTo(expected)); AssertBounds(packet);
        }
        private static void AssertBounds(PlayerObservationFormatter.Packet packet)
        {
            Assert.That(packet.Lines.Sum(line => Encoding.UTF8.GetByteCount(line)), Is.LessThanOrEqualTo(8192));
            foreach (string line in packet.Lines) { Assert.That(Encoding.UTF8.GetByteCount(line), Is.LessThanOrEqualTo(2048)); Parse(line); }
        }
    }
}
