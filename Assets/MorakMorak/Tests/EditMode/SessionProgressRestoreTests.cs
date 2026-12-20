using System.Linq;
using System.Text;
using MorakMorak.Application;
using MorakMorak.Contracts;
using MorakMorak.Infrastructure;
using NUnit.Framework;
using static MorakMorak.Application.ProgressSaveRecovery;
using static MorakMorak.Tests.EditMode.GameplayModelTestData;
using static MorakMorak.Tests.EditMode.ProgressSaveRestoreValidationTests;
using static MorakMorak.Tests.EditMode.SessionSaveRequestsTests;
using static MorakMorak.Tests.EditMode.ProgressSaveStorageObservationTests;
using AdmissionStatus = MorakMorak.Application.ProgressSaveAdmission.AdmissionStatus;

namespace MorakMorak.Tests.EditMode
{
    public sealed class SessionProgressRestoreTests
    {
        [Test]
        public void CurrentCandidatePinsSessionAndFilesWithoutPublishingOrAuthorizingWrites()
        {
            var test = new Scenario();
            var root = test.Game.Session.Current;
            var token = test.Game.Session.CurrentInputToken;
            var bytes = test.Put(StorageFileId.Current);
            var preparation = test.Begin();

            Assert.That(test.Game.Admission.IsActiveWriteTicket(preparation.Operation), Is.False);
            Assert.That(test.Game.Admission.GetWriteContext(preparation.Operation), Is.Null);
            Assert.That(test.Game.Requests.RequestManual("during restore").Status, Is.EqualTo(AdmissionStatus.Deferred));
            Assert.That(test.Game.Session.Tap(root.Gameplay.State.Stamp, 0, token).Error.Code, Is.EqualTo("SessionRestoreInProgress"));
            Assert.That(test.Game.Session.Tick().Error.Code, Is.EqualTo("SessionRestoreInProgress"));
            Assert.That(test.Game.Session.Observe().Error.Code, Is.EqualTo("SessionRestoreInProgress"));
            Assert.That(test.Game.Session.Advance().Error.Code, Is.EqualTo("SessionRestoreInProgress"));

            var basis = Valid(test.Restore.Read(preparation, test.Resolve));
            Assert.That(basis.Status, Is.EqualTo(Decision.ReadReady));
            Assert.That(basis.File.File, Is.EqualTo(StorageFileId.Current));
            Assert.That(basis.ReadVersion, Is.EqualTo(test.Game.Port.Stored(StorageFileId.Current).State.Version));
            Assert.That(Valid(test.Restore.Revalidate(preparation)), Is.SameAs(basis));
            Assert.That(test.Game.Session.Current, Is.SameAs(root));
            CollectionAssert.AreEqual(bytes, test.Game.Port.Stored(StorageFileId.Current).CopyBytes());
            Assert.That(test.Game.PublishCalls, Is.Zero);
            Assert.That(test.Restore.Cancel(preparation), Is.Null);
            Assert.That(test.Game.Session.NextCommandSequence, Is.EqualTo(0L));
            Assert.That(test.Game.Session.Tap(root.Gameplay.State.Stamp, 0, token).IsSuccessful, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BackupRequiresExplicitSelectionOfItsPinnedVersion(bool wrongVersion)
        {
            var test = new Scenario();
            var bytes = test.Put(StorageFileId.PreviousNormal);
            var preparation = test.Begin();
            var offer = Valid(test.Restore.Read(preparation, test.Resolve));
            Assert.That(offer.Status, Is.EqualTo(Decision.BackupAvailable));
            Assert.That(offer.Candidate, Is.Null);
            Assert.That(test.Restore.Revalidate(preparation).Error.Code, Is.EqualTo("StorageRestorePhaseMismatch"));

            var selected = test.Restore.SelectBackup(preparation, wrongVersion ? "wrong-version" : offer.ReadVersion);
            if (wrongVersion)
            {
                Assert.That(selected.Error.Code, Is.EqualTo("StorageBackupSelectionMismatch"));
                Assert.That(preparation.Basis, Is.Null);
            }
            else
            {
                Assert.That(Valid(selected).Status, Is.EqualTo(Decision.BackupReady));
                Assert.That(Valid(test.Restore.Revalidate(preparation)).Candidate, Is.Not.Null);
                Assert.That(test.Restore.Cancel(preparation), Is.Null);
            }

            Assert.That(test.Game.Port.Stored(StorageFileId.Current).State.Exists, Is.False);
            CollectionAssert.AreEqual(bytes, test.Game.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
            Assert.That(test.Game.PublishCalls, Is.Zero);
        }

        [TestCase("current")]
        [TestCase("backup")]
        [TestCase("empty")]
        public void VersionChangeOrAppearanceInvalidatesThePinnedBasis(string kind)
        {
            var test = new Scenario();
            var root = test.Game.Session.Current;
            var file = kind == "backup" ? StorageFileId.PreviousNormal : StorageFileId.Current;
            if (kind != "empty")
            {
                test.Put(file);
            }

            var preparation = test.Begin();
            var basis = Valid(test.Restore.Read(preparation, test.Resolve));
            if (kind == "backup")
            {
                Valid(test.Restore.SelectBackup(preparation, basis.ReadVersion));
            }
            else if (kind == "empty")
            {
                Assert.That(basis.Status, Is.EqualTo(Decision.NoData));
                Assert.That(basis.Candidate, Is.Null);
                Assert.That(basis.Observation.Files.All(row => !row.Read.State.Exists), Is.True);
                Assert.That(test.Restore.Revalidate(preparation).IsValid, Is.True);
            }

            var replacement = new byte[] { 123 };
            test.Game.Port.Put(file, replacement);
            Assert.That(test.Restore.Revalidate(preparation).Error.Code, Is.EqualTo("StorageObservationChanged"));
            Assert.That(preparation.Basis, Is.Null);
            CollectionAssert.AreEqual(replacement, test.Game.Port.Stored(file).CopyBytes());
            Assert.That(test.Game.Session.Current, Is.SameAs(root));
            Assert.That(test.Game.PublishCalls, Is.Zero);
        }

        [TestCase("read", "StorageReadFailed")]
        [TestCase("temporary", "StorageRecoveryEvidenceHeld")]
        [TestCase("unknown", "OutcomeUnknown")]
        [TestCase("foreign", "SaveOwnerMismatch")]
        public void ReadFailureOrEvidenceHoldsWithoutProducingNoData(string kind, string code)
        {
            var test = new Scenario();
            var root = test.Game.Session.Current;
            if (kind == "unknown")
            {
                Assert.That(test.Game.Admission.UpdateConditions(test.Game.Binding, true, EvidenceState.PublicationOutcomeUnknown), Is.Null);
                Assert.That(test.Restore.Begin(test.Game.Binding, test.Game.Binding.Owner, "startup").Error.Code, Is.EqualTo(code));
                Assert.That(test.Game.Port.Acquisitions, Is.Zero);
            }
            else
            {
                var preparation = test.Begin();
                if (kind == "read")
                {
                    test.Game.Port.Fault = "read";
                }
                else if (kind == "temporary")
                {
                    test.Game.Port.Put(StorageFileId.Temporary(preparation.Operation.OperationId), new byte[] { 123 });
                }
                else
                {
                    var bytes = test.Put(StorageFileId.Current);
                    string foreign = Encoding.UTF8.GetString(bytes).Replace("\"slotId\":\"slot-0001\"", "\"slotId\":\"slot-0002\"");
                    test.Game.Port.Put(StorageFileId.Current, Encoding.UTF8.GetBytes(foreign));
                }

                Assert.That(test.Restore.Read(preparation, test.Resolve).Error.Code, Is.EqualTo(code));
                Assert.That(preparation.Basis, Is.Null);
            }

            Assert.That(test.Game.Session.Current, Is.SameAs(root));
            Assert.That(test.Game.PublishCalls, Is.Zero);
            Assert.That(test.Game.Session.Tick().IsSuccessful, Is.True);
        }

        [TestCase("foreign", "SaveOwnerMismatch", "#/slotId")]
        [TestCase("source", "CompatibilityReviewRequired", "#/payload/provenance")]
        [TestCase("schema", "UnsupportedSaveSchema", "#/saveSchema")]
        public void UnverifiedCurrentCannotPublishOrOfferThePreviousNormal(string fault, string code, string field)
        {
            var test = new Scenario();
            var root = test.Game.Session.Current;
            var backup = test.Put(StorageFileId.PreviousNormal);
            var current = test.Put(StorageFileId.Current);
            string text = Encoding.UTF8.GetString(current);
            if (fault == "foreign") { text = text.Replace("\"slotId\":\"slot-0001\"", "\"slotId\":\"slot-0002\""); }
            if (fault == "schema") { text = text.Replace("\"saveSchema\":1", "\"saveSchema\":2"); }
            current = Encoding.UTF8.GetBytes(text);
            test.Game.Port.Put(StorageFileId.Current, current);
            int sessionPublications = 0;
            test.Game.Session.Published += _ => sessionPublications++;

            var preparation = test.Begin();
            var inspected = test.Restore.Read(preparation, (file, state, envelope) =>
                fault == "source" && file.Equals(StorageFileId.Current) ? null : test.Resolve(file, state, envelope));

            ConfigurationTestData.Error(inspected, code);
            Assert.That(inspected.Error.Field, Is.EqualTo(field));
            Assert.That(preparation.Basis, Is.Null);
            Assert.That(test.Restore.Apply(preparation).Error.Code, Is.EqualTo("StorageRestoreTicketUnavailable"));
            Assert.That(test.Game.Admission.IsActiveTicket(preparation.Operation), Is.False);
            CollectionAssert.AreEqual(current, test.Game.Port.Stored(StorageFileId.Current).CopyBytes());
            CollectionAssert.AreEqual(backup, test.Game.Port.Stored(StorageFileId.PreviousNormal).CopyBytes());
            Assert.That(test.Game.Port.Stored(StorageFileId.Temporary(preparation.Operation.OperationId)).State.Exists, Is.False);
            Assert.That(test.Game.Session.Current, Is.SameAs(root));
            Assert.That(sessionPublications, Is.Zero);
            Assert.That(test.Game.PublishCalls, Is.Zero);
        }

        [TestCase("owner")]
        [TestCase("target")]
        [TestCase("lifetime")]
        public void BindingOrInputBoundaryChangeDiscardsReadyCandidate(string kind)
        {
            var test = new Scenario();
            test.Put(StorageFileId.Current);
            var root = test.Game.Session.Current;
            var preparation = test.Begin();
            Valid(test.Restore.Read(preparation, test.Resolve));
            int acquisitions = test.Game.Port.Acquisitions;
            if (kind == "owner")
            {
                var other = Valid(ProgressSaveKey.Create("game-0003", "slot-0002"));
                Valid(test.Game.Admission.Bind(other, test.Game.Session, test.Game.Binding.Source, true, out _));
            }
            else if (kind == "target")
            {
                var replacement = new Fixture();
                Valid(test.Game.Admission.Bind(test.Game.Binding.Owner, replacement.Session, replacement.Binding.Source, true, out _));
            }
            else
            {
                Assert.That(test.Game.Session.FocusChanged(false).IsSuccessful, Is.True);
            }

            Assert.That(test.Restore.Revalidate(preparation).Error.Code, Is.EqualTo("StaleRestoreTarget"));
            Assert.That(test.Game.Port.Acquisitions, Is.EqualTo(acquisitions));
            Assert.That(test.Game.Session.Current, Is.SameAs(root));
            Assert.That(test.Game.PublishCalls, Is.Zero);
            Assert.That(test.Game.Session.Tick().IsSuccessful, Is.True);
        }

        [Test]
        public void WrongOwnerAndOccupiedLaneAreRejectedBeforeIO()
        {
            var test = new Scenario();
            var wrong = Valid(ProgressSaveKey.Create("game-0003", "slot-0002"));
            Assert.That(test.Restore.Begin(test.Game.Binding, wrong, "startup").Error.Code, Is.EqualTo("SaveOwnerMismatch"));
            var save = test.Game.Requests.RequestManual("save");
            Assert.That(test.Restore.Begin(test.Game.Binding, test.Game.Binding.Owner, "startup").Error.Code, Is.EqualTo("StorageAdmissionBusy"));
            Assert.That(test.Game.Port.Acquisitions, Is.Zero);
            Assert.That(test.Game.Admission.Complete(save.Ticket), Is.True);
            Assert.That(test.Restore.Cancel(test.Begin()), Is.Null);
        }

        internal static ProgressSaveRecovery.Result ApproveForSaveTests(ProgressSaveAdmission admission, ProgressSaveAdmission.Binding binding,
            PortDouble port, IProgressSaveDocumentCodec codec)
        {
            var restore = new SessionProgressRestore(admission, port, codec);
            var preparation = Valid(restore.Begin(binding, binding.Owner, "startup"));
            port.UseOperation(preparation.Operation);
            Valid(restore.Read(preparation));
            var started = Valid(restore.StartNewGame(preparation, binding.Owner));
            Assert.That(admission.CancelPending(binding, started.InitialSave), Is.True);
            return started.Basis;
        }

        internal sealed class Scenario
        {
            internal readonly Fixture Game = new Fixture(approveNewGame: false);
            internal readonly SessionProgressRestore Restore;
            private readonly ProgressSaveDocumentWriter _codec = new ProgressSaveDocumentWriter();

            internal Scenario()
            {
                Restore = new SessionProgressRestore(Game.Admission, Game.Port, _codec);
            }

            internal SessionProgressRestore.Preparation Begin()
            {
                var preparation = Valid(Restore.Begin(Game.Binding, Game.Binding.Owner, "startup"));
                Game.Port.UseOperation(preparation.Operation);
                return preparation;
            }

            internal byte[] Put(StorageFileId file, ProgressSaveEnvelope envelope = null)
            {
                var bytes = Valid(_codec.Encode(envelope ?? Running(Game.Binding.Source)));
                Game.Port.Put(file, bytes);
                return bytes;
            }

            internal FeatureValidationResult<ProgressSaveStorageObserver.Evidence> Resolve(StorageFileId file, StorageFileState state,
                ProgressSaveEnvelope envelope) => FeatureValidationResult<ProgressSaveStorageObserver.Evidence>.Success(
                    new ProgressSaveStorageObserver.Evidence(Game.Binding.Source));
        }
    }
}
