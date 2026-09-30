namespace reflict_mod_manager.Models
{
    /// <summary>
    /// A directory external to the game's installation folder that it writes to at runtime (saves, configs).
    /// Declared per game, with each profile symlinking its own private copy.
    /// </summary>
    public class CustomPathEntry
    {
        public string VariableName { get; set; } = "";
        public string Path { get; set; } = "";
    }
}
