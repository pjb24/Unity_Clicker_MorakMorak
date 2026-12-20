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

        public FeatureValidationResult<StorageFileRead> ReadPublicationEvidence(StorageOperation operation, StoragePublicationEvidence evidence)
        {
            return ObserveFiles(() =>
            {
                string directory = FindOwnerDirectory(operation.Owner);
                return directory == null ? StorageFileRead.Absent : ReadEvidence(directory, evidence, operation.Budget);
            }, "StorageReadFailed", PublicationEvidenceField);
        }

        private StoragePublicationEvidence RetainPublicationEvidence(StorageOperation operation, string directory, string temporary, StoragePublishRequest request)
        {
            var budget = operation.Budget;
            var observation = Observe(operation);
            if (!observation.IsValid) { throw new ObservationFailure(observation.Error); }
            var observed = observation.Value;
            if (observed.HasUnclassifiedEntries) { throw EvidenceFailure("StorageUnclassifiedEntries"); }

            var publications = observed.PublicationEvidence;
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
                if (ReferenceEquals(row, current) || ReferenceEquals(row, previous)) { continue; }

                bool rotatedOut = previous != null && previous.Current.Version == row.Candidate.Version;
                bool notApplied = row.Current.Version == request.Current.Version && row.Previous.Version == request.PreviousNormal.Version;
                if (!rotatedOut && !notApplied) { throw EvidenceFailure("CompatibilityReviewRequired"); }
                obsolete.Add(row);
            }

            if (observed.Files.Count(file => file.Role == StorageFileRole.Temporary || file.Role == StorageFileRole.Quarantine)
                + (current == null ? 0 : 1) + (previous == null ? 0 : 1) >= StorageDirectoryContents.MaximumEvidenceFilesForNewWrites)
            {
                throw EvidenceFailure("SaveHistoryBudgetExceeded");
            }

            var candidate = new StoragePublicationEvidence(request.Temporary, request.Current, request.PreviousNormal);
            // The writer already validated T. Its expected version binds this independent copy to those sealed bytes.
            var source = ReadBytes(Path.Combine(directory, temporary), budget, PublicationEvidenceField);
            if (source.State.Version != candidate.Candidate.Version) { throw EvidenceFailure("StorageVersionChanged"); }
            string name = EvidenceName(candidate);
            RequireBudget(budget.ObserveFile(name));
            RequireBudget(budget.CheckRemaining(0, 0, source.Length));
            foreach (var row in obsolete) { File.Delete(Path.Combine(directory, EvidenceName(row))); }
            using (var file = new FileStream(Path.Combine(directory, name), FileMode.CreateNew, FileAccess.Write, FileShare.None, 1))
            {
                Transfer(budget, file, file, source.CopyBytes());
                file.Flush(true);
            }

            return candidate;
        }

        private static StorageFileRead ReadEvidence(string directory, StoragePublicationEvidence evidence, StorageIoBudget budget)
        {
            string path = FindExistingFile(directory, EvidenceName(evidence), budget, PublicationEvidenceField);
            if (path == null) { return StorageFileRead.Absent; }
            var read = ReadBytes(path, budget, PublicationEvidenceField);
            if (read.State.Version != evidence.Candidate.Version) { throw EvidenceFailure("CompatibilityReviewRequired"); }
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

        private static ObservationFailure EvidenceFailure(string code) =>
            new ObservationFailure(new FeatureDiagnostic(code,
                code == "CompatibilityReviewRequired" ? "#/payload/ledger" : PublicationEvidenceField));
    }
}
