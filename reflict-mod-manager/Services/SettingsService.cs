using Microsoft.Extensions.Logging;
using reflict_mod_manager.Helpers;
using reflict_mod_manager.Models;
using System;
using System.IO;
using System.Text.Json;

namespace reflict_mod_manager.Services
{
    public class SettingsService(ILogger<SettingsService> logger) : ISettingsService
    {
        private static readonly JsonSerializerOptions SerializerOptions = new() { WriteIndented = true };

        /// <summary>
        /// Loads the application's global settings.
        /// </summary>
        /// <returns>The loaded settings, or default settings if loading fails.</returns>
        public AppSettings Load()
        {
            // First-time launch
            if (!File.Exists(AppPaths.SettingsFilePath))
                return new AppSettings();

            // Load settings from file, falls back to default if reading or parsing fails
            try
            {
                var json = File.ReadAllText(AppPaths.SettingsFilePath);
                return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
            }
            catch (JsonException ex)
            {
                logger.LogWarning(ex, "Settings file is invalid, using the defaults instead");
                return new AppSettings();
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Failed to read the settings file, using the defaults instead");
                return new AppSettings();
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning(ex, "Failed to read the settings file (access denied), using the defaults instead");
                return new AppSettings();
            }
        }

        /// <summary>
        /// Saves settings to a file.
        /// </summary>
        /// <param name="settings"></param>
        /// <returns>an OperationResult indicating success or failure</returns>
        public OperationResult Save(AppSettings settings)
        {
            try
            {
                var json = JsonSerializer.Serialize(settings, SerializerOptions);
                AtomicFile.WriteAllText(AppPaths.SettingsFilePath, json);
                return OperationResult.Ok();
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Failed to save the settings file");
                return OperationResult.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                logger.LogWarning(ex, "Failed to save the settings file, access denied");
                return OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }
        }
    }
}
