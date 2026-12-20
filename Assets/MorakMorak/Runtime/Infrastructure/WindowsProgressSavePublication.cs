using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using MorakMorak.Contracts;

namespace MorakMorak.Infrastructure
{
    // Implementations advertise only filesystem operations whose guarantees they can provide.
    // File paths supplied by the store are in the same validated owner directory.
    public interface IProgressSaveFilePublication
    {
        StorageGuarantees GetCapabilities(string directory);
        void MoveNew(string temporary, string current);
        void ReplaceExisting(string temporary, string current, string backup);
    }

    internal sealed class WindowsProgressSavePublication : IProgressSaveFilePublication
    {
        public StorageGuarantees GetCapabilities(string directory)
        {
            if (Environment.OSVersion.Platform != PlatformID.Win32NT)
            {
                return StorageGuarantees.None;
            }

            string root = Path.GetPathRoot(directory);
            // Skip UNC/device paths and filesystems outside the local NTFS contract.
            if (root == null || root.Length != 3 || root[1] != ':')
            {
                return StorageGuarantees.None;
            }

            var drive = new DriveInfo(root);
            if (drive.DriveType != DriveType.Fixed || !string.Equals(drive.DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase))
            {
                return StorageGuarantees.None;
            }

            // A mounted volume or junction could invalidate the drive capability.
            for (var part = new DirectoryInfo(directory); part != null; part = part.Parent)
            {
                try
                {
                    const FileAttributes exclusion = FileAttributes.ReparsePoint | FileAttributes.Device;
                    var attributes = File.GetAttributes(part.FullName);
                    if ((attributes & exclusion) != 0 || (attributes & FileAttributes.Directory) == 0)
                    {
                        return StorageGuarantees.None;
                    }
                }
                catch (IOException error) when (error is FileNotFoundException || error is DirectoryNotFoundException)
                {
                    // The caller can query capabilities before the owner directory is created.
                }
            }

            return StorageGuarantees.AtomicCreate | StorageGuarantees.AtomicReplaceWithBackup | StorageGuarantees.AtomicRepairPreservingBackup;
        }

        public void MoveNew(string temporary, string current)
        {
            // No replace-existing or copy-allowed flags.
            if (!MoveFileExW(temporary, current, 0))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        public void ReplaceExisting(string temporary, string current, string backup)
        {
            if (!ReplaceFileW(current, temporary, backup, 0, IntPtr.Zero, IntPtr.Zero))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool MoveFileExW(string source, string destination, uint flags);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ReplaceFileW(string current, string temporary, string backup, uint flags, IntPtr exclude, IntPtr reserved);
    }
}
