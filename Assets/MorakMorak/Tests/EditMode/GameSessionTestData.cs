using System;
using System.Collections.Generic;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Core;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    internal sealed class GameSessionTestData
    {
        internal readonly PrototypeSupplyTestData Supply = new PrototypeSupplyTestData();
        internal readonly Clock Source = new Clock();
        internal readonly PrototypeGameDefinition Definition;
        internal readonly GameSession Session;

        internal GameSessionTestData(int firstOwned = 0, string yield = "1", bool tap = true, bool purchase = true,
            bool production = true, bool resource = true, bool blockedPurchase = false, IMonotonicClockSource clock = null)
        {
            var input = PrototypePolicyTestData.Input();
            PrototypePolicyTestData.Automation(input)["initialCount"] = firstOwned.ToString(System.Globalization.CultureInfo.InvariantCulture);
            PrototypePolicyTestData.Automation(input)["production"] = yield;
            var policy = PrototypePolicyTestData.Valid(input);
            string policyText = GameplayModelTestData.Valid(Supply.Codec.Encode(policy));
            string configuration = PrototypeSupplyTestData.ConfigurationText();
            foreach (var pair in new[] { new KeyValuePair<string, bool>("feature-0005", resource), new KeyValuePair<string, bool>("feature-0006", tap),
                new KeyValuePair<string, bool>("feature-0007", production), new KeyValuePair<string, bool>("feature-0008", purchase) })
            {
                if (!pair.Value) { configuration = configuration.Replace("\"id\":\"" + pair.Key + "\",\"requested\":true", "\"id\":\"" + pair.Key + "\",\"requested\":false"); }
            }
            var bound = GameplayModelTestData.Valid(Supply.Validator.Bind(new ConfigurationJsonCodec().Parse(configuration).Value,
                Supply.Document(policyText), ImplementedFeatureRegistry.CreateProductSupport()));
            var items = new List<FeatureItemRequirement>();
            foreach (var item in bound.Configuration.Items)
            {
                items.Add(blockedPurchase && item.OwnerFeatureId == "feature-0008" && item.ContentId == "automation-0001"
                    ? new FeatureItemRequirement(item.OwnerFeatureId, item.ContentId, null, new[] { "feature-0030" }) : item);
            }
            var workspace = ConfigurationTestData.Workspace();
            var prepared = Supply.Configuration.Open(workspace, configuration, items: items, policyRevision: 3);
            Definition = new PrototypeGameDefinition(prepared.Configuration, bound.Policy, bound.RegistryRevision, bound.PolicySourceKey,
                bound.PolicySourceVersion, bound.PolicyIdentity, bound.DefinitionIdentity, bound.PresentationSelection);
            Session = GameplayModelTestData.Valid(GameSession.Create(Definition, Supply.Configuration.Catalog, Supply.Configuration.Graph,
                new ConfigurationJsonCodec(), clock ?? Source, true));
        }

        internal GameSessionResult Tap(long sequence, NumericBudget budget = null)
        {
            return Session.Tap(Session.Current.Gameplay.State.Stamp, sequence, budget);
        }

        internal GameSessionResult Buy(long sequence, string id = "automation-0001", ExactValue quantity = null)
        {
            return Session.Purchase(Session.Current.Gameplay.State.Stamp, sequence, id, quantity ?? ExactValue.One);
        }

        internal void Taps(int count)
        {
            for (int index = 0; index < count; index++) { Success(Tap(index)); }
        }

        internal static void Success(GameSessionResult result)
        {
            Assert.That(result.IsSuccessful, Is.True, result.Error == null ? "" : result.Error.Code);
        }

        internal static void Error(GameSessionResult result, string code)
        {
            Assert.That(result.IsSuccessful, Is.False);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.InputPublished, Is.False);
        }

        internal sealed class Clock : IMonotonicClockSource
        {
            internal long Counter;
            internal string Epoch = "session-test";
            internal long Frequency = 1000;
            internal string Failure;
            internal bool Throw;
            internal Action OnRead;
            internal int Reads;
            public FeatureValidationResult<MonotonicClockSample> ReadMonotonic()
            {
                Reads++;
                if (OnRead != null) { OnRead(); }
                if (Throw) { throw new InvalidOperationException("clock failure"); }
                return Failure == null ? FeatureValidationResult<MonotonicClockSample>.Success(new MonotonicClockSample(Epoch, Counter, Frequency))
                    : FeatureValidationResult<MonotonicClockSample>.Failure(new FeatureDiagnostic(Failure, "fake.clock"));
            }
        }
    }
}
