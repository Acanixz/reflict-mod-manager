namespace reflict_mod_manager.Models
{
    /// <summary>
    /// Representation of an imported mod in a profile's load order.
    /// </summary>
    public class ModReference
    {
        public string ModId { get; set; } = "";
        public string Version { get; set; } = "";
        public bool Enabled { get; set; } = true;
    }
}
