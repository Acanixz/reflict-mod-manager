using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>
    /// Records that two or more enabled mods claim the same file at compile time.
    /// Kept in Profile.Conflicts even after resolution for auditability.
    /// </summary>
    public class ConflictReport
    {
        public string RelativeFilePath { get; set; } = "";
        public List<string> ConflictingModIds { get; set; } = new();
        public bool Resolved { get; set; }
    }
}
