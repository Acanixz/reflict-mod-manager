using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>
    /// Plain data collected by the "Add Game" screen, passed to <see cref="Services.IGameEntryService.BuildFromInput"/>.
    /// Kept as a DTO (Data Transfer Object) so the service layer never depends on the presentation layer.
    /// </summary>
    public class GameEntryInput
    {
        public string Name { get; set; } = "";
        public string IconPath { get; set; } = "";
        public string ThumbnailPath { get; set; } = "";

        /// <summary>
        /// Optional label for the first installation this creates (e.g. "Steam").
        /// Usually left blank until a second installation is added.
        /// </summary>
        public string Label { get; set; } = "";

        public string InstallationPath { get; set; } = "";
        public string ExecutablePath { get; set; } = "";
        public List<CustomPathEntry> CustomPaths { get; set; } = new();
        public List<ExcludedFolderEntry> ExcludedFolders { get; set; } = new();
    }
}
