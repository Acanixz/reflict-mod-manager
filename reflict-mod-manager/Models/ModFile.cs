namespace reflict_mod_manager.Models
{
    /// <summary>
    /// One file belonging to a Mod, addressed by its path relative to its <see cref="Target"/> folder
    /// inside the mod's own install root. Used by conflict detection (same Target+RelativePath claimed
    /// by two enabled mods) and to verify integrity via Hash.
    /// </summary>
    public class ModFile
    {
        /// <summary>Target folder name for "GameInstallation/" mod files.</summary>
        public const string GameInstallationTarget = "GameInstallation";

        /// <summary>
        /// Either <see cref="GameInstallationTarget"/>, or a CustomPathEntry.
        /// VariableName this file belongs in instead (e.g. "Documents").
        /// </summary>
        public string Target { get; set; } = GameInstallationTarget;

        public string RelativePath { get; set; } = "";
        public string Hash { get; set; } = "";
        public long SizeBytes { get; set; }
    }
}
