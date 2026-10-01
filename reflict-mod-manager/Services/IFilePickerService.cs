using Avalonia.Platform.Storage;
using System.Threading.Tasks;

namespace reflict_mod_manager.Services
{
    /// <summary>Wraps Avalonia's StorageProvider so ViewModels can pick files/folders without touching the View.</summary>
    public interface IFilePickerService
    {
        Task<string?> PickFolderAsync(FolderPickerOpenOptions options, string? suggestedStartLocation = null);
        Task<string?> PickFileAsync(FilePickerOpenOptions options, string? suggestedStartLocation = null);
        Task<string?> BrowseImageAsync();
    }
}
