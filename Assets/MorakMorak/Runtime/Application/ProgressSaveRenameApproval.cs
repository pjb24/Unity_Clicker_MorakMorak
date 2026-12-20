using System;
using System.Collections.Generic;
using MorakMorak.Contracts;

namespace MorakMorak.Application
{
    // Supplied by the trusted migration composition, outside the save document and player confirmation.
    public sealed class ProgressSaveRenameApproval
    {
        public ProgressSaveRenameApproval(ProgressSaveKey owner, string planId, int planVersion, string converterId,
            int converterVersion, string readVersion, string progressHash, ProgressSaveSource original, ProgressSaveSource target,
            int sourceRevision, int targetRevision, IEnumerable<Rename> renames)
        {
            if (owner == null || original == null || target == null || renames == null)
            {
                throw new ArgumentNullException("rename approval input");
            }

            Owner = owner;
            PlanId = planId;
            PlanVersion = planVersion;
            ConverterId = converterId;
            ConverterVersion = converterVersion;
            ReadVersion = readVersion;
            ProgressHash = progressHash;
            Original = original;
            Target = target;
            SourceRevision = sourceRevision;
            TargetRevision = targetRevision;
            var mappings = new List<Rename>();
            foreach (var rename in renames)
            {
                if (mappings.Count == PrototypePolicyLimits.MaximumAutomations + 1)
                {
                    throw new PolicyException("MigrationUnsupported");
                }

                mappings.Add(rename);
            }

            Renames = mappings.AsReadOnly();
        }

        public ProgressSaveKey Owner { get; }
        public string PlanId { get; }
        public int PlanVersion { get; }
        public string ConverterId { get; }
        public int ConverterVersion { get; }
        public string ReadVersion { get; }
        public string ProgressHash { get; }
        public ProgressSaveSource Original { get; }
        public ProgressSaveSource Target { get; }
        public int SourceRevision { get; }
        public int TargetRevision { get; }
        public IReadOnlyList<Rename> Renames { get; }

        public sealed class Rename
        {
            public Rename(string source, string target)
            {
                Source = source;
                Target = target;
            }

            public string Source { get; }
            public string Target { get; }
        }
    }
}
