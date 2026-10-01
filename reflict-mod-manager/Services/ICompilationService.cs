using reflict_mod_manager.Models;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Builds a profile's GameInstallation out of hard links. 
    /// NOTE: Not implemented yet! Vanilla compilation expected for TCC II, multi-profile expected for TCC III.
    /// Internally expected to use <see cref="IConflictDetectionService"/> and <see cref="ILinkService"/>.
    /// </summary>
    public interface ICompilationService
    {
        Task<CompilationResult> CompileAsync(CompilationRequest request);
    }
}
