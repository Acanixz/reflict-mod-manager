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
    /// <param name="createHome"></param>
    public class GameViewModelFactory(
        IGameEntryService gameEntryService,
        ICompilationService compilationService,
        IPathMappingService pathMappingService,
        IModLibraryService modLibraryService,
        IConflictDetectionService conflictDetectionService,
        IFilePickerService filePickerService,
        INavigationService navigation,
        Func<HomeViewModel> createHome,
        Func<AddGameViewModel> createAddGameViewModel) : IGameViewModelFactory
    {
        /// <summary>
        /// Creates a new <see cref="GameViewModel"/> for the specified <see cref="GameEntry"/>.
        /// Check class summary for why this is a factory rather than a service.
        /// </summary>
        /// <param name="entry"></param>
        /// <returns>a new GameViewModel instance</returns>
        public GameViewModel Create(GameEntry entry) =>
            new(entry, gameEntryService, compilationService, pathMappingService, modLibraryService, conflictDetectionService,
                filePickerService, navigation, createHome(), createAddGameViewModel);
    }
}
