using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using reflict_mod_manager.Services;

namespace reflict_mod_manager.ViewModels
{
    /// <summary>
    /// Owns the main window's visibility and the system tray icon.
    /// </summary>
    public class TrayController(Window mainWindow, ISettingsService settingsService)
    {
        private readonly Window _mainWindow = mainWindow;
        private readonly ISettingsService _settingsService = settingsService;

        /// <summary>Built the first time the window is hidden, then kept for the session.</summary>
        private TrayIcon? _trayIcon;

        /// <summary>
        /// Hides Reflict to the system tray when the user has configured it to do so.
        /// </summary>
        public void HideWhilePlaying()
        {
            if (!_settingsService.Load().MinimizeWhilePlaying)
                return;

            EnsureTrayIcon().IsVisible = true;
            _mainWindow.Hide();
        }

        /// <summary>Brings the main window back to the foreground and takes the tray icon away.</summary>
        public void Restore()
        {
            if (_mainWindow.WindowState == WindowState.Minimized)
                _mainWindow.WindowState = WindowState.Normal;

            _mainWindow.Show();
            _mainWindow.Activate();

            if (_trayIcon is not null)
                _trayIcon.IsVisible = false;
        }

        /// <summary>
        /// Builds the tray icon on first use. It is never built at startup on purpose: TrayIcon
        /// defaults to visible, so constructing one already registers it with the shell, which
        /// would flash a tray slot for users who never turned the option on.
        /// </summary>
        private TrayIcon EnsureTrayIcon()
        {
            if (_trayIcon is not null)
                return _trayIcon;

            var openItem = new NativeMenuItem("Open Reflict");
            openItem.Click += (_, _) => SafeInvoke(Restore);

            var exitItem = new NativeMenuItem("Exit");
            exitItem.Click += (_, _) => SafeInvoke(Shutdown);

            // --- Create tray icon and menu ---
            _trayIcon = new TrayIcon
            {
                Icon = _mainWindow.Icon,
                ToolTipText = "Reflict Mod Manager",
                Menu = new NativeMenu
                {
                    Items = { openItem, exitItem }
                }
            };
            _trayIcon.Clicked += (_, _) => SafeInvoke(Restore);

            if (Application.Current is { } app)
            {
                TrayIcon.SetIcons(app, new TrayIcons { _trayIcon });

                if (app.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                    desktop.Exit += (_, _) => _trayIcon?.Dispose();
            }

            return _trayIcon;
        }

        /// <summary>
        /// Tray callbacks arrive from the native window procedure, so an exception escaping one
        /// would cross the interop boundary. Swallowing beats taking the app down from the tray.
        /// </summary>
        private static void SafeInvoke(System.Action action)
        {
            try
            {
                action();
            }
            catch (System.Exception)
            {
                // Nothing safe to do here; the window stays where it is.
            }
        }

        private static void Shutdown()
        {
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
                desktop.Shutdown();
        }
    }
}
