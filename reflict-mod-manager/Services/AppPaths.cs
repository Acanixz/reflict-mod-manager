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

        /// <summary>One Reflict-{yyyy-MM-dd}.log per day, written by <see cref="FileLoggerProvider"/>.</summary>
        public static string LogsFolderPath => Path.Combine(RootPath, "Logs");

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

        /// <summary>
        /// Returns the path to a profile's ProfileManifest.json, 
        /// a secondary copy of the profile kept next to its GameInstallation folder.
        /// NOTE: GameManifest.json stays the source of truth, currently unused.
        /// </summary>
        public static string GetProfileManifestPath(string profileFolderPath) =>
            Path.Combine(profileFolderPath, "ProfileManifest.json");

        /// <summary>Returns the path to a specific profile's GameInstallation folder.</summary>
        public static string GetGameInstallationFolderPath(string profileFolderPath) =>
            Path.Combine(profileFolderPath, "GameInstallation");

        /// <summary>Returns the path to a profile's PATHs folder (one subfolder per linked CustomPathEntry).</summary>
        public static string GetPathsFolderPath(string profileFolderPath) => Path.Combine(profileFolderPath, "PATHs");

        /// <summary>Returns the path to one CustomPathEntry's private copy inside a profile.</summary>
        public static string GetPathMappingFolderPath(string profileFolderPath, string variableName) =>
            Path.Combine(GetPathsFolderPath(profileFolderPath), PathHelper.SanitizeFileName(variableName));

        /// <summary>
        /// Returns the path to the PATHsBackup folder inside an instance, where backups of CustomPathEntry's original data are stored.
        /// </summary>
        public static string GetPathsBackupFolderPath(string instanceFolderPath) => Path.Combine(instanceFolderPath, "PATHsBackup");

        /// <summary>Returns the path to one CustomPathEntry's backup inside an instance.</summary>
        public static string GetPathBackupFolderPath(string instanceFolderPath, string variableName) =>
            Path.Combine(GetPathsBackupFolderPath(instanceFolderPath), PathHelper.SanitizeFileName(variableName));

        public static void EnsureDirectoriesExist()
        {
            Directory.CreateDirectory(GamesFolderPath);
        }
    }
}
