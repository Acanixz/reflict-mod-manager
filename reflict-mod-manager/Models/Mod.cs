using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>
    /// A mod imported into a game's library (Games/{GAME_NAME}/Mods/{MOD_NAME}_{VERSION}_{HASH}/).
    /// Multiple profiles reuse the same imported Mod without duplicating its files on disk.
    /// </summary>
    public class Mod
    {
        public string ModId { get; set; } = "";
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Author { get; set; } = "";
        public string TargetGameId { get; set; } = "";
        public string InstalledPath { get; set; } = "";
        public List<ModDependency> Dependencies { get; set; } = new();
        public List<ModFile> Files { get; set; } = new();
    }
}
