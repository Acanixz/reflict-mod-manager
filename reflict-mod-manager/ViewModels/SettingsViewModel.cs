using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using reflict_mod_manager.Models;
using reflict_mod_manager.Services;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>Program-wide settings screen.</summary>
    public partial class SettingsViewModel : ViewModelBase
    {
        private readonly ISettingsService _settingsService;
        private readonly INavigationService _navigation;
        private readonly HomeViewModel _home;
        private AppSettings _savedSettings;

        public SettingsViewModel(ISettingsService settingsService, INavigationService navigation, HomeViewModel home)
        {
            _settingsService = settingsService;
            _navigation = navigation;
            _home = home;
            _savedSettings = settingsService.Load();
            LoadFrom(_savedSettings);
            ApplyTheme();
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(IsLightTheme))]
        [NotifyPropertyChangedFor(nameof(IsDarkTheme))]
        [NotifyPropertyChangedFor(nameof(HasChanges))]
        [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
        public partial AppTheme Theme { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasChanges))]
        [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
        public partial bool FollowSystemTheme { get; set; }

        public bool IsLightTheme
        {
            get => Theme == AppTheme.Light;
            set { if (value) Theme = AppTheme.Light; }
        }

        public bool IsDarkTheme
        {
            get => Theme == AppTheme.Dark;
            set { if (value) Theme = AppTheme.Dark; }
        }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasChanges))]
        [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
        public partial bool ShowSplashScreen { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasChanges))]
        [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
        public partial bool ShowTipsOnHomeScreen { get; set; }

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasChanges))]
        [NotifyCanExecuteChangedFor(nameof(ApplyCommand))]
        public partial bool MinimizeWhilePlaying { get; set; }

        partial void OnThemeChanged(AppTheme value) => ApplyTheme();
        partial void OnFollowSystemThemeChanged(bool value) => ApplyTheme();

        [ObservableProperty]
        public partial string? SaveError { get; set; }

        /// <summary>
        /// Whether anything is waiting to be applied. AppSettings is a class, not a record, so
        /// there is no value equality to lean on; the editable fields are compared one by one.
        /// </summary>
        public bool HasChanges =>
            Theme != _savedSettings.Theme ||
            FollowSystemTheme != _savedSettings.FollowSystemTheme ||
            ShowSplashScreen != _savedSettings.ShowSplashScreen ||
            ShowTipsOnHomeScreen != _savedSettings.ShowTipsOnHomeScreen ||
            MinimizeWhilePlaying != _savedSettings.MinimizeWhilePlaying;

        /// <summary>
        /// Saves and applies the settings. Shows an error and reverts if saving fails.
        /// </summary>
        [RelayCommand(CanExecute = nameof(HasChanges))]
        private void Apply()
        {
            var settings = BuildSettings();
            var result = _settingsService.Save(settings);
            if (!result.Success)
            {
                LoadFrom(_savedSettings);
                SaveError = $"Couldn't save settings: {result.ErrorMessage}";
                return;
            }

            _savedSettings = settings;
            SaveError = null;

            // Triggers state changes, since no property setter ran to refresh "HasChanges".
            NotifyChangeState();
        }

        /// <summary>
        /// Discards the pending changes and leaves the screen. Stays enabled even with nothing
        /// changed, because it doubles as the way out of the page.
        /// </summary>
        [RelayCommand]
        private void Cancel()
        {
            LoadFrom(_savedSettings);
            SaveError = null;
            _navigation.NavigateTo(_home);
        }

        [RelayCommand]
        private void RestoreDefaults() => LoadFrom(new AppSettings());

        private void LoadFrom(AppSettings settings)
        {
            Theme = settings.Theme;
            FollowSystemTheme = settings.FollowSystemTheme;
            ShowSplashScreen = settings.ShowSplashScreen;
            ShowTipsOnHomeScreen = settings.ShowTipsOnHomeScreen;
            MinimizeWhilePlaying = settings.MinimizeWhilePlaying;
            ApplyTheme();

            // Setting a property to the value it already held raises nothing, so the command state
            // is refreshed explicitly instead of relying on the setters above.
            NotifyChangeState();
        }

        private void NotifyChangeState()
        {
            OnPropertyChanged(nameof(HasChanges));
            ApplyCommand.NotifyCanExecuteChanged();
        }

        /// <summary>
        /// Builds an AppSettings object from the current settings in the Viewmodel.
        /// Unedited fields are re-read from disk to prevent data desyncing.
        /// </summary>
        /// <returns></returns>
        private AppSettings BuildSettings()
        {
            var current = _settingsService.Load();

            return new AppSettings
            {
                Theme = Theme,
                FollowSystemTheme = FollowSystemTheme,
                ShowSplashScreen = ShowSplashScreen,
                ShowTipsOnHomeScreen = ShowTipsOnHomeScreen,
                MinimizeWhilePlaying = MinimizeWhilePlaying,
                SkipAdminElevationExplanation = current.SkipAdminElevationExplanation,
                LastPlayedGameId = current.LastPlayedGameId
            };
        }

        private void ApplyTheme()
        {
            if (Application.Current is null)
                return;

            Application.Current.RequestedThemeVariant = FollowSystemTheme
                ? ThemeVariant.Default
                : Theme == AppTheme.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
        }
    }
}
