namespace reflict_mod_manager.ViewModels
{
    /// <summary>One conflicting file on a mod's details page.</summary>
    public class ModConflictRow(string filePath, string otherMods, string result)
    {
        /// <summary>
        /// Target and path of the disputed file, 
        /// e.g. "GameInstallation/System/Test.ini".
        /// </summary>
        public string FilePath { get; } = filePath;

        /// <summary>
        /// The other enabled mods that include the same file, comma-separated.
        /// </summary>
        public string OtherMods { get; } = otherMods;

        /// <summary>
        /// What the game's conflict strategy does with this file.
        /// </summary>
        public string Result { get; } = result;
    }
}
