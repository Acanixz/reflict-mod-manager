using reflict_mod_manager.Models;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Wraps hard link / symbolic link creation for the compilation pipeline. Not implemented yet.
    /// Scoped for TCC II alongside <see cref="ICompilationService"/> (single-profile compilation);
    /// profile-switching support is TCC III.
    /// </summary>
    public interface ILinkService
    {
        OperationResult CreateHardLink(string sourceFilePath, string linkFilePath);
        OperationResult CreateDirectoryLink(string sourceDirectoryPath, string linkDirectoryPath);
        OperationResult RemoveLink(string linkPath);

        /// <summary>Hard links cannot cross volumes, so it must be checked before attempting one.</summary>
        bool IsSameVolume(string pathA, string pathB);

        /// <summary>Can the current process/user can create symbolic links on this machine?</summary>
        bool HasSymlinkPrivilege();
    }
}
