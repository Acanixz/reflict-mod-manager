using CommunityToolkit.Mvvm.Input;
using reflict_mod_manager.Models;
using reflict_mod_manager.Services;
using System;
using System.Collections.Generic;
using System.Linq;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// Mod details page, showing the mod's information and its current conflicts.
    /// </summary>
    public partial class ModDetailsViewModel : ViewModelBase
    {
        private readonly INavigationService _navigation;

        public ModDetailsViewModel(GameViewModel game, ModRowViewModel row, INavigationService navigation)
        {
            Game = game;
            Row = row;
            _navigation = navigation;

            var usesPriorityOrder = game.Entry.ConfResolutionMode == ConflictResolutionMode.PriorityOrder;
            var modNamesById = new Dictionary<string, string>();
            foreach (var mod in game.Mods)
                modNamesById.TryAdd(mod.Mod.ModId, mod.Name);
            string NameOf(string modId) => modNamesById.GetValueOrDefault(modId, modId);

            Conflicts = row.Conflicts
                .OrderBy(conflict => conflict.RelativeFilePath, StringComparer.OrdinalIgnoreCase)
                .Select(conflict => new ModConflictRow(
                    conflict.RelativeFilePath,
                    string.Join(", ", conflict.ConflictingModIds.Where(id => id != row.Mod.ModId).Select(NameOf)),
                    DescribeResult(conflict, row.Mod.ModId, usesPriorityOrder, NameOf)))
                .ToList();

            ConflictsSummary = DescribeConflicts(row, Conflicts.Count, usesPriorityOrder);
            LoadOrderText = $"{game.Mods.IndexOf(row) + 1} of {game.Mods.Count}";
        }

        /// <summary>The game page this one was opened from, and returns to.</summary>
        public GameViewModel Game { get; }
        public ModRowViewModel Row { get; }

        public string GameName => Game.GameName;
        public string Name => Row.Name;
        public string Author => Row.Mod.Author;
        public string Version => Row.Version;
        public int FileCount => Row.FileCount;
        public string InstalledPath => Row.Mod.InstalledPath;
        public string StatusText => Row.IsEnabled ? "Enabled" : "Disabled";

        /// <summary>Position in the profile's load order, 1 being the highest priority.</summary>
        public string LoadOrderText { get; }

        public IReadOnlyList<ModConflictRow> Conflicts { get; }
        public bool HasConflicts => Conflicts.Count > 0;
        public string ConflictsSummary { get; }

        [RelayCommand]
        private void Back() => _navigation.NavigateTo(Game);

        private static string DescribeResult(ConflictReport conflict, string modId, bool usesPriorityOrder, Func<string, string> nameOf)
        {
            if (!usesPriorityOrder)
                return "Blocks compiling";

            // Mods are listed most to least prioritary, so the first one wins the file (RN02)
            var winnerId = conflict.ConflictingModIds[0];
            return winnerId == modId ? "This mod wins" : $"{nameOf(winnerId)} wins";
        }

        private static string DescribeConflicts(ModRowViewModel row, int conflictCount, bool usesPriorityOrder)
        {
            if (!row.IsEnabled)
                return "This mod is disabled, conflict checking is skippped.";

            if (conflictCount == 0)
                return "No conflicts with the other enabled mods in this profile.";

            var files = conflictCount == 1 ? "1 file is" : $"{conflictCount} files are";
            return usesPriorityOrder
                ? $"{files} also in other enabled mods. The mod higher in the list wins each file."
                : $"{files} also in other enabled mods. Disable or remove one of the mods.";
        }
    }
}
