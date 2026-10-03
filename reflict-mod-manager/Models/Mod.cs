using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>
    /// A mod imported into a game's shared library (Games/{CATALOG_FOLDER}/Mods/
    /// {MOD_NAME}_{VERSION}_{HASH}/). Lives at the catalog level, not inside any one installation —
    /// every <see cref="GameInstance"/> of the same <see cref="GameEntry"/> can reuse the same
    /// imported Mod in its profiles without duplicating its files on disk.
    /// </summary>
    public class Mod
    {
        public string ModId { get; set; } = "";
        public string Name { get; set; } = "";
        public string Version { get; set; } = "";
        public string Author { get; set; } = "";

        /// <summary>
        /// Id of the catalog <see cref="GameEntry"/>.
        /// Targets multiple <see cref="GameInstance"/>s of the same game
        /// (as longs as all directories are valid).
        /// </summary>
        public string TargetGameId { get; set; } = "";
        public string InstalledPath { get; set; } = "";
        public List<ModDependency> Dependencies { get; set; } = new();
        public List<ModFile> Files { get; set; } = new();
    }
}
