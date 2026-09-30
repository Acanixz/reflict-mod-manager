namespace reflict_mod_manager.Models
{
    /// <summary>
    /// A folder inside the game's installation that must be skipped when compiling a profile
    /// (e.g. it holds another copy's save data and would otherwise leak into every profile).
    /// </summary>
    public class ExcludedFolderEntry
    {
        public string FolderName { get; set; } = "";
        public string FullPath { get; set; } = "";
    }
}
