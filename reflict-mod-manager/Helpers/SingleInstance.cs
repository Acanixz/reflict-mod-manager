using Avalonia.Threading;
using reflict_mod_manager.Services;
using System;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace reflict_mod_manager.Helpers
{
    /// <summary>
    /// Keeps a single Reflict per library, and lets a second launch bring the running one back
    /// instead of opening a rival window.
    /// <para>
    /// The scope is the library, not machine: the name is derived from
    /// <see cref="AppPaths.RootPath"/>, so two copies installed in different folders still run side
    /// by side, while two copies of the same folder do not. 
    /// </para>
    /// </summary>
    public static class SingleInstance
    {
        /// <summary>
        ///  A session-wide named event that acts as a doorbell for the running instance.
        /// </summary>
        private static readonly string SignalName = BuildSignalName();

        private static EventWaitHandle? _signal;
        private static RegisteredWaitHandle? _registration;

        /// <summary>
        /// Rings the doorbell of an instance that already owns this library, if there is one.
        /// </summary>
        /// <returns>true when another instance was notified and this one should quit.</returns>
        public static bool TrySignalRunningInstance()
        {
            try
            {
                using var running = EventWaitHandle.OpenExisting(SignalName);
                running.Set();
                return true;
            }
            catch (WaitHandleCannotBeOpenedException)
            {
                // Nobody is running from this library.
                return false;
            }
            catch (UnauthorizedAccessException)
            {
                // The handle exists but this process may not open it. Carrying on is the old
                // behaviour, and Claim() catches the case a moment later.
                return false;
            }
            catch (PlatformNotSupportedException)
            {
                // Named events are a Windows primitive; on Unix the .NET runtime has historically
                // refused them (named Mutex is the one that works there). Reflict is Windows-only
                // today, but this runs before anything else in Main, so an unguarded throw
                // here would stop the app from starting at all on the Linux port (RNF02, activity
                // 3.m). Degrade instead: no single-instance guard, same behaviour as before it
                // existed. Swapping the primitive is a decision for when Linux is actually tested.
                Trace.WriteLine("Single-instance guard is unavailable on this platform; continuing without it.");
                return false;
            }
        }

        /// <summary>
        /// Takes ownership of the library for this process. Call it only once the process is sure
        /// it is the one that will stay (that is, after the elevation check).
        /// </summary>
        /// <returns>false when another instance got there first, so this one should quit.</returns>
        public static bool Claim()
        {
            bool createdNew;

            try
            {
                _signal = new EventWaitHandle(false, EventResetMode.AutoReset, SignalName, out createdNew);
            }
            catch (PlatformNotSupportedException)
            {
                // Same reasoning as in TrySignalRunningInstance: carry on unguarded rather than
                // refuse to start. _signal stays null, so OnSignal below quietly does nothing.
                Trace.WriteLine("Single-instance guard is unavailable on this platform; continuing without it.");
                return true;
            }

            if (createdNew)
                return true;

            // Lost the race, or TrySignalRunningInstance couldn't open the handle earlier.
            _signal.Set();
            _signal.Dispose();
            _signal = null;
            return false;
        }

        /// <summary>
        /// Runs <paramref name="onSignal"/> on the UI thread every time another launch rings the
        /// doorbell. Does nothing if this process never claimed the library.
        /// </summary>
        public static void OnSignal(Action onSignal)
        {
            if (_signal is null || _registration is not null)
                return;

            _registration = ThreadPool.RegisterWaitForSingleObject(
                _signal,
                (_, _) => Dispatcher.UIThread.Post(onSignal),
                null,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }

        /// <summary>
        /// Builds a signal for the single-instance guard based 
        /// on the application root path.
        /// </summary>
        private static string BuildSignalName()
        {
            var root = AppPaths.RootPath.TrimEnd('\\', '/').ToLowerInvariant();
            var hash = SHA256.HashData(Encoding.UTF8.GetBytes(root));
            return $"Local\\Reflict-{Convert.ToHexString(hash)[..16].ToLowerInvariant()}";
        }
    }
}
