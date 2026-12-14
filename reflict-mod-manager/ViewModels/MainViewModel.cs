using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using reflict_mod_manager.Models;
using reflict_mod_manager.Services;
using System;
using System.Collections.ObjectModel;
using System.Linq;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// Root ViewModel.
    /// Contains navbar + library on the left, contents the right.
    /// </summary>
    public partial class MainViewModel : ViewModelBase
    {
        private readonly INavigationService _navigation;
        private readonly IGameEntryService _gameEntryService;
        private readonly HomeViewModel _home;
        private readonly Func<AddGameViewModel> _createAddGameViewModel;
        private readonly IGameViewModelFactory _gameViewModelFactory;
        private readonly NotificationsViewModel _notificationsPage;

        public MainViewModel(
            INavigationService navigation,
            IGameEntryService gameEntryService,
            NotificationCenter notifications,
            HomeViewModel home,
            HelpViewModel help,
            SettingsViewModel settings,
            CreditsViewModel credits,
            NotificationsViewModel notificationsPage,
            Func<AddGameViewModel> createAddGameViewModel,
            IGameViewModelFactory gameViewModelFactory)
        {
            _navigation = navigation;
            _gameEntryService = gameEntryService;
            Notifications = notifications;
            _home = home;
            Help = help;
            Settings = settings;
            Credits = credits;
            _notificationsPage = notificationsPage;
            _createAddGameViewModel = createAddGameViewModel;
            _gameViewModelFactory = gameViewModelFactory;

            _navigation.Navigated += _ =>
            {
                CurrentPage = _navigation.CurrentView;
                RefreshLibrary();
                SyncSelectedLibraryEntryWithCurrentPage();
            };

            RefreshLibrary();
            _navigation.NavigateTo(_home);
        }

        public NotificationCenter Notifications { get; }
        public HelpViewModel Help { get; }
        public SettingsViewModel Settings { get; }
        public CreditsViewModel Credits { get; }

        [ObservableProperty]
        public partial ViewModelBase? CurrentPage { get; set; }

        public ObservableCollection<GameEntry> Library { get; } = new();

        [ObservableProperty]
        public partial GameEntry? SelectedLibraryEntry { get; set; }

        partial void OnSelectedLibraryEntryChanged(GameEntry? value)
        {
            if (value is null)
                return;

            // Exception: Game ViewModel is already loaded, just ignore it
            if (CurrentPage is GameViewModel current && current.Entry.Id == value.Id)
                return;

            _navigation.NavigateTo(_gameViewModelFactory.Create(value));
        }

        public string ProgramVersion => AppInfo.ProgramVersion;

        [RelayCommand]
        private void NavigateHome() => _navigation.NavigateTo(_home);

        [RelayCommand]
        private void NavigateHelp() => _navigation.NavigateTo(Help);

        [RelayCommand]
        private void NavigateSettings() => _navigation.NavigateTo(Settings);

        [RelayCommand]
        private void NavigateCredits() => _navigation.NavigateTo(Credits);

        [RelayCommand]
        private void ShowNotifications() => _navigation.NavigateTo(_notificationsPage);

        [RelayCommand]
        private void AddGame() => _navigation.NavigateTo(_createAddGameViewModel());

        private void RefreshLibrary()
        {
            var entries = _gameEntryService.LoadAll(out var manifestIssues)
                .OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            // RF23: a game whose manifest can't be read is simply absent from the list above, so it
            // would just go missing from the sidebar with nothing said about it.
            Notifications.PublishManifestIssues(manifestIssues, "game-manifest", "game",
                "This game stays out of the library until Reflict can read the file again. Nothing was "
                + "deleted: its installation, profiles and mods are all still on disk.");

            // Merge by Id instead of Clear()+re-add: GameEntry has no value equality.
            // Replacing the selection would make the ListBox's SelectedItem
            // lose its match and silently clear the sidebar highlight on every navigation
            // (this runs after every page change, including selecting a game itself).
            for (var i = Library.Count - 1; i >= 0; i--)
            {
                if (entries.All(e => e.Id != Library[i].Id))
                    Library.RemoveAt(i);
            }

            for (var i = 0; i < entries.Count; i++)
            {
                var existing = Library.FirstOrDefault(e => e.Id == entries[i].Id);
                if (existing is null)
                {
                    Library.Insert(i, entries[i]);
                }
                else
                {
                    var currentIndex = Library.IndexOf(existing);
                    if (currentIndex != i)
                        Library.Move(currentIndex, i);
                }
            }
        }

        /// <summary>
        /// Keeps the library selection in sync with the current page.
        /// Non-library pages (eg. Home, Settings, Help) will clear the selection.
        /// NOTE: mod details page still belongs to its game, so the game stays highlighted.
        /// </summary>
        private void SyncSelectedLibraryEntryWithCurrentPage()
        {
            var gameId = CurrentPage switch
            {
                GameViewModel game => game.Entry.Id,
                ModDetailsViewModel modDetails => modDetails.Game.Entry.Id,
                _ => null
            };
            SelectedLibraryEntry = gameId is null ? null : Library.FirstOrDefault(e => e.Id == gameId);
        }
    }
}
