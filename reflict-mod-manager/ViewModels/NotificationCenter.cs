using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using reflict_mod_manager.Models;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// Session-scoped list of the non-modal notices shown in the window's status bar and on the
    /// notifications page.
    /// </summary>
    public partial class NotificationCenter : ObservableObject
    {
        /// <summary>
        /// Keys the user cleared using the "Clear All" button.
        /// </summary>
        private readonly HashSet<string> _dismissedKeys = new();

        public NotificationCenter()
        {
            Notifications.CollectionChanged += (_, _) =>
            {
                OnPropertyChanged(nameof(HasNotifications));
                OnPropertyChanged(nameof(AlertText));
            };
        }

        /// <summary>Newest first.</summary>
        public ObservableCollection<Notification> Notifications { get; } = new();

        public bool HasNotifications => Notifications.Count > 0;

        /// <summary>What the status bar's left item reads. Wired to running operations in TCC III.</summary>
        [ObservableProperty]
        public partial string StatusText { get; set; } = "Ready";

        /// <summary>Pulses the status bar's alert until the user opens the list.</summary>
        [ObservableProperty]
        public partial bool IsAlerting { get; set; }

        /// <summary>The status bar's alert label, counting the most severe kind present.</summary>
        public string AlertText
        {
            get
            {
                var errors = Notifications.Count(notification => notification.Severity == NotificationSeverity.Error);
                if (errors > 0)
                    return errors == 1 ? "1 error" : $"{errors} errors";

                var warnings = Notifications.Count(notification => notification.Severity == NotificationSeverity.Warning);
                if (warnings > 0)
                    return warnings == 1 ? "1 warning" : $"{warnings} warnings";

                return Notifications.Count == 1 ? "1 notification" : $"{Notifications.Count} notifications";
            }
        }

        /// <summary>
        /// Adds a notification, unless it carries a Key that's already listed or was cleared.
        /// </summary>
        public void Publish(Notification notification)
        {
            // Every publisher runs on the UI thread today (service calls are awaited back onto it),
            // but an ObservableCollection mutated off it would take the window down.
            if (!Dispatcher.UIThread.CheckAccess())
            {
                Dispatcher.UIThread.Post(() => Publish(notification));
                return;
            }

            if (notification.Key is not null &&
                (_dismissedKeys.Contains(notification.Key) ||
                 Notifications.Any(existing => existing.Key == notification.Key)))
            {
                return;
            }

            Notifications.Insert(0, notification);
            IsAlerting = true;
        }

        /// <summary>Reports every manifest a library scan couldn't read.</summary>
        public void PublishManifestIssues(IEnumerable<ManifestIssue> issues, string keyPrefix, string subject, string consequence)
        {
            foreach (var issue in issues)
                Publish(Notification.ForManifestIssue(issue, keyPrefix, subject, consequence));
        }

        /// <summary>Stops the status bar's pulse. Called when the notifications page is opened.</summary>
        public void MarkAllSeen() => IsAlerting = false;

        [RelayCommand]
        private void ClearAll()
        {
            foreach (var notification in Notifications)
            {
                if (notification.Key is not null)
                    _dismissedKeys.Add(notification.Key);
            }

            Notifications.Clear();
            MarkAllSeen();
        }
    }
}
