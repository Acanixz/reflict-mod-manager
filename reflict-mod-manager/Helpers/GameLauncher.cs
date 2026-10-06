using reflict_mod_manager.Models;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace reflict_mod_manager.Helpers
{
    public static class GameLauncher
    {
        /// <summary>
        /// Starts a compiled profile's executable with its GameInstallation/ folder as the working
        /// directory.
        /// </summary>
        public static OperationResult Launch(GameInstance instance, string gameInstallationPath)
        {
            var relativeExecutablePath = Path.GetRelativePath(instance.InstallationPath, instance.ExecutablePath);
            var compiledExecutablePath = Path.Combine(gameInstallationPath, relativeExecutablePath);

            if (!File.Exists(compiledExecutablePath))
                return OperationResult.Fail(OperationErrorType.NotFound,
                    $"Compiled executable not found: {compiledExecutablePath}");

            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = compiledExecutablePath,
                    WorkingDirectory = gameInstallationPath,
                    UseShellExecute = false
                });
                return OperationResult.Ok();
            }
            catch (Win32Exception ex)
            {
                return OperationResult.Fail(OperationErrorType.IOError, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                return OperationResult.Fail(OperationErrorType.PermissionDenied, ex.Message);
            }
        }
    }
}
