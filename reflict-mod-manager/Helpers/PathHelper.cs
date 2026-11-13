using System;
using System.IO;
using System.Linq;
using System.Text;

namespace reflict_mod_manager.Helpers
{
    /// <summary>
    /// Utility methods for working with file and directory paths.
    /// </summary>
    public static class PathHelper
    {
        /// <summary>Checks whether <paramref name="filePath"/> lives inside <paramref name="directoryPath"/>.</summary>
        public static bool IsPathInsideDirectory(string filePath, string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || string.IsNullOrWhiteSpace(directoryPath))
                return false;

            var normalizedDir = Path.GetFullPath(directoryPath)
                .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            var normalizedFile = Path.GetFullPath(filePath);

            return normalizedFile.StartsWith(normalizedDir, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Checks whether two paths point at the same location, ignoring case and trailing separators.</summary>
        public static bool PathsAreEqual(string pathA, string pathB)
        {
            var normA = Path.GetFullPath(pathA).TrimEnd(Path.DirectorySeparatorChar);
            var normB = Path.GetFullPath(pathB).TrimEnd(Path.DirectorySeparatorChar);
            return string.Equals(normA, normB, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Checks whether two paths are the same, or one of them contains the other.</summary>
        public static bool PathsOverlap(string pathA, string pathB) =>
            PathsAreEqual(pathA, pathB) || IsPathInsideDirectory(pathA, pathB) || IsPathInsideDirectory(pathB, pathA);

        /// <summary>Checks whether <paramref name="path"/> is the root of a volume, e.g. "C:\" or "\\server\share".</summary>
        public static bool IsVolumeRoot(string path)
        {
            var fullPath = Path.GetFullPath(path);
            var root = Path.GetPathRoot(fullPath);
            return !string.IsNullOrEmpty(root) && PathsAreEqual(fullPath, root);
        }

        /// <summary>
        /// Resolves an asset path stored in a manifest (relative to the folder containing that
        /// manifest) into an absolute path. Leaves already-rooted paths and empty values untouched.
        /// </summary>
        public static string ResolveAssetPath(string assetPath, string baseFolderPath)
        {
            if (string.IsNullOrWhiteSpace(assetPath) || Path.IsPathRooted(assetPath))
                return assetPath;

            return Path.Combine(baseFolderPath, assetPath);
        }

        /// <summary>Replaces characters that are illegal in file/directory names with an underscore.</summary>
        public static string SanitizeFileName(string name)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            var sanitized = new StringBuilder(name.Length);
            foreach (var c in name)
                sanitized.Append(invalidChars.Contains(c) ? '_' : c);

            return sanitized.ToString().Trim();
        }

        /// <summary>Recursively copies a directory's contents, including empty subdirectories.</summary>
        public static void CopyDirectoryRecursive(string sourceDirectoryPath, string destinationDirectoryPath)
        {
            Directory.CreateDirectory(destinationDirectoryPath);

            foreach (var subDirectoryPath in Directory.EnumerateDirectories(sourceDirectoryPath, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(destinationDirectoryPath, Path.GetRelativePath(sourceDirectoryPath, subDirectoryPath)));

            foreach (var filePath in Directory.EnumerateFiles(sourceDirectoryPath, "*", SearchOption.AllDirectories))
                File.Copy(filePath, Path.Combine(destinationDirectoryPath, Path.GetRelativePath(sourceDirectoryPath, filePath)), overwrite: true);
        }

        /// <summary>Checks whether <paramref name="path"/> is a directory symbolic link (reparse point).</summary>
        public static bool IsSymbolicLink(string path) =>
            Directory.Exists(path) && (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

        /// <summary>Resolves a directory symlink's immediate target, or null if it isn't one.</summary>
        public static string? ResolveSymbolicLinkTarget(string linkPath) =>
            Directory.ResolveLinkTarget(linkPath, returnFinalTarget: false)?.FullName;
    }
}
