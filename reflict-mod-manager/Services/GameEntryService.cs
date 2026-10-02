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
            var id = GameEntry.GenerateId(input.Name, input.InstallationPath);

            var entry = new GameEntry
            {
                Id = id,
                Name = input.Name,
                IconPath = input.IconPath,
                ThumbnailPath = input.ThumbnailPath,
                InstallationPath = input.InstallationPath,
                ExecutablePath = input.ExecutablePath,
                CustomPaths = input.CustomPaths.ToList(),
                ExcludedFolders = input.ExcludedFolders.ToList()
            };

            // TODO: Implement setup screen to capture game's initial state into the Vanilla profile.
            entry.Profiles.Add(new Profile
            {
                ProfileName = VanillaProfileName,
                GameId = id,
                Status = ProfileStatus.Draft
            });

            return entry;
        }

        public OperationResult Save(GameEntry entry)
        {
            if (FindManifestPathById(entry.Id) is { } existingManifestPath)
            {
                return OperationResult.Fail(OperationErrorType.Conflict,
                    $"A game with the same name and installation path is already registered ({existingManifestPath}).");
            }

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

        public OperationResult RemoveGame(string gameId)
        {
            var manifestPath = FindManifestPathById(gameId);
            if (manifestPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, $"No registered game with Id '{gameId}'.");

            var gameFolderPath = Path.GetDirectoryName(manifestPath)!;
            try
            {
                Directory.Delete(gameFolderPath, recursive: true);
                logger.LogInformation("Removed game {GameId} from the library ({GameFolderPath})", gameId, gameFolderPath);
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
