using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;

namespace MorakMorak.Infrastructure
{
    // Zero denotes success. A failure preserves the Android errno before any cleanup.
    internal interface IAndroidSaveFileOperations
    {
        bool HasRenameNoReplace { get; }
        int OpenDirectory(int parent, string name, bool pathOnly, out int descriptor);
        int OpenEntry(int directory, string name, out int descriptor);
        int GetEntry(int descriptor, out AndroidSaveEntry entry);
        int CheckDirectoryAccess(int directory);
        int CreateDirectory(int parent, string name);
        int CreateFile(int directory, string name, out int descriptor);
        int RenameNoReplace(int directory, string source, string destination);
        int Rename(int directory, string source, string destination);
        int Link(int directory, string source, string destination);
        int Unlink(int directory, string name);
        int RemoveDirectory(int parent, string name);
        int Sync(int descriptor);
        int Close(int descriptor);
    }

    internal readonly struct AndroidSaveEntry
    {
        internal AndroidSaveEntry(ulong device, ulong inode, uint mode, int mount)
        {
            Device = device;
            Inode = inode;
            Mode = mode;
            Mount = mount;
        }

        internal ulong Device { get; }
        internal ulong Inode { get; }
        internal uint Mode { get; }
        internal int Mount { get; }
        internal bool IsRegular => (Mode & 0xf000) == 0x8000;
        internal bool IsDirectory => (Mode & 0xf000) == 0x4000;
        internal bool SameMount(AndroidSaveEntry other) => Device == other.Device && Mount == other.Mount;
        internal bool SameFile(AndroidSaveEntry other) => SameMount(other) && Inode == other.Inode;
    }

    internal static class AndroidSaveErrno
    {
        internal const int Io = 5;
        internal const int Missing = 2;
        internal const int Exists = 17;
        internal const int CrossDevice = 18;
        internal const int NotDirectory = 20;
        internal const int Invalid = 22;
        internal const int NoSystemCall = 38;
        internal const int NotSupported = 95;
    }

    internal static class AndroidSaveFileOperations
    {
        internal static IntPtr ResolveRenameNoReplace(int apiLevel, Func<string, IntPtr> findSymbol) =>
            apiLevel >= 30 ? findSymbol("renameat2") : IntPtr.Zero;

        internal static IAndroidSaveFileOperations CreateForPlayer(int apiLevel)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (apiLevel >= 25 && RuntimeInformation.ProcessArchitecture == Architecture.Arm64)
            {
                return new Bionic(apiLevel);
            }
#endif
            return null;
        }

#if UNITY_ANDROID && !UNITY_EDITOR
        private sealed class Bionic : IAndroidSaveFileOperations
        {
            private const string LibC = "libc.so";
            private const int CloseOnExec = 0x80000;
            // O_DIRECTORY and O_NOFOLLOW use the ARM64 UAPI values.
            private const int DirectoryOnly = 0x4000;
            private const int NoFollow = 0x8000;
            private const int PathOnly = 0x200000;
            private const int CreateExclusiveWrite = 0x00c1;
            private const int RemoveDirectoryFlag = 0x200;
            private const int WriteAndSearchAccess = 3;
            private const uint NoReplace = 1;
            private readonly bool _hasRenameNoReplace;

            internal Bionic(int apiLevel)
            {
                // In Bionic LP64, RTLD_DEFAULT is zero. Its libc remains loaded.
                _hasRenameNoReplace = ResolveRenameNoReplace(apiLevel, name => FindSymbol(IntPtr.Zero, name)) != IntPtr.Zero;
            }

            public bool HasRenameNoReplace => _hasRenameNoReplace;

            public int OpenDirectory(int parent, string name, bool pathOnly, out int descriptor) =>
                Open(parent, name, DirectoryOnly | NoFollow | CloseOnExec | (pathOnly ? PathOnly : 0), 0, out descriptor);

            public int OpenEntry(int directory, string name, out int descriptor) =>
                Open(directory, name, PathOnly | NoFollow | CloseOnExec, 0, out descriptor);

