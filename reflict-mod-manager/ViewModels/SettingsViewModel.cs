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
        public partial bool CompileAutomaticallyOnPlay { get; set; }

        [ObservableProperty]
        public partial bool MinimizeWhilePlaying { get; set; }

        [ObservableProperty]
        public partial bool AskBeforeLaunchingWithUnresolvedConflicts { get; set; }

        partial void OnThemeChanged(AppTheme value) => ApplyTheme();
        partial void OnFollowSystemThemeChanged(bool value) => ApplyTheme();

        [RelayCommand]
        private void Apply()
        {
            _savedSettings = BuildSettings();
            _settingsService.Save(_savedSettings);
        }

        [RelayCommand]
        private void Cancel()
        {
            LoadFrom(_savedSettings);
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
            CompileAutomaticallyOnPlay = settings.CompileAutomaticallyOnPlay;
            MinimizeWhilePlaying = settings.MinimizeWhilePlaying;
            AskBeforeLaunchingWithUnresolvedConflicts = settings.AskBeforeLaunchingWithUnresolvedConflicts;
            ApplyTheme();
        }

        private AppSettings BuildSettings() => new()
        {
            Theme = Theme,
            FollowSystemTheme = FollowSystemTheme,
            ShowSplashScreen = ShowSplashScreen,
            OpenLastPlayedGame = OpenLastPlayedGame,
            ShowTipsOnHomeScreen = ShowTipsOnHomeScreen,
            CompileAutomaticallyOnPlay = CompileAutomaticallyOnPlay,
            MinimizeWhilePlaying = MinimizeWhilePlaying,
            AskBeforeLaunchingWithUnresolvedConflicts = AskBeforeLaunchingWithUnresolvedConflicts,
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
