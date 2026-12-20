using System.Numerics;
using MorakMorak.Contracts;
using MorakMorak.Core;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductCompositionTests
    {
        [Test]
        public void ActualProductInputs_UseRevisionThreeRealSessionGatesAndReadOnlyQuery()
        {
            var data = new ProductCompositionTestData();
            var product = GameplayModelTestData.Valid(data.Initialize());
            Assert.That(product.Definition.Configuration.Revision.GameId, Is.EqualTo("game-0003"));
            Assert.That(product.Definition.Configuration.Revision.SupportRevision, Is.EqualTo(3));
            Assert.That(product.Definition.Configuration.IsTestSupport, Is.False);
            Assert.That(product.Definition.Configuration.Support.Count, Is.EqualTo(7));
            Assert.That(product.Definition.PresentationSelection.Mode, Is.EqualTo(ThemeSelectionMode.Off));
            var query = GameplayModelTestData.Valid(product.ReadGameplay());
            foreach (string id in new[] { "feature-0001", "feature-0005", "feature-0006", "feature-0007", "feature-0008" })
            {
                Assert.That(query.Availability.Features[id].IsAvailable, Is.True);
            }
            Assert.That(query.Availability.Features["feature-0027"].Requested, Is.True);
            Assert.That(query.Availability.Features["feature-0027"].IsImplementationSupported, Is.False);
            Assert.That(query.Automations[0].Price.Value.ToString(), Is.EqualTo("10/1"));
            Assert.That(data.Clock.Reads, Is.EqualTo(1));
            var root = product.Binding.Current;
            var second = GameplayModelTestData.Valid(product.ReadGameplay());
            Assert.That(second.Source.State.Stamp.Matches(root.Gameplay.State.Stamp), Is.True);
            Assert.That(second.Availability.Stamp, Is.SameAs(root.Gameplay.State.Stamp.Evaluation));
            Assert.That(product.Binding.Current, Is.SameAs(root));
            Assert.That(data.Clock.Reads, Is.EqualTo(1));
        }

        [Test]
        public void ProductTapPurchaseAndTick_ReachDomainExactlyThroughTheComposedBinding()
        {
            var data = new ProductCompositionTestData();
            var product = GameplayModelTestData.Valid(data.Initialize());
            for (int index = 0; index < 9; index++) { GameSessionTestData.Success(ProductCompositionTestData.Tap(product, index)); }
            GameSessionTestData.Error(ProductCompositionTestData.Buy(product, 9), "InsufficientResource");
            GameSessionTestData.Success(ProductCompositionTestData.Tap(product, 10));
            GameSessionTestData.Success(ProductCompositionTestData.Buy(product, 11));
            var purchased = GameplayModelTestData.Valid(product.ReadGameplay());
            Assert.That(purchased.Source.State.Balance, Is.EqualTo(ExactValue.Zero));
            Assert.That(purchased.Automations[0].Owned, Is.EqualTo(BigInteger.One));
            Assert.That(purchased.Automations[0].Price.Value.ToString(), Is.EqualTo("12/1"));
            data.Clock.Counter = 1000;
            GameSessionTestData.Success(product.Binding.Tick());
            var produced = GameplayModelTestData.Valid(product.ReadGameplay());
            Assert.That(produced.Source.State.Balance, Is.EqualTo(ExactValue.One));
            Assert.That(produced.Source.Facts.TapCount, Is.EqualTo(new BigInteger(10)));
            Assert.That(produced.Source.Facts.ProductionAcquired, Is.EqualTo(ExactValue.One));
            Assert.That(produced.Source.Facts.PurchaseSpent.ToString(), Is.EqualTo("10/1"));
            Assert.That(produced.Source.State.Stamp.Revision, Is.EqualTo(12));
        }

        [TestCase("feature-0005")]
        [TestCase("feature-0006")]
        [TestCase("feature-0007")]
        [TestCase("feature-0008")]
        public void ExplicitOff_PreservesRequestedFlagsAndBlocksItsActualCommand(string feature)
        {
            var data = new ProductCompositionTestData();
            data.FlagOff(feature);
            var product = GameplayModelTestData.Valid(data.Initialize());
            var before = product.Binding.Current;
            int reads = data.Clock.Reads;
            var result = feature == "feature-0006" || feature == "feature-0005"
                ? ProductCompositionTestData.Tap(product, 0) : ProductCompositionTestData.Buy(product, 0);
            GameSessionTestData.Error(result, "FeatureUnavailable");
            Assert.That(data.Clock.Reads, Is.EqualTo(reads));
            Assert.That(product.Binding.Current, Is.SameAs(before));
            var query = GameplayModelTestData.Valid(product.ReadGameplay());
            Assert.That(query.Availability.Features[feature].Requested, Is.False);
            Assert.That(query.Availability.Features[feature].IsImplementationSupported, Is.True);
            Assert.That(query.Availability.Features[feature].IsAvailable, Is.False);
        }

        [Test]
        public void MissingOptionalFlags_StayOffAndUnimplementedRequestsAreNotPromoted()
        {
            var data = new ProductCompositionTestData();
            data.Configuration = data.Configuration.Replace("\"featureFlags\": [", "\"featureFlags\": [{\"id\":\"feature-0009\",\"requested\":true},");
            data.Configuration = data.Configuration.Replace("{\"id\":\"feature-0003\",\"requested\":true},", "");
            var product = GameplayModelTestData.Valid(data.Initialize());
            var query = GameplayModelTestData.Valid(product.ReadGameplay());
            Assert.That(query.Availability.Features["feature-0030"].Requested, Is.True);
            Assert.That(query.Availability.Features["feature-0030"].IsImplementationSupported, Is.True);
            Assert.That(query.Availability.Features["feature-0030"].IsAvailable, Is.True);
            Assert.That(query.Availability.Features["feature-0003"].Requested, Is.False);
            Assert.That(query.Availability.Features["feature-0003"].IsExplicit, Is.False);
            Assert.That(query.Availability.Features["feature-0003"].IsAvailable, Is.False);
            Assert.That(query.Availability.Features["feature-0009"].Requested, Is.True);
            Assert.That(query.Availability.Features["feature-0009"].IsImplementationSupported, Is.False);
            Assert.That(query.Availability.Features["feature-0009"].IsAvailable, Is.False);
            GameSessionTestData.Success(ProductCompositionTestData.Tap(product, 0));
        }

        [Test]
        public void MissingBaseFlag_IsOffAndUnknownItemDoesNotEnterClockOrDomain()
        {
            var data = new ProductCompositionTestData();
            data.Configuration = data.Configuration.Replace("    {\"id\":\"feature-0006\",\"requested\":true},", "");
            var product = GameplayModelTestData.Valid(data.Initialize());
            GameSessionTestData.Error(ProductCompositionTestData.Tap(product, 0), "FeatureUnavailable");
            int reads = data.Clock.Reads;
            GameSessionTestData.Error(ProductCompositionTestData.Buy(product, 0, "automation-9999"), "UnknownItemRequirement");
            Assert.That(data.Clock.Reads, Is.EqualTo(reads));
            Assert.That(product.Binding.Current.Gameplay.State.Stamp.Revision, Is.EqualTo(0));
        }

        [Test]
        public void PreviewSupport_RemainsEmptyAndSeparateFromProductRegistrations()
        {
            var product = ImplementedFeatureRegistry.CreateProductSupport();
            var preview = ImplementedFeatureRegistry.CreatePreviewSupport();
            Assert.That(product.Revision, Is.EqualTo(3));
            Assert.That(product.Registrations.Count, Is.EqualTo(7));
            Assert.That(product.IsTestScope, Is.False);
            Assert.That(preview.Revision, Is.EqualTo(1));
            Assert.That(preview.Registrations, Is.Empty);
            foreach (var registration in product.Registrations) { Assert.That(registration.ImplementationKey.StartsWith("Test."), Is.False); }
        }

        [Test]
        public void RuntimeProfile_IsNormalizedCanonicalDataAndNeverRequiresAiPathsInTheProduct()
        {
            var data = new ProductCompositionTestData();
            Assert.That(data.Profile, Is.EqualTo(ProductCompositionTestData.Read("AI/00_Project/IDENTIFIER_POLICY.json").Replace("\r\n", "\n")));
            var product = GameplayModelTestData.Valid(data.Initialize());
            Assert.That(GameplayModelTestData.Valid(product.ReadGameplay()).Automations.Count, Is.EqualTo(3));
        }
    }
}
