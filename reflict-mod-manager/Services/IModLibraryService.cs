using reflict_mod_manager.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Imports and manages a game's mod library.
    /// Not implemented yet!
    /// <see cref="ImportModAsync"/> from a local folder is scoped for TCC II; extracting mods
    /// packaged as .zip is planned for TCC III. This contract exists so the presentation
    /// layer and <see cref="ICompilationService"/> can already be designed against it.
    /// </summary>
    public interface IModLibraryService
    {
        Task<OperationResult<Mod>> ImportModAsync(string gameId, string sourcePath);
        OperationResult RemoveMod(string gameId, string modId);
        List<Mod> ListModsForGame(string gameId);
        OperationResult ValidateModManifest(string manifestPath);
    }
}
