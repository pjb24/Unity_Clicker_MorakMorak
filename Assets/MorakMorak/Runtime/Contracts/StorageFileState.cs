using System;
using System.Collections.Generic;
using System.Linq;

namespace MorakMorak.Contracts
{
    public enum StorageFileRole
    {
        Current,
        PreviousNormal,
        Temporary,
        Quarantine,
        RotationCopy
    }

    // Identifies a role relative to the operation's validated game/slot owner.
    public sealed class StorageFileId : IEquatable<StorageFileId>
    {
        private StorageFileId(StorageFileRole role, Guid operationId)
        {
            Role = role;
            OperationId = operationId;
        }

        public static StorageFileId Current { get; } = new StorageFileId(StorageFileRole.Current, Guid.Empty);
        public static StorageFileId PreviousNormal { get; } = new StorageFileId(StorageFileRole.PreviousNormal, Guid.Empty);
        public StorageFileRole Role { get; }
        public Guid OperationId { get; }

        public static StorageFileId Temporary(Guid operationId) => Evidence(StorageFileRole.Temporary, operationId);
        public static StorageFileId Quarantine(Guid operationId) => Evidence(StorageFileRole.Quarantine, operationId);
        public static StorageFileId RotationCopy(Guid operationId) => Evidence(StorageFileRole.RotationCopy, operationId);

        private static StorageFileId Evidence(StorageFileRole role, Guid operationId)
        {
            if (operationId == Guid.Empty)
            {
                throw new ArgumentException("Evidence requires a nonempty operation ticket.", nameof(operationId));
            }

            return new StorageFileId(role, operationId);
        }

        public bool Equals(StorageFileId other)
        {
            return other != null && Role == other.Role && OperationId == other.OperationId;
        }

        public override bool Equals(object obj) => Equals(obj as StorageFileId);
        public override int GetHashCode() => ((int)Role * 397) ^ OperationId.GetHashCode();
    }

    public sealed class StorageDirectoryContents
    {
        public const int MaximumEvidenceFilesForNewWrites = 8;

        public StorageDirectoryContents(IEnumerable<StorageFileId> files, bool hasUnclassifiedEntries,
            IEnumerable<StoragePublicationEvidence> publicationEvidence = null)
        {
            if (files == null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            var seen = new HashSet<StorageFileId>();
            var copy = new List<StorageFileId>();
            foreach (var file in files)
            {
                if (file == null || copy.Count == StorageIoBudget.MaximumDirectoryEntries || !seen.Add(file))
                {
                    throw new ArgumentException("The observed file roles must be unique and within the directory budget.", nameof(files));
                }

                copy.Add(file);
            }

            Files = copy.AsReadOnly();
            HasUnclassifiedEntries = hasUnclassifiedEntries;
            PublicationEvidence = new List<StoragePublicationEvidence>(
                publicationEvidence ?? Array.Empty<StoragePublicationEvidence>()).AsReadOnly();
        }

        public IReadOnlyList<StorageFileId> Files { get; }
        public bool HasUnclassifiedEntries { get; }
        public IReadOnlyList<StoragePublicationEvidence> PublicationEvidence { get; }

        public bool MatchesPublicationEvidence(IReadOnlyList<StoragePublicationEvidence> expected)
        {
            var candidates = new HashSet<string>(StringComparer.Ordinal);
            return PublicationEvidence.Count == expected.Count && PublicationEvidence.All(row =>
                candidates.Add(row.Candidate.Version) && expected.Any(other =>
                    row.Candidate.Version == other.Candidate.Version && row.Current.Version == other.Current.Version
                    && row.Previous.Version == other.Previous.Version));
        }
    }

    // These versions bind a sealed envelope to the expected file pair before rotation.
    public sealed class StoragePublicationEvidence
    {
        public StoragePublicationEvidence(StorageFileState candidate, StorageFileState current, StorageFileState previous)
        {
            if (candidate == null || !candidate.Exists || current == null || !current.Exists || previous == null)
            {
                throw new ArgumentException("Publication evidence requires a candidate and its predecessor.");
            }

            Candidate = candidate;
            Current = current;
            Previous = previous;
        }

        public StorageFileState Candidate { get; }
        public StorageFileState Current { get; }
        public StorageFileState Previous { get; }
    }

    // A known physical state. I/O errors are carried separately by the port result.
    public sealed class StorageFileState
    {
        private StorageFileState(bool exists, string version)
        {
            Exists = exists;
            Version = version;
        }

        public static StorageFileState Absent { get; } = new StorageFileState(false, null);
        public bool Exists { get; }
        public string Version { get; }

        public static StorageFileState Present(string version)
        {
            var digest = new byte[32];
            if (version == null || version.Length != 44 || !Convert.TryFromBase64String(version, digest, out int size)
                || size != digest.Length || Convert.ToBase64String(digest) != version)
            {
                throw new ArgumentException("A read version must be a canonical Base64 SHA-256 digest.", nameof(version));
            }

            return new StorageFileState(true, version);
        }
    }

    public sealed class StorageFileRead
    {
        private readonly byte[] _bytes;

        private StorageFileRead(StorageFileState state, byte[] bytes)
        {
            State = state;
            _bytes = bytes;
        }

        public static StorageFileRead Absent { get; } = new StorageFileRead(StorageFileState.Absent, null);
        public StorageFileState State { get; }
        public int Length { get { return _bytes == null ? 0 : _bytes.Length; } }

        // The adapter computes the digest from the exact bytes supplied to this factory.
        public static StorageFileRead Present(byte[] bytes, string version)
        {
            if (bytes == null)
            {
                throw new ArgumentNullException(nameof(bytes));
            }

            return new StorageFileRead(StorageFileState.Present(version), (byte[])bytes.Clone());
        }

        public byte[] CopyBytes() => _bytes == null ? null : (byte[])_bytes.Clone();

        public bool HasSameBytes(StorageFileRead other) => other != null && State.Exists == other.State.Exists
            && _bytes.AsSpan().SequenceEqual(other._bytes.AsSpan());
    }
}
