using reflict_mod_manager.Models;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Loads and saves the application's global settings.
    /// Used only by the presentation layer.
    /// </summary>
    public interface ISettingsService
    {
        AppSettings Load();
        OperationResult Save(AppSettings settings);
    }
}
