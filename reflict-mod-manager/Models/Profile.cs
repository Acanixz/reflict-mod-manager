using System;
using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>
    /// An installation profile for one <see cref="GameInstance"/>: a mod load order plus a set of
    /// external PATH mappings, compiled into Instances/{InstanceId}/Profiles/{PROFILE_NAME}/
    /// GameInstallation/ via hard links. Every instance gets its own "Vanilla" profile when it's
    /// registered for the first time.
    /// </summary>
    public class Profile
    {
        public string ProfileName { get; set; } = "";
        public string InstanceId { get; set; } = "";

        /// <summary>First is most prioritary in the list, last is least prioritary.</summary>
        public List<ModReference> ModLoadOrder { get; set; } = new();

        /// <summary>List that maps a game's external PATHs to the profile's private copies.</summary>
        public List<PathMapping> PathMappings { get; set; } = new();

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? LastCompiledAt { get; set; }

        public ProfileStatus Status { get; set; } = ProfileStatus.Draft;

        /// <summary>History of conflicts found across compilations, kept for auditability.</summary>
        public List<ConflictReport> Conflicts { get; set; } = new();
    }
}
