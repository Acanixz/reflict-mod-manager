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
            var claimantsByRelativePath = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            foreach (var mod in enabledModsInLoadOrder)
            {
                // Claim files for each mod
                foreach (var file in mod.Files)
                {
                    if (!claimantsByRelativePath.TryGetValue(file.RelativePath, out var modIds))
                        claimantsByRelativePath[file.RelativePath] = modIds = new List<string>();

                    modIds.Add(mod.ModId);
                }
            }

            // Locate conflicts by finding files claimed by more than one mod
            return claimantsByRelativePath
                .Where(pair => pair.Value.Count > 1)
                .Select(pair => new ConflictReport
                {
                    RelativeFilePath = pair.Key,
                    ConflictingModIds = pair.Value,
                    Resolved = false
                })
                .ToList();
        }
    }
}
