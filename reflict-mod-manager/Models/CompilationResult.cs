using System.Collections.Generic;

namespace reflict_mod_manager.Models
{
    /// <summary>Outcome of <see cref="Services.ICompilationService.CompileAsync"/>.</summary>
    public class CompilationResult : OperationResult
    {
        public List<ConflictReport> Conflicts { get; init; } = new();

        public string GameInstallationPath { get; init; } = "";

        public static CompilationResult Ok(string gameInstallationPath, List<ConflictReport> conflicts) => new()
        {
            Success = true,
            GameInstallationPath = gameInstallationPath,
            Conflicts = conflicts
        };

        /// <param name="conflicts">Conflicts found before the failure, if detection got that far.</param>
        public static CompilationResult Fail(OperationErrorType errorType, string message, List<ConflictReport>? conflicts = null) => new()
        {
            Success = false,
            ErrorType = errorType,
            ErrorMessage = message,
            Conflicts = conflicts ?? new()
        };
    }
}
