using reflict_mod_manager.Helpers;
using System;
using System.IO;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Central place for the Reflict's file layout
    /// </summary>
    public static class AppPaths
    {
        public static string RootPath => AppContext.BaseDirectory;

        public static string SettingsFilePath => Path.Combine(RootPath, "Settings.config");

        public static string GamesFolderPath => Path.Combine(RootPath, "Games");

        /// <summary>Returns the path to the Mods folder for a given game.</summary>
        public static string GetModsFolderPath(string gameFolderPath) => Path.Combine(gameFolderPath, "Mods");

        /// <summary>Returns the path to the Instances folder for a given game.</summary>
        public static string GetInstancesFolderPath(string gameFolderPath) => Path.Combine(gameFolderPath, "Instances");

        /// <summary>Returns the path to a specific instance's folder.</summary>
        public static string GetInstanceFolderPath(string gameFolderPath, string instanceId) =>
            Path.Combine(GetInstancesFolderPath(gameFolderPath), instanceId);

        /// <summary>Returns the path to the Profiles folder for a given instance.</summary>
        public static string GetProfilesFolderPath(string instanceFolderPath) => Path.Combine(instanceFolderPath, "Profiles");

        /// <summary>Returns the path to a specific profile's folder.</summary>
        public static string GetProfileFolderPath(string instanceFolderPath, string profileName) =>
            Path.Combine(GetProfilesFolderPath(instanceFolderPath), PathHelper.SanitizeFileName(profileName));

        /// <summary>Returns the path to a specific profile's GameInstallation folder.</summary>
        public static string GetGameInstallationFolderPath(string profileFolderPath) =>
            Path.Combine(profileFolderPath, "GameInstallation");

        public static void EnsureDirectoriesExist()
        {
            Directory.CreateDirectory(GamesFolderPath);
        }
    }
}
