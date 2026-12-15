using Avalonia;
using reflict_mod_manager.Helpers;
using System;

namespace reflict_mod_manager
{
    internal sealed class Program
    {
        // Initialization code. Don't use any Avalonia, third-party APIs or any
        // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
        // yet and stuff might break.
        [STAThread]
        public static void Main(string[] args)
        {
            // Checked before Avalonia starts, so a second launch never flashes a window: it just
            // brings the running instance back (it may be hidden in the tray) and leaves.
            if (SingleInstance.TrySignalRunningInstance())
                return;

            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        }

        // Avalonia configuration, don't remove; also used by visual designer.
        public static AppBuilder BuildAvaloniaApp()
            => AppBuilder.Configure<App>()
                .UsePlatformDetect()
#if DEBUG
                .WithDeveloperTools()
#endif
                .WithInterFont()
                .LogToTrace();
    }
}
