using reflict_mod_manager.Models;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// Creates a <see cref="GameViewModel"/> for a specific <see cref="GameEntry"/>.
    /// Not a service because it needs to be injected with the <see cref="GameEntry"/> at runtime.
    /// </summary>
    public interface IGameViewModelFactory
    {
        GameViewModel Create(GameEntry entry);
    }
}
