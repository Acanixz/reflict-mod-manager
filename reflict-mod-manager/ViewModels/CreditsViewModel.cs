using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Reflection;

namespace reflict_mod_manager.ViewModels
{
    public partial class CreditsViewModel : ViewModelBase
    {
        public string ProgramVersion => AppInfo.ProgramVersion;

        public ObservableCollection<string> Contributors { get; } = new(LoadContributors());

        /// <summary>Loads contributor names from CREDITS.md.</summary>
        private static IEnumerable<string> LoadContributors()
        {
            var assembly = Assembly.GetExecutingAssembly();
            using var stream = assembly.GetManifestResourceStream("CREDITS.md");
            if (stream is null)
                yield break;

            using var reader = new StreamReader(stream);
            while (reader.ReadLine() is { } line)
            {
                var trimmed = line.Trim();
                if (trimmed.StartsWith("- "))
                    yield return trimmed[2..].Trim();
            }
        }
    }
}
