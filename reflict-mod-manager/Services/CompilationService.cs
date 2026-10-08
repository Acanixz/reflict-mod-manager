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
    /// JSON-free implementation of <see cref="ICompilationService"/>.
    /// Scoped for TCC II to a single ("Vanilla") profile per instance;
    /// Profile-switching planned to TCC III.
    /// </summary>
    public class CompilationService(
        IGameEntryService gameEntryService,
        ILinkService linkService,
        IConflictDetectionService conflictDetectionService,
        IManifestSerializer manifestSerializer,
        ILogger<CompilationService> logger) : ICompilationService
    {
        private const string ProfileManifestFileName = "ProfileManifest.json";

        public Task<CompilationResult> CompileAsync(CompilationRequest request) => Task.Run(() => Compile(request));

        private CompilationResult Compile(CompilationRequest request)
        {
            var instance = request.Instance;
            var profile = request.Profile;

            // --- Validate the request and the instance's installation folder. ---
            if (!Directory.Exists(instance.InstallationPath))
                return CompilationResult.Fail(OperationErrorType.NotFound,
                    $"Installation folder not found: {instance.InstallationPath}");

            var gameFolderPath = gameEntryService.FindGameFolderPath(request.Game.Id);
            if (gameFolderPath is null)
                return CompilationResult.Fail(OperationErrorType.NotFound,
                    $"Game '{request.Game.Id}' isn't registered.");

            if (!linkService.IsSameVolume(instance.InstallationPath, gameFolderPath))
                return CompilationResult.Fail(OperationErrorType.ValidationFailed,
                    "The game installation and Reflict's library are on different volumes. Hard links can't cross volumes!");

            WarnAboutUnresolvedModTargets(request);

            // --- Detect conflicts between enabled mods, and either block or resolve them according to the profile's settings ---
            var conflicts = conflictDetectionService.DetectConflicts(request.ResolvedMods);
            if (conflicts.Count > 0 && request.Game.ConfResolutionMode == ConflictResolutionMode.Blocked)
            {
                return CompilationResult.Fail(OperationErrorType.Conflict,
                    $"{conflicts.Count} file(s) are claimed by more than one enabled mod. Disable or remove one of them, then try again.");
            }

            foreach (var conflict in conflicts)
                conflict.Resolved = request.Game.ConfResolutionMode == ConflictResolutionMode.PriorityOrder;

            var instanceFolderPath = AppPaths.GetInstanceFolderPath(gameFolderPath, instance.Id);
            var profileFolderPath = AppPaths.GetProfileFolderPath(instanceFolderPath, profile.ProfileName);
            var gameInstallationPath = AppPaths.GetGameInstallationFolderPath(profileFolderPath);

            // --- Build staging folder first, swap once everything is ready or discard if necessary ---
            CleanUpOrphanedBuildFolders(profileFolderPath);
            var stagingPath = Path.Combine(profileFolderPath, $"GameInstallation.staging_{Guid.NewGuid():N}");

            var linkResult = LinkInstallationFiles(instance, stagingPath);
            if (linkResult.Success)
                linkResult = LinkResolvedMods(request.ResolvedMods, stagingPath);

            if (!linkResult.Success)
            {
                TryDeleteDirectory(stagingPath);
                return CompilationResult.Fail(linkResult.ErrorType, "Failed to link installation files, make sure " +
                    $"the game is not running and no other process is accessing its files. Error: {linkResult.ErrorMessage}");
            }

            var promoteResult = PromoteStagingDirectory(stagingPath, gameInstallationPath);
            if (!promoteResult.Success)
            {
                TryDeleteDirectory(stagingPath);

                // A denied rename here is almost always another process (the game itself, an
                // antivirus scan, a cloud-sync client...) transiently holding the folder open -
                // the retries in PromoteStagingDirectory already absorb the common, short-lived
                // case, so if it still failed, point the player at the likely cause instead of
                // surfacing the bare Win32 exception text.
                var errorMessage = promoteResult.ErrorType == OperationErrorType.PermissionDenied
                    ? $"{promoteResult.ErrorMessage} Make sure {request.Game.Name} isn't still running, " +
                      "and that no antivirus or cloud-sync tool is scanning its folder, then try again."
                    : promoteResult.ErrorMessage;

                return CompilationResult.Fail(promoteResult.ErrorType, errorMessage);
            }

            // --- Linking OK, update the profile manifest and return the result ---
            manifestSerializer.WriteProfileManifest(Path.Combine(profileFolderPath, ProfileManifestFileName), profile);

            profile.Status = ProfileStatus.Compiled;
            profile.LastCompiledAt = DateTime.UtcNow;
            profile.Conflicts.AddRange(conflicts);

            logger.LogInformation("Compiled profile '{ProfileName}' for instance {InstanceId} into {GameInstallationPath}",
                profile.ProfileName, instance.Id, gameInstallationPath);

            return CompilationResult.Ok(gameInstallationPath, conflicts);
        }

        /// <summary>Hard-links every file under the instance's InstallationPath, skipping declared ExcludedFolders.</summary>
        private OperationResult LinkInstallationFiles(GameInstance instance, string destinationRoot)
        {
            var excludedFolderPaths = instance.ExcludedFolders.Select(f => f.FullPath).ToList();

            foreach (var sourceFilePath in Directory.EnumerateFiles(instance.InstallationPath, "*", SearchOption.AllDirectories))
            {
                // Ignore files inside excluded folders
                if (excludedFolderPaths.Any(excludedPath => PathHelper.IsPathInsideDirectory(sourceFilePath, excludedPath)))
                    continue;

                var relativePath = Path.GetRelativePath(instance.InstallationPath, sourceFilePath);
                var destinationFilePath = Path.Combine(destinationRoot, relativePath);

                var result = linkService.CreateHardLink(sourceFilePath, destinationFilePath);
                if (!result.Success)
                    return result;
            }

            return OperationResult.Ok();
        }

        /// <summary>
        /// Overlays resolved mods on top of the base game, lowest priority is linked first, so a higher
        /// priority mod's link is the last one written and therefore wins any shared file. Only files
        /// targeting GameInstallation are handled here - a mod's Custom-PATH-targeted files are
        /// overlaid separately by <see cref="IPathMappingService.ApplyModOverlayAsync"/>.
        /// </summary>
        private OperationResult LinkResolvedMods(List<Mod> resolvedModsMostToLeastPriority, string destinationRoot)
        {
            foreach (var mod in Enumerable.Reverse(resolvedModsMostToLeastPriority))
            {
                foreach (var modFile in mod.Files.Where(f => string.Equals(f.Target, ModFile.GameInstallationTarget, StringComparison.OrdinalIgnoreCase)))
                {
                    var destinationFilePath = Path.Combine(destinationRoot, modFile.RelativePath);

                    // A mod's own RelativePath is untrusted input, unlike the game's real files above.
                    if (!PathHelper.IsPathInsideDirectory(destinationFilePath, destinationRoot))
                        return OperationResult.Fail(OperationErrorType.ValidationFailed,
                            $"Mod '{mod.Name}' declares a file path that escapes the installation folder: {modFile.RelativePath}");

                    var sourceFilePath = Path.Combine(mod.InstalledPath, modFile.Target, modFile.RelativePath);

                    // Overwrites a lower-priority mod's (or the base game's) link to the same relative path.
                    if (File.Exists(destinationFilePath))
                        File.Delete(destinationFilePath);

                    var result = linkService.CreateHardLink(sourceFilePath, destinationFilePath);
                    if (!result.Success)
                        return result;
                }
            }

            return OperationResult.Ok();
        }

        /// <summary>
        /// Logs a warning for any resolved mod file whose Target is neither GameInstallation nor one of
        /// this instance's declared Custom PATHs, since it has nowhere to go.
        /// </summary>
        private void WarnAboutUnresolvedModTargets(CompilationRequest request)
        {
            var validTargets = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ModFile.GameInstallationTarget };
            foreach (var customPath in request.Instance.CustomPaths)
                validTargets.Add(customPath.VariableName);

            foreach (var mod in request.ResolvedMods)
            {
                foreach (var target in mod.Files.Select(f => f.Target).Distinct().Where(t => !validTargets.Contains(t)))
                    logger.LogWarning(
                        "Mod '{ModName}' targets '{Target}', which isn't GameInstallation or a Custom PATH declared on this instance - its files for that target weren't linked anywhere.",
                        mod.Name, target);
            }
        }

        /// <summary>
        /// Promotes a staging folder to the final GameInstallation folder.
        /// </summary>
        private static OperationResult PromoteStagingDirectory(string stagingPath, string finalPath)
        {
            try
            {
                // Path 1: First compilation, no previous build to back up.
                if (!Directory.Exists(finalPath))
                {
                    MoveDirectoryWithRetry(stagingPath, finalPath);
                    return OperationResult.Ok();
                }

                // Path 2: There is a previous build, try to promote the new one.
                var previousBuildPath = $"{finalPath}.previous_{Guid.NewGuid():N}";
                MoveDirectoryWithRetry(finalPath, previousBuildPath);
                try
                {
                    MoveDirectoryWithRetry(stagingPath, finalPath);
                }
                catch
                {
                    // Error promoting the new build, restore the previous one.
                    MoveDirectoryWithRetry(previousBuildPath, finalPath);
                    throw;
                }

                // Erase previous build now that the new one is promoted.
                TryDeleteDirectory(previousBuildPath);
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

        /// <summary>Removes any staging/backup folder left behind by an earlier, interrupted compile.</summary>
        private static void CleanUpOrphanedBuildFolders(string profileFolderPath)
        {
            if (!Directory.Exists(profileFolderPath))
                return;

            var orphanPaths = Directory.EnumerateDirectories(profileFolderPath, "GameInstallation.staging_*")
                .Concat(Directory.EnumerateDirectories(profileFolderPath, "GameInstallation.previous_*"));

            foreach (var orphanPath in orphanPaths)
                TryDeleteDirectory(orphanPath);
        }

        private const int MaxFileOperationRetries = 5;
        private static readonly TimeSpan FileOperationRetryDelay = TimeSpan.FromMilliseconds(250);

        /// <summary>
        /// Renames a directory, retrying a few times on a short delay first.
        /// Prevents transient locks from causing compilation errors.
        /// </summary>
        private static void MoveDirectoryWithRetry(string sourcePath, string destinationPath)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    Directory.Move(sourcePath, destinationPath);
                    return;
                }
                catch (Exception ex) when (attempt < MaxFileOperationRetries && ex is IOException or UnauthorizedAccessException)
                {
                    Thread.Sleep(FileOperationRetryDelay);
                }
            }
        }

        /// <summary>
        /// Attempts to delete a directory, retrying a few times on a short delay first.
        /// Failure is logged but not fatal.
        /// </summary>
        /// <param name="path"></param>
        private static void TryDeleteDirectory(string path)
        {
            for (var attempt = 1; attempt <= MaxFileOperationRetries; attempt++)
            {
                try
                {
                    if (!Directory.Exists(path))
                        return;

                    ClearReadOnlyAttributes(path);
                    Directory.Delete(path, recursive: true);
                    return;
                }
                catch (IOException) when (attempt < MaxFileOperationRetries)
                {
                    Thread.Sleep(FileOperationRetryDelay);
                }
                catch (UnauthorizedAccessException) when (attempt < MaxFileOperationRetries)
                {
                    Thread.Sleep(FileOperationRetryDelay);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }

        /// <summary>
        /// Clears the read-only attribute from every file under <paramref name="path"/>. Hard-linked
        /// files share the same on-disk attributes as their source, so a game installed from
        /// read-only physical media can leave every linked copy read-only too - and a recursive
        /// Directory.Delete throws UnauthorizedAccessException the moment it meets one.
        /// </summary>
        private static void ClearReadOnlyAttributes(string path)
        {
            foreach (var filePath in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                var attributes = File.GetAttributes(filePath);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(filePath, attributes & ~FileAttributes.ReadOnly);
            }
        }
    }
}
