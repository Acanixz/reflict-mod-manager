using reflict_mod_manager.Models;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Wraps hard link / symbolic link creation for the compilation pipeline.
    /// Scoped for TCC II alongside <see cref="ICompilationService"/> (single-profile compilation);
    /// profile-switching support is TCC III.
    /// </summary>
    public interface ILinkService
    {
        OperationResult CreateHardLink(string sourceFilePath, string linkFilePath);
        OperationResult CreateDirectoryLink(string sourceDirectoryPath, string linkDirectoryPath);
        OperationResult RemoveLink(string linkPath);

        /// <summary>
        /// Deletes a file (usually one hard link among several) even if it's read-only, without
        /// changing its attributes. 
        /// NOTE: Hard links share their attributes with every other name of the
        /// same file, so clearing a read-only flag would also clear it on the base game's original.
        /// </summary>
        OperationResult DeleteFile(string filePath);

        /// <summary>
        /// Deletes a folder and everything inside it the same way as <see cref="DeleteFile"/>.
        /// Directory links found inside are removed as links, never followed.
        /// </summary>
        OperationResult DeleteDirectoryTree(string directoryPath);

        /// <summary>Hard links cannot cross volumes, so it must be checked before attempting one.</summary>
        bool IsSameVolume(string pathA, string pathB);

        /// <summary>Can the current process/user can create symbolic links on this machine?</summary>
        bool HasSymlinkPrivilege();
    }
}
