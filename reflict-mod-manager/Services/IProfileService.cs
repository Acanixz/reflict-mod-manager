using reflict_mod_manager.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Creates and manages profiles
    /// NOTE: Not implemented yet (per-profile compilation is planned for TCC III);
    /// this contract exists so the presentation layer can already be designed against it.
    /// </summary>
    public interface IProfileService
    {
        Task<OperationResult<Profile>> CreateProfileAsync(string gameId, string profileName);
        OperationResult DeleteProfile(string gameId, string profileName);
        OperationResult SetModLoadOrder(string gameId, string profileName, List<ModReference> loadOrder);
        ProfileStatus GetProfileStatus(string gameId, string profileName);

        /// <summary>Assembles a <see cref="CompilationRequest"/> and delegates to <see cref="ICompilationService"/> for compilation</summary>
        Task<CompilationResult> CompileProfileAsync(GameEntry game, Profile profile);
    }
}
