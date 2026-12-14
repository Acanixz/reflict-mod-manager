using Microsoft.Extensions.Logging;
using reflict_mod_manager.Helpers;
using reflict_mod_manager.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// JSON-free implementation of <see cref="IModLibraryService"/>.
    /// Scoped for TCC II to importing a mod from an already-unpacked local folder;
    /// extracting mods packaged as .zip is TCC III.
    /// A mod's source folder is expected to hold, alongside an optional ModManifest.json, one
    /// subfolder per destination its files belong to: "GameInstallation" for the compiled install, or
    /// a name matching a CustomPathEntry.VariableName (e.g. "Documents") for files that belong in a
    /// Custom PATH instead. Files sitting loose at the source root aren't imported.
    /// </summary>
    public class ModLibraryService(
        IGameEntryService gameEntryService,
        IManifestSerializer manifestSerializer,
        ILinkService linkService,
        ILogger<ModLibraryService> logger) : IModLibraryService
    {
        private const string ManifestFileName = "ModManifest.json";

        public Task<OperationResult<Mod>> ImportModAsync(string gameId, string sourcePath) =>
            Task.Run(() =>
            {
                var result = ImportMod(gameId, sourcePath);
                if (!result.Success)
                    logger.LogWarning("Failed to import a mod from {SourcePath} for game {GameId} ({ErrorType}): {ErrorMessage}",
                        sourcePath, gameId, result.ErrorType, result.ErrorMessage);

                return result;
            });

        private OperationResult<Mod> ImportMod(string gameId, string sourcePath)
        {
            if (!Directory.Exists(sourcePath))
                return OperationResult<Mod>.Fail(OperationErrorType.NotFound, $"Mod folder not found: {sourcePath}");

            var gameFolderPath = gameEntryService.FindGameFolderPath(gameId);
            if (gameFolderPath is null)
                return OperationResult<Mod>.Fail(OperationErrorType.NotFound, $"No registered game with Id '{gameId}'.");

            var (name, version, author, dependencies) = ReadSourceMetadata(Path.Combine(sourcePath, ManifestFileName), sourcePath);

            var modId = ComputeModId(name, author, version);
            var modFolderName = $"{PathHelper.SanitizeFileName(name)}_{PathHelper.SanitizeFileName(version)}_{modId}";
            var destinationPath = Path.Combine(AppPaths.GetModsFolderPath(gameFolderPath), modFolderName);

            // The source must never contain (or be contained by) where it's about to be copied.
            // Picking something like C:\ or Reflict's own install folder as the source would otherwise
            // make the copy below feed into itself.
            if (PathHelper.PathsAreEqual(sourcePath, destinationPath) ||
                PathHelper.IsPathInsideDirectory(destinationPath, sourcePath) ||
                PathHelper.IsPathInsideDirectory(sourcePath, destinationPath))
            {
                return OperationResult<Mod>.Fail(OperationErrorType.ValidationFailed,
                    "That folder contains (or is inside) Reflict's own mod library path. Pick a folder outside of Reflict's install directory.");
            }

            try
            {
                PathHelper.CopyDirectoryRecursive(sourcePath, destinationPath);

                var files = ScanTargetedFiles(destinationPath, out var looseRootFileCount);
                // --- No files found ---
                if (files.Count == 0)
                {
                    TryDeleteImportedFolder(destinationPath);

                    var hint = looseRootFileCount > 0
                        ? $" Found {looseRootFileCount} file(s) directly in the mod's folder - move them into a 'GameInstallation' subfolder (or one named after a Custom PATH, e.g. 'Documents') first."
                        : "";
                    return OperationResult<Mod>.Fail(OperationErrorType.ValidationFailed, $"No files found to import for mod '{name}'.{hint}");
                }

                var mod = new Mod
                {
                    ModId = modId,
                    Name = name,
                    Version = version,
                    Author = author,
                    TargetGameId = gameId,
                    InstalledPath = destinationPath,
                    Dependencies = dependencies,
                    Files = files
                };

                var manifestDestinationPath = Path.Combine(destinationPath, ManifestFileName);
                var writeResult = manifestSerializer.WriteModManifest(manifestDestinationPath, mod);
                if (!writeResult.Success)
                    return OperationResult<Mod>.Fail(writeResult.ErrorType, writeResult.ErrorMessage);

                logger.LogInformation("Imported mod '{ModName}' ({ModId}) for game {GameId} from {SourcePath}",
                    name, modId, gameId, sourcePath);

                return OperationResult<Mod>.Ok(mod);
            }
            catch (IOException ex)
            {
                return OperationResult<Mod>.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return OperationResult<Mod>.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }
        }

        public OperationResult RemoveMod(string gameId, string modId)
        {
            // Find game
            var gameFolderPath = gameEntryService.FindGameFolderPath(gameId);
            if (gameFolderPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, $"No registered game with Id '{gameId}'.");

            // Find mod for specified game
            var modFolderPath = FindModFolderPath(gameFolderPath, modId);
            if (modFolderPath is null)
                return OperationResult.Fail(OperationErrorType.NotFound, $"No mod with Id '{modId}' for this game.");

            // Delete mod folder and all its contents
            var result = linkService.DeleteDirectoryTree(modFolderPath);
            if (result.Success)
                logger.LogInformation("Removed mod {ModId} from game {GameId}", modId, gameId);
            else
                logger.LogWarning("Failed to remove mod {ModId} from game {GameId}: {ErrorMessage}", modId, gameId, result.ErrorMessage);

            return result;
        }

        public List<Mod> ListModsForGame(string gameId) => ListModsForGame(gameId, out _);

        public List<Mod> ListModsForGame(string gameId, out List<ManifestIssue> failures)
        {
            var mods = new List<Mod>();
            failures = new List<ManifestIssue>();

            var gameFolderPath = gameEntryService.FindGameFolderPath(gameId);
            if (gameFolderPath is null)
                return mods;

            var modsFolderPath = AppPaths.GetModsFolderPath(gameFolderPath);
            if (!Directory.Exists(modsFolderPath))
                return mods;

            foreach (var manifestPath in Directory.EnumerateFiles(modsFolderPath, ManifestFileName, SearchOption.AllDirectories))
            {
                var readResult = manifestSerializer.ReadModManifest(manifestPath);
                if (readResult.Success && readResult.Value is not null)
                    mods.Add(readResult.Value);
                else
                {
                    logger.LogWarning("Skipping malformed mod manifest at {ManifestPath}: {ErrorMessage}", manifestPath, readResult.ErrorMessage);
                    failures.Add(new ManifestIssue
                    {
                        ManifestPath = manifestPath,
                        ErrorType = readResult.ErrorType,
                        ErrorMessage = readResult.ErrorMessage
                    });
                }
            }

            return mods;
        }

        /// <summary>Validates if a mod's manifest is present and readable</summary>
        public OperationResult ValidateModManifest(string manifestPath)
        {
            if (!File.Exists(manifestPath))
                return OperationResult.Fail(OperationErrorType.NotFound, $"Manifest not found: {manifestPath}");

            var readResult = manifestSerializer.ReadModManifest(manifestPath);
            return readResult.Success
                ? OperationResult.Ok()
                : OperationResult.Fail(readResult.ErrorType, readResult.ErrorMessage);
        }

        /// <summary>Finds the path of a mod's folder given its ID and the game's folder path.</summary>
        private string? FindModFolderPath(string gameFolderPath, string modId)
        {
            // --- No mods folder yet, so no mods to find ---
            var modsFolderPath = AppPaths.GetModsFolderPath(gameFolderPath);
            if (!Directory.Exists(modsFolderPath))
                return null;

            // --- Locate the mod folder by reading every manifest and matching its ModId ---
            foreach (var manifestPath in Directory.EnumerateFiles(modsFolderPath, ManifestFileName, SearchOption.AllDirectories))
            {
                var readResult = manifestSerializer.ReadModManifest(manifestPath);
                if (readResult.Success && readResult.Value?.ModId == modId)
                    return Path.GetDirectoryName(manifestPath);
            }

            return null;
        }

        /// <summary>
        /// Scans a copied mod folder's top-level subfolders - each one names the Target its files
        /// belong to ("GameInstallation", or a Custom PATH's VariableName) - and hashes every file
        /// found inside them.
        /// Files sitting loose at the mod's root (besides ModManifest.json) aren't
        /// part of any Target under this convention, so they're skipped;
        /// <paramref name="looseRootFileCount"/> reports how many so the caller can hint at the fix.
        /// </summary>
        private static List<ModFile> ScanTargetedFiles(string destinationPath, out int looseRootFileCount)
        {
            var files = new List<ModFile>();

            // --- Create ModFile entries for every file in every subfolder of the mod's root ---
            foreach (var targetFolderPath in Directory.EnumerateDirectories(destinationPath))
            {
                var target = Path.GetFileName(targetFolderPath);
                foreach (var filePath in Directory.EnumerateFiles(targetFolderPath, "*", SearchOption.AllDirectories))
                {
                    files.Add(new ModFile
                    {
                        Target = target,
                        RelativePath = Path.GetRelativePath(targetFolderPath, filePath),
                        Hash = ComputeFileHash(filePath),
                        SizeBytes = new FileInfo(filePath).Length
                    });
                }
            }

            // --- Calculate loose root file count (besides ModManifest.json) for hinting at the fix ---
            var manifestPath = Path.Combine(destinationPath, ManifestFileName);
            looseRootFileCount = Directory.EnumerateFiles(destinationPath)
                .Count(filePath => !PathHelper.PathsAreEqual(filePath, manifestPath));

            return files;
        }

        /// <summary>Best-effort cleanup of a copy that turned out to have nothing importable in it.</summary>
        private void TryDeleteImportedFolder(string destinationPath)
        {
            var result = linkService.DeleteDirectoryTree(destinationPath);
            if (!result.Success)
                logger.LogWarning("Couldn't clean up the empty mod copy at {DestinationPath}: {ErrorMessage}", destinationPath, result.ErrorMessage);
        }

        /// <summary>
        /// Attempts to read a mod's metadata from its manifest, or falls back to default values if the manifest is missing or malformed.
        /// </summary>
        private (string Name, string Version, string Author, List<ModDependency> Dependencies) ReadSourceMetadata(string manifestPath, string sourcePath)
        {
            // --- Try to read the manifest if it exists ---
            if (File.Exists(manifestPath))
            {
                var readResult = manifestSerializer.ReadModManifest(manifestPath);
                if (readResult.Success && readResult.Value is not null)
                    return (readResult.Value.Name, readResult.Value.Version, readResult.Value.Author, readResult.Value.Dependencies);
            }

            // --- No manifest found, use default metadata ---
            // Note: sourcePath is the folder the user picked to import
            var folderName = Path.GetFileName(sourcePath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            return (folderName, "1.0.0", "Unknown", new List<ModDependency>());
        }

        /// <summary>Calculates mod ID based on a hash of name + author + version.</summary>
        private static string ComputeModId(string name, string author, string version)
        {
            var bytes = Encoding.UTF8.GetBytes($"{name}|{author}|{version}");
            var hashBytes = SHA256.HashData(bytes);
            return Convert.ToHexString(hashBytes)[..16].ToLowerInvariant();
        }

        private static string ComputeFileHash(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            var hashBytes = SHA256.HashData(stream);
            return Convert.ToHexString(hashBytes).ToLowerInvariant();
        }
    }
}
