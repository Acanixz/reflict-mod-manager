using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using reflict_mod_manager.Helpers;
using MsBox.Avalonia.Enums;
using reflict_mod_manager.Models;
using reflict_mod_manager.Services;
using reflict_mod_manager.ViewModels;
using reflict_mod_manager.Views;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Security.Principal;
using System.Threading.Tasks;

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
                // Prevent shutdown while the splash window is up
                desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

                // Preload settings so splash can be hidden before service provider is built
                var settingsService = new SettingsService(NullLogger<SettingsService>.Instance);
                var settings = settingsService.Load();

                var splashViewModel = new SplashViewModel();
                var splash = new SplashWindow { DataContext = splashViewModel };

                if (settings.ShowSplashScreen)
                {
                    desktop.MainWindow = splash;
                    splash.Show();
                }

                _ = RunStartupAsync(desktop, splash, splashViewModel, settingsService, settings);
            }

            base.OnFrameworkInitializationCompleted();
        }

        /// <summary>
        /// Guards the startup chain from an exception without a proper error handler.
        /// </summary>
        private static async Task RunStartupAsync(IClassicDesktopStyleApplicationLifetime desktop, SplashWindow splash,
            SplashViewModel splashViewModel, ISettingsService settingsService, AppSettings settings)
        {
            try
            {
                await StartupAsync(desktop, splash, splashViewModel, settingsService, settings);
            }
            catch (Exception ex)
            {
                // The file logger lives in the container, which may be exactly what failed.
                Trace.WriteLine($"Reflict failed to start: {ex}");
                desktop.Shutdown();
            }
        }

        /// <summary>
        /// Builds the service/ViewModel graph while the splash window is up, then hands off to the
        /// real MainWindow.
        /// </summary>
        private static async Task StartupAsync(IClassicDesktopStyleApplicationLifetime desktop, SplashWindow splash,
            SplashViewModel splashViewModel, ISettingsService settingsService, AppSettings settings)
        {
            Task Pause(int milliseconds) => splash.IsVisible ? Task.Delay(milliseconds) : Task.CompletedTask;

            // --- Permissions check ---
            splashViewModel.StatusText = "Checking permissions...";
            splashViewModel.Progress = 10;
            await Pause(200);

            // Show admin warning if user is unelevated, or debug warning.
            if (!IsRunningAsAdministrator())
            {
                if (!Debugger.IsAttached)
                {
                    // Splash is required to show the admin consent dialog
                    if (!splash.IsVisible)
                    {
                        desktop.MainWindow = splash;
                        splash.Show();
                    }

                    await HandleMissingAdminPrivilegeAsync(desktop, splashViewModel, settingsService, settings);
                    return;
                }

                // Fire-and-forget due to a bug where pressing X deadlocks the app if left awaiting
                _ = ShowDebuggerNotElevatedWarningAsync();
            }

            // Try to claim the single-instance lock. Closes if there's already a running instance.
            if (!SingleInstance.Claim())
            {
                desktop.Shutdown();
                return;
            }

            // --- Load Settings ---
            splashViewModel.StatusText = "Loading settings...";
            splashViewModel.Progress = 20;
            await Pause(200);

            var mainWindow = new MainWindow();
            var provider = BuildServiceProvider(mainWindow);
            StartLogging(provider.GetRequiredService<ILogger<App>>());

            // --- Load library ---
            splashViewModel.StatusText = "Loading games library...";
            splashViewModel.Progress = 60;

            var mainViewModel = provider.GetRequiredService<MainViewModel>();
            mainWindow.DataContext = mainViewModel;
            await Pause(200);

            // --- Ready ---
            splashViewModel.StatusText = "Ready!";
            splashViewModel.Progress = 100;
            await Pause(350);

            desktop.MainWindow = mainWindow;
            mainWindow.Show();
            splash.Close();

            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            // A second launch rings this; same way back as the tray icon's menu.
            var tray = provider.GetRequiredService<TrayController>();
            SingleInstance.OnSignal(tray.Restore);
        }

        /// <summary>
        /// Marks the start of a session in the log file
        /// </summary>
        private static void StartLogging(ILogger<App> logger)
        {
            logger.LogInformation("Reflict {ProgramVersion} started", AppInfo.ProgramVersion);

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
                logger.LogCritical(e.ExceptionObject as Exception, "Unhandled exception, Reflict is closing");

            TaskScheduler.UnobservedTaskException += (_, e) =>
                logger.LogError(e.Exception, "Unobserved exception in a background task");
        }

        /// <summary>
        /// Shows the admin consent dialog and relaunches the app elevated if the user grants it.
        /// </summary>
        private static async Task HandleMissingAdminPrivilegeAsync(IClassicDesktopStyleApplicationLifetime desktop,
            SplashViewModel splashViewModel, ISettingsService settingsService, AppSettings settings)
        {
            // Check admin access after settings and logs are loaded
            if (!settings.SkipAdminElevationExplanation)
            {
                splashViewModel.StatusText = "Waiting for administrator access...";
                splashViewModel.IsProgressIndeterminate = true;

                var consentGranted = new TaskCompletionSource<bool>();
                void OnGranted() => consentGranted.TrySetResult(true);
                void OnDeclined() => consentGranted.TrySetResult(false);

                splashViewModel.AdminAccessGranted += OnGranted;
                splashViewModel.AdminAccessDeclined += OnDeclined;
                splashViewModel.NeedsAdminConsent = true;

                var granted = await consentGranted.Task;

                splashViewModel.AdminAccessGranted -= OnGranted;
                splashViewModel.AdminAccessDeclined -= OnDeclined;
                splashViewModel.NeedsAdminConsent = false;
                splashViewModel.IsProgressIndeterminate = false;

                if (!granted)
                {
                    desktop.Shutdown();
                    return;
                }

                if (splashViewModel.DontShowAdminExplanationAgain)
                {
                    settings.SkipAdminElevationExplanation = true;
                    settingsService.Save(settings);
                }
            }

            splashViewModel.StatusText = "Requesting administrator access...";

            if (!TryRelaunchElevated())
            {
                // The user declined the native UAC prompt itself (or it couldn't be shown at all).
                splashViewModel.StatusText = "Administrator access is required to continue. Closing...";
                splashViewModel.Progress = 0;
                await Task.Delay(3000);
            }

            desktop.Shutdown();
        }

        /// <summary>Relaunches the current executable elevated. Always exits the caller afterwards.</summary>
        private static bool TryRelaunchElevated()
        {
            try
            {
                var exePath = Process.GetCurrentProcess().MainModule!.FileName!;
                Process.Start(new ProcessStartInfo
                {
                    FileName = exePath,
                    UseShellExecute = true,
                    Verb = "runas"
                });
                return true;
            }
            catch (Win32Exception)
            {
                // ERROR_CANCELLED (1223): the user clicked "No" on the UAC prompt.
                return false;
            }
        }

        private static bool IsRunningAsAdministrator()
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }

        /// <summary>
        /// Debugging reminder only, a real (non-debugger) launch never reaches this.
        /// </summary>
        private static Task ShowDebuggerNotElevatedWarningAsync() =>
            Dialogs.ShowMessageAsync(
                "Skipping administrator request due to debugger!",
                "A debugger is attached, compilations will likely fail unless you run the elevated executable (at bin/).",
                Icon.Warning);

        /// <summary>
        /// Wires up the domain/service layer and the ViewModels that consume it.
        /// </summary>
        private static IServiceProvider BuildServiceProvider(MainWindow mainWindow)
        {
            var services = new ServiceCollection();
            services.AddLogging(builder => builder
                .AddProvider(new TraceLoggerProvider())
                .AddProvider(new FileLoggerProvider(AppPaths.LogsFolderPath)));

            // Services
            services.AddSingleton<IManifestSerializer, JsonManifestSerializer>();
            services.AddSingleton<IGameEntryService, GameEntryService>();
            services.AddSingleton<ILinkService, LinkService>();
            services.AddSingleton<IConflictDetectionService, ConflictDetectionService>();
            services.AddSingleton<ICompilationService, CompilationService>();
            services.AddSingleton<IPathMappingService, PathMappingService>();
            services.AddSingleton<IModLibraryService, ModLibraryService>();
            services.AddSingleton<ISettingsService, SettingsService>();
            services.AddSingleton<INavigationService, NavigationService>();
            services.AddSingleton<IFilePickerService>(new FilePickerService(mainWindow));

            // ViewModels
            services.AddSingleton<NotificationCenter>();
            services.AddSingleton(sp => new TrayController(mainWindow, sp.GetRequiredService<ISettingsService>()));
            services.AddSingleton<HomeViewModel>();
            services.AddSingleton<HelpViewModel>();
            services.AddSingleton<SettingsViewModel>();
            services.AddSingleton<CreditsViewModel>();
            services.AddSingleton<NotificationsViewModel>();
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
