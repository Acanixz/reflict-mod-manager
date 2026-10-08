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
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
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
        private readonly IPathMappingService _pathMappingService;
        private readonly IModLibraryService _modLibraryService;
        private readonly IConflictDetectionService _conflictDetectionService;
        private readonly IFilePickerService _filePickerService;
        private readonly INavigationService _navigation;
        private readonly HomeViewModel _home;
        private readonly Func<AddGameViewModel> _createAddGameViewModel;

        public GameViewModel(
            GameEntry entry,
            IGameEntryService gameEntryService,
            ICompilationService compilationService,
            IPathMappingService pathMappingService,
            IModLibraryService modLibraryService,
            IConflictDetectionService conflictDetectionService,
            IFilePickerService filePickerService,
            INavigationService navigation,
            HomeViewModel home,
            Func<AddGameViewModel> createAddGameViewModel)
        {
            Entry = entry;
            _gameEntryService = gameEntryService;
            _compilationService = compilationService;
            _pathMappingService = pathMappingService;
            _modLibraryService = modLibraryService;
            _conflictDetectionService = conflictDetectionService;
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

        partial void OnSelectedProfileChanged(Profile? value) => RefreshMods();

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
                var resolvedMods = Mods.Where(row => row.IsEnabled).Select(row => row.Mod).ToList();

                var request = new CompilationRequest
                {
                    Game = Entry,
                    Instance = SelectedInstance,
                    Profile = SelectedProfile,
                    ResolvedMods = resolvedMods
                };

                var compileResult = await _compilationService.CompileAsync(request);
                if (!compileResult.Success)
                {
                    PlayError = compileResult.ErrorMessage;
                    return null;
                }

                // --- Link this instance's custom PATHs to the just-compiled profile's private copies ---
                var pathsResult = await AttachCustomPathsAsync(SelectedInstance, SelectedProfile);
                if (!pathsResult.Success)
                {
                    PlayError = pathsResult.ErrorMessage;
                    return null;
                }

                // --- Overlay each resolved mod's Custom-PATH-targeted files, replacing whatever the
                // previous compile placed there on a mod's behalf (never touching player saves/config) ---
                var overlayResult = await _pathMappingService.ApplyModOverlayAsync(SelectedInstance, SelectedProfile, resolvedMods);
                if (!overlayResult.Success)
                {
                    PlayError = overlayResult.ErrorMessage;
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
        /// Attaches every declared CustomPathEntry to the profile's private copy 
        /// and makes sure already-linked ones still point at it.
        /// </summary>
        private async Task<OperationResult> AttachCustomPathsAsync(GameInstance instance, Profile profile)
        {
            foreach (var customPath in instance.CustomPaths)
            {
                var attachResult = await _pathMappingService.BackupAndAttachAsync(instance, customPath);
                if (!attachResult.Success)
                    return attachResult;
            }

            return await _pathMappingService.RelinkActiveProfileAsync(instance, profile);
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

        // ---- Mods Tab ----

        public ObservableCollection<ModRowViewModel> Mods { get; } = new();

        [ObservableProperty]
        public partial ModRowViewModel? SelectedMod { get; set; }

        [ObservableProperty]
        public partial bool IsImportingMod { get; set; }

        [ObservableProperty]
        public partial string? ModsError { get; set; }

        /// <summary>
        /// Mods already in the game's shared library that aren't in the selected profile's
        /// load order yet. This lets a previously-removed mod be re-added without re-importing its folder.
        /// </summary>
        public ObservableCollection<Mod> AvailableLibraryMods { get; } = new();

        [ObservableProperty]
        public partial Mod? SelectedLibraryMod { get; set; }

        /// <summary>
        /// Rebuilds the Mods tab's rows from the selected profile's ModLoadOrder, resolving each
        /// ModReference against the game's shared library.
        /// Broken references are silently skipped.
        /// </summary>
        private void RefreshMods()
        {
            // --- Unsubscribe from old rows and clear collection ---
            foreach (var row in Mods)
                row.EnabledChanged -= OnModRowEnabledChanged;

            Mods.Clear();
            SelectedMod = null;

            if (SelectedInstance is null || SelectedProfile is null)
            {
                AvailableLibraryMods.Clear();
                SelectedLibraryMod = null;
                return;
            }

            // --- Rebuild the rows from updated profile load order and library ---
            var library = _modLibraryService.ListModsForGame(Entry.Id).ToDictionary(mod => mod.ModId);
            foreach (var reference in SelectedProfile.ModLoadOrder)
            {
                if (!library.TryGetValue(reference.ModId, out var mod))
                    continue;

                var row = new ModRowViewModel(mod, reference);
                row.EnabledChanged += OnModRowEnabledChanged;
                Mods.Add(row);
            }

            RefreshAvailableLibraryMods(library.Values);
            RefreshConflicts();
        }

        /// <summary>
        /// Recomputes which of the game's library mods aren't referenced by the selected
        /// profile yet.
        /// </summary>
        private void RefreshAvailableLibraryMods(IEnumerable<Mod> library)
        {
            var referencedModIds = SelectedProfile!.ModLoadOrder.Select(reference => reference.ModId).ToHashSet();

            AvailableLibraryMods.Clear();
            foreach (var mod in library.Where(mod => !referencedModIds.Contains(mod.ModId)))
                AvailableLibraryMods.Add(mod);

            SelectedLibraryMod = null;
        }

        private void OnModRowEnabledChanged(object? sender, EventArgs e)
        {
            RefreshConflicts();
            PersistSelectedInstance();
        }

        /// <summary>
        /// Recomputes per-row conflict labels from every currently-enabled mod, most to least prioritary.
        /// </summary>
        private void RefreshConflicts()
        {
            var enabledModsInOrder = Mods.Where(row => row.IsEnabled).Select(row => row.Mod).ToList();
            var conflicts = _conflictDetectionService.DetectConflicts(enabledModsInOrder);

            foreach (var row in Mods)
                row.ConflictLabel = "";

            foreach (var conflict in conflicts)
            {
                foreach (var modId in conflict.ConflictingModIds)
                {
                    var row = Mods.FirstOrDefault(r => r.Mod.ModId == modId);
                    if (row is null)
                        continue;

                    row.ConflictLabel = row.ConflictLabel.Length == 0
                        ? $"conflicts on {conflict.RelativeFilePath}"
                        : $"{row.ConflictLabel}; {conflict.RelativeFilePath}";
                }
            }
        }

        /// <summary>
        /// Saves the selected instance after mod load-order changes 
        /// (add/remove/reorder/enable mods).
        /// </summary>
        private void PersistSelectedInstance()
        {
            if (SelectedInstance is not null)
                _gameEntryService.UpdateInstance(Entry.Id, SelectedInstance);
        }

        /// <summary>
        /// Imports a mod from a local folder into the game's shared library (RF03's "folder" half)
        /// and appends it, enabled, to the selected profile's load order as a new ModReference.
        /// </summary>
        [RelayCommand]
        private async Task InstallMod()
        {
            if (SelectedInstance is null || SelectedProfile is null)
                return;

            var sourcePath = await _filePickerService.PickFolderAsync(
                new FolderPickerOpenOptions { Title = "Select the mod's folder" });
            if (sourcePath is null)
                return;

            IsImportingMod = true;
            ModsError = null;

            try
            {
                var importResult = await _modLibraryService.ImportModAsync(Entry.Id, sourcePath);
                if (!importResult.Success || importResult.Value is null)
                {
                    ModsError = importResult.ErrorMessage;
                    return;
                }

                SelectedProfile.ModLoadOrder.Add(new ModReference
                {
                    ModId = importResult.Value.ModId,
                    Version = importResult.Value.Version,
                    Enabled = true
                });

                PersistSelectedInstance();
                RefreshMods();
            }
            finally
            {
                IsImportingMod = false;
            }
        }

        /// <summary>Re-attaches a mod that's already in the game's shared library.</summary>
        [RelayCommand]
        private void AddExistingMod()
        {
            if (SelectedProfile is null || SelectedLibraryMod is null)
                return;

            SelectedProfile.ModLoadOrder.Add(new ModReference
            {
                ModId = SelectedLibraryMod.ModId,
                Version = SelectedLibraryMod.Version,
                Enabled = true
            });

            PersistSelectedInstance();
            RefreshMods();
        }

        /// <summary>
        /// Removes a ModReference from the profile's load order.
        /// The imported mod itself stays in the game's shared library 
        /// (removing it there entirely is TCC III scope).
        /// </summary>
        [RelayCommand]
        private void RemoveModReference(ModRowViewModel? row)
        {
            if (row is null || SelectedProfile is null)
                return;

            SelectedProfile.ModLoadOrder.Remove(row.Reference);
            PersistSelectedInstance();
            RefreshMods();
        }

        [RelayCommand]
        private void MoveModUp(ModRowViewModel? row) => MoveModReference(row, -1);

        [RelayCommand]
        private void MoveModDown(ModRowViewModel? row) => MoveModReference(row, 1);

        /// <summary>Swaps a ModReference's position in the load order - first is most prioritary.</summary>
        private void MoveModReference(ModRowViewModel? row, int delta)
        {
            if (row is null || SelectedProfile is null)
                return;

            var order = SelectedProfile.ModLoadOrder;
            var index = order.IndexOf(row.Reference);
            var newIndex = index + delta;
            if (index < 0 || newIndex < 0 || newIndex >= order.Count)
                return;

            (order[index], order[newIndex]) = (order[newIndex], order[index]);
            PersistSelectedInstance();
            RefreshMods();
            SelectedMod = Mods.FirstOrDefault(m => m.Reference == row.Reference);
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

        /// <summary>
        /// Removes a game entry from the library, restoring it back to its original state
        /// </summary>
        /// <returns></returns>
        [RelayCommand]
        private async Task RemoveGame()
        {
            // --- Detach every instance's Custom PATHs first, so the user can still access them afterward ---
            foreach (var instance in Entry.Instances)
            {
                var detachResult = await _pathMappingService.DetachAsync(instance);
                if (!detachResult.Success)
                {
                    RemoveGameError = detachResult.ErrorMessage;
                    return;
                }
            }

            // --- Finally, remove the game entry itself from the mod manager's library ---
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
