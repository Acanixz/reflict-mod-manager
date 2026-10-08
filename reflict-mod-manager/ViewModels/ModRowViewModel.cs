using CommunityToolkit.Mvvm.ComponentModel;
using reflict_mod_manager.Models;
using System;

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

        [ObservableProperty]
        public partial string ConflictLabel { get; set; } = "";

        /// <summary>Raised when the user toggles the checkbox, so the owning ViewModel can
        /// recompute conflicts and persist the change.</summary>
        public event EventHandler? EnabledChanged;

        partial void OnIsEnabledChanged(bool value)
        {
            Reference.Enabled = value;
            EnabledChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
