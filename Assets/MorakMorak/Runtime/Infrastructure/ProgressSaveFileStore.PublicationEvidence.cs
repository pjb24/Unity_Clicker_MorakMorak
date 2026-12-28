using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed partial class ProgressSaveFileStore
    {
        private const string EvidencePrefix = "publication-v1.";
        private const string PublicationEvidenceField = "storage.publicationEvidence";
        private const int MaxPublicationRecords = 3;

        public FeatureValidationResult<StorageFileRead> ReadPublicationEvidence(StorageOperation operation, StoragePublicationEvidence evidence)
        {
            return ObserveFiles(() =>
            {
                string directory = FindOwnerDirectory(operation.Owner);
                return directory == null ? StorageFileRead.Absent : ReadEvidence(directory, evidence, operation.Budget);
            }, "StorageReadFailed", PublicationEvidenceField);
        }

        private int RetainPublicationEvidence(FileLease lease, string directory, string temporary, StoragePublishRequest request,
            StorageFileRead currentRead, StorageFileRead previousRead, StorageDirectoryContents observed)
        {
            var budget = lease.Operation.Budget;
            var publications = observed.PublicationEvidence;
            var expectedHistory = request.ExpectedRotationHistory;
            if (expectedHistory != null && !observed.MatchesPublicationEvidence(expectedHistory))
            {
                throw EvidenceFailure("StorageObservationChanged");
            }
            var candidate = request.ExpectedPublicationEvidence;
            if (publications.Any(row => row.Candidate.Version == candidate.Candidate.Version))
            {
                lease.TemporaryVersion = null;
                throw EvidenceFailure("StorageRecoveryEvidenceHeld");
            }

            var current = publications.SingleOrDefault(row => row.Candidate.Version == request.Current.Version);
            var previous = publications.SingleOrDefault(row => row.Candidate.Version == request.PreviousNormal.Version);
            if (current != null && current.Current.Version != request.PreviousNormal.Version)
            {
                throw EvidenceFailure("CompatibilityReviewRequired");
            }

            var obsolete = new List<StoragePublicationEvidence>();
            foreach (var row in publications)
            {
                var read = ReadEvidence(directory, row, budget);
                if (!read.State.Exists) { throw EvidenceFailure("StorageVersionChanged"); }
                if (ReferenceEquals(row, current) || ReferenceEquals(row, previous))
                {
                    var original = ReferenceEquals(row, current) ? currentRead : previousRead;
                    if (!read.HasSameBytes(original)) { throw EvidenceFailure("CompatibilityReviewRequired"); }
                    continue;
                }

                // Only retire an old record covered by the two verified successor publications.
                bool superseded = expectedHistory != null && current != null && previous != null
                    && previous.Current.Version == row.Candidate.Version;
                if (!superseded) { throw EvidenceFailure("StorageRecoveryEvidenceHeld"); }
                obsolete.Add(row);
            }

            if (observed.Files.Count(file => file.Role == StorageFileRole.Temporary || file.Role == StorageFileRole.Quarantine)
                + (current == null ? 0 : 1) + (previous == null ? 0 : 1) >= StorageDirectoryContents.MaximumEvidenceFilesForNewWrites)
            {
                throw EvidenceFailure("SaveHistoryBudgetExceeded");
            }

            // The writer already validated T. Read it from this lease's slot and bind the copy to those bytes.
            var source = ReadExpectedFile(directory, temporary, candidate.Candidate, budget);
            string name = EvidenceName(candidate);
            RequireBudget(budget.ObserveFile(name));
            RequireBudget(budget.CheckRemaining(1, 0, 2L * source.Length));
            // Once record creation can leave evidence, keep the staged file for recovery as well.
            lease.TemporaryVersion = null;
            var written = WriteEvidenceFile(budget, Path.Combine(directory, name), source.CopyBytes(),
                PublicationEvidenceField, "StoragePublicationEvidence");
            if (written.Status != StorageMutationStatus.Applied)
            {
                throw new ObservationFailure(written.Diagnostic);
            }

            CheckRetainedPublicationEvidence(directory, candidate, source, budget);
            foreach (var row in obsolete) { File.Delete(Path.Combine(directory, EvidenceName(row))); }
            return publications.Count - obsolete.Count + 1;
        }

        private static void CheckRetainedPublicationEvidence(string directory, StoragePublicationEvidence evidence,
            StorageFileRead source, StorageIoBudget budget)
        {
            if (!ReadEvidence(directory, evidence, budget).HasSameBytes(source))
            {
                throw EvidenceFailure("StorageVersionChanged");
            }
        }

        private static StorageFileRead ReadEvidence(string directory, StoragePublicationEvidence evidence, StorageIoBudget budget)
        {
            string path = FindExistingFile(directory, EvidenceName(evidence), budget, PublicationEvidenceField);
            if (path == null) { return StorageFileRead.Absent; }
            var read = ReadBytes(path, budget, PublicationEvidenceField);
            if (read.State.Version != evidence.Candidate.Version)
            {
                throw EvidenceFailure("CompatibilityReviewRequired", "PublishedSnapshotVersionMismatch");
            }
            return read;
        }

        private static string EvidenceName(StoragePublicationEvidence row) =>
            EvidencePrefix + NameVersion(row.Candidate) + "." + NameVersion(row.Current) + "." + NameVersion(row.Previous);

        private static string NameVersion(StorageFileState file) =>
            file.Exists ? file.Version.TrimEnd('=').Replace('+', '-').Replace('/', '_') : "none";

        private static StoragePublicationEvidence ReadEvidenceName(string name)
        {
            if (!name.StartsWith(EvidencePrefix, StringComparison.Ordinal)) { return null; }
            var parts = name.Substring(EvidencePrefix.Length).Split('.');
            if (parts.Length != 3) { return null; }
            try
            {
                var row = new StoragePublicationEvidence(ParseVersion(parts[0]), ParseVersion(parts[1]), ParseVersion(parts[2]));
                return EvidenceName(row) == name ? row : null;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        private static StorageFileState ParseVersion(string text) => text == "none" ? StorageFileState.Absent
            : StorageFileState.Present(text.Replace('-', '+').Replace('_', '/') + "=");

        private static ObservationFailure EvidenceFailure(string code, string details = null) =>
            new ObservationFailure(new FeatureDiagnostic(code,
                code == "CompatibilityReviewRequired" ? "#/payload/ledger" : PublicationEvidenceField, details: details));
    }
}
