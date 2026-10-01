using reflict_mod_manager.ViewModels;
using System;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Lets any ViewModel request a change of the main content page using a mediator pattern.
    /// </summary>
    public interface INavigationService
    {
        ViewModelBase? CurrentView { get; }

        event Action<ViewModelBase>? Navigated;

        void NavigateTo(ViewModelBase viewModel);
    }

    /// <summary>
    /// Optional hook for ViewModels that need to refresh themselves every time they become the
    /// active page (e.g. reloading the game library after a game was added or removed).
    /// </summary>
    public interface INavigationAware
    {
        void OnNavigatedTo();
    }
}
