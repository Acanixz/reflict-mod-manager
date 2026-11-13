using Microsoft.Extensions.Logging;
using reflict_mod_manager.Helpers;
using reflict_mod_manager.Models;
using System;
using System.IO;
using System.Text.Json;

namespace reflict_mod_manager.Services
{
    /// <summary>JSON-backed implementation of <see cref="IManifestSerializer"/>.</summary>
    public class JsonManifestSerializer(ILogger<JsonManifestSerializer> logger) : IManifestSerializer
    {
        private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

        public OperationResult<GameEntry> ReadGameManifest(string manifestPath) => Read<GameEntry>(manifestPath);
        public OperationResult WriteGameManifest(string manifestPath, GameEntry entry) => Write(manifestPath, entry);

        public OperationResult<Mod> ReadModManifest(string manifestPath) => Read<Mod>(manifestPath);
        public OperationResult WriteModManifest(string manifestPath, Mod mod) => Write(manifestPath, mod);

        public OperationResult<Profile> ReadProfileManifest(string manifestPath) => Read<Profile>(manifestPath);
        public OperationResult WriteProfileManifest(string manifestPath, Profile profile) => Write(manifestPath, profile);

        private OperationResult<T> Read<T>(string manifestPath)
        {
            if (!File.Exists(manifestPath))
                return OperationResult<T>.Fail(OperationErrorType.NotFound, $"Manifest not found: {manifestPath}");

            try
            {
                var json = File.ReadAllText(manifestPath);
                var value = JsonSerializer.Deserialize<T>(json);
                return value is null
                    ? OperationResult<T>.Fail(OperationErrorType.ValidationFailed, $"Manifest is empty: {manifestPath}")
                    : OperationResult<T>.Ok(value);
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Skipping malformed manifest at {ManifestPath}", manifestPath);
                return OperationResult<T>.Fail(OperationErrorType.ValidationFailed, $"Malformed manifest ({manifestPath}): {ex.Message}");
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Failed to read manifest at {ManifestPath}", manifestPath);
                return OperationResult<T>.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning(ex, "Failed to read manifest at {ManifestPath}, access denied", manifestPath);
                return OperationResult<T>.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }
        }

        private OperationResult Write<T>(string manifestPath, T value)
        {
            try
            {
                var directory = Path.GetDirectoryName(manifestPath);
                if (!string.IsNullOrEmpty(directory))
                    Directory.CreateDirectory(directory);

                var json = JsonSerializer.Serialize(value, SerializerOptions);
                AtomicFile.WriteAllText(manifestPath, json);
                return OperationResult.Ok();
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Failed to write manifest at {ManifestPath}", manifestPath);
                return OperationResult.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning(ex, "Failed to write manifest at {ManifestPath}, access denied", manifestPath);
                return OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }
        }
    }
}
