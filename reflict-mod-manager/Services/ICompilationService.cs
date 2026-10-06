using reflict_mod_manager.Models;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Builds a profile's GameInstallation out of hard links against its GameInstance's
    /// InstallationPath (see <see cref="CompilationRequest.Instance"/>.
    /// Scoped for TCC II to a single ("Vanilla") profile per instance; multi-profile is TCC III.
    /// Internally uses <see cref="IConflictDetectionService"/> and <see cref="ILinkService"/>.
    /// </summary>
    public interface ICompilationService
    {
        Task<CompilationResult> CompileAsync(CompilationRequest request);
    }
}
