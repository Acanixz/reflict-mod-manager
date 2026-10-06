using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using System;
using System.ComponentModel;
using System.Diagnostics;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>Drives the splash window shown while the service/DI graph starts.</summary>
    public partial class SplashViewModel : ViewModelBase
    {
        [ObservableProperty]
        public partial string StatusText { get; set; } = "Starting...";

        [ObservableProperty]
        public partial double Progress { get; set; }

        /// <summary>
        /// True while waiting on something with no known duration
        /// (e.g. the user clicking through the admin consent dialog).
        /// </summary>
        [ObservableProperty]
        public partial bool IsProgressIndeterminate { get; set; }

        /// <summary>
        /// True while Reflict is explaining why it needs to relaunch itself elevated, before the
        /// native Windows UAC prompt appears, see App.HandleMissingAdminPrivilegeAsync.
        /// </summary>
        [ObservableProperty]
        public partial bool NeedsAdminConsent { get; set; }

        [ObservableProperty]
        public partial bool DontShowAdminExplanationAgain { get; set; }

        public event Action? AdminAccessGranted;
        public event Action? AdminAccessDeclined;

        [RelayCommand]
        private void GrantAdminAccess() => AdminAccessGranted?.Invoke();

        [RelayCommand]
        private void DeclineAdminAccess() => AdminAccessDeclined?.Invoke();

        [RelayCommand]
        private static void OpenHardLinkExplanation()
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://en.wikipedia.org/wiki/Hard_link",
                    UseShellExecute = true
                });
            }
            catch (Win32Exception)
            {
                // No default browser registered or similar -- nothing to recover into, the link is optional.
            }
        }

        public string ProgramVersion => AppInfo.ProgramVersion;
    }
}
