using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using reflict_mod_manager.Models;
using reflict_mod_manager.Services;
using System;
using System.Collections.ObjectModel;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// A registered game's page.
    /// Most of the data is placeholder for now.
    /// </summary>
    public partial class GameViewModel : ViewModelBase
    {
        private readonly IGameEntryService _gameEntryService;
        private readonly INavigationService _navigation;
        private readonly HomeViewModel _home;
        private readonly Func<AddGameViewModel> _createAddGameViewModel;

        public GameViewModel(
            GameEntry entry,
            IGameEntryService gameEntryService,
            INavigationService navigation,
            HomeViewModel home,
            Func<AddGameViewModel> createAddGameViewModel)
        {
            Entry = entry;
            _gameEntryService = gameEntryService;
            _navigation = navigation;
            _home = home;
            _createAddGameViewModel = createAddGameViewModel;

            Instances = new ObservableCollection<GameInstance>(entry.Instances);
            SelectedInstance = Instances.Count > 0 ? Instances[0] : null;
        }

        public GameEntry Entry { get; }

        public string GameName => Entry.Name;
        public string ThumbnailPath => Entry.ThumbnailPath;
        public string IconPath => Entry.IconPath;

        public ObservableCollection<GameInstance> Instances { get; }

        /// <summary>Shows instance picker once there's more than one to pick from.</summary>
        public bool HasMultipleInstances => Instances.Count > 1;

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(InstallationPath))]
        [NotifyPropertyChangedFor(nameof(ExecutablePath))]
        public partial GameInstance? SelectedInstance { get; set; }

        public string InstallationPath => SelectedInstance?.InstallationPath ?? "";
        public string ExecutablePath => SelectedInstance?.ExecutablePath ?? "";

        public ObservableCollection<Profile> Profiles { get; } = new();

        [ObservableProperty]
        public partial Profile? SelectedProfile { get; set; }

        partial void OnSelectedInstanceChanged(GameInstance? value)
        {
            Profiles.Clear();
            if (value is not null)
                foreach (var profile in value.Profiles)
                    Profiles.Add(profile);

            SelectedProfile = Profiles.Count > 0 ? Profiles[0] : null;
        }

        [ObservableProperty]
        public partial string? RemoveGameError { get; set; }

        [RelayCommand]
        private void AddInstallation()
        {
            var addGame = _createAddGameViewModel();
            addGame.ExistingGame = Entry;
            _navigation.NavigateTo(addGame);
        }

        // TODO: removing a game unlinks it from the mod manager. Once compilation/PATH
        // linking exist, this must also call IPathMappingService.DetachAsync for every
        // instance (and drop any compiled GameInstallation hard links) before deleting
        // Reflict's own copy.
        [RelayCommand]
        private void RemoveGame()
        {
            var result = _gameEntryService.RemoveGame(Entry.Id);
            if (!result.Success)
            {
                RemoveGameError = result.ErrorMessage;
                return;
            }

            _navigation.NavigateTo(_home);
        }
    }
}
