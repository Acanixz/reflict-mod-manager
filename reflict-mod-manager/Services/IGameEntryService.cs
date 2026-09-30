using reflict_mod_manager.Models;
using System.Collections.Generic;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Registers and manages games in the library.
    /// </summary>
    public interface IGameEntryService
    {
        /// <summary>Builds a new GameEntry from user input, including its "Vanilla" profile.</summary>
        GameEntry BuildFromInput(GameEntryInput input);

        /// <summary>
        /// Persists a GameEntry to Games/{GAME_NAME}/GameManifest.json, cloning its icon/thumbnail
        /// alongside the manifest.
        /// Fails with <see cref="OperationErrorType.Conflict"/> if 
        /// a game with the same Id (Name + InstallationPath) is already registered.
        /// </summary>
        OperationResult Save(GameEntry entry);

        /// <summary>Loads every registered game, skipping manifests that are missing or malformed.</summary>
        List<GameEntry> LoadAll();

        /// <summary>
        /// Removes a game from the library. Only deletes Reflict's own copy of its data (manifest +
        /// imported mods), the original installation at InstallationPath is never touched.
        /// </summary>
        OperationResult RemoveGame(string gameId);
    }
}
