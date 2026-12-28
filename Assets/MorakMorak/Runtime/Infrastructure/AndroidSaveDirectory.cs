using System;
using System.Collections.Generic;

namespace MorakMorak.Infrastructure
{
    // Holds the app root, saves, game and slot descriptors through the caller's operation.
    internal sealed class AndroidSaveDirectory
    {
        private const int WorkingDirectory = -100; // AT_FDCWD, ignored for "/".
        private readonly IAndroidSaveFileOperations _files;
        private readonly List<int> _descriptors = new List<int>();
        private AndroidSaveEntry _rootEntry;

        private AndroidSaveDirectory(IAndroidSaveFileOperations files)
        {
            _files = files;
        }

        internal int Root => _descriptors[0];
        internal int Target => _descriptors[_descriptors.Count - 1];

        internal static int Open(IAndroidSaveFileOperations files, string root, string owner, bool allowMissing,
            out AndroidSaveDirectory directory)
        {
            directory = null;
            if (string.IsNullOrEmpty(root) || root[0] != '/' || string.IsNullOrEmpty(owner))
            {
                return AndroidSaveErrno.Invalid;
            }

            var rootParts = root.Substring(1).Split('/');
            string prefix = root + "/";
            if (!owner.StartsWith(prefix, StringComparison.Ordinal))
            {
                return AndroidSaveErrno.Invalid;
            }

            var ownerParts = owner.Substring(prefix.Length).Split('/');
            if (ownerParts.Length != 3 || ownerParts[0] != "saves"
                || !Array.TrueForAll(rootParts, IsName) || !Array.TrueForAll(ownerParts, IsName))
            {
                return AndroidSaveErrno.Invalid;
            }

            var opened = new AndroidSaveDirectory(files);
            try
            {
                int error = opened.OpenRoot(rootParts);
                if (error == 0)
                {
                    error = opened.OpenOwner(ownerParts, allowMissing);
                }

                if (error == 0)
                {
                    directory = opened;
                }

                return error;
            }
            finally
            {
                if (directory == null)
                {
                    opened.Close();
                }
            }
        }

        internal int InspectFile(string name, out AndroidSaveEntry entry) => InspectFile(Target, name, out entry);

        internal int InspectFile(int directory, string name, out AndroidSaveEntry entry)
        {
            entry = default;
            if (!IsName(name))
            {
                return AndroidSaveErrno.Invalid;
            }

            int error = _files.OpenEntry(directory, name, out int descriptor);
            if (error != 0)
            {
                return error;
            }

            try
            {
                error = _files.GetEntry(descriptor, out entry);
                if (error == 0 && !entry.IsRegular)
                {
                    error = AndroidSaveErrno.Invalid;
                }
                if (error == 0 && !_rootEntry.SameMount(entry))
                {
                    error = AndroidSaveErrno.CrossDevice;
                }
            }
            finally
            {
                int closeError = _files.Close(descriptor);
                if (error == 0)
                {
                    error = closeError;
                }
            }

            return error;
        }

        internal int CheckDirectory(int descriptor) => ReadDirectory(descriptor, sameMount: true, out _);

        internal int CheckTarget(string root, string owner)
        {
            int error = Open(_files, root, owner, allowMissing: false, out var reopened);
            if (error != 0)
            {
                return error;
            }

            int closeError;
            try
            {
                error = _files.GetEntry(Target, out var original);
                if (error == 0)
                {
                    error = _files.GetEntry(reopened.Target, out var current);
                    if (error == 0 && !original.SameFile(current))
                    {
                        error = AndroidSaveErrno.Invalid;
                    }
                }
            }
            finally
            {
                closeError = reopened.Close();
            }

            return error == 0 ? closeError : error;
        }

        internal int SyncTree()
        {
            // A new slot or game name is persisted by syncing its parent, from slot to root.
            for (int index = _descriptors.Count - 1; index >= 0; index--)
            {
                int error = _files.Sync(_descriptors[index]);
                if (error != 0)
                {
                    return error;
                }
            }

            return 0;
        }

        internal int Close()
        {
            int firstError = 0;
            for (int index = _descriptors.Count - 1; index >= 0; index--)
            {
                int error = _files.Close(_descriptors[index]);
                if (firstError == 0)
                {
                    firstError = error;
                }
            }

            _descriptors.Clear();
            return firstError;
        }

        private int OpenRoot(string[] parts)
        {
            int error = _files.OpenDirectory(WorkingDirectory, "/", pathOnly: true, out int parent);
            if (error != 0)
            {
                return error;
            }

            try
            {
                for (int index = 0; index < parts.Length; index++)
                {
                    bool isRoot = index == parts.Length - 1;
                    error = _files.OpenDirectory(parent, parts[index], pathOnly: !isRoot, out int child);
                    if (error != 0)
                    {
                        return error;
                    }

                    error = _files.Close(parent);
                    parent = child;
                    if (error != 0)
                    {
                        return error;
                    }
                }

                error = ReadDirectory(parent, sameMount: false, out _rootEntry);
                if (error == 0)
                {
                    _descriptors.Add(parent);
                    parent = -1;
                }

                return error;
            }
            finally
            {
                if (parent >= 0)
                {
                    _files.Close(parent);
                }
            }
        }

        private int OpenOwner(string[] parts, bool allowMissing)
        {
            foreach (string part in parts)
            {
                int error = _files.OpenDirectory(Target, part, pathOnly: false, out int descriptor);
                if (error != 0)
                {
                    return allowMissing && error == AndroidSaveErrno.Missing ? 0 : error;
                }

                _descriptors.Add(descriptor);
                error = CheckDirectory(descriptor);
                if (error != 0)
                {
                    return error;
                }
            }

            return 0;
        }

        private int ReadDirectory(int descriptor, bool sameMount, out AndroidSaveEntry entry)
        {
            int error = _files.GetEntry(descriptor, out entry);
            if (error != 0)
            {
                return error;
            }

            if (!entry.IsDirectory)
            {
                return AndroidSaveErrno.NotDirectory;
            }

            return sameMount && !_rootEntry.SameMount(entry) ? AndroidSaveErrno.CrossDevice : 0;
        }

        internal static bool IsName(string name) => !string.IsNullOrEmpty(name) && name != "." && name != ".."
            && name.IndexOf('/') < 0 && name.IndexOf('\\') < 0 && name.IndexOf('\0') < 0;
    }
}
