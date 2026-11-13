using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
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
        private readonly ILinkService _linkService;
        private readonly INavigationService _navigation;
        private readonly HomeViewModel _home;
        private readonly IGameViewModelFactory _gameViewModelFactory;

        public AddGameViewModel(
            IFilePickerService filePickerService,
            IGameEntryService gameEntryService,
            ILinkService linkService,
            INavigationService navigation,
            HomeViewModel home,
            IGameViewModelFactory gameViewModelFactory)
        {
            _filePickerService = filePickerService;
            _gameEntryService = gameEntryService;
            _linkService = linkService;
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

        /// <summary>
        /// Is the icon taken from the executable rather than picked by the user
        /// </summary>
        [ObservableProperty]
        public partial bool IsIconFromExecutable { get; set; }

        [RelayCommand]
        private async Task BrowseIcon()
        {
            var path = await _filePickerService.BrowseImageAsync();
            if (path is null) return;

            ClearExecutableIcon();
            IconPath = path;
        }

        /// <summary>
        /// New games only: an installation added to an existing game keeps that game's icon.
        /// </summary>
        private bool CanUseExecutableIcon => IsNewGame && (string.IsNullOrEmpty(IconPath) || IsIconFromExecutable);

        /// <summary>
        /// Uses the executable's own icon while the user hasn't picked one, but selected an executable.
        /// </summary>
        private async Task UseExecutableIconAsync(string executablePath)
        {
            if (!CanUseExecutableIcon)
                return;

            var extractedPath = await Task.Run(() => ExecutableIcon.ExtractToTempFile(executablePath));

            // The user may have picked an icon or another executable in the meantime
            if (!CanUseExecutableIcon || ExecutablePath != executablePath)
            {
                ExecutableIcon.DeleteTempFile(extractedPath);
                return;
            }

            ClearExecutableIcon();
            if (extractedPath is null)
                return;

            IconPath = extractedPath;
            IsIconFromExecutable = true;
        }

        /// <summary>Drops an icon taken from the executable, deleting its temporary file; a picked one stays.</summary>
        private void ClearExecutableIcon()
        {
            if (!IsIconFromExecutable)
                return;

            ExecutableIcon.DeleteTempFile(IconPath);
            IconPath = "";
            IsIconFromExecutable = false;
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
        [NotifyPropertyChangedFor(nameof(VolumeWarning))]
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

            DuplicateInstallationWarning = FindDuplicateInstallationWarning(value);
        }

        /// <summary>
        /// Warns, without blocking the registration, that this folder is already registered as some game's
        /// installation. Refusing it outright is planned for TCC III.
        /// </summary>
        [ObservableProperty]
        public partial string DuplicateInstallationWarning { get; set; } = "";

        private string FindDuplicateInstallationWarning(string installationPath)
        {
            if (string.IsNullOrWhiteSpace(installationPath))
                return "";

            foreach (var game in _gameEntryService.LoadAll())
            {
                var instance = game.Instances.FirstOrDefault(i => PathHelper.PathsAreEqual(i.InstallationPath, installationPath));
                if (instance is null)
                    continue;

                var label = string.IsNullOrWhiteSpace(instance.Label) ? "" : $" (\"{instance.Label}\")";
                var registeredAs = game.Id == ExistingGame?.Id ? $"one of this game's installations{label}" : $"{game.Name}{label}";
                return $"This folder is already registered as {registeredAs}. Registering it again is allowed, but it's usually a mistake!";
            }

            return "";
        }

        /// <summary>
        /// Warns, without blocking the registration, that hard links can't reach an
        /// installation on another volume, so compiling it will be refused.
        /// </summary>
        public string VolumeWarning =>
            string.IsNullOrWhiteSpace(InstallationPath) || _linkService.IsSameVolume(InstallationPath, AppPaths.GamesFolderPath)
                ? ""
                : $"This folder is on a different drive than Reflict's library ({Path.GetPathRoot(AppPaths.GamesFolderPath)}). " +
                  "You can register it, but you won't be able to play it until both are on the same drive.";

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
            await UseExecutableIconAsync(path);
        }

        partial void OnExecutablePathChanged(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                ClearExecutableIcon();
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

            var error = ValidateCustomPath(path);
            if (error is not null)
            {
                await ShowMessage("Invalid path", error, Icon.Warning);
                return;
            }

            CustomPathValue = path;
        }

        /// <summary>
        /// Refuses folders Reflict must never replace with a link: a volume root, and
        /// anything overlapping the installation or Reflict's own folder (library, logs, settings).
        /// </summary>
        /// <returns>The reason it's refused, or null if the path is acceptable.</returns>
        private string? ValidateCustomPath(string path)
        {
            if (PathHelper.IsVolumeRoot(path))
                return "A custom PATH can't be the root of a drive.";

            if (PathHelper.PathsOverlap(path, InstallationPath))
                return "A custom PATH can't be the same as, contain, or be contained by the game installation folder.";

            if (PathHelper.PathsOverlap(path, AppPaths.RootPath))
                return "A custom PATH can't be the same as, contain, or be contained by Reflict's own folder.";

            return null;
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
                // Save doesn't return Conflict yet: an already-registered folder is only warned about for now
                // (DuplicateInstallationWarning). Refusing it in Save and AddInstance is planned for TCC III.
                var title = result.ErrorType == OperationErrorType.Conflict ? "Game already registered" : "Couldn't save this game";
                await ShowMessage(title, result.ErrorMessage, Icon.Error);
                return;
            }

            // Save already copied it into the game's folder as icon.ico
            if (IsIconFromExecutable)
                ExecutableIcon.DeleteTempFile(IconPath);

            _navigation.NavigateTo(_gameViewModelFactory.Create(entry));
        }

        [RelayCommand]
        private void Cancel()
        {
            ClearExecutableIcon();
            _navigation.NavigateTo(_home);
        }

        private static Task ShowMessage(string title, string message, Icon icon) =>
            Dialogs.ShowMessageAsync(title, message, icon);
    }
}
