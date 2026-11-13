using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace reflict_mod_manager.ViewModels
{
    public partial class HelpViewModel : ViewModelBase
    {
        private readonly List<HelpTopic> _allTopics = BuildTopics();

        public HelpViewModel() => ApplyFilter();

        public ObservableCollection<HelpTopic> Topics { get; } = new();

        [ObservableProperty]
        public partial string SearchText { get; set; } = "";

        partial void OnSearchTextChanged(string value) => ApplyFilter();

        private void ApplyFilter()
        {
            var matches = _allTopics.Where(t =>
                string.IsNullOrWhiteSpace(SearchText) ||
                t.Question.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                t.Answer.Contains(SearchText, StringComparison.OrdinalIgnoreCase));

            Topics.Clear();
            foreach (var topic in matches)
                Topics.Add(topic);
        }

        private static List<HelpTopic> BuildTopics() =>
        [
            new HelpTopic(
                "What does Reflict do to my game folder?",
                "Reflict creates a new folder for each profile, then fills it with hardlinks to the game files (see \"What are hardlinks?\"). " +
                "So you can have different copies of the game with different mods installed, all without touching the original game folder."),
            new HelpTopic(
                "Which mod wins when two mods change the same file?",
                "If your game has support for load order, Reflict will use the mod at the top of the list. " +
                "If your game doesn't support load order, the compilation will fail and you'll need to " +
                "manually resolve the conflict (disable or remove one of the mods from the profile). "),
            new HelpTopic(
                "What is the Vanilla profile?",
                "Before a newly added game is ready to use, you'll go through a short setup step " +
                "where you can adjust its install path, PATHs, and exclusions. That setup creates " +
                "your first profile, \"Vanilla\". It represents the game exactly as it was already " +
                "installed, which may already include mods from before Reflict. That's your " +
                "starting point."),
            new HelpTopic(
                "Where are my saves stored?",
                "Each profile keeps its own copy of the game's Custom PATHs (the save and settings folders declared when the game was added), " +
                "inside Reflict's folder at Games\\<game>\\Instances\\<installation>\\Profiles\\<profile>\\PATHs. " +
                "The original folder becomes a shortcut (symlink) to the active profile's copy, so the game still finds its saves where it expects them. " +
                "If you want to back up your saves, copy the profile's PATHs folder somewhere safe."),
            new HelpTopic(
                "I moved/uninstalled my game, now Reflict is broken. What do I do?",
                "Reflict will show a recovery screen for games with a missing folder." +
                " You can choose the new location for the base game, or remove it from the library." +
                " Mods and profiles will be preserved as long as you don't remove the game from the library."),
            new HelpTopic(
                "I uninstalled my game from outside Reflict, but the disk space is still taken. What happened?",
                "Profiles use hardlinks to create shortcuts to the original files. This means " +
                "that the game files are still on disk until all hardlinks are removed. " +
                "Just remove the game from the library and it'll finish freeing up the space."),
            new HelpTopic(
                "What are hardlinks?",
                "Hardlinks are like shortcuts, but they point to the same file on the disk instead of making a duplicate. " + 
                "This means that you can have 30 copies of the same game, but they all point to the same files, so it takes " +
                "up the same amount of space as one copy."),
            new HelpTopic(
                "How do I uninstall Reflict safely?",
                "Remove each game from your library first, from that game's Settings tab. Removing a " +
                "game puts its real folders back and deletes Reflict's shortcuts in the same step, so " +
                "once every game is removed, it's safe to delete Reflict's own folder. Note that " +
                "removing a game loses any profiles and mods you'd set up for it, reverting it back to the original, " +
                "untouched installation.")
        ];
    }
}
