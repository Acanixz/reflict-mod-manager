using Microsoft.Extensions.Logging;
using reflict_mod_manager.Helpers;
using reflict_mod_manager.Models;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Service responsible for managing game entries in the mod manager. 
    /// It provides functionality to build, save, load, and remove game entries.
    /// </summary>
    /// <param name="manifestSerializer"></param>
    /// <param name="linkService"></param>
    /// <param name="logger"></param>
    public class GameEntryService(IManifestSerializer manifestSerializer, ILinkService linkService, ILogger<GameEntryService> logger) : IGameEntryService
    {
        private const string ManifestFileName = "GameManifest.json";
        private const string VanillaProfileName = "Vanilla";

        private readonly IManifestSerializer _manifestSerializer = manifestSerializer;

        /// <summary>
        /// Game Id -> GameManifest.json path, so <see cref="FindManifestPathById"/> 
        /// doesn't read every manifest in the library on each call.
        /// </summary>
        private readonly ConcurrentDictionary<string, string> _manifestPathsById = new();

        public GameEntry BuildFromInput(GameEntryInput input)
        {
            var gameId = NewId();

            var instance = BuildInstance(gameId, new GameInstanceInput
            {
                Label = input.Label,
                InstallationPath = input.InstallationPath,
                ExecutablePath = input.ExecutablePath,
                CustomPaths = input.CustomPaths,
                ExcludedFolders = input.ExcludedFolders
            });

            var entry = new GameEntry
            {
                Id = gameId,
                Name = input.Name,
                IconPath = input.IconPath,
                ThumbnailPath = input.ThumbnailPath
            };
            entry.Instances.Add(instance);

            return entry;
        }

        public OperationResult Save(GameEntry entry)
        {
            var folderName = PathHelper.SanitizeFileName(entry.Name);
            var gameFolderPath = Path.Combine(AppPaths.GamesFolderPath, folderName);

            // Add entry ID to folder name if it collides with another game folder
            if (Directory.Exists(gameFolderPath))
            {
                folderName = $"{folderName}_{entry.Id}";
                gameFolderPath = Path.Combine(AppPaths.GamesFolderPath, folderName);
            }

            try
            {
                Directory.CreateDirectory(gameFolderPath);

                // Clone icon/thumbnail (returns relative paths, not usable right now)
                entry.IconPath = CopyAssetIntoFolder(entry.IconPath, gameFolderPath, "icon");
                entry.ThumbnailPath = CopyAssetIntoFolder(entry.ThumbnailPath, gameFolderPath, "thumbnail");
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Failed to register game '{GameName}' at {GameFolderPath}", entry.Name, gameFolderPath);
                return OperationResult.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning(ex, "Failed to register game '{GameName}' at {GameFolderPath}, access denied", entry.Name, gameFolderPath);
                return OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }

            // Resolve absolute paths
            entry.IconPath = PathHelper.ResolveAssetPath(entry.IconPath, gameFolderPath);
            entry.ThumbnailPath = PathHelper.ResolveAssetPath(entry.ThumbnailPath, gameFolderPath);

            // Write manifest file
            var manifestPath = Path.Combine(gameFolderPath, ManifestFileName);
            var result = _manifestSerializer.WriteGameManifest(manifestPath, entry);

            if (result.Success)
            {
                _manifestPathsById[entry.Id] = manifestPath;
                foreach (var instance in entry.Instances)
                    WriteProfileManifests(manifestPath, instance);

                logger.LogInformation("Registered game '{GameName}' ({GameId}) at {ManifestPath}", entry.Name, entry.Id, manifestPath);
            }
            else
                logger.LogWarning("Failed to register game '{GameName}': {ErrorMessage}", entry.Name, result.ErrorMessage);

            return result;
        }

        public List<GameEntry> LoadAll() => LoadAll(out _);

        public List<GameEntry> LoadAll(out List<ManifestIssue> failures)
        {
            var entries = new List<GameEntry>();
            failures = new List<ManifestIssue>();

            if (!Directory.Exists(AppPaths.GamesFolderPath))
                return entries;

            foreach (var manifestPath in EnumerateManifestPaths())
            {
                // Add games with valid manifests
                var entry = ReadEntry(manifestPath, out var issue);
                if (entry is not null)
                    entries.Add(entry);
                else if (issue is not null)
                    failures.Add(issue);
            }

            return entries;
        }

        public GameEntry? Load(string gameId)
        {
            var manifestPath = FindManifestPathById(gameId);
            return manifestPath is null ? null : ReadEntry(manifestPath, out _);
        }

        /// <summary>Reads one game manifest, resolving its icon/thumbnail to absolute paths.</summary>
        /// <param name="manifestPath">The manifest to read.</param>
        /// <param name="issue">Why it could not be read, when it could not. Null on success.</param>
        /// <returns>Null if the manifest is missing or malformed.</returns>
        private GameEntry? ReadEntry(string manifestPath, out ManifestIssue? issue)
        {
            var result = _manifestSerializer.ReadGameManifest(manifestPath);
            if (!result.Success || result.Value is null)
            {
                logger.LogError("Failed to read game manifest at {ManifestPath}: {ErrorMessage}", manifestPath, result.ErrorMessage);
                issue = new ManifestIssue
                {
                    ManifestPath = manifestPath,
                    ErrorType = result.ErrorType,
                    ErrorMessage = result.ErrorMessage
                };
                return null;
            }

            issue = null;
            var entry = result.Value;
            _manifestPathsById[entry.Id] = manifestPath;

            var gameFolderPath = Path.GetDirectoryName(manifestPath)!;
            entry.IconPath = PathHelper.ResolveAssetPath(entry.IconPath, gameFolderPath);
            entry.ThumbnailPath = PathHelper.ResolveAssetPath(entry.ThumbnailPath, gameFolderPath);

            return entry;
        }

        public OperationResult<GameEntry> AddInstance(string gameId, GameInstanceInput input)
        {
            // Find game manifest
            var manifestPath = FindManifestPathById(gameId);
            if (manifestPath is null)
                return OperationResult<GameEntry>.Fail(OperationErrorType.NotFound, $"No registered game with Id '{gameId}'.");

            // Ensure game manifest is valid and read it
            var readResult = _manifestSerializer.ReadGameManifest(manifestPath);
            if (!readResult.Success || readResult.Value is null)
                return OperationResult<GameEntry>.Fail(readResult.ErrorType, readResult.ErrorMessage);

            // Create new game instance
            var entry = readResult.Value;
            var instance = BuildInstance(entry.Id, input);
            entry.Instances.Add(instance);

            var writeResult = _manifestSerializer.WriteGameManifest(manifestPath, entry);
            if (writeResult.Success)
            {
                WriteProfileManifests(manifestPath, instance);
                logger.LogInformation("Added installation '{Label}' to game '{GameName}' ({GameId})", input.Label, entry.Name, entry.Id);
            }
            else
                logger.LogWarning("Failed to add installation to game '{GameName}': {ErrorMessage}", entry.Name, writeResult.ErrorMessage);

            return writeResult.Success
                ? OperationResult<GameEntry>.Ok(entry)
                : OperationResult<GameEntry>.Fail(writeResult.ErrorType, writeResult.ErrorMessage);
        }

        public OperationResult RemoveGame(string gameId)
        {
            var manifestPath = FindManifestPathById(gameId);
            if (manifestPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, $"No registered game with Id '{gameId}'.");

            var gameFolderPath = Path.GetDirectoryName(manifestPath)!;

            // The manifest goes first, so it disappears from the library even
            // if it fails halfway through deletion
            var manifestResult = linkService.DeleteFile(manifestPath);
            if (!manifestResult.Success)
            {
                logger.LogWarning("Failed to remove game {GameId}, couldn't delete its manifest: {ErrorMessage}", gameId, manifestResult.ErrorMessage);
                return manifestResult;
            }

            _manifestPathsById.TryRemove(gameId, out _);

            // Safely delete hard-links without clearing read-only attributes
            var result = linkService.DeleteDirectoryTree(gameFolderPath);
            if (result.Success)
            {
                logger.LogInformation("Removed game {GameId} and every installation under it from the library ({GameFolderPath})", gameId, gameFolderPath);
                return result;
            }

            logger.LogWarning("Removed game {GameId} from the library, but couldn't delete everything in {GameFolderPath}: {ErrorMessage}",
                gameId, gameFolderPath, result.ErrorMessage);

            return OperationResult.Fail(result.ErrorType,
                $"The game was removed from the library, but some of its files in {gameFolderPath} couldn't be deleted ({result.ErrorMessage}). " +
                "Close the program using them, then delete that folder by hand.");
        }

        public OperationResult CheckGameFolderNotInUse(string gameId)
        {
            var manifestPath = FindManifestPathById(gameId);
            if (manifestPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, $"No registered game with Id '{gameId}'.");

            var gameFolderPath = Path.GetDirectoryName(manifestPath)!;
            var probePath = $"{gameFolderPath}.in_use_check_{Guid.NewGuid():N}";

            try
            {
                Directory.Move(gameFolderPath, probePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.LogWarning("Game {GameId}'s folder {GameFolderPath} is in use, refusing to remove it: {ErrorMessage}", gameId, gameFolderPath, ex.Message);
                return OperationResult.Fail(OperationErrorType.Conflict,
                    $"A file in this game's folder in Reflict's library ({gameFolderPath}) is in use by another program, such as an " +
                    "antivirus scan, a cloud-sync client, or an Explorer or terminal window open inside it. Close it, then try again.");
            }

            // Put it back right away. Whatever opens a file in it during these few milliseconds usually lets go soon.
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    Directory.Move(probePath, gameFolderPath);
                    return OperationResult.Ok();
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    if (attempt >= RenameBackAttempts)
                    {
                        logger.LogError(ex, "Couldn't rename {ProbePath} back to {GameFolderPath}", probePath, gameFolderPath);
                        return OperationResult.Fail(OperationErrorType.IOError,
                            $"Reflict couldn't rename the folder {probePath} back to {gameFolderPath} ({ex.Message}). " +
                            "Rename it back by hand before using this game again.");
                    }

                    Thread.Sleep(RenameBackDelay);
                }
            }
        }

        private const int RenameBackAttempts = 20;
        private static readonly TimeSpan RenameBackDelay = TimeSpan.FromMilliseconds(250);

        public string? FindGameFolderPath(string gameId)
        {
            var manifestPath = FindManifestPathById(gameId);
            return manifestPath is null ? null : Path.GetDirectoryName(manifestPath);
        }
        
        public OperationResult UpdateInstance(string gameId, GameInstance instance)
        {
            // --- Validate game and instance existence ---
            var manifestPath = FindManifestPathById(gameId);
            if (manifestPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, $"No registered game with Id '{gameId}'.");

            var readResult = _manifestSerializer.ReadGameManifest(manifestPath);
            if (!readResult.Success || readResult.Value is null)
                return OperationResult.Fail(readResult.ErrorType, readResult.ErrorMessage);

            // --- Get entry and find the index of the instance to update ---
            var entry = readResult.Value;
            var index = entry.Instances.FindIndex(i => i.Id == instance.Id);
            if (index < 0)
                return OperationResult.Fail(OperationErrorType.NotFound, $"Instance '{instance.Id}' isn't registered under game '{gameId}'.");
            
            entry.Instances[index] = instance;

            // --- Update entry ---
            var writeResult = _manifestSerializer.WriteGameManifest(manifestPath, entry);
            if (writeResult.Success)
            {
                WriteProfileManifests(manifestPath, instance);
                logger.LogInformation("Updated installation {InstanceId} for game {GameId}", instance.Id, gameId);
            }
            else
                logger.LogWarning("Failed to update installation {InstanceId} for game {GameId}: {ErrorMessage}", instance.Id, gameId, writeResult.ErrorMessage);

            return writeResult;
        }

        public OperationResult UpdateConflictResolutionMode(string gameId, ConflictResolutionMode mode)
        {
            // Validate manifest exists and is readable, then update value
            var manifestPath = FindManifestPathById(gameId);
            if (manifestPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, $"No registered game with Id '{gameId}'.");

            var readResult = _manifestSerializer.ReadGameManifest(manifestPath);
            if (!readResult.Success || readResult.Value is null)
                return OperationResult.Fail(readResult.ErrorType, readResult.ErrorMessage);

            var entry = readResult.Value;
            entry.ConfResolutionMode = mode;

            // Update manifest with new conflict resolution mode
            var writeResult = _manifestSerializer.WriteGameManifest(manifestPath, entry);
            if (writeResult.Success)
                logger.LogInformation("Set conflict resolution for game {GameId} to {ConflictResolutionMode}", gameId, mode);
            else
                logger.LogWarning("Failed to set conflict resolution for game {GameId}: {ErrorMessage}", gameId, writeResult.ErrorMessage);

            return writeResult;
        }

        /// <summary>
        /// Mirrors each of the instance's profiles into its ProfileManifest.json.
        /// Must be written every time the instance updates, so the copy doesn't lag 
        /// behind GameManifest.json
        /// </summary>
        private void WriteProfileManifests(string manifestPath, GameInstance instance)
        {
            var instanceFolderPath = AppPaths.GetInstanceFolderPath(Path.GetDirectoryName(manifestPath)!, instance.Id);

            foreach (var profile in instance.Profiles)
            {
                var profileManifestPath = AppPaths.GetProfileManifestPath(AppPaths.GetProfileFolderPath(instanceFolderPath, profile.ProfileName));
                var result = _manifestSerializer.WriteProfileManifest(profileManifestPath, profile);
                if (!result.Success)
                    logger.LogWarning("Couldn't update the profile manifest of '{ProfileName}' at {ProfileManifestPath}: {ErrorMessage}",
                        profile.ProfileName, profileManifestPath, result.ErrorMessage);
            }
        }

        /// <summary>
        /// Builds a new GameInstance for <paramref name="gameId"/>, including its "Vanilla" profile.
        /// </summary>
        private static GameInstance BuildInstance(string gameId, GameInstanceInput input)
        {
            var instanceId = NewId();

            var instance = new GameInstance
            {
                Id = instanceId,
                GameId = gameId,
                Label = input.Label,
                InstallationPath = input.InstallationPath,
                ExecutablePath = input.ExecutablePath,
                CustomPaths = input.CustomPaths.ToList(),
                ExcludedFolders = input.ExcludedFolders.ToList()
            };

            instance.Profiles.Add(new Profile
            {
                ProfileName = VanillaProfileName,
                InstanceId = instanceId,
                Status = ProfileStatus.Draft
            });

            return instance;
        }

        /// <summary>
        /// Generates a random, stable identifier for a GameEntry or GameInstance.
        /// Previously used a hash from name + installation, but it would be unfeasible
        /// to confirm if the same installation from another PC is the same installation.
        /// </summary>
        private static string NewId() => Guid.NewGuid().ToString("N")[..16];

        /// <summary>
        /// Copies an asset directly into the game's folder, used for icons and thumbnails.
        /// </summary>
        /// <param name="sourcePath"></param>
        /// <param name="gameFolderPath"></param>
        /// <param name="baseFileName"></param>
        /// <returns>The path to the copied asset, or the original path if the copy failed.</returns>
        private static string CopyAssetIntoFolder(string sourcePath, string gameFolderPath, string baseFileName)
        {
            if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                return sourcePath;

            var fileName = baseFileName + Path.GetExtension(sourcePath);
            var destinationPath = Path.Combine(gameFolderPath, fileName);

            if (!PathHelper.PathsAreEqual(sourcePath, destinationPath))
                File.Copy(sourcePath, destinationPath, overwrite: true);

            return fileName;
        }

        private IEnumerable<string> EnumerateManifestPaths() =>
            Directory.EnumerateFiles(AppPaths.GamesFolderPath, ManifestFileName, SearchOption.AllDirectories);

        /// <summary>
        ///  Finds the manifest path of a registered game by its Id.
        /// </summary>
        /// <param name="id"></param>
        /// <returns>Null if no game is found, otherwise the path to the game's manifest file.</returns>
        private string? FindManifestPathById(string id)
        {
            if (string.IsNullOrEmpty(id) || !Directory.Exists(AppPaths.GamesFolderPath))
                return null;

            // Main: Use cached path if available
            if (_manifestPathsById.TryGetValue(id, out var cachedPath))
            {
                // Validate and read cached manifest
                var cachedResult = _manifestSerializer.ReadGameManifest(cachedPath);
                if (cachedResult.Success && cachedResult.Value?.Id == id)
                    return cachedPath;

                // Delete cached manifest if it's invalid
                _manifestPathsById.TryRemove(id, out _);
            }

            // Alternative: Enumerate all manifests and find the matching game Id.
            foreach (var manifestPath in EnumerateManifestPaths())
            {
                var result = _manifestSerializer.ReadGameManifest(manifestPath);
                if (!result.Success || result.Value is null)
                    continue;

                _manifestPathsById[result.Value.Id] = manifestPath;
                if (result.Value.Id == id)
                    return manifestPath;
            }

            return null;
        }
    }
}
