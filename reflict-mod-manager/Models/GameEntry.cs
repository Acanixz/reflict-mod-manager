using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>
    /// A game registered in the library (persisted as Games/{CATALOG_FOLDER}/GameManifest.json).
    /// This is the catalog-level entry: the same game the user owns on Steam, GOG, or a CD copy
    /// is a single GameEntry with multiple <see cref="Instances"/>, sharing one Mods/ library.
    /// </summary>
    public class GameEntry
    {
        /// <summary>
        /// Stable identifier assigned once when the entry is created. Never derived from
        /// Name or any instance's path, so it survives renames and stays the same across every
        /// installation the user links to it.
        /// </summary>
        public string Id { get; set; } = "";

        public string Name { get; set; } = "Untitled Game";

        public SupportedOS TargetOS { get; set; } = SupportedOS.Windows;

        public string IconPath { get; set; } = "";
        public string ThumbnailPath { get; set; } = "";

        public ConflictResolutionMode ConfResolutionMode { get; set; } = ConflictResolutionMode.Blocked;

        public List<GameInstance> Instances { get; set; } = new();
    }
}
