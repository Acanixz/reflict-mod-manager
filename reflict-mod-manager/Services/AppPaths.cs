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

        public static string ProfilesFolderPath => Path.Combine(RootPath, "Profiles");

        public static void EnsureDirectoriesExist()
        {
            Directory.CreateDirectory(GamesFolderPath);
            Directory.CreateDirectory(ProfilesFolderPath);
        }
    }
}
