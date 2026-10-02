using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using reflict_mod_manager.Services;
using reflict_mod_manager.ViewModels;
using reflict_mod_manager.Views;
using System;

namespace reflict_mod_manager
{
    public partial class App : Application
    {
        public override void Initialize()
        {
            AvaloniaXamlLoader.Load(this);
        }

        public override void OnFrameworkInitializationCompleted()
        {
            AppPaths.EnsureDirectoriesExist();

            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                var mainWindow = new MainWindow();
                desktop.MainWindow = mainWindow;

                var provider = BuildServiceProvider(mainWindow);
                mainWindow.DataContext = provider.GetRequiredService<MainViewModel>();
            }

            base.OnFrameworkInitializationCompleted();
        }

        /// <summary>
        /// Wires up the domain/service layer and the ViewModels that consume it.
        /// </summary>
        private static IServiceProvider BuildServiceProvider(MainWindow mainWindow)
        {
            var services = new ServiceCollection();
            services.AddLogging(builder => builder.AddProvider(new TraceLoggerProvider()));

            // Services
            services.AddSingleton<IManifestSerializer, JsonManifestSerializer>();
            services.AddSingleton<IGameEntryService, GameEntryService>();
            services.AddSingleton<ISettingsService, SettingsService>();
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IFilePickerService>(new FilePickerService(mainWindow));

            // ViewModels
            services.AddSingleton<HomeViewModel>();
            services.AddSingleton<HelpViewModel>();
            services.AddSingleton<SettingsViewModel>();
            services.AddSingleton<CreditsViewModel>();
            services.AddSingleton<MainViewModel>();
            services.AddSingleton<Func<HomeViewModel>>(sp => sp.GetRequiredService<HomeViewModel>);

            // GameViewModel takes a runtime GameEntry, so it isn't resolved from the container
            // directly. Instead, it's built by this factory from already-registered singletons.
            services.AddSingleton<IGameViewModelFactory, GameViewModelFactory>();

            // AddGameViewModel is a transient, it needs to reset states every time it's opened.
            services.AddTransient<AddGameViewModel>();
            services.AddSingleton<Func<AddGameViewModel>>(sp => sp.GetRequiredService<AddGameViewModel>);

            return services.BuildServiceProvider();
        }
    }
}
