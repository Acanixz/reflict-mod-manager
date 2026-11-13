using Microsoft.Extensions.Logging;
using reflict_mod_manager.Helpers;
using reflict_mod_manager.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// JSON-free implementation of <see cref="IPathMappingService"/>.
    /// A profile's PATHs/{VariableName} folder holds the real directory content, and the game's
    /// original external PATH becomes a symbolic link pointing at it.
    /// Re-pointing a PATH between two different profiles of the same instance (TCC III) is not ready yet,
    /// since every instance has exactly one profile ("Vanilla") for now.
    /// </summary>
    public class PathMappingService(
        IGameEntryService gameEntryService,
        ILinkService linkService,
        ILogger<PathMappingService> logger) : IPathMappingService
    {
        public List<PathMapping> SuggestPathMappings(GameInstance instance) =>
            instance.CustomPaths.Select(customPath => new PathMapping
            {
                OriginalPath = customPath,
                ProfileRelativePath = Path.Combine("PATHs", PathHelper.SanitizeFileName(customPath.VariableName)),
                LinkType = LinkType.SymbolicLink,
                Status = PathLinkStatus.NotLinked
            }).ToList();

        public Task<OperationResult> BackupAndAttachAsync(GameInstance instance, CustomPathEntry customPath) =>
            Task.Run(() => LogIfFailed(BackupAndAttach(instance, customPath), $"attach Custom PATH '{customPath.VariableName}'", instance));

        public Task<OperationResult> RelinkActiveProfileAsync(GameInstance instance, Profile profile) =>
            Task.Run(() => LogIfFailed(RelinkActiveProfile(instance, profile), $"relink the Custom PATHs of profile '{profile.ProfileName}'", instance));

        public Task<OperationResult> DetachAsync(GameInstance instance) =>
            Task.Run(() => LogIfFailed(Detach(instance), "detach the Custom PATHs", instance));

        public Task<OperationResult> ApplyModOverlayAsync(GameInstance instance, Profile profile, List<Mod> resolvedModsMostToLeastPriority) =>
            Task.Run(() => LogIfFailed(ApplyModOverlay(instance, profile, resolvedModsMostToLeastPriority), $"apply mod files to the Custom PATHs of profile '{profile.ProfileName}'", instance));

        /// <summary>Records a failed operation in the log before handing it back.</summary>
        private OperationResult LogIfFailed(OperationResult result, string operation, GameInstance instance)
        {
            if (!result.Success)
                logger.LogWarning("Failed to {Operation} for instance {InstanceId} ({ErrorType}): {ErrorMessage}",
                    operation, instance.Id, result.ErrorType, result.ErrorMessage);

            return result;
        }

        /// <summary>
        /// Takes a standalone, never-touched-again backup of <paramref name="customPath"/>'s original
        /// contents the first time this instance ever links it, seeds the active profile's own
        /// working folder from that backup, and replaces <paramref name="customPath"/> with a symlink
        /// pointing at the working folder.
        /// </summary>
        private OperationResult BackupAndAttach(GameInstance instance, CustomPathEntry customPath)
        {
            // Single-profile scope (TCC II): the instance's one-and-only profile is the attach target.
            var profile = instance.Profiles.FirstOrDefault();
            if (profile is null)
                return OperationResult.Fail(OperationErrorType.ValidationFailed, "This installation has no profile yet.");

            var gameFolderPath = gameEntryService.FindGameFolderPath(instance.GameId);
            if (gameFolderPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, "Couldn't resolve this game's folder on disk.");

            var instanceFolderPath = AppPaths.GetInstanceFolderPath(gameFolderPath, instance.Id);
            var profileFolderPath = AppPaths.GetProfileFolderPath(instanceFolderPath, profile.ProfileName);
            var backupFolderPath = AppPaths.GetPathBackupFolderPath(instanceFolderPath, customPath.VariableName);
            var mapping = FindOrCreateMapping(profile, customPath);
            var privateFolderPath = AppPaths.GetPathMappingFolderPath(profileFolderPath, customPath.VariableName);

            // Already linked and the link is correct? Nothing to do.
            if (mapping.Status == PathLinkStatus.Linked && PathHelper.IsSymbolicLink(customPath.Path))
                return OperationResult.Ok();

            try
            {
                // --- Ensure the symlink is not taken by another game ---
                var sourceResult = ResolveRealContentSource(customPath.Path, gameFolderPath, customPath.VariableName);
                if (!sourceResult.Success)
                    return sourceResult;

                var (resolvedSource, isSiblingAdoption) = sourceResult.Value;

                // is PATH in use by another instance of the same game?
                if (isSiblingAdoption)
                {
                    // --- Create the external PATH's copy based on the original contents of the backup ---
                    var siblingBackup = resolvedSource;
                    if (!Directory.Exists(privateFolderPath))
                        CopyDirectoryAtomically(siblingBackup, privateFolderPath);
                }
                else
                {
                    // --- Backup the original state of the external PATH the first time this instance ever links it ---
                    var originalContent = resolvedSource;

                    if (!Directory.Exists(backupFolderPath))
                        CopyDirectoryAtomically(originalContent, backupFolderPath);

                    // --- Already backed up, but the PATH is a real folder again, only continue if nothing will be lost ---
                    else if (originalContent is not null && !HoldsOnlyBackedUpFiles(originalContent, backupFolderPath))
                    {
                        mapping.Status = PathLinkStatus.Broken;
                        return OperationResult.Fail(OperationErrorType.Conflict,
                            $"{DescribeUnbackedFolder(customPath)} Reflict won't replace them. Please move that folder somewhere else, then try again.");
                    }

                    // Copy backup to the profile's private folder (read comment below)
                    // FIXME: always seeds from the backup - fine while `profile` can only ever be the
                    // first/only one (Vanilla), but once multi-profile creation exists this needs an
                    // "is this the first profile" check, since later profiles should start
                    // blank instead (new profile = fresh install).
                    if (!Directory.Exists(privateFolderPath))
                        CopyDirectoryAtomically(backupFolderPath, privateFolderPath);
                }

                var linkResult = ReplaceWithDirectoryLink(privateFolderPath, customPath.Path);
                if (!linkResult.Success)
                {
                    mapping.Status = PathLinkStatus.Broken;
                    return linkResult;
                }

                mapping.ProfileRelativePath = Path.GetRelativePath(profileFolderPath, privateFolderPath);
                mapping.Status = PathLinkStatus.Linked;
                instance.OriginalBackupTaken = true;

                logger.LogInformation("Attached custom PATH '{VariableName}' for instance {InstanceId} -> {PrivateFolderPath} (backup: {BackupFolderPath})",
                    customPath.VariableName, instance.Id, privateFolderPath, backupFolderPath);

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

        /// <summary>
        /// Makes sure every already-linked CustomPathEntry still points at <paramref name="profile"/>'s
        /// own private folder, re-creating the link if it's missing or points somewhere else.
        /// </summary>
        private OperationResult RelinkActiveProfile(GameInstance instance, Profile profile)
        {
            // --- Validate profile ---
            var profileFolderPath = ResolveProfileFolderPath(instance, profile);
            if (profileFolderPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, "Couldn't resolve this game's folder on disk.");

            foreach (var customPath in instance.CustomPaths)
            {
                var mapping = FindOrCreateMapping(profile, customPath);
                if (mapping.Status != PathLinkStatus.Linked)
                    // Skip non-mapped PATHs, only <see cref="BackupAndAttach"/> creates new links here
                    continue;

                var privateFolderPath = AppPaths.GetPathMappingFolderPath(profileFolderPath, customPath.VariableName);

                if (PathHelper.IsSymbolicLink(customPath.Path) &&
                    PathHelper.PathsAreEqual(PathHelper.ResolveSymbolicLinkTarget(customPath.Path) ?? "", privateFolderPath))
                    // Path is already linked correctly, skip
                    continue;

                try
                {
                    // Create source folder if it doesn't exist yet
                    if (!Directory.Exists(privateFolderPath))
                        Directory.CreateDirectory(privateFolderPath);
                }
                catch (IOException ex)
                {
                    return OperationResult.Fail(OperationErrorType.IOError, ex.Message);
                }
                catch (UnauthorizedAccessException ex)
                {
                    return OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
                }

                // Pull the lever, Kronk
                var linkResult = ReplaceWithDirectoryLink(privateFolderPath, customPath.Path);
                if (!linkResult.Success)
                {
                    // Wrong lever!
                    mapping.Status = PathLinkStatus.Broken;
                    return linkResult;
                }
            }

            return OperationResult.Ok();
        }

        /// <summary>
        /// Reverts every link this instance created,
        /// restoring each CustomPathEntry from its untouched backup.
        /// </summary>
        private OperationResult Detach(GameInstance instance)
        {
            var instanceFolderPath = ResolveInstanceFolderPath(instance);
            if (instanceFolderPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, "Couldn't resolve this game's folder on disk.");

            try
            {
                // --- Check every PATH before restoring any: one that can't be restored keeps the game as it is ---
                foreach (var customPath in instance.CustomPaths)
                {
                    var backupFolderPath = AppPaths.GetPathBackupFolderPath(instanceFolderPath, customPath.VariableName);
                    var isRealFolder = !PathHelper.IsSymbolicLink(customPath.Path) && Directory.Exists(customPath.Path);

                    // The backup can't go back over files it doesn't have, and it's deleted along with the game right after
                    if (isRealFolder && Directory.Exists(backupFolderPath) && !HoldsOnlyBackedUpFiles(customPath.Path, backupFolderPath))
                        return OperationResult.Fail(OperationErrorType.Conflict,
                            $"{DescribeUnbackedFolder(customPath)} Removing the game now would mix the backup with the current files. "
                            + "Please move that folder somewhere else, then try again.");
                }

                // --- Delete symlink and restore original contents ---
                foreach (var customPath in instance.CustomPaths)
                {
                    var backupFolderPath = AppPaths.GetPathBackupFolderPath(instanceFolderPath, customPath.VariableName);
                    var restoreResult = RestoreFromBackup(customPath.Path, backupFolderPath);
                    if (!restoreResult.Success)
                        return restoreResult;
                }
            }
            catch (IOException ex)
            {
                return OperationResult.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }

            // --- Update mapping and backup status ---
            foreach (var profile in instance.Profiles)
                foreach (var mapping in profile.PathMappings)
                    mapping.Status = PathLinkStatus.NotLinked;

            instance.OriginalBackupTaken = false;
            logger.LogInformation("Detached every custom PATH for instance {InstanceId}", instance.Id);

            return OperationResult.Ok();
        }

        /// <summary>
        /// Reapplies mod files to the profile's CustomPathEntries without destroying the player data.
        /// </summary>
        private OperationResult ApplyModOverlay(GameInstance instance, Profile profile, List<Mod> resolvedModsMostToLeastPriority)
        {
            var profileFolderPath = ResolveProfileFolderPath(instance, profile);
            if (profileFolderPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, "Couldn't resolve this game's folder on disk.");

            try
            {
                foreach (var customPath in instance.CustomPaths)
                {
                    var privateFolderPath = AppPaths.GetPathMappingFolderPath(profileFolderPath, customPath.VariableName);
                    if (!Directory.Exists(privateFolderPath))
                        // Not attached yet - BackupAndAttachAsync runs before this and creates it.
                        continue;

                    var previouslyOwnedPaths = profile.ModManagedPathFiles.GetValueOrDefault(customPath.VariableName) ?? [];
                    var newlyOwnedPaths = new List<string>();
                    var overlaid = false;

                    try
                    {
                        var result = OverlayModFiles(customPath, privateFolderPath, previouslyOwnedPaths, newlyOwnedPaths, resolvedModsMostToLeastPriority);
                        if (!result.Success)
                            return result;

                        overlaid = true;
                    }
                    finally
                    {
                        // A failure midway leaves some of the previous and some of the new mod files in place.
                        // Both stay listed, so the next compile deletes them instead of leaving them mixed up.
                        profile.ModManagedPathFiles[customPath.VariableName] = overlaid
                            ? newlyOwnedPaths
                            : previouslyOwnedPaths.Union(newlyOwnedPaths, StringComparer.OrdinalIgnoreCase).ToList();
                    }
                }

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

        /// <summary>
        /// Deletes the files a previous compilation placed in a Custom PATH's folder 
        /// on the mods' behalf, then hard-links the resolved mods' files for that PATH.
        /// Each file linked is added to <paramref name="newlyOwnedPaths"/>.
        /// </summary>
        private OperationResult OverlayModFiles(CustomPathEntry customPath, string privateFolderPath, List<string> previouslyOwnedPaths,
            List<string> newlyOwnedPaths, List<Mod> resolvedModsMostToLeastPriority)
        {
            // --- Remove previous mod owned files ---
            // They're hard links to the mod library, so a read-only one is deleted as is.
            foreach (var relativePath in previouslyOwnedPaths)
            {
                var deleteResult = linkService.DeleteFile(Path.Combine(privateFolderPath, relativePath));
                if (!deleteResult.Success)
                    return deleteResult;
            }

            // --- Add new mod files, lowest priority first so the highest priority one wins ---
            foreach (var mod in Enumerable.Reverse(resolvedModsMostToLeastPriority))
            {
                foreach (var modFile in mod.Files.Where(f => string.Equals(f.Target, customPath.VariableName, StringComparison.OrdinalIgnoreCase)))
                {
                    var destinationFilePath = Path.Combine(privateFolderPath, modFile.RelativePath);

                    // Relative path must not escape the custom PATH's folder
                    if (!PathHelper.IsPathInsideDirectory(destinationFilePath, privateFolderPath))
                        return OperationResult.Fail(OperationErrorType.ValidationFailed,
                            $"Mod '{mod.Name}' declares a file path that escapes Custom PATH '{customPath.VariableName}': {modFile.RelativePath}");

                    var sourceFilePath = Path.Combine(mod.InstalledPath, modFile.Target, modFile.RelativePath);

                    // --- Create file hardlink (overwrite if it already exists) ---
                    var deleteResult = linkService.DeleteFile(destinationFilePath);
                    if (!deleteResult.Success)
                        return deleteResult;

                    var linkResult = linkService.CreateHardLink(sourceFilePath, destinationFilePath);
                    if (!linkResult.Success)
                        return linkResult;

                    newlyOwnedPaths.Add(modFile.RelativePath);
                }
            }

            return OperationResult.Ok();
        }

        /// <summary>
        /// Finds the real directory that should seed <paramref name="path"/>: itself if it's a real
        /// directory; if it's a Reflict-made symlink into a sibling instance of this same game, that
        /// sibling's <c>PATHsBackup</c> (shared pre-Reflict state, never its drifted working copy),
        /// with <c>IsSiblingAdoption</c> true; if it's a symlink into a different game, fails with
        /// <c>Conflict</c> instead of stealing it. Null <c>Source</c> just means nothing's there.
        /// </summary>
        private OperationResult<(string? Source, bool IsSiblingAdoption)> ResolveRealContentSource(string path, string gameFolderPath, string variableName)
        {
            // Exit 1: A real directory, not a symlink
            if (!PathHelper.IsSymbolicLink(path))
                return OperationResult<(string?, bool)>.Ok((Directory.Exists(path) ? path : null, false));

            // Exit 2: Symlink, but nothing's there, treat as empty source
            var target = PathHelper.ResolveSymbolicLinkTarget(path);
            if (target is null || !Directory.Exists(target))
                return OperationResult<(string?, bool)>.Ok((null, false));

            // Exit 3: Symlink points outside of the game's folder
            if (!PathHelper.IsPathInsideDirectory(target, gameFolderPath))
                return OperationResult<(string?, bool)>.Fail(OperationErrorType.Conflict,
                    $"'{path}' is already managed by Reflict for a different game. Remove it from that game first, or pick a different folder.");

            // Exit 4: Symlink points to an invalid game instance folder
            var siblingInstanceId = ExtractInstanceIdUnderGameFolder(gameFolderPath, target);
            if (siblingInstanceId is null)
                return OperationResult<(string?, bool)>.Ok((null, true));

            // Exit 5: Symlink points to a valid sibling instance of the same game, adopt its backup if it exists
            var siblingBackupPath = AppPaths.GetPathBackupFolderPath(AppPaths.GetInstanceFolderPath(gameFolderPath, siblingInstanceId), variableName);
            return OperationResult<(string?, bool)>.Ok((Directory.Exists(siblingBackupPath) ? siblingBackupPath : null, true));
        }

        /// <summary>Reads the {InstanceId} segment out of a path shaped like gameFolderPath/Instances/{InstanceId}/...</summary>
        private static string? ExtractInstanceIdUnderGameFolder(string gameFolderPath, string pathUnderGameFolder)
        {
            var relativePath = Path.GetRelativePath(gameFolderPath, pathUnderGameFolder);
            var segments = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return segments.Length >= 2 && segments[0] == "Instances" ? segments[1] : null;
        }

        private string? ResolveInstanceFolderPath(GameInstance instance)
        {
            var gameFolderPath = gameEntryService.FindGameFolderPath(instance.GameId);
            return gameFolderPath is null ? null : AppPaths.GetInstanceFolderPath(gameFolderPath, instance.Id);
        }

        private string? ResolveProfileFolderPath(GameInstance instance, Profile profile)
        {
            var instanceFolderPath = ResolveInstanceFolderPath(instance);
            return instanceFolderPath is null ? null : AppPaths.GetProfileFolderPath(instanceFolderPath, profile.ProfileName);
        }

        private static PathMapping FindOrCreateMapping(Profile profile, CustomPathEntry customPath)
        {
            var mapping = profile.PathMappings.FirstOrDefault(m => m.OriginalPath.VariableName == customPath.VariableName);
            if (mapping is not null)
                return mapping;

            mapping = new PathMapping
            {
                OriginalPath = customPath,
                ProfileRelativePath = Path.Combine("PATHs", PathHelper.SanitizeFileName(customPath.VariableName)),
                LinkType = LinkType.SymbolicLink,
                Status = PathLinkStatus.NotLinked
            };
            profile.PathMappings.Add(mapping);
            return mapping;
        }

        /// <summary>
        /// Turns the PATH into a real folder and restores the backup contents
        /// </summary>
        private OperationResult RestoreFromBackup(string path, string backupFolderPath)
        {
            var hasBackup = Directory.Exists(backupFolderPath);

            // --- Exit 1: PATH is a real folder ---
            if (!PathHelper.IsSymbolicLink(path))
            {
                if (hasBackup && Directory.Exists(path))
                    CopyMissingFiles(backupFolderPath, path);
                else if (hasBackup)
                    CopyDirectoryAtomically(backupFolderPath, path);

                return OperationResult.Ok();
            }

            // Copy backup nearby to take the place of the symlink if it exists
            var stagingPath = hasBackup ? CopyDirectoryToStaging(backupFolderPath, path) : null;
    
            var removeResult = linkService.RemoveLink(path);
            if (!removeResult.Success)
            {
                // --- Exit 2: PATH is a symlink that couldn't be removed ---
                if (stagingPath is not null)
                    linkService.DeleteDirectoryTree(stagingPath);

                return removeResult;
            }

            // --- Exit 3: Symlink removed, the staged backup (if any) takes its place ---
            if (stagingPath is not null)
                MoveStagedDirectory(stagingPath, path);

            return OperationResult.Ok();
        }

        /// <summary>Suffix of the temporary folders copies are made in, before being renamed into place.</summary>
        private const string StagingSuffix = ".reflict_partial_";

        /// <summary>
        /// Atomically copies <paramref name="sourceDirectoryPath"/> to <paramref name="destinationDirectoryPath"/>, 
        /// creates an empty folder if there's no source.
        /// </summary>
        private void CopyDirectoryAtomically(string? sourceDirectoryPath, string destinationDirectoryPath)
        {
            if (sourceDirectoryPath is null)
            {
                // Create an empty directory if source is null (no backup, no adoption, nothing to copy).
                Directory.CreateDirectory(destinationDirectoryPath);
                return;
            }

            MoveStagedDirectory(CopyDirectoryToStaging(sourceDirectoryPath, destinationDirectoryPath), destinationDirectoryPath);
        }

        /// <summary>
        /// Copies a directory into a new temporary folder next to 
        /// <paramref name="destinationDirectoryPath"/>
        /// </summary>
        /// <returns>The temporary folder, for <see cref="MoveStagedDirectory"/> to rename into place.</returns>
        private string CopyDirectoryToStaging(string sourceDirectoryPath, string destinationDirectoryPath)
        {
            // Remove separator to avoid using the path itself instead of its parent
            destinationDirectoryPath = destinationDirectoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            var parentPath = Path.GetDirectoryName(destinationDirectoryPath);
            // --- Delete leftover staging folders from previous failed attempts, if any ---
            if (parentPath is not null && Directory.Exists(parentPath))
            {
                foreach (var leftoverPath in Directory.EnumerateDirectories(parentPath, Path.GetFileName(destinationDirectoryPath) + StagingSuffix + "*"))
                    linkService.DeleteDirectoryTree(leftoverPath);
            }

            // --- Create staging folder and copy the source into it ---
            var stagingPath = $"{destinationDirectoryPath}{StagingSuffix}{Guid.NewGuid():N}";
            try
            {
                PathHelper.CopyDirectoryRecursive(sourceDirectoryPath, stagingPath);
                return stagingPath;
            }
            catch
            {
                linkService.DeleteDirectoryTree(stagingPath);
                throw;
            }
        }

        /// <summary>Renames a finished copy into place, deleting it if that fails.</summary>
        private void MoveStagedDirectory(string stagingPath, string destinationDirectoryPath)
        {
            try
            {
                Directory.Move(stagingPath, destinationDirectoryPath);
            }
            catch
            {
                linkService.DeleteDirectoryTree(stagingPath);
                throw;
            }
        }

        /// <summary>Copies the files of <paramref name="sourceDirectoryPath"/> that 
        /// <paramref name="destinationDirectoryPath"/> doesn't have.</summary>
        private static void CopyMissingFiles(string sourceDirectoryPath, string destinationDirectoryPath)
        {
            // Create subdirectories
            foreach (var subDirectoryPath in Directory.EnumerateDirectories(sourceDirectoryPath, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(destinationDirectoryPath, Path.GetRelativePath(sourceDirectoryPath, subDirectoryPath)));

            // Copy files, no overwrite
            foreach (var filePath in Directory.EnumerateFiles(sourceDirectoryPath, "*", SearchOption.AllDirectories))
            {
                var destinationFilePath = Path.Combine(destinationDirectoryPath, Path.GetRelativePath(sourceDirectoryPath, filePath));
                if (!File.Exists(destinationFilePath))
                    File.Copy(filePath, destinationFilePath);
            }
        }

        /// <summary>
        /// Whether every file in <paramref name="folderPath"/> is also in 
        /// <paramref name="backupFolderPath"/>
        /// </summary>
        private static bool HoldsOnlyBackedUpFiles(string folderPath, string backupFolderPath)
        {
            foreach (var filePath in Directory.EnumerateFiles(folderPath, "*", SearchOption.AllDirectories))
            {
                var file = new FileInfo(filePath);
                var backupFile = new FileInfo(Path.Combine(backupFolderPath, Path.GetRelativePath(folderPath, filePath)));

                // Exit 1: File doesn't exist or data doesn't match
                if (!backupFile.Exists || backupFile.Length != file.Length)
                    return false;

                // Exit 2: Write times don't match
                // NOTE: FAT32 and exFAT store write times in 2 second steps
                if ((backupFile.LastWriteTimeUtc - file.LastWriteTimeUtc).Duration() > TimeSpan.FromSeconds(2))
                    return false;
            }

            // Exit 3: Every file matches
            return true;
        }

        private static string DescribeUnbackedFolder(CustomPathEntry customPath) =>
            $"The Custom PATH '{customPath.VariableName}' ({customPath.Path}) is a regular folder again, and it has files that " +
            "aren't in Reflict's backup of it (saves made while playing outside Reflict, for example).";

        private const int MaxFileOperationRetries = 5;
        private static readonly TimeSpan FileOperationRetryDelay = TimeSpan.FromMilliseconds(250);

        /// <summary>
        /// Clears whatever sits at <paramref name="linkPath"/> and replaces it with a directory
        /// symlink to <paramref name="targetPath"/> (retries if needed).
        /// </summary>
        private OperationResult ReplaceWithDirectoryLink(string targetPath, string linkPath)
        {
            var lastFailure = OperationResult.Fail(OperationErrorType.IOError, "Unknown error.");

            for (var attempt = 1; attempt <= MaxFileOperationRetries; attempt++)
            {
                try
                {
                    // Read-only entries are deleted as they are, without clearing their attribute.
                    var clearResult = OperationResult.Ok();
                    if (PathHelper.IsSymbolicLink(linkPath))
                        linkService.RemoveLink(linkPath);
                    else if (Directory.Exists(linkPath))
                        clearResult = linkService.DeleteDirectoryTree(linkPath);

                    var linkResult = clearResult.Success ? linkService.CreateDirectoryLink(targetPath, linkPath) : clearResult;
                    if (linkResult.Success)
                        return linkResult;

                    lastFailure = linkResult;
                }
                catch (IOException ex)
                {
                    lastFailure = OperationResult.Fail(OperationErrorType.IOError, ex.Message);
                }
                catch (UnauthorizedAccessException ex)
                {
                    lastFailure = OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
                }

                if (attempt < MaxFileOperationRetries)
                    Thread.Sleep(FileOperationRetryDelay);
            }

            return lastFailure;
        }
    }
}
