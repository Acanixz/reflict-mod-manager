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
        private readonly ISettingsService _settingsService;
        private readonly Func<AddGameViewModel> _createAddGameViewModel;
        private readonly IGameViewModelFactory _gameViewModelFactory;

        public HomeViewModel(
            IGameEntryService gameEntryService,
            INavigationService navigation,
            ISettingsService settingsService,
            Func<AddGameViewModel> createAddGameViewModel,
            IGameViewModelFactory gameViewModelFactory)
        {
            _gameEntryService = gameEntryService;
            _navigation = navigation;
            _settingsService = settingsService;
            _createAddGameViewModel = createAddGameViewModel;
            _gameViewModelFactory = gameViewModelFactory;

            Refresh();
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowTipOfTheDay))]
        public partial bool HasGames { get; set; }

        /// <summary>The game shown on the "Continue" card, or null until a game is played.</summary>
        [ObservableProperty]
        public partial GameEntry? ContinueGame { get; set; }

        /// <summary>Mirrors <see cref="AppSettings.ShowTipsOnHomeScreen"/>, re-read on every visit.</summary>
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ShowTipOfTheDay))]
        public partial bool ShowTips { get; set; }

        /// <summary>The tip box belongs to the "welcome back" screen, so it needs both conditions.</summary>
        public bool ShowTipOfTheDay => HasGames && ShowTips;

        public void OnNavigatedTo() => Refresh();

        /// <summary>
        /// Remembers <paramref name="gameId"/> as the last played game, so the "Continue" card
        /// points at it on the next visit. Called by <see cref="GameViewModel"/> after a launch.
        /// </summary>
        public void RememberLastPlayed(string gameId)
        {
            var settings = _settingsService.Load();
            settings.LastPlayedGameId = gameId;
            _settingsService.Save(settings);
        }

        private void Refresh()
        {
            var settings = _settingsService.Load();
            ShowTips = settings.ShowTipsOnHomeScreen;

            var entries = _gameEntryService.LoadAll();
            HasGames = entries.Count > 0;

            // No game played yet (or the last one was removed). Hide the card entirely.
            ContinueGame = settings.LastPlayedGameId is null
                ? null
                : entries.FirstOrDefault(e => e.Id == settings.LastPlayedGameId);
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
