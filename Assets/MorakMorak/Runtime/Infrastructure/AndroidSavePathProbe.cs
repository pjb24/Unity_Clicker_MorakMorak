using System;

namespace MorakMorak.Infrastructure
{
    internal readonly struct AndroidSavePathSupport
    {
        internal AndroidSavePathSupport(int pathError, int renameError = AndroidSaveErrno.NotSupported,
            int noReplaceError = AndroidSaveErrno.NotSupported, int linkAndUnlinkError = AndroidSaveErrno.NotSupported,
            string pathPhase = null)
        {
            PathError = pathError;
            RenameError = renameError;
            NoReplaceError = noReplaceError;
            LinkAndUnlinkError = linkAndUnlinkError;
            PathPhase = pathPhase;
        }

        internal int PathError { get; }
        internal int RenameError { get; }
        internal int NoReplaceError { get; }
        internal int LinkAndUnlinkError { get; }
        internal string PathPhase { get; }
        internal bool RenameNoReplaceUnsupported => NoReplaceError == AndroidSaveErrno.NoSystemCall
            || NoReplaceError == AndroidSaveErrno.NotSupported || NoReplaceError == AndroidSaveErrno.Invalid
            || NoReplaceError == AndroidSaveErrno.CrossDevice;
    }

    internal sealed class AndroidSavePathProbe
    {
        private const string Source = "source";
        private const string Target = "target";
        private readonly IAndroidSaveFileOperations _files;

        internal AndroidSavePathProbe(IAndroidSaveFileOperations files)
        {
            _files = files ?? throw new ArgumentNullException(nameof(files));
        }

        internal AndroidSavePathSupport Check(string root, string owner)
        {
            int error = AndroidSaveDirectory.Open(_files, root, owner, allowMissing: true, out var directory);
            if (error != 0)
            {
                return new AndroidSavePathSupport(error, pathPhase: "OpenDirectory");
            }

            AndroidSavePathSupport support;
            int closeError;
            try
            {
                string phase = "CheckDirectoryAccess";
                error = _files.CheckDirectoryAccess(directory.Target);
                if (error == 0)
                {
                    phase = "SyncDirectoryTree";
                    error = directory.SyncTree();
                }

                support = error == 0 ? CheckInScratch(directory) : new AndroidSavePathSupport(error, pathPhase: phase);
            }
            finally
            {
                closeError = directory.Close();
            }

            return closeError == 0 || support.PathError != 0 ? support
                : new AndroidSavePathSupport(closeError, pathPhase: "CloseDirectoryTree");
        }

        private AndroidSavePathSupport CheckInScratch(AndroidSaveDirectory directory)
        {
            // Keep probe data outside the save inventory, including if the process is stopped.
            string name = ".morak-save-probe-" + Guid.NewGuid().ToString("N");
            int error = _files.CreateDirectory(directory.Root, name);
            if (error != 0)
            {
                return new AndroidSavePathSupport(error, pathPhase: "CreateScratch");
            }

            AndroidSavePathSupport support;
            int removeError;
            try
            {
                error = _files.OpenDirectory(directory.Root, name, pathOnly: false, out int scratch);
                support = error == 0 ? CheckOperations(directory, scratch)
                    : new AndroidSavePathSupport(error, pathPhase: "OpenScratch");
            }
            finally
            {
                removeError = _files.RemoveDirectory(directory.Root, name);
                if (removeError == 0)
                {
                    removeError = _files.Sync(directory.Root);
                }
            }

            return removeError == 0 || support.PathError != 0 ? support
                : new AndroidSavePathSupport(removeError, pathPhase: "CleanScratch");
        }

        private AndroidSavePathSupport CheckOperations(AndroidSaveDirectory directory, int scratch)
        {
            int renameError = AndroidSaveErrno.NotSupported;
            int noReplaceError = AndroidSaveErrno.NoSystemCall;
            int linkError = AndroidSaveErrno.NotSupported;
            int error;
            int closeError;
            try
            {
                error = directory.CheckDirectory(scratch);
                if (error == 0)
                {
                    renameError = CheckOperation(directory, scratch, ProbeOperation.Replace, out error);
                }
                if (error == 0 && _files.HasRenameNoReplace)
                {
                    noReplaceError = CheckOperation(directory, scratch, ProbeOperation.NoReplace, out error);
                }
                if (error == 0)
                {
                    linkError = CheckOperation(directory, scratch, ProbeOperation.LinkAndUnlink, out error);
                }
                if (error == 0)
                {
                    error = _files.Sync(scratch);
                }
            }
            finally
            {
                closeError = _files.Close(scratch);
            }

            if (error == 0)
            {
                error = closeError;
            }

            return error == 0 ? new AndroidSavePathSupport(0, renameError, noReplaceError, linkError)
                : new AndroidSavePathSupport(error, renameError, noReplaceError, linkError, pathPhase: "ProbeScratch");
        }

