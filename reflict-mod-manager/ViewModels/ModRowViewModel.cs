using CommunityToolkit.Mvvm.ComponentModel;
using reflict_mod_manager.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// Presentation-only wrapper pairing a resolved <see cref="Models.Mod"/> with its
    /// <see cref="ModReference"/> inside a profile's load order.
    /// </summary>
    public partial class ModRowViewModel(Mod mod, ModReference reference) : ObservableObject
    {
        public Mod Mod { get; } = mod;
        public ModReference Reference { get; } = reference;

        public string Name => Mod.Name;
        public string Version => Mod.Version;
        public int FileCount => Mod.Files.Count;

        [ObservableProperty]
        public partial bool IsEnabled { get; set; } = reference.Enabled;

        /// <summary>
        /// One-line summary under the mod's name, counting files only; the per-file
        /// breakdown lives on the mod's details page.
        /// </summary>
        [ObservableProperty]
        public partial string ConflictLabel { get; set; } = "";

        /// <summary>Conflicts this mod takes part in, from the last detection.</summary>
        public IReadOnlyList<ConflictReport> Conflicts { get; private set; } = [];

        /// <summary>Raised when the user toggles the checkbox, so the owning ViewModel can
        /// recompute conflicts and persist the change.</summary>
        public event EventHandler? EnabledChanged;

        partial void OnIsEnabledChanged(bool value)
        {
            Reference.Enabled = value;
            EnabledChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>
        /// Stores this mod's conflicts and rebuilds <see cref="ConflictLabel"/>.
        /// </summary>
        public void SetConflicts(IReadOnlyList<ConflictReport> conflicts, bool usesPriorityOrder)
        {
            Conflicts = conflicts;

            if (conflicts.Count == 0)
            {
                ConflictLabel = "";
                return;
            }

            if (!usesPriorityOrder)
            {
                ConflictLabel = conflicts.Count == 1 ? "1 conflicting file" : $"{conflicts.Count} conflicting files";
                return;
            }

            var wins = conflicts.Count(conflict => conflict.ConflictingModIds[0] == Mod.ModId);
            var losses = conflicts.Count - wins;

            var parts = new List<string>(2);
            if (wins > 0)
                parts.Add($"overrides {CountFiles(wins)}");
            if (losses > 0)
                parts.Add($"overridden on {CountFiles(losses)}");

            ConflictLabel = string.Join(", ", parts);
        }

        internal static string CountFiles(int count) => count == 1 ? "1 file" : $"{count} files";
    }
}
