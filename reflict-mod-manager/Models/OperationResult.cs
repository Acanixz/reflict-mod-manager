namespace reflict_mod_manager.Models
{
    /// <summary>
    /// Result of a service operation that can fail for an expected reason. 
    /// Services return this instead of throwing, so the presentation layer can
    /// branch on <see cref="ErrorType"/> without try/catch around every call.
    /// </summary>
    public class OperationResult
    {
        public bool Success { get; init; }
        public OperationErrorType ErrorType { get; init; } = OperationErrorType.None;
        public string ErrorMessage { get; init; } = "";

        public static OperationResult Ok() => new() { Success = true };

        public static OperationResult Fail(OperationErrorType errorType, string message) => new()
        {
            Success = false,
            ErrorType = errorType,
            ErrorMessage = message
        };
    }

    /// <summary>
    /// Same as <see cref="OperationResult"/>, but also carries a value on success
    /// (e.g. a loaded manifest or a list of discovered games).
    /// </summary>
    public class OperationResult<T> : OperationResult
    {
        public T? Value { get; init; }

        public static OperationResult<T> Ok(T value) => new() { Success = true, Value = value };

        public static new OperationResult<T> Fail(OperationErrorType errorType, string message) => new()
        {
            Success = false,
            ErrorType = errorType,
            ErrorMessage = message
        };
    }
}
