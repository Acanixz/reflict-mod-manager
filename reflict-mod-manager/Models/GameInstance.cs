using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>
    /// One physical installation of a catalog <see cref="GameEntry"/> (e.g. Steam, and another is CD).
    /// Owns its own installation path, PATHs, and profiles.
    /// Profiles can't be shared across instances, since <see cref="InstallationPath"/> varies.
    /// Persisted nested inside Games/{CATALOG_FOLDER}/GameManifest.json, under Instances/{Id}/.
    /// </summary>
    public class GameInstance
    {
        /// <summary>Stable identifier assigned once when the instance is registered.</summary>
        public string Id { get; set; } = "";

        /// <summary>Id of the catalog <see cref="GameEntry"/> this installation belongs to.</summary>
        public string GameId { get; set; } = "";

        /// <summary>User label to tell instances of the same game apart (e.g. "Steam", "CD").
        /// Optional while the game only has one registered installation.</summary>
        public string Label { get; set; } = "";

        public string InstallationPath { get; set; } = "";
        public string ExecutablePath { get; set; } = "";

        public List<CustomPathEntry> CustomPaths { get; set; } = new();
        public List<ExcludedFolderEntry> ExcludedFolders { get; set; } = new();

        public List<Profile> Profiles { get; set; } = new();

        /// <summary>
        /// Whether this installation's original state was already backed up before any
        /// PATH was linked.
        /// </summary>
        public bool OriginalBackupTaken { get; set; }
    }
}
