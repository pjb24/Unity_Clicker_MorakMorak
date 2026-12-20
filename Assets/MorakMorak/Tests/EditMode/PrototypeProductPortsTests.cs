using System;
using System.Collections.Generic;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;

namespace MorakMorak.Tests.EditMode
{
    public sealed class PrototypeProductPortsTests
    {
        private const StorageGuarantees Rotation = StorageGuarantees.CooperativeLease | StorageGuarantees.FileFlush
            | StorageGuarantees.AtomicReplaceWithBackup;

        [Test]
        public void CapabilityQueriesFollowTheValidatedSlotOnTheSharedPort()
        {
            var firstData = new ProductCompositionTestData();
            var secondData = new ProductCompositionTestData { SlotId = "slot-0002" };
            var queried = new List<ProgressSaveKey>();
            var port = new ProgressSaveStorageObservationTests.PortDouble(null)
            {
                CapabilitiesOverride = owner =>
                {
                    queried.Add(owner);
                    return owner.SlotId == firstData.SlotId ? Rotation : StorageGuarantees.CooperativeLease;
                }
            };
            firstData.ProgressStorage = port;
            secondData.ProgressStorage = port;
            using (var first = GameplayModelTestData.Valid(firstData.Initialize()))
            using (var second = GameplayModelTestData.Valid(secondData.Initialize()))
            {
                Assert.That(first.ProgressStorage, Is.SameAs(port));
                Assert.That(second.ProgressStorage, Is.SameAs(port));
                Assert.That(first.ProgressOwner.LogicalPath, Is.EqualTo("saves/game-0003/slot-0001/progress.json"));
                Assert.That(second.ProgressOwner.LogicalPath, Is.EqualTo("saves/game-0003/slot-0002/progress.json"));
                Assert.That(first.ProgressStorageCapabilities, Is.EqualTo(Rotation));
                Assert.That(second.ProgressStorageCapabilities, Is.EqualTo(StorageGuarantees.CooperativeLease));
                Assert.That(first.CheckProgressPublication(StorageGuarantees.AtomicReplaceWithBackup), Is.Null);
                Assert.That(second.CheckProgressPublication(StorageGuarantees.AtomicReplaceWithBackup).Code, Is.EqualTo("StorageCapabilityUnavailable"));
                CollectionAssert.AreEqual(new[] { first.ProgressOwner, second.ProgressOwner, first.ProgressOwner, second.ProgressOwner }, queried);
            }
            Assert.That(port.Acquisitions, Is.Zero);
            Assert.That(port.Reads, Is.Zero);
        }

        [TestCase(null)]
        [TestCase("../slot-0001")]
        public void InvalidSlotStopsPreparationBeforeClockOrHost(string slot)
        {
            var data = new ProductCompositionTestData { SlotId = slot };
            ConfigurationTestData.Error(data.Initialize(), "InvalidIdentifier");
            Assert.That(data.Clock.Reads, Is.Zero);
            Assert.That(data.Target.Calls, Is.Zero);
        }

        [TestCase(StorageGuarantees.None)]
        [TestCase(Rotation & ~StorageGuarantees.CooperativeLease)]
        [TestCase(Rotation & ~StorageGuarantees.FileFlush)]
        [TestCase(Rotation & ~StorageGuarantees.AtomicReplaceWithBackup)]
        public void EachMissingPortGuaranteeBlocksPublication(StorageGuarantees capabilities)
        {
            var port = new ProgressSaveStorageObservationTests.PortDouble(null) { Capabilities = capabilities };
            var data = new ProductCompositionTestData { ProgressStorage = port };
            using (var product = GameplayModelTestData.Valid(data.Initialize()))
            {
                Assert.That(product.ProgressStorageCapabilities, Is.EqualTo(capabilities));
                Assert.That(product.CheckProgressPublication(StorageGuarantees.AtomicReplaceWithBackup).Code, Is.EqualTo("StorageCapabilityUnavailable"));
            }
            Assert.That(port.Acquisitions, Is.Zero);
        }

        [Test]
        public void MissingPortReportsUnavailablePublicationWhileGameplayIsReadable()
        {
            using (var product = GameplayModelTestData.Valid(new ProductCompositionTestData().Initialize()))
            {
                Assert.That(product.ProgressStorageCapabilities, Is.EqualTo(StorageGuarantees.None));
                Assert.That(product.CheckProgressPublication(StorageGuarantees.AtomicCreate).Code, Is.EqualTo("StorageCapabilityUnavailable"));
                Assert.That(product.ReadGameplay().IsValid, Is.True);
            }
        }

        [Test]
        public void StartupAndTickReadTheSameClockInObservationOrder()
        {
            var reads = new List<string>();
            long counter = 9;
            var clock = new StopwatchClockSource("product-clock", () => { reads.Add("monotonic"); return counter; },
                () => 1000, () => { reads.Add("utc"); return 20; });
            using (var product = GameplayModelTestData.Valid(new ProductCompositionTestData().Initialize(clock)))
            {
                CollectionAssert.AreEqual(new[] { "monotonic", "utc" }, reads);
                counter++;
                GameSessionTestData.Success(product.Binding.Tick());
                CollectionAssert.AreEqual(new[] { "monotonic", "utc", "monotonic", "utc" }, reads);
            }
            var observation = GameplayModelTestData.Valid(clock.ReadObservation());
            Assert.That(observation.Monotonic.Epoch, Is.EqualTo("product-clock"));
            Assert.That(observation.Monotonic.Counter, Is.EqualTo(10));
            Assert.That(GameplayModelTestData.Valid(observation.Utc).Ticks, Is.EqualTo(20));
        }

        [Test]
        public void FailedMonotonicReadStopsStartupBeforeUtcOrHost()
        {
            int utcReads = 0;
            var clock = new StopwatchClockSource("product-clock", () => throw new InvalidOperationException(), () => 1000,
                () => { utcReads++; return 0; });
            var data = new ProductCompositionTestData();
            ConfigurationTestData.Error(data.Initialize(clock), "TimeSourceUnavailable");
            Assert.That(utcReads, Is.Zero);
            Assert.That(data.Target.Calls, Is.Zero);
        }

        [TestCase(false, "TimestampOutOfRange")]
        [TestCase(true, "TimeSourceUnavailable")]
        public void InvalidUtcRemainsAnExplicitFailureOnTheMonotonicObservation(bool throws, string diagnostic)
        {
            var clock = new StopwatchClockSource("product-clock", () => 7, () => 1000,
                () => throws ? throw new InvalidOperationException() : -1);
            var observation = GameplayModelTestData.Valid(clock.ReadObservation());
            Assert.That(observation.Monotonic.Counter, Is.EqualTo(7));
            ConfigurationTestData.Error(observation.Utc, diagnostic);
        }
    }
}
