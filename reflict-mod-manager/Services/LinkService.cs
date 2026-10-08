using reflict_mod_manager.Models;
using System;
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

        private const int ErrorFileNotFound = 2;
        private const int ErrorPathNotFound = 3;
        private const int ErrorAccessDenied = 5;
        private const int ErrorPrivilegeNotHeld = 1314;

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
