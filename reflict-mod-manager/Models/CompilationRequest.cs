using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>
    /// A compilation request, assembled by <see cref="Services.IProfileService.CompileProfileAsync"/>
    /// and handed to <see cref="Services.ICompilationService"/>.
    /// Builds a profile's GameInstallation without the compiler having to re-resolve mod references itself.
    /// </summary>
    public class CompilationRequest
    {
        /// <summary>The catalog entry, required for ConfResolutionMode policy.</summary>
        public GameEntry Game { get; set; } = new();

        /// <summary>
        /// The specific installation being compiled into.
        /// Hard links in GameInstallation/ must land on the same volume 
        /// as this instance's InstallationPath.
        /// </summary>
        public GameInstance Instance { get; set; } = new();

        public Profile Profile { get; set; } = new();
        public List<Mod> ResolvedMods { get; set; } = new();
    }
}
