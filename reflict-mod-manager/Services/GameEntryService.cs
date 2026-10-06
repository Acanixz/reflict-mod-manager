using Microsoft.Extensions.Logging;
using reflict_mod_manager.Helpers;
using reflict_mod_manager.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Service responsible for managing game entries in the mod manager. 
    /// It provides functionality to build, save, load, and remove game entries.
    /// </summary>
    /// <param name="manifestSerializer"></param>
    /// <param name="logger"></param>
    public class GameEntryService(IManifestSerializer manifestSerializer, ILogger<GameEntryService> logger) : IGameEntryService
    {
        private const string ManifestFileName = "GameManifest.json";
        private const string VanillaProfileName = "Vanilla";

        private readonly IManifestSerializer _manifestSerializer = manifestSerializer;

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

            Directory.CreateDirectory(gameFolderPath);

            // Clone icon/thumbnail (returns relative paths, not usable right now)
            entry.IconPath = CopyAssetIntoFolder(entry.IconPath, gameFolderPath, "icon");
            entry.ThumbnailPath = CopyAssetIntoFolder(entry.ThumbnailPath, gameFolderPath, "thumbnail");

            // Resolve absolute paths
            entry.IconPath = PathHelper.ResolveAssetPath(entry.IconPath, gameFolderPath);
            entry.ThumbnailPath = PathHelper.ResolveAssetPath(entry.ThumbnailPath, gameFolderPath);

            // Write manifest file
            var manifestPath = Path.Combine(gameFolderPath, ManifestFileName);
            var result = _manifestSerializer.WriteGameManifest(manifestPath, entry);

            if (result.Success)
                logger.LogInformation("Registered game '{GameName}' ({GameId}) at {ManifestPath}", entry.Name, entry.Id, manifestPath);
            else
                logger.LogWarning("Failed to register game '{GameName}': {ErrorMessage}", entry.Name, result.ErrorMessage);

            return result;
        }

        public List<GameEntry> LoadAll()
        {
            var entries = new List<GameEntry>();

            if (!Directory.Exists(AppPaths.GamesFolderPath))
                return entries;

            foreach (var manifestPath in EnumerateManifestPaths())
            {
                var result = _manifestSerializer.ReadGameManifest(manifestPath);
                if (!result.Success || result.Value is null)
                {
                    logger.LogError("Failed to read game manifest at {ManifestPath}: {ErrorMessage}", manifestPath, result.ErrorMessage);
                    continue; // Skip malformed/unreadable manifest
                }

                var entry = result.Value;
                var gameFolderPath = Path.GetDirectoryName(manifestPath)!;
                entry.IconPath = PathHelper.ResolveAssetPath(entry.IconPath, gameFolderPath);
                entry.ThumbnailPath = PathHelper.ResolveAssetPath(entry.ThumbnailPath, gameFolderPath);

                entries.Add(entry);
            }

            return entries;
        }

        public OperationResult<GameEntry> AddInstance(string gameId, GameInstanceInput input)
        {
            var manifestPath = FindManifestPathById(gameId);
            if (manifestPath is null)
                return OperationResult<GameEntry>.Fail(OperationErrorType.NotFound, $"No registered game with Id '{gameId}'.");

            var readResult = _manifestSerializer.ReadGameManifest(manifestPath);
            if (!readResult.Success || readResult.Value is null)
                return OperationResult<GameEntry>.Fail(readResult.ErrorType, readResult.ErrorMessage);

            var entry = readResult.Value;
            entry.Instances.Add(BuildInstance(entry.Id, input));

            var writeResult = _manifestSerializer.WriteGameManifest(manifestPath, entry);
            if (writeResult.Success)
                logger.LogInformation("Added installation '{Label}' to game '{GameName}' ({GameId})", input.Label, entry.Name, entry.Id);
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
            try
            {
                Directory.Delete(gameFolderPath, recursive: true);
                logger.LogInformation("Removed game {GameId} and every installation under it from the library ({GameFolderPath})", gameId, gameFolderPath);
                return OperationResult.Ok();
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Failed to remove game {GameId}, is any program using the folder?", gameId);
                return OperationResult.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning(ex, "Failed to remove game {GameId}, access denied", gameId);
                return OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }
        }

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
                logger.LogInformation("Updated installation {InstanceId} for game {GameId}", instance.Id, gameId);
            else
                logger.LogWarning("Failed to update installation {InstanceId} for game {GameId}: {ErrorMessage}", instance.Id, gameId, writeResult.ErrorMessage);

            return writeResult;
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

            foreach (var manifestPath in EnumerateManifestPaths())
            {
                var result = _manifestSerializer.ReadGameManifest(manifestPath);
                if (result.Success && result.Value?.Id == id)
                    return manifestPath;
            }

            return null;
        }
    }
}
