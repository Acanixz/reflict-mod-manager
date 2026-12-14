using reflict_mod_manager.Models;
using System;
using System.IO;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>How prominently a <see cref="Notification"/> is presented.</summary>
    public enum NotificationSeverity
    {
        Information,
        Warning,
        Error
    }

    /// <summary>
    /// Presentation-only record of something worth telling the user about that shouldn't interrupt
    /// them with a modal dialog.
    /// </summary>
    public class Notification
    {
        public NotificationSeverity Severity { get; init; } = NotificationSeverity.Information;

        public string Title { get; init; } = "";

        public string Detail { get; init; } = "";

        /// <summary>
        /// Identifies a notification describing a lasting state ("this manifest can't be read"), so
        /// re-reporting it is ignored instead of stacking duplicates.
        /// Null for one-off events ("this compilation failed"), which always stack.
        /// </summary>
        public string? Key { get; init; }

        /// <summary>Timestamp from when the notification was created.</summary>
        public DateTimeOffset Timestamp { get; } = DateTimeOffset.Now;

        public string TimeText => Timestamp.ToString("HH:mm:ss");

        public string SeverityText => Severity switch
        {
            NotificationSeverity.Error => "Error",
            NotificationSeverity.Warning => "Warning",
            _ => "Info"
        };

        /// <summary>Builds the notice for a manifest the library scan couldn't read.</summary>
        /// <param name="issue">What the scan reported back.</param>
        /// <param name="keyPrefix">Namespaces the Key, so a game and a mod manifest never collide.</param>
        /// <param name="subject">What was skipped, for example "game".</param>
        /// <param name="consequence">What the user sees because of it.</param>
        public static Notification ForManifestIssue(ManifestIssue issue, string keyPrefix, string subject, string consequence) =>
            new()
            {
                Severity = NotificationSeverity.Error,
                Key = $"{keyPrefix}:{issue.ManifestPath}",
                Title = $"Couldn't read a {subject}'s manifest: {Path.GetFileName(issue.ManifestPath)}",
                Detail = $"{consequence}\n\n{issue.ErrorMessage}"
            };
    }
}
