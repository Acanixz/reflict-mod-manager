using reflict_mod_manager.Models;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Reads and writes manifest files on disk.
    /// Isolates JSON from the system, so it only ever uses domain types.
    /// </summary>
    public interface IManifestSerializer
    {
        OperationResult<GameEntry> ReadGameManifest(string manifestPath);
        OperationResult WriteGameManifest(string manifestPath, GameEntry entry);

        OperationResult<Mod> ReadModManifest(string manifestPath);
        OperationResult WriteModManifest(string manifestPath, Mod mod);

        OperationResult<Profile> ReadProfileManifest(string manifestPath);
        OperationResult WriteProfileManifest(string manifestPath, Profile profile);
    }
}
