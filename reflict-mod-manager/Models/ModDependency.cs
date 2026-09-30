namespace reflict_mod_manager.Models
{
    /// <summary>
    /// A version range of another mod that must be present for this mod to work.
    /// Will be developed during TCC III.
    /// </summary>
    public class ModDependency
    {
        public string ModId { get; set; } = "";
        public string MinVersion { get; set; } = "";
        public string MaxVersion { get; set; } = "";
    }
}
