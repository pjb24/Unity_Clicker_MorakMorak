using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Tests.EditMode.ProgressSaveGameplayValidationTests;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;

namespace MorakMorak.Tests.EditMode
{
    public sealed class ProgressSaveMigrationTests
    {
        private const string OldAutomation = "automation-0001";
        private const string NewAutomation = "automation-0004";
        private const string OldResource = "resource-0001";
        private const string NewResource = "resource-0002";
        private const string ReadVersion = "verified-read-version";

        [Test]
        public void ApprovedRename_MapsAllGameplayReferencesAndPreservesExactValuesAndOriginalBytes()
        {
            var source = Source();
            var target = Target();
            var before = Running(source);
            var live = new GameSessionTestData().Session;
            var published = live.Current;
            var bytes = Encode(before);
            var originalBytes = (byte[])bytes.Clone();
            var approval = Approve(before.Header.Owner, source, target, bytes);
            var migration = new ProgressSaveMigration(new ProgressSaveDocumentWriter());
            var result = migration.ConvertRename(bytes, ReadVersion, before.Header.Owner, before.Header.Owner, approval, true);

            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
            var after = result.Candidate;
            Assert.That(after.Header.ContentRevision, Is.EqualTo(2));
            Assert.That(after.Payload.Provenance, Is.SameAs(target.Provenance));
            Assert.That(after.Payload.State.ResourceId, Is.EqualTo(NewResource));
            Assert.That(after.Payload.Facts.ResourceId, Is.EqualTo(NewResource));
            Assert.That(after.Payload.State.Balance, Is.EqualTo(before.Payload.State.Balance));
            var row = after.Payload.State.Automations.Single(item => item.ContentId == NewAutomation);
            var prior = before.Payload.State.Automations.Single(item => item.ContentId == OldAutomation);
            Assert.That(row.Owned, Is.EqualTo(prior.Owned));
            Assert.That(row.PurchaseIndex, Is.EqualTo(prior.PurchaseIndex));
            Assert.That(row.Groups[0].DefinitionIdentity, Is.EqualTo(target.Provenance.DefinitionIdentity));
            Assert.That(row.Groups[0].AutomationId, Is.EqualTo(NewAutomation));
            Assert.That(row.Groups[0].ResourceId, Is.EqualTo(NewResource));
            Assert.That(row.Groups[0].Progress, Is.EqualTo(prior.Groups[0].Progress));
            Assert.That(after.Payload.Facts.Automations.Single(item => item.ContentId == NewAutomation).Produced,
                Is.EqualTo(before.Payload.Facts.Automations.Single(item => item.ContentId == OldAutomation).Produced));
            CollectionAssert.AreEqual(new[] { NewAutomation }, after.Payload.Time.Pending[0].ProductionIds);
            Assert.That(after.Payload.Time.Pending[0].Context.DefinitionIdentity, Is.EqualTo(target.Provenance.DefinitionIdentity));
            Assert.That(after.Payload.Time.Pending[0].Context.Revision, Is.EqualTo(before.Payload.Time.Pending[0].Context.Revision));
            Assert.That(after.Payload.Time.Pending[0].Duration, Is.EqualTo(before.Payload.Time.Pending[0].Duration));
            Assert.That(after.Payload.Capture.GameplayRevision, Is.EqualTo(before.Payload.Capture.GameplayRevision));
            Assert.That(result.Approval.Original, Is.SameAs(source));
            Assert.That(result.ProgressHash, Is.EqualTo(Hash(originalBytes)));
            Assert.That(result.ReadVersion, Is.EqualTo(ReadVersion));
            CollectionAssert.AreEqual(originalBytes, bytes);
            Assert.That(live.Current, Is.SameAs(published));

            var repeat = migration.ConvertRename(bytes, ReadVersion, before.Header.Owner, before.Header.Owner, approval, true);
            Assert.That(repeat.IsValid, Is.True);
            CollectionAssert.AreEqual(Encode(after), Encode(repeat.Candidate));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ApprovedRename_ProjectsVerifiedHistoryWithoutReissuingReceiptsOrPayingAgain(bool compacted)
        {
            var source = Source();
            var target = Target();
            var before = Offline(source, compacted ? "compacted" : null);
            var verifiedHistory = Offline(source, compacted ? "compacted" : null);
            var bytes = Encode(before);
            var owner = before.Header.Owner;
            var result = new ProgressSaveMigration(new ProgressSaveDocumentWriter())
                .ConvertRename(bytes, ReadVersion, owner, owner, Approve(owner, source, target, bytes), true, verifiedHistory);

            Assert.That(result.IsValid, Is.True, result.Error == null ? "" : result.Error.Code);
            var prior = before.Payload.Ledger;
            var after = result.Candidate.Payload;
            Assert.That(after.Ledger.LineageId, Is.EqualTo(prior.LineageId));
            Assert.That(after.Ledger.GenerationId, Is.EqualTo(prior.GenerationId));
            Assert.That(after.Time.Simulation, Is.EqualTo(before.Payload.Time.Simulation));
            Assert.That(after.Facts.ProductionAcquired, Is.EqualTo(before.Payload.Facts.ProductionAcquired));
            if (compacted)
            {
                Assert.That(after.Ledger.Checkpoint.RetiredThroughIntervalOrdinal, Is.EqualTo(prior.Checkpoint.RetiredThroughIntervalOrdinal));
                Assert.That(after.Ledger.Checkpoint.AutomationTotals[0].ContentId, Is.EqualTo(NewAutomation));
                Assert.That(after.Ledger.Checkpoint.AutomationTotals[0].Produced, Is.EqualTo(prior.Checkpoint.AutomationTotals[0].Produced));
                return;
            }

            Assert.That(after.Ledger.Receipts[0].GenerationId, Is.EqualTo(prior.Receipts[0].GenerationId));
            Assert.That(after.Ledger.Receipts[0].GameplayRevision, Is.EqualTo(prior.Receipts[0].GameplayRevision));
            Assert.That(after.Ledger.Receipts[0].Span.To, Is.EqualTo(prior.Receipts[0].Span.To));
            Assert.That(after.Ledger.Receipts[0].AutomationDeltas[0].ContentId, Is.EqualTo(NewAutomation));
            Assert.That(after.Ledger.Receipts[0].AutomationDeltas[0].Produced, Is.EqualTo(prior.Receipts[0].AutomationDeltas[0].Produced));
            Assert.That(after.Ledger.Intervals[0].PolicySource.DefinitionIdentity, Is.EqualTo(target.Provenance.DefinitionIdentity));
            Assert.That(after.Ledger.Intervals[0].PolicySource.OfflinePolicyVersion, Is.EqualTo(prior.Intervals[0].PolicySource.OfflinePolicyVersion));
            CollectionAssert.AreEqual(new[] { NewAutomation }, after.Ledger.Intervals[0].Spans[0].ProductionIds);
            Assert.That(after.Time.HeadConsumed, Is.EqualTo(before.Payload.Time.HeadConsumed));
            Assert.That(result.PendingHeadBlock.Code, Is.EqualTo("FeatureUnavailable"));
        }

        [TestCase("approval", "CompatibilityReviewRequired", "migration.plan")]
        [TestCase("converter", "MigrationUnsupported", "migration.plan")]
        [TestCase("hash", "CompatibilityReviewRequired", "migration.source")]
        [TestCase("read-version", "CompatibilityReviewRequired", "migration.source")]
        [TestCase("other-slot", "MigrationOwnerMismatch", "#/slotId")]
        [TestCase("revision", "MigrationRevisionMismatch", "migration.plan")]
        [TestCase("kind", "RenameKindMismatch", "migration.plan")]
        [TestCase("duplicate-target", "DuplicateRenameTarget", "migration.plan")]
        [TestCase("chain", "ChainedRename", "migration.plan")]
        [TestCase("unmapped-resource", "IncompleteMigrationReferences", "migration.target.contents")]
        [TestCase("period", "MigrationUnsupported", "migration.target.policy")]
        [TestCase("flags", "MigrationUnsupported", "migration.target.configuration")]
        [TestCase("registry", "MigrationUnsupported", "migration.target.provenance")]
        [TestCase("source-context", "InconsistentSaveCapture", "#/payload/time/pending/0/context/definitionIdentity")]
        [TestCase("unverified-history", "CompatibilityReviewRequired", "#/payload/ledger")]
        [TestCase("unknown", "UnknownField", "#/payload/unregistered")]
        public void InvalidApprovalOrDefinition_LeavesOriginalUntouched(string fault, string code, string field)
        {
            var source = Source();
            var target = Target(fault);
            var original = fault == "unverified-history" ? Offline(source) : Running(source, fault == "source-context" ? "foreign-context" : null);
            var bytes = Encode(original);
            if (fault == "unknown")
            {
                bytes = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(bytes).Replace("\"payload\":{", "\"payload\":{\"unregistered\":1,"));
            }

            var before = (byte[])bytes.Clone();
            var owner = original.Header.Owner;
            var sourceKey = fault == "other-slot" ? ProgressSaveKey.Create(owner.GameId, "slot-0002").Value : owner;
            var approval = fault == "approval" ? null : Approve(owner, source, target, bytes, fault);
            var result = new ProgressSaveMigration(new ProgressSaveDocumentWriter()).ConvertRename(before,
                fault == "read-version" ? "different-version" : ReadVersion, owner, sourceKey, approval, true);

            AssertFailure(result, code, field);
            CollectionAssert.AreEqual(bytes, before);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LateCanonicalCheckOrTargetReadbackFailure_ReturnsNoCandidate(bool alterRoundTrip)
        {
            var source = Source();
            var target = Target();
            var envelope = Running(source);
            var bytes = Encode(envelope);
            var owner = envelope.Header.Owner;
            var codec = new LateFailureCodec(alterRoundTrip);
            var result = new ProgressSaveMigration(codec).ConvertRename(bytes, ReadVersion, owner, owner,
                Approve(owner, source, target, bytes), true);

            AssertFailure(result, alterRoundTrip ? "MigrationInvariantViolation" : "SaveValidationBudgetExceeded",
                alterRoundTrip ? "migration.roundTrip" : "#/payload");
            Assert.That(codec.Encodes, Is.EqualTo(alterRoundTrip ? 2 : 3));
            Assert.That(result.ProgressHash, Is.EqualTo(Hash(bytes)));
        }

        [Test]
        public void NumericBudgetSpentBySourceLeavesNoTargetCandidate()
        {
            var source = Source();
            var target = Target();
            var envelope = Running(source);
            var bytes = Encode(envelope);
            var owner = envelope.Header.Owner;
            var approval = Approve(owner, source, target, bytes);
            var migration = new ProgressSaveMigration(new ProgressSaveDocumentWriter());
            var baseline = new ProgressSaveValidationWork();
            Assert.That(migration.ConvertRename(bytes, ReadVersion, owner, owner, approval, true, work: baseline).IsValid, Is.True);
            var work = new ProgressSaveValidationWork();
            for (int index = 0; index <= ProgressSaveValidationWork.MaximumNumericOperations - baseline.NumericOperations; index++)
            {
                work.TakeNumericBatch("#").Consume();
            }

            var result = migration.ConvertRename(bytes, ReadVersion, owner, owner, approval, true, work: work);
            Assert.That(result.Error.Code, Is.EqualTo("SaveValidationBudgetExceeded"));
            Assert.That(result.Error.Details, Is.EqualTo("maxNumericPrimitiveOperationsAcrossBatches"));
            Assert.That(result.Candidate, Is.Null);
        }

        private static ProgressSaveSource Target(string fault = null)
        {
            return Source(revision: 2, configurationChange: text =>
            {
                string renamed = text.Replace(OldAutomation, NewAutomation).Replace(OldResource, NewResource);
                return fault == "flags" ? renamed.Replace("\"id\":\"feature-0008\",\"requested\":true",
                    "\"id\":\"feature-0008\",\"requested\":false") : renamed;
            }, policyChange: text =>
            {
                string renamed = text.Replace(OldAutomation, NewAutomation).Replace(OldResource, NewResource)
                    .Replace("\"policyRevision\": 1", "\"policyRevision\": 2");
                return fault == "period" ? renamed.Replace("\"periodSeconds\":\"5/3\"", "\"periodSeconds\":\"2\"") : renamed;
            }, registryChange: fault == "registry" ? text => text.Replace("\"status\":\"reserved\"", "\"status\":\"deleted\"") : (Func<string, string>)null);
        }

        private static ProgressSaveRenameApproval Approve(ProgressSaveKey owner, ProgressSaveSource original, ProgressSaveSource target,
            byte[] bytes, string fault = null)
        {
            var automation = new ProgressSaveRenameApproval.Rename(OldAutomation, fault == "kind" ? NewResource : NewAutomation);
            var resource = new ProgressSaveRenameApproval.Rename(OldResource, NewResource);
            var rows = fault == "unmapped-resource" ? new[] { automation } : new[] { automation, resource };
            if (fault == "chain" || fault == "duplicate-target")
            {
                rows = rows.Append(new ProgressSaveRenameApproval.Rename(fault == "chain" ? NewAutomation : "automation-0002",
                    fault == "chain" ? "automation-0005" : NewAutomation)).ToArray();
            }

            return new ProgressSaveRenameApproval(owner, "approved-test-rename", 1, ProgressSaveMigration.RenameConverterId,
                fault == "converter" ? 2 : ProgressSaveMigration.RenameConverterVersion, ReadVersion,
                fault == "hash" ? Hash(new byte[] { 0 }) : Hash(bytes), original, target, 1, fault == "revision" ? 3 : 2, rows);
        }

        private static byte[] Encode(ProgressSaveEnvelope envelope)
        {
            return GameplayModelTestData.Valid(new ProgressSaveDocumentWriter().Encode(envelope));
        }

        private static string Hash(byte[] bytes)
        {
            using (var sha256 = SHA256.Create())
            {
                return Convert.ToBase64String(sha256.ComputeHash(bytes));
            }
        }

        private static void AssertFailure(ProgressSaveMigration.Result result, string code, string field)
        {
            Assert.That(result.IsValid, Is.False);
            Assert.That(result.Candidate, Is.Null);
            Assert.That(result.Error.Code, Is.EqualTo(code));
            Assert.That(result.Error.Field, Is.EqualTo(field));
        }

        private sealed class LateFailureCodec : IProgressSaveDocumentCodec
        {
            private readonly IProgressSaveDocumentCodec _codec = new ProgressSaveDocumentWriter();
            private readonly bool _alterRoundTrip;
            public int Encodes { get; private set; }

            internal LateFailureCodec(bool alterRoundTrip)
            {
                _alterRoundTrip = alterRoundTrip;
            }

            public FeatureValidationResult<ProgressSaveEnvelope> ReadEnvelope(byte[] bytes, ProgressSaveKey expectedOwner,
                ProgressSaveKey sourceKey, ProgressSaveValidationWork work)
            {
                return _codec.ReadEnvelope(bytes, expectedOwner, sourceKey, work);
            }

            public FeatureValidationResult<byte[]> Encode(ProgressSaveEnvelope envelope, ProgressSaveValidationWork work)
            {
                Encodes++;
                if (_alterRoundTrip && Encodes == 2)
                {
                    return FeatureValidationResult<byte[]>.Success(new byte[] { 0 });
                }

                if (!_alterRoundTrip && envelope.Header.ContentRevision == 2)
                {
                    return FeatureValidationResult<byte[]>.Failure(new FeatureDiagnostic("SaveValidationBudgetExceeded", "#/payload"));
                }

                return _codec.Encode(envelope, work);
            }
        }
    }
}
