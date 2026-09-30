namespace reflict_mod_manager.Models
{
    /// <summary>
    /// Target operating system for a registered game. 
    /// Windows is the only supported OS for now, linux planned after TCC III.
    /// </summary>
    public enum SupportedOS
    {
        Windows
    }

    /// <summary>
    /// How a game resolves a file conflict between two enabled mods during profile compilation.
    /// Belongs to the game (GameEntry), so every profile behaves the same way.
    /// </summary>
    public enum ConflictResolutionMode
    {
        /// <summary>Compilation is blocked until the user resolves the conflict manually (disable or remove mod).</summary>
        Blocked,

        /// <summary>The mod higher in the load order silently wins the conflicting file by replacing it last.</summary>
        PriorityOrder
    }

    /// <summary>Lifecycle state of a profile relative to its last compilation.</summary>
    public enum ProfileStatus
    {
        /// <summary>Created but never compiled.</summary>
        Draft,

        /// <summary>Compiled and up to date with its current mod load order/PATHs.</summary>
        Compiled,

        /// <summary>Was compiled, but its mods/PATHs changed since, compilation needed.</summary>
        Stale
    }

    /// <summary>How a PathMapping is realized on disk.</summary>
    public enum LinkType
    {
        HardLink,
        SymbolicLink
    }

    /// <summary>Current link state of a PathMapping.</summary>
    public enum PathLinkStatus
    {
        NotLinked,
        Linked,
        Broken
    }

    /// <summary>
    /// Classifies why a service operation failed, so the presentation layer can present it
    /// without depending on exception types or parsing error strings.
    /// </summary>
    public enum OperationErrorType
    {
        None,
        NotFound,
        ValidationFailed,
        IOError,
        PermissionDenied,
        Conflict
    }

    /// <summary>Interface theme preference (RNF... UC12).</summary>
    public enum AppTheme
    {
        Light,
        Dark
    }
}
