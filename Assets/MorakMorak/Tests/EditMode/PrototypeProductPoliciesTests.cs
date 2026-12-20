using System;
using System.Linq;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Bootstrap;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.ProductCompositionTestData;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductPoliciesTests
    {
        [TestCase("authored", true, true)]
        [TestCase("off", false, true)]
        [TestCase("missing", false, false)]
        public void ProductKeepsTheAuthoredOfflineRequestOrUsesMissingOff(string mode, bool requested, bool isExplicit)
        {
            var port = new ProgressSaveStorageObservationTests.PortDouble(null)
            {
                Capabilities = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush | StorageGuarantees.AtomicReplaceWithBackup
            };
            var data = new ProductCompositionTestData { ProgressStorage = port };
            if (mode == "off") { data.FlagOff("feature-0003"); }
            if (mode == "missing") { data.Configuration = data.Configuration.Replace("{\"id\":\"feature-0003\",\"requested\":true},", ""); }
            using (var product = Valid(data.Initialize()))
            {
                var value = Valid(product.EvaluateOfflineProduction(product.Binding.Current.Gameplay.State.Stamp));
                Assert.That(value.Features.Offline.Requested, Is.EqualTo(requested));
                Assert.That(value.Features.Offline.IsExplicit, Is.EqualTo(isExplicit));
                Assert.That(value.IsAvailable, Is.EqualTo(requested));
                Assert.That(product.ProgressPolicies.Offline.Policy.Rate, Is.EqualTo(ExactValue.One));
            }
        }

        [TestCase("0", "1", "0/1")]
        [TestCase("2", "3", "2/3")]
        public void ProductUsesAValidatedExactRateFromTheCurrentPolicy(string numerator, string denominator, string expected)
        {
            var data = new ProductCompositionTestData();
            var changed = WithRate(Encoding.UTF8.GetString(ReadProgressPolicy("OFFLINE_POLICY")), numerator, denominator);
            data.ProgressPolicies = Supply(changed);
            using (var product = Valid(data.Initialize()))
            {
                var policy = product.ProgressPolicies.Offline;
                Assert.That(policy.Policy.Rate.ToString(), Is.EqualTo(expected));
                Assert.That(policy.Version, Is.EqualTo(PrototypeSupplyTestData.Hash(changed)));
            }
        }

        [TestCase("-1", "1")]
        [TestCase("1", "0")]
        [TestCase("2", "4")]
        public void InvalidExactRateFailsBeforeSessionOrHost(string numerator, string denominator)
        {
            var data = new ProductCompositionTestData
            {
                ProgressPolicies = Supply(WithRate(Encoding.UTF8.GetString(ReadProgressPolicy("OFFLINE_POLICY")), numerator, denominator))
            };
            var result = data.Initialize();
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Error.Field, Does.StartWith("#/settlement/rate"));
            Assert.That(data.Clock.Reads, Is.Zero);
            Assert.That(data.Target.Calls, Is.Zero);
        }

        [TestCase("open")]
        [TestCase("closed")]
        [TestCase("unknown")]
        public void ProductUsesTheRecordedProfileForOlderBoundaries(string mode)
        {
            var canonical = Read("AI/00_Project/OFFLINE_POLICY.json");
            var historical = WithRate(canonical.Replace("\"numerator\": \"86400\"", "\"numerator\": \"2\""), "2", "3");
            var current = WithRate(canonical, "5", "7");
            var port = new ProgressSaveStorageObservationTests.PortDouble(null)
            {
                Capabilities = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush | StorageGuarantees.AtomicReplaceWithBackup
            };
            var data = new ProductCompositionTestData
            {
                ProgressStorage = port,
                ProgressPolicies = mode == "unknown" ? Supply(current) : Supply(current, historical)
            };
            data.Policy.Document = data.Supply.Document(PrototypePolicyTestData.FixtureText().Replace(
                "\"production\":\"1\",\"periodSeconds\":\"1\",\"initialCount\":\"0\"",
                "\"production\":\"1/2\",\"periodSeconds\":\"5/3\",\"initialCount\":\"2\""));
            data.Clock.Utc = 4 * TimeSpan.TicksPerSecond;
            using (var product = Valid(data.Initialize()))
            {
                var progress = product.Progress;
                var source = progress.Binding.Source;
                var previous = new SessionOfflineProductionCalculationTests.Fixture("2", "3", capSeconds: 2, source: source);
                Assert.That(previous.Game.Policy.Version, Is.EqualTo(PrototypeSupplyTestData.Hash(historical)));
                var envelope = previous.Game.Open(source);
                if (mode == "closed")
                {
                    var game = previous.Game;
                    OfflineWritePublicationTests.ConfigureStaging(game);
                    game.Port.PublishOverride = (lease, request) => OfflineWritePublicationTests.Rotate(game, lease, request);
                    var write = OfflineSettlementWriteTests.Prepare(previous);
                    envelope = game.Save.PublishOfflineWrite(game.Save.StageOfflineSettlement(write)).ConfirmedEnvelope;
                    Assert.That(envelope, Is.Not.Null);
                }

                var bytes = Valid(new ProgressSaveDocumentWriter().Encode(envelope));
                port.Put(StorageFileId.Current, bytes);
                var restore = Valid(progress.Restore.Begin(progress.Binding, product.ProgressOwner, "archived policy"));
                port.UseOperation(restore.Operation);
                var basis = Valid(progress.Restore.Read(restore, (_, _, _) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                    new ProgressSaveStorageObserver.Evidence(source, envelope))));
                var applied = Valid(progress.Restore.Apply(restore));
                port.AcceptFreshOperation = true;
                var before = product.Binding.Current;

                if (mode == "closed")
                {
                    var remaining = Valid(progress.PrepareRecoveredAllocation(before.Gameplay.State.Stamp, basis, 1));
                    Assert.That(remaining.Policy.Policy.Rate, Is.EqualTo(N("2/3")));
                    Assert.That(remaining.Consumed, Is.EqualTo(ExactValue.One));
                    Assert.That(remaining.RemainingApproved, Is.EqualTo(ExactValue.One));
                    Assert.That(remaining.Excluded, Is.EqualTo(N("2")));
                }
                else
                {
                    var result = progress.PrepareOfflinePartition(basis, applied.Absence);
                    if (mode == "unknown") { ConfigurationTestData.Error(result, "OfflinePolicySourceUnavailable"); }
                    else
                    {
                        var interval = Valid(result).Interval;
                        Assert.That(interval.PolicySource.OfflinePolicyVersion, Is.EqualTo(previous.Game.Policy.Version));
                        Assert.That(interval.Spans[0].Disposition, Is.EqualTo(ProgressSaveLedger.DispositionKind.Approved));
                        Assert.That(interval.Spans[0].RawTo, Is.EqualTo(N("2")));
                        Assert.That(interval.Spans[1].Reason, Is.EqualTo("CapExceeded"));
                        Assert.That(interval.Spans[1].RawTo, Is.EqualTo(N("4")));
                    }
                }
                Assert.That(product.Binding.Current, Is.SameAs(before));
                CollectionAssert.AreEqual(bytes, port.Stored(StorageFileId.Current).CopyBytes());
            }
        }

        private static PrototypeProductPolicies.Inputs Supply(string current, params string[] historical) =>
            new PrototypeProductPolicies.Inputs(ReadProgressPolicy("SAVE_POLICY"), Encoding.UTF8.GetBytes(current),
                ReadProgressPolicy("NUMERIC_POLICY"), ReadProgressPolicy("TIME_POLICY"), historical.Select(text => Encoding.UTF8.GetBytes(text)).ToArray());

        private static string WithRate(string text, string numerator, string denominator)
        {
            int start = text.IndexOf("\"rate\": {", text.IndexOf("\"settlement\": {", StringComparison.Ordinal), StringComparison.Ordinal);
            int end = text.IndexOf('}', start);
            string rate = "\"rate\":{\"numericSchema\":1,\"numerator\":\"" + numerator + "\",\"denominator\":\"" + denominator + "\"}";
            return text.Substring(0, start) + rate + text.Substring(end + 1);
        }

        [TestCase("SAVE_POLICY")]
        [TestCase("OFFLINE_POLICY")]
        [TestCase("NUMERIC_POLICY")]
        [TestCase("TIME_POLICY")]
        public void BundledPolicyMatchesTheCanonicalSourceWithPinnedLineEndings(string name)
        {
            var canonical = Read("AI/00_Project/" + name + ".json").Replace("\r\n", "\n");
            CollectionAssert.AreEqual(Encoding.UTF8.GetBytes(canonical), ReadProgressPolicy(name));
        }

        [Test]
        public void CompositionExposesOnlyExactValidatedPolicyFingerprints()
        {
            var data = new ProductCompositionTestData();
            var offline = ReadProgressPolicy("OFFLINE_POLICY");
            string archived = Encoding.UTF8.GetString(offline).Replace("\"numerator\": \"86400\"", "\"numerator\": \"3600\"");
            data.ProgressPolicies = new PrototypeProductPolicies.Inputs(ReadProgressPolicy("SAVE_POLICY"), offline,
                ReadProgressPolicy("NUMERIC_POLICY"), ReadProgressPolicy("TIME_POLICY"), new[] { Encoding.UTF8.GetBytes(archived) });

            var product = Valid(data.Initialize());
            var policies = product.ProgressPolicies;
            var original = policies.FindOfflinePolicy(PrototypeSupplyTestData.Hash(archived));
            Assert.That(policies.Save, Is.Not.Null);
            Assert.That(original.Policy.CapSeconds.ToString(), Is.EqualTo("3600/1"));
            Assert.That(policies.Offline.Policy.CapSeconds.ToString(), Is.EqualTo("86400/1"));
            Assert.That(policies.FindOfflinePolicy(PrototypeSupplyTestData.Hash(Encoding.UTF8.GetString(offline))), Is.SameAs(policies.Offline));
            Assert.That(policies.FindOfflinePolicy(PrototypeSupplyTestData.Hash(archived + "\n")), Is.Null);
            Assert.That(policies.FindOfflinePolicy(null), Is.Null);
            Assert.That(data.Target.Current, Is.SameAs(product.Binding));
        }

        [TestCase("missing-save", "MissingProductAsset")]
        [TestCase("missing-offline", "OfflinePolicySourceUnavailable")]
        [TestCase("invalid-offline", "InvalidEncoding")]
        [TestCase("cross-time", "InvalidOfflinePolicy")]
        [TestCase("invalid-archive", "InvalidEncoding")]
        public void InvalidSupplyFailsBeforeClockReadOrHostAttachment(string fault, string code)
        {
            var data = new ProductCompositionTestData();
            var save = fault == "missing-save" ? null : ReadProgressPolicy("SAVE_POLICY");
            var offline = ReadProgressPolicy("OFFLINE_POLICY");
            if (fault == "missing-offline") { offline = null; }
            if (fault == "invalid-offline") { offline = new byte[] { 255 }; }
            var time = ReadProgressPolicy("TIME_POLICY");
            if (fault == "cross-time")
            {
                time = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(time).Replace("\"offlineRewardCapSeconds\":  null", "\"offlineRewardCapSeconds\":  0"));
            }
            var historical = fault == "invalid-archive" ? new[] { new byte[] { 255 } } : Array.Empty<byte[]>();
            data.ProgressPolicies = new PrototypeProductPolicies.Inputs(save, offline, ReadProgressPolicy("NUMERIC_POLICY"), time, historical);

            Assert.That(data.Initialize().Error.Code, Is.EqualTo(code));
            Assert.That(data.Target.Calls, Is.Zero);
            Assert.That(data.Clock.Reads, Is.Zero);
            Assert.That(data.Controller.Current, Is.Null);
        }
    }
}
