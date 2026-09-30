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
        public GameEntry Game { get; set; } = new();
        public Profile Profile { get; set; } = new();
        public List<Mod> ResolvedMods { get; set; } = new();
    }
}