        private int CheckOperation(AndroidSaveDirectory directory, int scratch, ProbeOperation operation, out int pathError)
        {
            try
            {
                pathError = CreateSyncedFile(scratch, Source);
                if (pathError == 0)
                {
                    pathError = CreateSyncedFile(scratch, Target);
                }

                return pathError == 0 ? RunOperation(directory, scratch, operation) : AndroidSaveErrno.NotSupported;
            }
            finally
            {
                int sourceCleanup = _files.Unlink(scratch, Source);
                int targetCleanup = _files.Unlink(scratch, Target);
                if (sourceCleanup != 0 && sourceCleanup != AndroidSaveErrno.Missing)
                {
                    pathError = sourceCleanup;
                }
                else if (targetCleanup != 0 && targetCleanup != AndroidSaveErrno.Missing)
                {
                    pathError = targetCleanup;
                }
            }
        }

        private int RunOperation(AndroidSaveDirectory directory, int scratch, ProbeOperation operation)
        {
            int error = directory.InspectFile(scratch, Source, out AndroidSaveEntry originalSource);
            if (error != 0)
            {
                return error;
            }

            if (operation != ProbeOperation.Replace)
            {
                error = CheckCollision(directory, scratch, operation, originalSource);
                if (error != 0)
                {
                    return error;
                }
            }

            switch (operation)
            {
                case ProbeOperation.Replace:
                    error = _files.Rename(scratch, Source, Target);
                    break;
                case ProbeOperation.NoReplace:
                    error = _files.RenameNoReplace(scratch, Source, Target);
                    break;
                default:
                    error = _files.Link(scratch, Source, Target);
                    if (error == 0)
                    {
                        error = RequireSameFile(directory, scratch, Source, originalSource);
                    }
                    if (error == 0)
                    {
                        error = RequireSameFile(directory, scratch, Target, originalSource);
                    }
                    if (error == 0)
                    {
                        error = _files.Unlink(scratch, Source);
                    }
                    break;
            }

            if (error == 0)
            {
                error = RequireSameFile(directory, scratch, Target, originalSource);
            }
            if (error == 0 && directory.InspectFile(scratch, Source, out _) != AndroidSaveErrno.Missing)
            {
                error = AndroidSaveErrno.Io;
            }

            return error;
        }

        private int CheckCollision(AndroidSaveDirectory directory, int scratch, ProbeOperation operation, AndroidSaveEntry originalSource)
        {
            int error = directory.InspectFile(scratch, Target, out AndroidSaveEntry originalTarget);
            if (error != 0)
            {
                return error;
            }

            error = operation == ProbeOperation.NoReplace
                ? _files.RenameNoReplace(scratch, Source, Target)
                : _files.Link(scratch, Source, Target);
            if (error != AndroidSaveErrno.Exists)
            {
                return error == 0 ? AndroidSaveErrno.Io : error;
            }

            error = RequireSameFile(directory, scratch, Source, originalSource);
            if (error == 0)
            {
                error = RequireSameFile(directory, scratch, Target, originalTarget);
            }

            return error == 0 ? _files.Unlink(scratch, Target) : error;
        }

        private int CreateSyncedFile(int scratch, string name)
        {
            int error = _files.CreateFile(scratch, name, out int descriptor);
            if (error != 0)
            {
                return error;
            }

            int closeError;
            try
            {
                error = _files.Sync(descriptor);
            }
            finally
            {
                closeError = _files.Close(descriptor);
            }

            return error == 0 ? closeError : error;
        }

        private static int RequireSameFile(AndroidSaveDirectory directory, int scratch, string name, AndroidSaveEntry expected)
        {
            int error = directory.InspectFile(scratch, name, out AndroidSaveEntry actual);
            return error == 0 && !actual.SameFile(expected) ? AndroidSaveErrno.Io : error;
        }

        private enum ProbeOperation
        {
            Replace,
            NoReplace,
            LinkAndUnlink
        }
    }
}
