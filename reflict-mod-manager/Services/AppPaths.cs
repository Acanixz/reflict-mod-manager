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

        /// <summary>Shared and immutable mod library for a catalog game, common to every one of its instances.</summary>
        public static string GetModsFolderPath(string gameFolderPath) => Path.Combine(gameFolderPath, "Mods");

        /// <summary>Where a catalog game's individual installations (Steam, GOG, CD) live.</summary>
        public static string GetInstancesFolderPath(string gameFolderPath) => Path.Combine(gameFolderPath, "Instances");

        /// <summary>Profiles belong to one specific installation.</summary>
        public static string GetProfilesFolderPath(string instanceFolderPath) => Path.Combine(instanceFolderPath, "Profiles");

        public static void EnsureDirectoriesExist()
        {
            Directory.CreateDirectory(GamesFolderPath);
        }
    }
}
