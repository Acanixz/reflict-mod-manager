using Microsoft.Win32.SafeHandles;
using reflict_mod_manager.Models;
using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;

namespace reflict_mod_manager.Services
{
    /// <summary>JSON-free implementation of <see cref="ILinkService"/>, backed by Win32 hard links
    /// (no managed API exists for these) and the BCL's cross-platform symbolic link support.</summary>
    public class LinkService : ILinkService
    {
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateHardLinkW(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFileW(string lpFileName, uint dwDesiredAccess, FileShare dwShareMode,
            IntPtr lpSecurityAttributes, FileMode dwCreationDisposition, uint dwFlagsAndAttributes, IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetFileInformationByHandle(SafeFileHandle hFile, int fileInformationClass, ref uint lpFileInformation, uint dwBufferSize);

        private const int ErrorFileNotFound = 2;
        private const int ErrorPathNotFound = 3;
        private const int ErrorAccessDenied = 5;
        private const int ErrorInvalidFunction = 1;
        private const int ErrorNotSupported = 50;
        private const int ErrorInvalidParameter = 87;
        private const int ErrorPrivilegeNotHeld = 1314;

        private const uint DeleteAccess = 0x00010000;
        private const uint FileFlagOpenReparsePoint = 0x00200000;
        private const uint FileFlagBackupSemantics = 0x02000000; // Required to open a directory handle

        private const int FileDispositionInfoClass = 4;
        private const int FileDispositionInfoExClass = 21;
        private const uint FileDispositionFlagDelete = 0x1;
        private const uint FileDispositionFlagPosixSemantics = 0x2; // Name disappears on close, even if someone else holds the file open
        private const uint FileDispositionFlagIgnoreReadOnlyAttribute = 0x10; // Windows 10 1809+

        public OperationResult CreateHardLink(string sourceFilePath, string linkFilePath)
        {
            if (!File.Exists(sourceFilePath))
                return OperationResult.Fail(OperationErrorType.NotFound, $"Source file not found: {sourceFilePath}");

            var linkDirectory = Path.GetDirectoryName(linkFilePath);
            if (!string.IsNullOrEmpty(linkDirectory))
                Directory.CreateDirectory(linkDirectory);

            // Extend paths for Win32 API calls to avoid MAX_PATH limitations.
            var extendedSourcePath = ToExtendedLengthPath(sourceFilePath);
            var extendedLinkPath = ToExtendedLengthPath(linkFilePath);

            if (CreateHardLinkW(extendedLinkPath, extendedSourcePath, IntPtr.Zero))
                return OperationResult.Ok();

            var win32Error = Marshal.GetLastWin32Error();
            return OperationResult.Fail(MapWin32Error(win32Error),
                $"Failed to hard link '{sourceFilePath}' -> '{linkFilePath}' (Win32 error {win32Error}).");
        }

        /// <summary>
        /// Prefixes an absolute so raw Win32 calls can exceed MAX_PATH unconditionally.
        /// </summary>
        private static string ToExtendedLengthPath(string path)
        {
            // Get absolute path first
            var fullPath = Path.GetFullPath(path);

            // --- Return extended-length path ---
            if (fullPath.StartsWith(@"\\?\", StringComparison.Ordinal))
                return fullPath;

            return fullPath.StartsWith(@"\\", StringComparison.Ordinal)
                ? @"\\?\UNC\" + fullPath[2..]
                : @"\\?\" + fullPath;
        }

        public OperationResult CreateDirectoryLink(string sourceDirectoryPath, string linkDirectoryPath)
        {
            if (!Directory.Exists(sourceDirectoryPath))
                return OperationResult.Fail(OperationErrorType.NotFound, $"Source directory not found: {sourceDirectoryPath}");

            // Remove the ending slash to prevent accidentally creating a normal directory instead of a symlink
            linkDirectoryPath = linkDirectoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            var parentDirectory = Path.GetDirectoryName(linkDirectoryPath);
            if (!string.IsNullOrEmpty(parentDirectory))
                Directory.CreateDirectory(parentDirectory);

            try
            {
                Directory.CreateSymbolicLink(linkDirectoryPath, sourceDirectoryPath);
                return OperationResult.Ok();
            }
            catch (IOException ex)
            {
                return OperationResult.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }
        }

        public OperationResult RemoveLink(string linkPath)
        {
            try
            {
                if (File.Exists(linkPath))
                {
                    File.Delete(linkPath);
                    return OperationResult.Ok();
                }

                if (Directory.Exists(linkPath))
                {
                    // Non-recursive: on a reparse point this removes just the link, never the target's contents.
                    Directory.Delete(linkPath, recursive: false);
                    return OperationResult.Ok();
                }

                return OperationResult.Fail(OperationErrorType.NotFound, $"Link not found: {linkPath}");
            }
            catch (IOException ex)
            {
                return OperationResult.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }
        }

        public OperationResult DeleteFile(string filePath) =>
            File.Exists(filePath) ? DeleteEntry(filePath, isDirectory: false) : OperationResult.Ok();

        public OperationResult DeleteDirectoryTree(string directoryPath)
        {
            if (!Directory.Exists(directoryPath))
                return OperationResult.Ok();

            try
            {
                return DeleteTree(new DirectoryInfo(directoryPath));
            }
            catch (IOException ex)
            {
                return OperationResult.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }
        }

        private static readonly EnumerationOptions AllEntries = new()
        {
            AttributesToSkip = 0, // Hidden/system files (desktop.ini, thumbs.db...) block the folder's deletion too
            RecurseSubdirectories = false,
            IgnoreInaccessible = false
        };

        /// <summary>Depth-first: empties each folder before deleting it, stopping at the first failure.</summary>
        private static OperationResult DeleteTree(DirectoryInfo directory)
        {
            // A directory link's contents belong to its target, so only the link itself is removed.
            if ((directory.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                foreach (var entry in directory.EnumerateFileSystemInfos("*", AllEntries))
                {
                    var result = entry is DirectoryInfo subdirectory && (entry.Attributes & FileAttributes.ReparsePoint) == 0
                        ? DeleteTree(subdirectory)
                        : DeleteEntry(entry.FullName, isDirectory: entry is DirectoryInfo);

                    if (!result.Success)
                        return result;
                }
            }

            return DeleteEntry(directory.FullName, isDirectory: true);
        }

        /// <summary>
        /// Deletes one file, empty folder or link through its handle, asking NTFS to ignore the
        /// read-only attribute instead of clearing it first (which would clear it on every other
        /// hard link to the same file).
        /// </summary>
        private static OperationResult DeleteEntry(string path, bool isDirectory)
        {
            // Never follow a link: delete the link itself, not what it points at.
            var flags = FileFlagOpenReparsePoint | (isDirectory ? FileFlagBackupSemantics : 0);

            using var handle = CreateFileW(ToExtendedLengthPath(path), DeleteAccess, FileShare.ReadWrite | FileShare.Delete,
                IntPtr.Zero, FileMode.Open, flags, IntPtr.Zero);

            if (handle.IsInvalid)
            {
                var openError = Marshal.GetLastWin32Error();
                return openError is ErrorFileNotFound or ErrorPathNotFound
                    ? OperationResult.Ok() // Already gone
                    : DeleteFailure(path, openError);
            }

            var disposition = FileDispositionFlagDelete | FileDispositionFlagPosixSemantics | FileDispositionFlagIgnoreReadOnlyAttribute;
            if (SetFileInformationByHandle(handle, FileDispositionInfoExClass, ref disposition, sizeof(uint)))
                return OperationResult.Ok();

            var error = Marshal.GetLastWin32Error();

            // File systems without the extended flags (FAT32/exFAT, older Windows builds) still get a
            // regular delete. It fails on read-only entries instead of clearing their attribute.
            if (error is ErrorInvalidParameter or ErrorNotSupported or ErrorInvalidFunction)
            {
                uint deleteFile = 1;
                if (SetFileInformationByHandle(handle, FileDispositionInfoClass, ref deleteFile, sizeof(uint)))
                    return OperationResult.Ok();

                error = Marshal.GetLastWin32Error();
            }

            return DeleteFailure(path, error);
        }

        private static OperationResult DeleteFailure(string path, int win32Error) =>
            OperationResult.Fail(MapWin32Error(win32Error),
                $"Failed to delete '{path}': {new Win32Exception(win32Error).Message} (Win32 error {win32Error}).");

        public bool IsSameVolume(string pathA, string pathB)
        {
            var rootA = Path.GetPathRoot(Path.GetFullPath(pathA));
            var rootB = Path.GetPathRoot(Path.GetFullPath(pathB));
            return string.Equals(rootA, rootB, StringComparison.OrdinalIgnoreCase);
        }

        public bool HasSymlinkPrivilege()
        {
            var probeLinkPath = Path.Combine(Path.GetTempPath(), $"reflict_symlink_probe_{Guid.NewGuid():N}");

            try
            {
                Directory.CreateSymbolicLink(probeLinkPath, Path.GetTempPath());
                Directory.Delete(probeLinkPath, recursive: false);
                return true;
            }
            catch (IOException)
            {
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static OperationErrorType MapWin32Error(int win32Error) => win32Error switch
        {
            ErrorFileNotFound or ErrorPathNotFound => OperationErrorType.NotFound,
            ErrorAccessDenied or ErrorPrivilegeNotHeld => OperationErrorType.PermissionDenied,
            _ => OperationErrorType.IOError
        };
    }
}