            public int GetEntry(int descriptor, out AndroidSaveEntry entry)
            {
                entry = default;
                int error = Result(FStat(descriptor, out Stat status));
                if (error != 0)
                {
                    return error;
                }

                try
                {
                    string path = "/proc/self/fdinfo/" + descriptor.ToString(CultureInfo.InvariantCulture);
                    foreach (string line in File.ReadLines(path))
                    {
                        const string Prefix = "mnt_id:";
                        if (line.StartsWith(Prefix, StringComparison.Ordinal)
                            && int.TryParse(line.Substring(Prefix.Length), NumberStyles.Integer,
                                CultureInfo.InvariantCulture, out int mount) && mount > 0)
                        {
                            entry = new AndroidSaveEntry(status.Device, status.Inode, status.Mode, mount);
                            return 0;
                        }
                    }
                }
                catch (Exception errorReadingMount) when (errorReadingMount is IOException
                    || errorReadingMount is UnauthorizedAccessException || errorReadingMount is SecurityException)
                {
                    return AndroidSaveErrno.NotSupported;
                }

                return AndroidSaveErrno.NotSupported;
            }

            public int CheckDirectoryAccess(int directory) => Result(FAccessAt(directory, ".", WriteAndSearchAccess, 0));
            public int CreateDirectory(int parent, string name) => Result(MkdirAt(parent, name, 0x1c0)); // 0700
            public int CreateFile(int directory, string name, out int descriptor) =>
                Open(directory, name, CreateExclusiveWrite | NoFollow | CloseOnExec, 0x180, out descriptor); // 0600

            public int RenameNoReplace(int directory, string source, string destination)
            {
                if (!HasRenameNoReplace)
                {
                    return AndroidSaveErrno.NoSystemCall;
                }

                return Result(RenameAt2(directory, source, directory, destination, NoReplace));
            }

            public int Rename(int directory, string source, string destination) =>
                Result(RenameAt(directory, source, directory, destination));

            public int Link(int directory, string source, string destination) =>
                Result(LinkAt(directory, source, directory, destination, 0));

            public int Unlink(int directory, string name) => Result(UnlinkAt(directory, name, 0));
            public int RemoveDirectory(int parent, string name) => Result(UnlinkAt(parent, name, RemoveDirectoryFlag));
            public int Sync(int descriptor) => Result(FSync(descriptor));
            public int Close(int descriptor) => Result(CloseFd(descriptor));

            private static int Open(int parent, string name, int flags, uint mode, out int descriptor)
            {
                descriptor = OpenAt(parent, name, flags, mode);
                return Result(descriptor);
            }

            private static int Result(int result)
            {
                if (result >= 0)
                {
                    return 0;
                }

                int error = Marshal.GetLastWin32Error();
                return error == 0 ? AndroidSaveErrno.Io : error;
            }

            // Only these fields are read. The full ARM64 Bionic stat storage is 128 bytes.
            [StructLayout(LayoutKind.Explicit, Size = 128)]
            private struct Stat
            {
                [FieldOffset(0)] internal ulong Device;
                [FieldOffset(8)] internal ulong Inode;
                [FieldOffset(16)] internal uint Mode;
            }

            [DllImport("libdl.so", EntryPoint = "dlsym", CallingConvention = CallingConvention.Cdecl)]
            private static extern IntPtr FindSymbol(IntPtr handle, string symbol);

            [DllImport(LibC, EntryPoint = "openat", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
            private static extern int OpenAt(int directory, [MarshalAs(UnmanagedType.LPUTF8Str)] string name, int flags, uint mode);

            [DllImport(LibC, EntryPoint = "fstat", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
            private static extern int FStat(int descriptor, out Stat status);

            [DllImport(LibC, EntryPoint = "faccessat", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
            private static extern int FAccessAt(int directory, string name, int mode, int flags);

            [DllImport(LibC, EntryPoint = "mkdirat", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
            private static extern int MkdirAt(int directory, string name, uint mode);

            [DllImport(LibC, EntryPoint = "renameat", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
            private static extern int RenameAt(int sourceDirectory, string source, int destinationDirectory, string destination);

            // IL2CPP preserves errno for this direct P/Invoke, but omitted it for the delegate wrapper.
            [DllImport(LibC, EntryPoint = "renameat2", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
            private static extern int RenameAt2(int sourceDirectory, string source, int destinationDirectory, string destination, uint flags);

            [DllImport(LibC, EntryPoint = "linkat", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
            private static extern int LinkAt(int sourceDirectory, string source, int destinationDirectory, string destination, int flags);

            [DllImport(LibC, EntryPoint = "unlinkat", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
            private static extern int UnlinkAt(int directory, string name, int flags);

            [DllImport(LibC, EntryPoint = "fsync", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
            private static extern int FSync(int descriptor);

            [DllImport(LibC, EntryPoint = "close", CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
            private static extern int CloseFd(int descriptor);
        }
#endif
    }
}
