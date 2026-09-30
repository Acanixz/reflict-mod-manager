namespace reflict_mod_manager.Models
{
    /// <summary>
    /// One file belonging to a Mod, addressed by its path relative to the mod's install root.
    /// Used by conflict detection (same RelativePath claimed by two enabled mods) and to verify
    /// integrity via Hash.
    /// </summary>
    public class ModFile
    {
        public string RelativePath { get; set; } = "";
        public string Hash { get; set; } = "";
        public long SizeBytes { get; set; }
    }
}
