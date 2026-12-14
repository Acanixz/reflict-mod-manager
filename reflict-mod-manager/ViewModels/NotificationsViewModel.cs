using reflict_mod_manager.Services;
using System.Collections.ObjectModel;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// The notifications page: everything <see cref="NotificationCenter"/> collected this session.
    /// </summary>
    public class NotificationsViewModel(NotificationCenter center) : ViewModelBase, INavigationAware
    {
        /// <summary>Notification center for this session.</summary>
        public NotificationCenter Center { get; } = center;

        public ObservableCollection<Notification> Notifications => Center.Notifications;

        /// <summary>
        /// Opening the page counts as having read them, which stops the status bar pulsing.
        /// The rows themselves stay until "Clear all".
        /// </summary>
        public void OnNavigatedTo() => Center.MarkAllSeen();
    }
}
