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
            Task.Run(() => BackupAndAttach(instance, customPath));

        public Task<OperationResult> RelinkActiveProfileAsync(GameInstance instance, Profile profile) =>
            Task.Run(() => RelinkActiveProfile(instance, profile));

        public Task<OperationResult> DetachAsync(GameInstance instance) =>
            Task.Run(() => Detach(instance));

        public Task<OperationResult> ApplyModOverlayAsync(GameInstance instance, Profile profile, List<Mod> resolvedModsMostToLeastPriority) =>
            Task.Run(() => ApplyModOverlay(instance, profile, resolvedModsMostToLeastPriority));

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

                if (isSiblingAdoption)
                {
                    // --- Create the external PATH's copy based on the original contents of the backup ---
                    var siblingBackup = resolvedSource;
                    if (!Directory.Exists(privateFolderPath))
                    {
                        if (siblingBackup is not null)
                            PathHelper.CopyDirectoryRecursive(siblingBackup, privateFolderPath);
                        else
                            Directory.CreateDirectory(privateFolderPath);
                    }
                }
                else
                {
                    // --- Backup the original state of the external PATH the first time this instance ever links it ---
                    var originalContent = resolvedSource;
                    if (!Directory.Exists(backupFolderPath))
                    {
                        if (originalContent is not null)
                            PathHelper.CopyDirectoryRecursive(originalContent, backupFolderPath);
                        else
                            Directory.CreateDirectory(backupFolderPath);
                    }

                    // Copy backup to the profile's private folder (read comment below)
                    // FIXME: always seeds from the backup - fine while `profile` can only ever be the
                    // first/only one (Vanilla), but once multi-profile creation exists this needs an
                    // "is this the first profile" check, since later profiles should start
                    // blank instead (new profile = fresh install).
                    if (!Directory.Exists(privateFolderPath))
                        PathHelper.CopyDirectoryRecursive(backupFolderPath, privateFolderPath);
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

            foreach (var customPath in instance.CustomPaths)
            {
                var backupFolderPath = AppPaths.GetPathBackupFolderPath(instanceFolderPath, customPath.VariableName);

                try
                {
                    // --- Delete symlink and restore original contents ---
                    if (PathHelper.IsSymbolicLink(customPath.Path))
                        linkService.RemoveLink(customPath.Path);

                    if (Directory.Exists(backupFolderPath) && !Directory.Exists(customPath.Path))
                        PathHelper.CopyDirectoryRecursive(backupFolderPath, customPath.Path);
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
                        continue; // Not attached yet - BackupAndAttachAsync runs before this and creates it.

                    if (profile.ModManagedPathFiles.TryGetValue(customPath.VariableName, out var previouslyOwnedPaths))
                    {
                        // --- Remove previous mod owned files ---
                        foreach (var relativePath in previouslyOwnedPaths)
                        {
                            var filePath = Path.Combine(privateFolderPath, relativePath);
                            if (File.Exists(filePath))
                                File.Delete(filePath);
                        }
                    }

                    var newlyOwnedPaths = new List<string>();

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
                            if (File.Exists(destinationFilePath))
                                File.Delete(destinationFilePath);

                            var linkResult = linkService.CreateHardLink(sourceFilePath, destinationFilePath);
                            if (!linkResult.Success)
                                return linkResult;

                            newlyOwnedPaths.Add(modFile.RelativePath);
                        }
                    }

                    // Update list of mod-managed files for this CustomPathEntry
                    profile.ModManagedPathFiles[customPath.VariableName] = newlyOwnedPaths;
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
        /// Clears the read-only attribute from every file before deleting it.
        /// </summary>
        private static void ClearReadOnlyAndDelete(string path)
        {
            foreach (var filePath in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                var attributes = File.GetAttributes(filePath);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(filePath, attributes & ~FileAttributes.ReadOnly);
            }

            Directory.Delete(path, recursive: true);
        }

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
                    if (PathHelper.IsSymbolicLink(linkPath))
                        linkService.RemoveLink(linkPath);
                    else if (Directory.Exists(linkPath))
                        ClearReadOnlyAndDelete(linkPath);

                    var linkResult = linkService.CreateDirectoryLink(targetPath, linkPath);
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
