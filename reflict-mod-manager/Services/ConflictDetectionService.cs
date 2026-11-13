using reflict_mod_manager.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace reflict_mod_manager.Services
{
    /// <summary>JSON-free implementation of <see cref="IConflictDetectionService"/>.</summary>
    public class ConflictDetectionService : IConflictDetectionService
    {
        public List<ConflictReport> DetectConflicts(IReadOnlyList<Mod> enabledModsInLoadOrder)
        {
            // Keyed by Target+RelativePath, not RelativePath alone - two mods can coincidentally use
            // the same relative path for completely unrelated files if they target different places
            // (e.g. one's "readme.txt" goes into GameInstallation, another's into a Documents PATH).
            var claimants = new Dictionary<string, (string Target, string RelativePath, List<string> ModIds)>(StringComparer.OrdinalIgnoreCase);

            foreach (var mod in enabledModsInLoadOrder)
            {
                // Claim files for each mod
                foreach (var file in mod.Files)
                {
                    var key = $"{file.Target} {file.RelativePath}";
                    if (!claimants.TryGetValue(key, out var entry))
                        claimants[key] = entry = (file.Target, file.RelativePath, new List<string>());

                    entry.ModIds.Add(mod.ModId);
                }
            }

            // Locate conflicts by finding files claimed by more than one mod
            return claimants.Values
                .Where(entry => entry.ModIds.Count > 1)
                .Select(entry => new ConflictReport
                {
                    // RelativePath is stored with '\', normalized so the label doesn't mix separators
                    RelativeFilePath = $"{entry.Target}/{entry.RelativePath.Replace('\\', '/')}",
                    ConflictingModIds = entry.ModIds,
                    Resolved = false
                })
                .ToList();
        }
    }
}
