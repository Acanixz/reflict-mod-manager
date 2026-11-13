using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;

namespace reflict_mod_manager.ViewModels
{
    public partial class CreditsViewModel : ViewModelBase
    {
        public string ProgramVersion => AppInfo.ProgramVersion;

        public ObservableCollection<string> Contributors { get; }

        public ObservableCollection<string> ThirdPartyCredits { get; }

        public CreditsViewModel()
        {
            var sections = LoadSections();
            Contributors = new(sections.GetValueOrDefault("Contributors", []));
            ThirdPartyCredits = new(sections.GetValueOrDefault("Third-party", []));
        }

        /// <summary>
        /// Reads CREDITS.md and groups its top-level "- " items by the "## " heading above them.
        /// Anything else (prose, the indented license texts) is kept in the file but not displayed.
        /// </summary>
        private static Dictionary<string, List<string>> LoadSections()
        {
            var sections = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var assembly = Assembly.GetExecutingAssembly();
            using var stream = assembly.GetManifestResourceStream("CREDITS.md");
            if (stream is null)
                return sections;

            List<string>? current = null;
            using var reader = new StreamReader(stream);
            while (reader.ReadLine() is { } line)
            {
                if (line.StartsWith("## "))
                {
                    var heading = line[3..].Trim();
                    if (!sections.TryGetValue(heading, out current))
                        sections[heading] = current = [];
                }
                else if (current is not null && line.StartsWith("- "))
                {
                    current.Add(line[2..].Trim());
                }
            }

            return sections;
        }
    }
}
