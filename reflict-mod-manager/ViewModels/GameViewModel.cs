using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using reflict_mod_manager.Models;
using reflict_mod_manager.Services;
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

        public GameViewModel(GameEntry entry, IGameEntryService gameEntryService, INavigationService navigation, HomeViewModel home)
        {
            Entry = entry;
            _gameEntryService = gameEntryService;
            _navigation = navigation;
            _home = home;

            Profiles = new ObservableCollection<Profile>(entry.Profiles);
            SelectedProfile = Profiles.Count > 0 ? Profiles[0] : null;
        }

        public GameEntry Entry { get; }

        public string GameName => Entry.Name;
        public string InstallationPath => Entry.InstallationPath;
        public string ExecutablePath => Entry.ExecutablePath;
        public string ThumbnailPath => Entry.ThumbnailPath;
        public string IconPath => Entry.IconPath;

        public ObservableCollection<Profile> Profiles { get; }

        [ObservableProperty]
        public partial Profile? SelectedProfile { get; set; }

        [ObservableProperty]
        public partial string? RemoveGameError { get; set; }

        // TODO: removing a game unlinks it from the mod manager. Once compilation/PATH
        // linking exist, this must also call IPathMappingService.DetachAsync
        // (and drop any compiled GameInstallation hard links) before deleting Reflict's own copy.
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
