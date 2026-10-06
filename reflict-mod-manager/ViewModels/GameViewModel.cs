using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MessageBox.Avalonia.Enums;
using MsBox.Avalonia;
using MsBox.Avalonia.Enums;
using reflict_mod_manager.Helpers;
using reflict_mod_manager.Models;
using reflict_mod_manager.Services;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Threading.Tasks;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// A registered game's page.
    /// Most of the data is placeholder for now.
    /// </summary>
    public partial class GameViewModel : ViewModelBase
    {
        private readonly IGameEntryService _gameEntryService;
        private readonly ICompilationService _compilationService;
        private readonly IFilePickerService _filePickerService;
        private readonly INavigationService _navigation;
        private readonly HomeViewModel _home;
        private readonly Func<AddGameViewModel> _createAddGameViewModel;

        public GameViewModel(
            GameEntry entry,
            IGameEntryService gameEntryService,
            ICompilationService compilationService,
            IFilePickerService filePickerService,
            INavigationService navigation,
            HomeViewModel home,
            Func<AddGameViewModel> createAddGameViewModel)
        {
            Entry = entry;
            _gameEntryService = gameEntryService;
            _compilationService = compilationService;
            _filePickerService = filePickerService;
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
        [NotifyPropertyChangedFor(nameof(CanPlay))]
        [NotifyPropertyChangedFor(nameof(CanConfirmSetup))]
        [NotifyPropertyChangedFor(nameof(MissingFolderMessage))]
        public partial GameInstance? SelectedInstance { get; set; }

        public string InstallationPath => SelectedInstance?.InstallationPath ?? "";
        public string ExecutablePath => SelectedInstance?.ExecutablePath ?? "";

        public ObservableCollection<Profile> Profiles { get; } = new();

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanPlay))]
        [NotifyPropertyChangedFor(nameof(CanConfirmSetup))]
        [NotifyPropertyChangedFor(nameof(NeedsSetup))]
        [NotifyPropertyChangedFor(nameof(IsReadyToPlay))]
        public partial Profile? SelectedProfile { get; set; }

        partial void OnSelectedInstanceChanged(GameInstance? value)
        {
            Profiles.Clear();
            if (value is not null)
                foreach (var profile in value.Profiles)
                    Profiles.Add(profile);

            SelectedProfile = Profiles.Count > 0 ? Profiles[0] : null;
            RefreshInstallationStatus();
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanPlay))]
        [NotifyPropertyChangedFor(nameof(CanConfirmSetup))]
        public partial bool IsCompiling { get; set; }

        [ObservableProperty]
        public partial string? PlayError { get; set; }

        public bool CanPlay => SelectedInstance is not null && SelectedProfile is not null && !IsCompiling;

        // ---- Play tab state: a game's Play tab is exactly one of three mutually exclusive panels ----

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(NeedsSetup))]
        [NotifyPropertyChangedFor(nameof(IsReadyToPlay))]
        public partial bool IsInstallationMissing { get; set; }

        /// <summary>First-time setup: the instance has a profile, but it's never been compiled.</summary>
        public bool NeedsSetup => !IsInstallationMissing && SelectedProfile is not null && SelectedProfile.Status == ProfileStatus.Draft;

        /// <summary>Normal state: already compiled at least once, folder still where it should be.</summary>
        public bool IsReadyToPlay => !IsInstallationMissing && SelectedProfile is not null && SelectedProfile.Status != ProfileStatus.Draft;

        private void RefreshInstallationStatus() =>
            IsInstallationMissing = SelectedInstance is not null && !Directory.Exists(SelectedInstance.InstallationPath);

        [RelayCommand]
        private void TryAgain() => RefreshInstallationStatus();

        [RelayCommand]
        private async Task LocateFolder()
        {
            if (SelectedInstance is null)
                return;

            var newInstallationPath = await _filePickerService.PickFolderAsync(
                new FolderPickerOpenOptions { Title = $"Select {GameName}'s new installation folder" });
            if (newInstallationPath is null)
                return;

            // The old ExecutablePath/ExcludedFolders are absolute paths rooted at the old
            // InstallationPath; re-anchor each one at the newly picked folder instead of trusting
            // it blindly, and bail out if the executable isn't where it's supposed to be.
            var relativeExecutablePath = Path.GetRelativePath(SelectedInstance.InstallationPath, SelectedInstance.ExecutablePath);
            var newExecutablePath = Path.Combine(newInstallationPath, relativeExecutablePath);

            if (!File.Exists(newExecutablePath))
            {
                await ShowMessage("Executable not found",
                    $"Couldn't find \"{relativeExecutablePath}\" inside this folder. Make sure you picked the right one.", Icon.Warning);
                return;
            }

            foreach (var excludedFolder in SelectedInstance.ExcludedFolders)
            {
                var relativeExcludedPath = Path.GetRelativePath(SelectedInstance.InstallationPath, excludedFolder.FullPath);
                excludedFolder.FullPath = Path.Combine(newInstallationPath, relativeExcludedPath);
            }

            SelectedInstance.InstallationPath = newInstallationPath;
            SelectedInstance.ExecutablePath = newExecutablePath;

            _gameEntryService.UpdateInstance(Entry.Id, SelectedInstance);

            OnPropertyChanged(nameof(InstallationPath));
            OnPropertyChanged(nameof(ExecutablePath));
            RefreshInstallationStatus();
        }

        public string MissingFolderTitle => $"Reflict can't find {GameName}";

        public string MissingFolderMessage =>
            $"The folder {SelectedInstance?.InstallationPath} isn't there anymore. It may have been moved or renamed, or it's on a drive that isn't plugged in.";

        // Count of profiles in the selected instance, used during recovery screen
        public int SafeProfileCount => SelectedInstance?.Profiles.Count ?? 0;

        // ---- Setup / Play ----

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(CanConfirmSetup))]
        public partial bool AcknowledgedUnlinkWarning { get; set; }

        public bool CanConfirmSetup => CanPlay && AcknowledgedUnlinkWarning;

        /// <summary>
        /// Compiles the selected profile.
        /// </summary>
        /// <returns>The path to the compiled game installation, or null if compilation failed.</returns>
        private async Task<string?> CompileSelectedProfileAsync()
        {
            if (SelectedInstance is null || SelectedProfile is null)
                return null;

            IsCompiling = true;
            PlayError = null;

            try
            {
                var request = new CompilationRequest
                {
                    Game = Entry,
                    Instance = SelectedInstance,
                    Profile = SelectedProfile
                };

                var compileResult = await _compilationService.CompileAsync(request);
                if (!compileResult.Success)
                {
                    PlayError = compileResult.ErrorMessage;
                    return null;
                }

                // --- Update instance's profile status and save it ---
                _gameEntryService.UpdateInstance(Entry.Id, SelectedInstance);
                OnPropertyChanged(nameof(NeedsSetup));
                OnPropertyChanged(nameof(IsReadyToPlay));

                return compileResult.GameInstallationPath;
            }
            finally
            {
                IsCompiling = false;
            }
        }

        /// <summary>
        /// Compiles the selected profile, used for first-time setup.
        /// Note: This is the same as Play, but without launching afterward.
        /// </summary>
        [RelayCommand]
        private Task Setup() => CompileSelectedProfileAsync();

        /// <summary>
        /// Compiles the selected profile and launches the game afterward.
        /// </summary>
        [RelayCommand]
        private async Task Play()
        {
            var gameInstallationPath = await CompileSelectedProfileAsync();
            if (gameInstallationPath is null || SelectedInstance is null)
                return;

            var launchResult = GameLauncher.Launch(SelectedInstance, gameInstallationPath);
            if (!launchResult.Success)
                PlayError = launchResult.ErrorMessage;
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

        [RelayCommand]
        private void NotNow() => _navigation.NavigateTo(_home);

        // TODO: removing a game unlinks it from the mod manager. Compiled GameInstallation/ hard
        // links are already safe (deleting them is just dropping Reflict's own directory entries,
        // the real install is untouched) - but once PATH linking exists, this must also call
        // IPathMappingService.DetachAsync for every instance first, since a PATH's symlink target
        // lives outside Reflict's folder and wouldn't be restored by deleting Reflict's own copy alone.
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

        private static Task ShowMessage(string title, string message, Icon icon) =>
            MessageBoxManager.GetMessageBoxStandard(title, message, ButtonEnum.Ok, icon).ShowAsync();
    }
}
