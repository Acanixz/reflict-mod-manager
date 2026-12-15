using Microsoft.Extensions.Logging;
using reflict_mod_manager.Models;
using reflict_mod_manager.Services;
using System;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// HomeViewModel creates a GameViewModel for the "Continue" card, but
    /// the DI system would require a HomeViewModel to register a GameViewModel
    /// .. this is an infinite recursion, so we need a factory to break the cycle.
    /// </summary>
    /// <param name="gameEntryService"></param>
    /// <param name="compilationService"></param>
    /// <param name="pathMappingService"></param>
    /// <param name="modLibraryService"></param>
    /// <param name="conflictDetectionService"></param>
    /// <param name="filePickerService"></param>
    /// <param name="navigation"></param>
    /// <param name="notifications"></param>
    /// <param name="tray"></param>
    /// <param name="createHome"></param>
    /// <param name="createAddGameViewModel"></param>
    /// <param name="gameViewModelLogger"></param>
    public class GameViewModelFactory(
        IGameEntryService gameEntryService,
        ICompilationService compilationService,
        IPathMappingService pathMappingService,
        IModLibraryService modLibraryService,
        IConflictDetectionService conflictDetectionService,
        IFilePickerService filePickerService,
        INavigationService navigation,
        NotificationCenter notifications,
        TrayController tray,
        Func<HomeViewModel> createHome,
        Func<AddGameViewModel> createAddGameViewModel,
        ILogger<GameViewModel> gameViewModelLogger) : IGameViewModelFactory
    {
        /// <summary>
        /// Creates a new <see cref="GameViewModel"/> for the specified <see cref="GameEntry"/>.
        /// NOTE 1: Check class summary for why this is a factory rather than a service.
        /// NOTE 2: The page is built from the game's manifest on disk, not from 
        /// <paramref name="entry"/> itself to prevent diverging states in UI and on disk.
        /// </summary>
        /// <param name="entry">Identifies the game; only used as-is if its manifest can't be read.</param>
        /// <returns>a new GameViewModel instance</returns>
        public GameViewModel Create(GameEntry entry) =>
            new(gameEntryService.Load(entry.Id) ?? entry, gameEntryService, compilationService, pathMappingService,
                modLibraryService, conflictDetectionService, filePickerService, navigation, notifications, tray,
                createHome(), createAddGameViewModel, gameViewModelLogger);
    }
}
