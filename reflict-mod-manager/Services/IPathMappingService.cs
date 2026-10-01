using reflict_mod_manager.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Manages a profile's external PATH links.
    /// Not implemented yet! (multi-profile planned for TCC III).
    /// </summary>
    public interface IPathMappingService
    {
        List<PathMapping> SuggestPathMappings(GameEntry game);

        /// <summary>First-time link of a CustomPathEntry: preserves the original content before linking (RN03/RN04).</summary>
        Task<OperationResult> BackupAndAttachAsync(GameEntry game, CustomPathEntry customPath);

        /// <summary>Re-points the game's external PATHs at the newly active profile's copies (RF22).</summary>
        Task<OperationResult> RelinkActiveProfileAsync(GameEntry game, Profile profile);

        /// <summary>Restores the game's original PATHs, undoing every link Reflict created (RN06/RF23).</summary>
        Task<OperationResult> DetachAsync(GameEntry game);
    }
}
