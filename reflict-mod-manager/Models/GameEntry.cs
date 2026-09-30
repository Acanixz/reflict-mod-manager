using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace reflict_mod_manager.Models
{
    /// <summary>
    /// A game registered in the library (persisted as Games/{GAME_NAME}/GameManifest.json).
    /// </summary>
    public class GameEntry
    {
        /// <summary>Stable identifier derived from Name + InstallationPath, see <see cref="GenerateId"/>.</summary>
        public string Id { get; set; } = "";

        public string Name { get; set; } = "Untitled Game";

        public SupportedOS TargetOS { get; set; } = SupportedOS.Windows;

        public string IconPath { get; set; } = "";
        public string ThumbnailPath { get; set; } = "";

        public string InstallationPath { get; set; } = "";
        public string ExecutablePath { get; set; } = "";

        public List<CustomPathEntry> CustomPaths { get; set; } = new();
        public List<ExcludedFolderEntry> ExcludedFolders { get; set; } = new();

        public List<Profile> Profiles { get; set; } = new();

        public ConflictResolutionMode ConfResolutionMode { get; set; } = ConflictResolutionMode.Blocked;

        /// <summary>Whether the original installation was already backed up before any PATH was linked.</summary>
        public bool OriginalBackupTaken { get; set; }

        /// <summary>
        /// Computes a stable, unique identifier for a game based on its Name and InstallationPath
        /// (case-insensitive), so the same game can't be registered twice under a different Id.
        /// </summary>
        public static string GenerateId(string name, string installationPath)
        {
            var normalized = $"{name?.Trim().ToLowerInvariant()}|{installationPath?.Trim().ToLowerInvariant()}";
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
            return Convert.ToHexString(bytes)[..16].ToLowerInvariant();
        }
    }
}
