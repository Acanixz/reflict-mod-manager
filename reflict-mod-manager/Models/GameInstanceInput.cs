using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>
    /// Plain data collected by the "Add installation" flow, passed to
    /// <see cref="Services.IGameEntryService.AddInstance"/> to register another physical copy
    /// (Steam, GOG, a different disc...) of an already-catalogued game.
    /// </summary>
    public class GameInstanceInput
    {
        public string Label { get; set; } = "";
        public string InstallationPath { get; set; } = "";
        public string ExecutablePath { get; set; } = "";
        public List<CustomPathEntry> CustomPaths { get; set; } = new();
        public List<ExcludedFolderEntry> ExcludedFolders { get; set; } = new();
    }
}
