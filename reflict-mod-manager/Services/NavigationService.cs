using reflict_mod_manager.ViewModels;
using System;

namespace reflict_mod_manager.Services
{
    /// <summary>
    /// Lets any ViewModel request a change of the main content page using a mediator pattern.
    /// </summary>
    public class NavigationService : INavigationService
    {
        public ViewModelBase? CurrentView { get; private set; }

        public event Action<ViewModelBase>? Navigated;

        public void NavigateTo(ViewModelBase viewModel)
        {
            CurrentView = viewModel;
            Navigated?.Invoke(viewModel);

            if (viewModel is INavigationAware navigationAware)
                navigationAware.OnNavigatedTo();
        }
    }
}
