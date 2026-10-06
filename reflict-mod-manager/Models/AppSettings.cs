namespace reflict_mod_manager.Models
{
    /// <summary>
    /// Application-wide settings, persisted at <see cref="Services.AppPaths.SettingsFilePath"/>
    /// (Settings.config, JSON content). Applies to Reflict itself, not to any single game.
    /// </summary>
    public class AppSettings
    {
        /// <summary>Interface language</summary>
        public string InterfaceLanguage { get; set; } = "en";

        public AppTheme Theme { get; set; } = AppTheme.Light;
        public bool FollowSystemTheme { get; set; }

        /// <summary>Interface text scale, e.g. 1.0 = "Normal (100%)"</summary>
        public double TextScale { get; set; } = 1.0;

        public bool ShowSplashScreen { get; set; } = true;
        public bool OpenLastPlayedGame { get; set; } = true;
        public bool ShowTipsOnHomeScreen { get; set; } = true;
        
        /// <summary>Skips Reflict's "why does this need administrator" explanation screen on startup.</summary>
        public bool SkipAdminElevationExplanation { get; set; }

        public bool CompileAutomaticallyOnPlay { get; set; } = true;
        public bool MinimizeWhilePlaying { get; set; }
        public bool AskBeforeLaunchingWithUnresolvedConflicts { get; set; }

        /// <summary>Id of the last game played, used to build the Home screen's "Continue" card.</summary>
        public string? LastPlayedGameId { get; set; }
    }
}
