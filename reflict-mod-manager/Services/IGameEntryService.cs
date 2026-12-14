using reflict_mod_manager.Models;
using System.Collections.Generic;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Registers and manages games in the library.
    /// </summary>
    public interface IGameEntryService
    {
        /// <summary>
        /// Builds a new catalog GameEntry and its first GameInstance from user input,
        /// including that instance's "Vanilla" profile.
        /// </summary>
        GameEntry BuildFromInput(GameEntryInput input);

        /// <summary>
        /// Persists a brand new GameEntry to Games/{CATALOG_FOLDER}/GameManifest.json, cloning its
        /// icon/thumbnail alongside the manifest. Only ever used for the "new game" flow.
        /// Adding extra installations of an already-registered game goes through <see cref="AddInstance"/>.
        /// </summary>
        OperationResult Save(GameEntry entry);

        /// <summary>Loads every registered game, skipping manifests that are missing or malformed.</summary>
        List<GameEntry> LoadAll();

        /// <summary>
        /// Same as <see cref="LoadAll()"/>, but also hands back the manifests it had to skip, so the
        /// interface can warn about them instead of the game quietly vanishing from the library.
        /// </summary>
        List<GameEntry> LoadAll(out List<ManifestIssue> failures);

        /// <summary>Loads a single registered game from its manifest on disk.</summary>
        /// <returns>Null if no game with this Id is registered or its manifest can't be read.</returns>
        GameEntry? Load(string gameId);

        /// <summary>
        /// Registers another physical installation (e.g. a Steam copy vs. a CD copy) of an
        /// already-catalogued game, so it shares that catalog entry's Mods/ library instead of
        /// fragmenting into an unrelated registration. Returns the updated GameEntry on success.
        /// </summary>
        OperationResult<GameEntry> AddInstance(string gameId, GameInstanceInput input);

        /// <summary>
        /// Removes a game from the library.
        /// Every registered installation, their profiles, and the shared Mods/ library.
        /// This returns the game back to a state before Reflict registered it.
        /// The manifest is deleted first, so a failure afterwards still leaves the game out of the library
        /// (only leftover files remain, and the error says where).
        /// </summary>
        OperationResult RemoveGame(string gameId);

        /// <summary>
        /// Checks that no program holds a file open in the game's library folder, by renaming the folder and back.
        /// </summary>
        OperationResult CheckGameFolderNotInUse(string gameId);

        /// <summary>Resolves a registered game's on-disk folder (Games/{CATALOG_FOLDER}/) from its Id.</summary>
        /// <returns>Null if no game with this Id is registered.</returns>
        string? FindGameFolderPath(string gameId);

        /// <summary>
        /// Persists changes to an already-registered installation (e.g. a profile's Status/
        /// LastCompiledAt/Conflicts after <see cref="ICompilationService.CompileAsync"/>).
        /// </summary>
        OperationResult UpdateInstance(string gameId, GameInstance instance);

        /// <summary>
        /// Saves the game's conflict resolution strategy.
        /// Only this field is written, the rest of the manifest is kept as it is on disk.
        /// </summary>
        OperationResult UpdateConflictResolutionMode(string gameId, ConflictResolutionMode mode);
    }
}
