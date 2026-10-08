using reflict_mod_manager.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Manages a GameInstance's external PATH links.
    /// Implemented by <see cref="PathMappingService"/>, scoped to TCC II's single-profile-per-instance
    /// assumption (re-pointing a PATH between two profiles of the same instance is TCC III).
    /// </summary>
    public interface IPathMappingService
    {
        /// <summary>
        /// Suggests a list of <see cref="PathMapping"/> objects for the given <paramref name="instance"/>,
        /// based on its <see cref="GameInstance.CustomPaths"/> collection.
        /// </summary>
        /// <param name="instance"></param>
        /// <returns>List of suggested path mappings.</returns>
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

        /// <summary>
        /// Overlays each resolved mod's Custom-PATH-targeted files into that PATH's working copy
        /// (<paramref name="resolvedModsMostToLeastPriority"/>, same ordering/priority rule as
        /// <see cref="ICompilationService"/>'s GameInstallation overlay). Call once 
        /// per compile, after <see cref="BackupAndAttachAsync"/> / <see cref="RelinkActiveProfileAsync"/>
        /// have made sure every Custom PATH's working copy exists.
        /// </summary>
        Task<OperationResult> ApplyModOverlayAsync(GameInstance instance, Profile profile, List<Mod> resolvedModsMostToLeastPriority);
    }
}
