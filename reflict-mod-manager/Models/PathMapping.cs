namespace reflict_mod_manager.Models
{
    /// <summary>
    /// Links one of the game's CustomPathEntry declarations to this profile's private copy under
    /// Profiles/{PROFILE_NAME}/PATHs/.
    /// Uses a symbolic link (not a hard link) because it points at a directory, not an individual file.
    /// </summary>
    public class PathMapping
    {
        public CustomPathEntry OriginalPath { get; set; } = new();
        public string ProfileRelativePath { get; set; } = "";
        public LinkType LinkType { get; set; } = LinkType.SymbolicLink;
        public PathLinkStatus Status { get; set; } = PathLinkStatus.NotLinked;
    }
}
