using reflict_mod_manager.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Imports and manages a game's mod library.
    /// Implemented by <see cref="ModLibraryService"/>.
    /// <see cref="ImportModAsync"/> from a local folder is scoped for TCC II; extracting mods
    /// packaged as .zip is planned for TCC III.
    /// </summary>
    public interface IModLibraryService
    {
        Task<OperationResult<Mod>> ImportModAsync(string gameId, string sourcePath);
        OperationResult RemoveMod(string gameId, string modId);
        List<Mod> ListModsForGame(string gameId);

        /// <summary>
        /// Same as <see cref="ListModsForGame(string)"/>, but also hands back the manifests it had to
        /// skip, so the interface can warn about them instead of the mod quietly disappearing.
        /// </summary>
        List<Mod> ListModsForGame(string gameId, out List<ManifestIssue> failures);
        OperationResult ValidateModManifest(string manifestPath);
    }
}
