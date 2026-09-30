using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>Outcome of <see cref="Services.ICompilationService.CompileAsync"/>.</summary>
    public class CompilationResult : OperationResult
    {
        public List<ConflictReport> Conflicts { get; init; } = new();

        public static CompilationResult Ok(List<ConflictReport> conflicts) => new()
        {
            Success = true,
            Conflicts = conflicts
        };

        public static new CompilationResult Fail(OperationErrorType errorType, string message) => new()
        {
            Success = false,
            ErrorType = errorType,
            ErrorMessage = message
        };
    }
}
