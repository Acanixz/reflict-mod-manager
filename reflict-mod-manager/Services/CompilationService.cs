using Microsoft.Extensions.Logging;
using reflict_mod_manager.Helpers;
using reflict_mod_manager.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
            var stagingPath = Path.Combine(profileFolderPath, $"GameInstallation.staging_{Guid.NewGuid():N}");

            var linkResult = LinkInstallationFiles(instance, stagingPath);
            if (linkResult.Success)
                linkResult = LinkResolvedMods(request.ResolvedMods, stagingPath);

            if (!linkResult.Success)
            {
                TryDeleteDirectory(stagingPath);
                return CompilationResult.Fail(linkResult.ErrorType, linkResult.ErrorMessage);
            }

            var promoteResult = PromoteStagingDirectory(stagingPath, gameInstallationPath);
            if (!promoteResult.Success)
            {
                TryDeleteDirectory(stagingPath);
                return CompilationResult.Fail(promoteResult.ErrorType, promoteResult.ErrorMessage);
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
        /// priority mod's link is the last one written and therefore wins any shared file.
        /// </summary>
        private OperationResult LinkResolvedMods(List<Mod> resolvedModsMostToLeastPriority, string destinationRoot)
        {
            foreach (var mod in Enumerable.Reverse(resolvedModsMostToLeastPriority))
            {
                foreach (var modFile in mod.Files)
                {
                    var destinationFilePath = Path.Combine(destinationRoot, modFile.RelativePath);

                    // A mod's own RelativePath is untrusted input, unlike the game's real files above.
                    if (!PathHelper.IsPathInsideDirectory(destinationFilePath, destinationRoot))
                        return OperationResult.Fail(OperationErrorType.ValidationFailed,
                            $"Mod '{mod.Name}' declares a file path that escapes the installation folder: {modFile.RelativePath}");

                    var sourceFilePath = Path.Combine(mod.InstalledPath, modFile.RelativePath);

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
        /// Promotes a staging folder to the final GameInstallation folder.
        /// </summary>
        private static OperationResult PromoteStagingDirectory(string stagingPath, string finalPath)
        {
            try
            {
                // Path 1: First compilation, no previous build to back up.
                if (!Directory.Exists(finalPath))
                {
                    Directory.Move(stagingPath, finalPath);
                    return OperationResult.Ok();
                }

                // Path 2: There is a previous build, try to promote the new one.
                var previousBuildPath = $"{finalPath}.previous_{Guid.NewGuid():N}";
                Directory.Move(finalPath, previousBuildPath);
                try
                {
                    Directory.Move(stagingPath, finalPath);
                }
                catch
                {
                    // Error promoting the new build, restore the previous one.
                    Directory.Move(previousBuildPath, finalPath);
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

        private static void TryDeleteDirectory(string path)
        {
            try
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, recursive: true);
            }
            catch (IOException)
            {
                // Best-effort cleanup, a leftover staging/backup folder doesn't corrupt anything.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }
}
