using reflict_mod_manager.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Creates and manages profiles for a GameInstance.
    /// NOTE: Not implemented yet. <see cref="CompileProfileAsync"/> (single-profile compilation,
    /// against the auto-created "Vanilla" profile) is scoped for TCC II; creating/switching between
    /// multiple profiles is TCC III. This contract exists so the presentation layer can already be
    /// designed against it.
    /// </summary>
    public interface IProfileService
    {
        Task<OperationResult<Profile>> CreateProfileAsync(string instanceId, string profileName);
        OperationResult DeleteProfile(string instanceId, string profileName);
        OperationResult SetModLoadOrder(string instanceId, string profileName, List<ModReference> loadOrder);
        ProfileStatus GetProfileStatus(string instanceId, string profileName);

        /// <summary>Assembles a <see cref="CompilationRequest"/> and delegates to <see cref="ICompilationService"/> for compilation</summary>
        Task<CompilationResult> CompileProfileAsync(GameEntry game, GameInstance instance, Profile profile);
    }
}
