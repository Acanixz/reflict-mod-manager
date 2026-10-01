using reflict_mod_manager.Models;
using System.Collections.Generic;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Detects file conflicts between enabled mods by comparing the relative destination
    /// path of every file across all mods in a profile's load order.
    /// Not implemented yet! Scoped for TCC II alongside <see cref="ICompilationService"/> (single-profile compilation);
    /// </summary>
    public interface IConflictDetectionService
    {
        /// <summary><paramref name="enabledModsInLoadOrder"/> must already be ordered most -> least prioritary.</summary>
        List<ConflictReport> DetectConflicts(IReadOnlyList<Mod> enabledModsInLoadOrder);
    }
}
