using Microsoft.Extensions.Logging;
using reflict_mod_manager.Helpers;
using reflict_mod_manager.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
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
        ILogger<CompilationService> logger) : ICompilationService
    {
        public Task<CompilationResult> CompileAsync(CompilationRequest request) => Task.Run(() => CompileAndLog(request));

        /// <summary>Compiles and records the outcome in the log, whether it succeeded or not.</summary>
        private CompilationResult CompileAndLog(CompilationRequest request)
        {
            var stopwatch = Stopwatch.StartNew();
            var result = Compile(request);
            LogCompilation(request, result, stopwatch.Elapsed);
            return result;
        }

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

            var instanceFolderPath = AppPaths.GetInstanceFolderPath(gameFolderPath, instance.Id);
            var profileFolderPath = AppPaths.GetProfileFolderPath(instanceFolderPath, profile.ProfileName);
            var gameInstallationPath = AppPaths.GetGameInstallationFolderPath(profileFolderPath);

            // --- Refuse compilation if a process is running from the folder ---
            var runningExecutables = GameLauncher.FindProcessesRunningFrom(gameInstallationPath);
            if (runningExecutables.Count > 0)
                return CompilationResult.Fail(OperationErrorType.Conflict,
                    $"{request.Game.Name} is still running from this profile ({string.Join(", ", runningExecutables.Distinct(StringComparer.OrdinalIgnoreCase))}). " +
                    "Close it, then try again.");

            WarnAboutUnresolvedModTargets(request);

            // --- Detect conflicts between enabled mods, and either block or resolve them according to the profile's settings ---
            var conflicts = conflictDetectionService.DetectConflicts(request.ResolvedMods);
            if (conflicts.Count > 0 && request.Game.ConfResolutionMode == ConflictResolutionMode.Blocked)
            {
                return CompilationResult.Fail(OperationErrorType.Conflict,
                    $"{conflicts.Count} file(s) are claimed by more than one enabled mod. Disable or remove one of them, then try again.",
                    conflicts);
            }

            foreach (var conflict in conflicts)
                conflict.Resolved = request.Game.ConfResolutionMode == ConflictResolutionMode.PriorityOrder;

            // --- Build staging folder first, swap once everything is ready or discard if necessary ---
            var stagingPath = Path.Combine(profileFolderPath, $"GameInstallation.staging_{Guid.NewGuid():N}");

            OperationResult linkResult;
            try
            {
                CleanUpOrphanedBuildFolders(profileFolderPath);

                linkResult = LinkInstallationFiles(instance, stagingPath);
                if (linkResult.Success)
                    linkResult = LinkResolvedMods(request.ResolvedMods, stagingPath);
            }
            catch (IOException ex)
            {
                linkResult = OperationResult.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                linkResult = OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }

            if (!linkResult.Success)
            {
                TryDeleteDirectory(stagingPath);
                return CompilationResult.Fail(linkResult.ErrorType, "Failed to link installation files, make sure " +
                    $"the game is not running and no other process is accessing its files. Error: {linkResult.ErrorMessage}", conflicts);
            }

            var promoteResult = PromoteStagingDirectory(stagingPath, gameInstallationPath);
            if (!promoteResult.Success)
            {
                TryDeleteDirectory(stagingPath);

                return CompilationResult.Fail(promoteResult.ErrorType,
                    $"{promoteResult.ErrorMessage} Make sure {request.Game.Name} isn't still running, " +
                    "and that no antivirus or cloud-sync tool is scanning its folder, then try again.", conflicts);
            }

            // --- Linking OK, update the profile and return the result ---
            // Persisting it (and its ProfileManifest.json) is up to the caller, after the Custom PATH steps.
            profile.Status = ProfileStatus.Compiled;
            profile.LastCompiledAt = DateTime.UtcNow;
            profile.Conflicts = conflicts;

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
                    var deleteResult = linkService.DeleteFile(destinationFilePath);
                    if (!deleteResult.Success)
                        return deleteResult;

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
        /// Writes compilation results to the log
        /// </summary>
        private void LogCompilation(CompilationRequest request, CompilationResult result, TimeSpan elapsed)
        {
            // Get mod names for logging
            var modNames = new Dictionary<string, string>();
            foreach (var mod in request.ResolvedMods)
                modNames.TryAdd(mod.ModId, $"{mod.Name} {mod.Version}");

            // Write report to log
            var report = new StringBuilder();
            report.AppendLine($"Compilation {(result.Success ? "succeeded" : "failed")} after {elapsed.TotalSeconds:0.00} s");
            report.AppendLine($"  Game: {request.Game.Name} ({request.Game.Id}), conflict resolution: {request.Game.ConfResolutionMode}");
            report.AppendLine($"  Installation: {(string.IsNullOrWhiteSpace(request.Instance.Label) ? "(no label)" : request.Instance.Label)} " +
                              $"({request.Instance.Id}) at {request.Instance.InstallationPath}");
            report.AppendLine($"  Profile: {request.Profile.ProfileName}");

            if (request.ResolvedMods.Count == 0)
                report.AppendLine("  Mods applied: none");
            else
            {
                report.AppendLine($"  Mods applied, highest priority first ({request.ResolvedMods.Count}):");
                for (var i = 0; i < request.ResolvedMods.Count; i++)
                    report.AppendLine($"    {i + 1}. {modNames[request.ResolvedMods[i].ModId]} ({request.ResolvedMods[i].ModId})");
            }

            if (result.Conflicts.Count > 0)
            {
                report.AppendLine($"  Conflicts ({result.Conflicts.Count}):");
                foreach (var conflict in result.Conflicts)
                {
                    // ConflictingModIds follows the load order, so the first one is the highest priority.
                    var claimants = string.Join(", ", conflict.ConflictingModIds.Select(id => modNames.GetValueOrDefault(id, id)));
                    var resolution = conflict.Resolved
                        ? $"resolved by priority order, {modNames.GetValueOrDefault(conflict.ConflictingModIds[0], conflict.ConflictingModIds[0])} wins"
                        : "unresolved, compilation blocked!";
                    report.AppendLine($"    {conflict.RelativeFilePath}: {claimants} ({resolution})");
                }
            }
            else if (result.Success)
                report.AppendLine("  Conflicts: none");

            report.Append(result.Success
                ? $"  Output: {result.GameInstallationPath}"
                : $"  Error ({result.ErrorType}): {result.ErrorMessage}");

            if (result.Success)
                logger.LogInformation("{CompilationReport}", report.ToString());
            else
                logger.LogWarning("{CompilationReport}", report.ToString());
        }

        /// <summary>
        /// Promotes a staging folder to the final GameInstallation folder.
        /// </summary>
        private OperationResult PromoteStagingDirectory(string stagingPath, string finalPath)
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
        private void CleanUpOrphanedBuildFolders(string profileFolderPath)
        {
            if (!Directory.Exists(profileFolderPath))
                return;

            // Enumerates staging and previous folder, then lists them for deletion
            var orphanPaths = Directory.EnumerateDirectories(profileFolderPath, "GameInstallation.staging_*")
                .Concat(Directory.EnumerateDirectories(profileFolderPath, "GameInstallation.previous_*"))
                .ToList();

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
        /// Tries to delete a build folder, with a few retries and safe hard-link deletion.
        /// </summary>
        private void TryDeleteDirectory(string path)
        {
            var result = OperationResult.Ok();

            for (var attempt = 1; attempt <= MaxFileOperationRetries; attempt++)
            {
                result = linkService.DeleteDirectoryTree(path);
                if (result.Success)
                    return;

                if (attempt < MaxFileOperationRetries)
                    Thread.Sleep(FileOperationRetryDelay);
            }

            logger.LogWarning("Couldn't delete the build folder {Path}, the next compilation will try again: {ErrorMessage}", path, result.ErrorMessage);
        }
    }
}
