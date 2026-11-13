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
        public partial AppTheme Theme { get; set; }

        [ObservableProperty]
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
        public partial bool ShowSplashScreen { get; set; }

        [ObservableProperty]
        public partial bool OpenLastPlayedGame { get; set; }

        [ObservableProperty]
        public partial bool ShowTipsOnHomeScreen { get; set; }

        [ObservableProperty]
        public partial bool MinimizeWhilePlaying { get; set; }

        partial void OnThemeChanged(AppTheme value) => ApplyTheme();
        partial void OnFollowSystemThemeChanged(bool value) => ApplyTheme();

        [ObservableProperty]
        public partial string? SaveError { get; set; }

        /// <summary>
        /// Saves and applies the settings. Shows an error and reverts if saving fails.
        /// </summary>
        [RelayCommand]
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
        }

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
            OpenLastPlayedGame = settings.OpenLastPlayedGame;
            ShowTipsOnHomeScreen = settings.ShowTipsOnHomeScreen;
            MinimizeWhilePlaying = settings.MinimizeWhilePlaying;
            ApplyTheme();
        }

        private AppSettings BuildSettings() => new()
        {
            Theme = Theme,
            FollowSystemTheme = FollowSystemTheme,
            ShowSplashScreen = ShowSplashScreen,
            OpenLastPlayedGame = OpenLastPlayedGame,
            ShowTipsOnHomeScreen = ShowTipsOnHomeScreen,
            MinimizeWhilePlaying = MinimizeWhilePlaying,
            SkipAdminElevationExplanation = _savedSettings.SkipAdminElevationExplanation,
            LastPlayedGameId = _savedSettings.LastPlayedGameId
        };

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
