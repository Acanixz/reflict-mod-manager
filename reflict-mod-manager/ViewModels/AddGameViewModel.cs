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
using System.Linq;
using System.Threading.Tasks;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// ViewModel used to add new games to the mod manager.
    /// </summary>
    public partial class AddGameViewModel : ViewModelBase
    {
        private readonly IFilePickerService _filePickerService;
        private readonly IGameEntryService _gameEntryService;
        private readonly INavigationService _navigation;
        private readonly HomeViewModel _home;
        private readonly IGameViewModelFactory _gameViewModelFactory;

        public AddGameViewModel(
            IFilePickerService filePickerService,
            IGameEntryService gameEntryService,
            INavigationService navigation,
            HomeViewModel home,
            IGameViewModelFactory gameViewModelFactory)
        {
            _filePickerService = filePickerService;
            _gameEntryService = gameEntryService;
            _navigation = navigation;
            _home = home;
            _gameViewModelFactory = gameViewModelFactory;
        }

        // ---- Mode: brand new game, or another installation of an existing one ----
        // Set right after construction (before navigating here), never changes afterwards.
        // see GameViewModel.AddInstallation for the "another installation" entry point.
        public GameEntry? ExistingGame { get; set; }

        // Is this adding an instance to an existing game? (opposite of IsNewGame)
        public bool IsAddingInstance => ExistingGame is not null;

        // Is this creating a brand new game entry? (opposite of IsAddingInstance)
        public bool IsNewGame => ExistingGame is null;

        public string HeaderTitle => IsAddingInstance ? $"Add installation - {ExistingGame!.Name}" : "Add game";
        public string HeaderSubtitle => IsAddingInstance
            ? "Register another copy of this game (Steam, GOG, a different disc...). It'll share the same mod library."
            : "Add a new game and set it up for modding.";

        [ObservableProperty]
        public partial string Label { get; set; } = "";

        // ---- Name ----
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveGameCommand))]
        [NotifyPropertyChangedFor(nameof(ValidationMessage))]
        public partial string Name { get; set; } = "";

        // ---- Icon / Thumbnail ----
        [ObservableProperty]
        public partial string IconPath { get; set; } = "";

        [ObservableProperty]
        public partial string ThumbnailPath { get; set; } = "";

        [RelayCommand]
        private async Task BrowseIcon()
        {
            var path = await _filePickerService.BrowseImageAsync();
            if (path is not null) IconPath = path;
        }

        [RelayCommand]
        private async Task BrowseThumbnail()
        {
            var path = await _filePickerService.BrowseImageAsync();
            if (path is not null) ThumbnailPath = path;
        }

        // ---- Installation Path ----
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ExecutablePathDisplay))]
        [NotifyPropertyChangedFor(nameof(ValidationMessage))]
        [NotifyCanExecuteChangedFor(nameof(BrowseExecutablePathCommand))]
        [NotifyCanExecuteChangedFor(nameof(BrowseCustomPathCommand))]
        [NotifyCanExecuteChangedFor(nameof(BrowseExcludedFolderCommand))]
        [NotifyCanExecuteChangedFor(nameof(SaveGameCommand))]
        public partial string InstallationPath { get; set; } = "";

        [RelayCommand]
        private async Task BrowseInstallPath()
        {
            var path = await _filePickerService.PickFolderAsync(
                new FolderPickerOpenOptions { Title = "Select the game's installation folder" });
            if (path is not null) InstallationPath = path;
        }

        partial void OnInstallationPathChanged(string value)
        {
            if (!string.IsNullOrWhiteSpace(ExecutablePath) && !PathHelper.IsPathInsideDirectory(ExecutablePath, value))
                ExecutablePath = "";

            CustomPathName = "";
            CustomPathValue = "";
            ExcludedFolderPath = "";

            // Custom PATHs and excluded folders were validated against the previous InstallationPath;
            // re-validating each one is more expensive than just asking the user to re-add them.
            CustomPaths.Clear();
            ExcludedFolders.Clear();
        }

        // ---- Executable Path ----
        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(ExecutablePathDisplay))]
        [NotifyCanExecuteChangedFor(nameof(SaveGameCommand))]
        [NotifyPropertyChangedFor(nameof(ValidationMessage))]
        public partial string ExecutablePath { get; set; } = "";

        public string ExecutablePathDisplay =>
            string.IsNullOrWhiteSpace(ExecutablePath) || string.IsNullOrWhiteSpace(InstallationPath)
                ? ExecutablePath
                : Path.GetRelativePath(InstallationPath, ExecutablePath);

        private bool CanBrowseExecutablePath() => !string.IsNullOrWhiteSpace(InstallationPath);

        [RelayCommand(CanExecute = nameof(CanBrowseExecutablePath))]
        private async Task BrowseExecutablePath()
        {
            var path = await _filePickerService.PickFileAsync(new FilePickerOpenOptions
            {
                Title = "Select the game's executable",
                FileTypeFilter = new[] { new FilePickerFileType("Executable (*.exe)") { Patterns = ["*.exe"] } }
            }, InstallationPath);
            if (path is null) return;

            if (!PathHelper.IsPathInsideDirectory(path, InstallationPath))
            {
                await ShowMessage("Invalid executable",
                    "The executable must be inside the installation folder.", Icon.Forbidden);
                return;
            }

            ExecutablePath = path;
        }

        // ---- Custom PATHs ----
        public ObservableCollection<CustomPathEntry> CustomPaths { get; } = new();

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCustomPathCommand))]
        public partial string CustomPathName { get; set; } = "";

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddCustomPathCommand))]
        public partial string CustomPathValue { get; set; } = "";

        private bool CanBrowseCustomPath() => !string.IsNullOrWhiteSpace(InstallationPath);

        [RelayCommand(CanExecute = nameof(CanBrowseCustomPath))]
        private async Task BrowseCustomPath()
        {
            var path = await _filePickerService.PickFolderAsync(new FolderPickerOpenOptions { Title = "Select a custom PATH" });
            if (path is null) return;

            // Resolve original path if the CustomPATH is a symlink from the sibling installation
            path = ResolveToSiblingExternalPath(path) ?? path;

            if (PathHelper.IsPathInsideDirectory(InstallationPath, path) ||
                PathHelper.IsPathInsideDirectory(path, InstallationPath) ||
                PathHelper.PathsAreEqual(path, InstallationPath))
            {
                await ShowMessage("Invalid path",
                    "A custom PATH can't be the same as, contain, or be contained by the installation folder.", Icon.Warning);
                return;
            }

            CustomPathValue = path;
        }

        /// <summary>
        /// If <paramref name="pickedPath"/> actually sits inside a sibling installation's already-
        /// attached Custom PATH, returns that sibling's original external path instead of Reflict's internal one.
        /// </summary>
        private string? ResolveToSiblingExternalPath(string pickedPath)
        {
            if (ExistingGame is null)
                return null;

            foreach (var instance in ExistingGame.Instances)
            {
                foreach (var customPath in instance.CustomPaths)
                {
                    if (!PathHelper.IsSymbolicLink(customPath.Path))
                        continue;

                    var target = PathHelper.ResolveSymbolicLinkTarget(customPath.Path);
                    if (target is not null && PathHelper.PathsAreEqual(target, pickedPath))
                        return customPath.Path;
                }
            }

            return null;
        }

        private bool CanAddCustomPath() => !string.IsNullOrWhiteSpace(CustomPathName) && !string.IsNullOrWhiteSpace(CustomPathValue);

        [RelayCommand(CanExecute = nameof(CanAddCustomPath))]
        private async Task AddCustomPath()
        {
            if (CustomPaths.Any(p => p.VariableName.Equals(CustomPathName, StringComparison.OrdinalIgnoreCase)))
            {
                await ShowMessage("Duplicate variable name", "A custom PATH with this name was already added.", Icon.Warning);
                return;
            }

            CustomPaths.Add(new CustomPathEntry { VariableName = CustomPathName, Path = CustomPathValue });
            CustomPathName = "";
            CustomPathValue = "";
        }

        [RelayCommand]
        private void RemoveCustomPath(CustomPathEntry entry) => CustomPaths.Remove(entry);

        // ---- Excluded Folders ----
        public ObservableCollection<ExcludedFolderEntry> ExcludedFolders { get; } = new();

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(AddExcludedFolderCommand))]
        public partial string ExcludedFolderPath { get; set; } = "";

        private bool CanBrowseExcludedFolder() => !string.IsNullOrWhiteSpace(InstallationPath);

        [RelayCommand(CanExecute = nameof(CanBrowseExcludedFolder))]
        private async Task BrowseExcludedFolder()
        {
            var path = await _filePickerService.PickFolderAsync(
                new FolderPickerOpenOptions { Title = "Select a folder to exclude" }, InstallationPath);
            if (path is null) return;

            if (!PathHelper.IsPathInsideDirectory(path, InstallationPath))
            {
                await ShowMessage("Invalid path", "The excluded folder must be inside the installation folder.", Icon.Warning);
                return;
            }

            if (PathHelper.PathsAreEqual(path, InstallationPath))
            {
                await ShowMessage("Invalid path", "The excluded folder can't be the installation folder itself.", Icon.Warning);
                return;
            }

            ExcludedFolderPath = path;
        }

        private bool CanAddExcludedFolder() => !string.IsNullOrWhiteSpace(ExcludedFolderPath);

        [RelayCommand(CanExecute = nameof(CanAddExcludedFolder))]
        private async Task AddExcludedFolder()
        {
            if (ExcludedFolders.Any(f => f.FullPath.Equals(ExcludedFolderPath, StringComparison.OrdinalIgnoreCase)))
            {
                await ShowMessage("Duplicate folder", "This folder was already excluded.", Icon.Warning);
                return;
            }

            ExcludedFolders.Add(new ExcludedFolderEntry
            {
                FullPath = ExcludedFolderPath,
                FolderName = Path.GetRelativePath(InstallationPath, ExcludedFolderPath)
            });
            ExcludedFolderPath = "";
        }

        [RelayCommand]
        private void RemoveExcludedFolder(ExcludedFolderEntry entry) => ExcludedFolders.Remove(entry);

        // ---- Validation / Save / Cancel ----
        public string ValidationMessage =>
            IsNewGame && string.IsNullOrWhiteSpace(Name)
                ? "Name and installation folder are required."
                : string.IsNullOrWhiteSpace(InstallationPath)
                    ? "Installation folder is required."
                    : string.IsNullOrWhiteSpace(ExecutablePath)
                        ? "Pick the game's executable."
                        : "";

        private bool CanSaveGame() =>
            (IsAddingInstance || !string.IsNullOrWhiteSpace(Name)) &&
            !string.IsNullOrWhiteSpace(InstallationPath) &&
            !string.IsNullOrWhiteSpace(ExecutablePath);

        [RelayCommand(CanExecute = nameof(CanSaveGame))]
        private async Task SaveGame()
        {
            if (IsAddingInstance)
            {
                var instanceInput = new GameInstanceInput
                {
                    Label = Label,
                    InstallationPath = InstallationPath,
                    ExecutablePath = ExecutablePath,
                    CustomPaths = CustomPaths.ToList(),
                    ExcludedFolders = ExcludedFolders.ToList()
                };

                var instanceResult = _gameEntryService.AddInstance(ExistingGame!.Id, instanceInput);
                if (!instanceResult.Success || instanceResult.Value is null)
                {
                    await ShowMessage("Couldn't add this installation", instanceResult.ErrorMessage, Icon.Error);
                    return;
                }

                _navigation.NavigateTo(_gameViewModelFactory.Create(instanceResult.Value));
                return;
            }

            var input = new GameEntryInput
            {
                Name = Name,
                IconPath = IconPath,
                ThumbnailPath = ThumbnailPath,
                Label = Label,
                InstallationPath = InstallationPath,
                ExecutablePath = ExecutablePath,
                CustomPaths = CustomPaths.ToList(),
                ExcludedFolders = ExcludedFolders.ToList()
            };

            var entry = _gameEntryService.BuildFromInput(input);
            var result = _gameEntryService.Save(entry);

            if (!result.Success)
            {
                var title = result.ErrorType == OperationErrorType.Conflict ? "Game already registered" : "Couldn't save this game";
                await ShowMessage(title, result.ErrorMessage, Icon.Error);
                return;
            }

            _navigation.NavigateTo(_gameViewModelFactory.Create(entry));
        }

        [RelayCommand]
        private void Cancel() => _navigation.NavigateTo(_home);

        private static Task ShowMessage(string title, string message, Icon icon) =>
            MessageBoxManager.GetMessageBoxStandard(title, message, ButtonEnum.Ok, icon).ShowAsync();
    }
}
