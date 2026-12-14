namespace reflict_mod_manager.Models
{
    /// <summary>
    /// One manifest that couldn't be read during a library scan, handed back to the caller next to
    /// the entries that did load.
    /// </summary>
    public class ManifestIssue
    {
        public string ManifestPath { get; init; } = "";
        public OperationErrorType ErrorType { get; init; } = OperationErrorType.None;
        public string ErrorMessage { get; init; } = "";
    }
}
