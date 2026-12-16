using Avalonia.Media.Imaging;
using Avalonia.Platform;
using System;
using System.Diagnostics;

namespace reflict_mod_manager.Helpers
{
    /// <summary>
    /// Bundled placeholder images for the application
    /// </summary>
    public static class AppImages
    {
        /// <summary>Shown behind a game thumbnail that is unset, missing or unreadable.</summary>
        public static Bitmap? NoThumbnail { get; } = Load("Assets/Thumbnail.png");

        /// <summary>Shown behind a game icon that is unset, missing or unreadable.</summary>
        public static Bitmap? NoIcon { get; } = Load("Assets/PlaceholderIcon.png");

        private static Bitmap? Load(string assetPath)
        {
            try
            {
                var assembly = typeof(AppImages).Assembly.GetName().Name;
                using var stream = AssetLoader.Open(new Uri($"avares://{assembly}/{assetPath}"));
                return new Bitmap(stream);
            }
            catch (Exception ex)
            {
                // A missing or corrupt bundled asset must not take the window down: the
                // control simply renders nothing, exactly as it did before the placeholder.
                Trace.WriteLine($"Failed to load bundled image '{assetPath}': {ex.Message}");
                return null;
            }
        }
    }
}
