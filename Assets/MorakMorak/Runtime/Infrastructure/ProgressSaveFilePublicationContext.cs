using System;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    public sealed class ProgressSaveFilePublicationContext
    {
        internal ProgressSaveFilePublicationContext(string rootDirectory, string ownerDirectory,
            StorageOperation operation, StoragePublishRequest request, string currentName,
            string previousNormalName, string temporaryName, string quarantineName, int confirmationEntries,
            Func<FeatureDiagnostic> checkBeforeMutation = null, string rotationCopyName = null,
            Func<FeatureValidationResult<StorageFileState>> prepareRotationCopy = null,
            Func<bool, FeatureDiagnostic> checkRotationCurrent = null, Func<bool, FeatureDiagnostic> checkRotationBackup = null,
            string publicationEvidenceName = null)
        {
            RootDirectory = rootDirectory;
            OwnerDirectory = ownerDirectory;
            Operation = operation;
            Request = request;
            CurrentName = currentName;
            PreviousNormalName = previousNormalName;
            TemporaryName = temporaryName;
            QuarantineName = quarantineName;
            ConfirmationEntries = confirmationEntries;
            CheckBeforeMutation = checkBeforeMutation;
            RotationCopyName = rotationCopyName;
            PrepareRotationCopy = prepareRotationCopy;
            CheckRotationCurrent = checkRotationCurrent;
            CheckRotationBackup = checkRotationBackup;
            PublicationEvidenceName = publicationEvidenceName;
        }

        public string RootDirectory { get; }
        public string OwnerDirectory { get; }
        public StorageOperation Operation { get; }
        public StoragePublishRequest Request { get; }
        public string CurrentName { get; }
        public string PreviousNormalName { get; }
        public string TemporaryName { get; }
        public string QuarantineName { get; }
        public string RotationCopyName { get; }
        internal int ConfirmationEntries { get; }
        internal Func<FeatureDiagnostic> CheckBeforeMutation { get; }
        internal Func<FeatureValidationResult<StorageFileState>> PrepareRotationCopy { get; }
        internal Func<bool, FeatureDiagnostic> CheckRotationCurrent { get; }
        internal Func<bool, FeatureDiagnostic> CheckRotationBackup { get; }
        internal string PublicationEvidenceName { get; }
    }
}
