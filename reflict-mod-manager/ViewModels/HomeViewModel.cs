using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using reflict_mod_manager.Models;
using reflict_mod_manager.Services;
using System;
using System.Linq;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// Home screen: 
    /// - Three-step onboarding when the library is empty or
    /// - Continue playing card when library has games
    /// </summary>
    public partial class HomeViewModel : ViewModelBase, INavigationAware
    {
        private readonly IGameEntryService _gameEntryService;
        private readonly INavigationService _navigation;
        private readonly Func<AddGameViewModel> _createAddGameViewModel;
        private readonly IGameViewModelFactory _gameViewModelFactory;

        public HomeViewModel(
            IGameEntryService gameEntryService,
            INavigationService navigation,
            Func<AddGameViewModel> createAddGameViewModel,
            IGameViewModelFactory gameViewModelFactory)
        {
            _gameEntryService = gameEntryService;
            _navigation = navigation;
            _createAddGameViewModel = createAddGameViewModel;
            _gameViewModelFactory = gameViewModelFactory;

            Refresh();
        }

        [ObservableProperty]
        public partial bool HasGames { get; set; }

        /// <summary>
        /// The game shown on the "Continue" card.
        /// TODO: Reflict doesn't track play sessions yet, so this is the
        /// most recently registered game rather than a genuine "last played" one.
        /// </summary>
        [ObservableProperty]
        public partial GameEntry? ContinueGame { get; set; }

        public void OnNavigatedTo() => Refresh();

        private void Refresh()
        {
            var entries = _gameEntryService.LoadAll();
            HasGames = entries.Count > 0;
            ContinueGame = entries.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        }

        [RelayCommand]
        private void AddGame() => _navigation.NavigateTo(_createAddGameViewModel());

        [RelayCommand]
        private void ContinuePlaying()
        {
            if (ContinueGame is not null)
                _navigation.NavigateTo(_gameViewModelFactory.Create(ContinueGame));
        }
    }
}
