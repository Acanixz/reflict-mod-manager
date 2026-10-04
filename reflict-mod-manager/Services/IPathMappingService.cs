using reflict_mod_manager.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Manages a GameInstance's external PATH links.
    /// CustomPaths live on the instance (not the catalog entry), since two instances of the 
    /// same game can each point at their own real installation folder.
    /// Not implemented yet! (multi-profile planned for TCC III).
    /// </summary>
    public interface IPathMappingService
    {
        List<PathMapping> SuggestPathMappings(GameInstance instance);

        /// <summary>
        /// First-time link of a CustomPathEntry: preserves the original content before linking.
        /// NOTE: instances of the SAME catalog game sharing one real external folder is okay, the exception
        /// is when two instance of different catalog games share one real external folder, which is not supported.
        /// </summary>
        Task<OperationResult> BackupAndAttachAsync(GameInstance instance, CustomPathEntry customPath);

        /// <summary>Re-points the instance's external PATHs at the newly active profile's folders.</summary>
        Task<OperationResult> RelinkActiveProfileAsync(GameInstance instance, Profile profile);

        /// <summary>Restores the instance's original PATHs, undoing every link Reflict created.</summary>
        Task<OperationResult> DetachAsync(GameInstance instance);
    }
}
