using Avalonia.Controls;
using Avalonia.Platform.Storage;
using System.IO;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Service responsible for handling file and folder picking operations using Avalonia's StorageProvider.
    /// </summary>
    /// <param name="mainWindow"></param>
    public class FilePickerService(Window mainWindow) : IFilePickerService
    {
        private readonly Window _mainWindow = mainWindow;

        public async Task<string?> PickFolderAsync(FolderPickerOpenOptions options, string? suggestedStartLocation = null)
        {
            options.SuggestedStartLocation = await GetStartLocationAsync(suggestedStartLocation);
            var folders = await _mainWindow.StorageProvider.OpenFolderPickerAsync(options);
            return folders.Count > 0 ? folders[0].Path.LocalPath : null;
        }

        public async Task<string?> PickFileAsync(FilePickerOpenOptions options, string? suggestedStartLocation = null)
        {
            options.SuggestedStartLocation = await GetStartLocationAsync(suggestedStartLocation);
            var files = await _mainWindow.StorageProvider.OpenFilePickerAsync(options);
            return files.Count > 0 ? files[0].Path.LocalPath : null;
        }

        public Task<string?> BrowseImageAsync() => PickFileAsync(new FilePickerOpenOptions
        {
            Title = "Select an image",
            FileTypeFilter = new[]
            {
                new FilePickerFileType("Image Files") { Patterns = new[] { "*.png", "*.jpg", "*.jpeg", "*.bmp", "*.gif" } }
            }
        });

        private async Task<IStorageFolder?> GetStartLocationAsync(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
                return null;

            return await _mainWindow.StorageProvider.TryGetFolderFromPathAsync(path);
        }
    }
}
