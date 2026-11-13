using Microsoft.Win32.SafeHandles;
using reflict_mod_manager.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace reflict_mod_manager.Helpers
{
    public static class GameLauncher
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageNameW(SafeProcessHandle hProcess, uint dwFlags, [Out] char[] lpExeName, ref uint lpdwSize);

        // Constant for limited information queries
        private const uint ProcessQueryLimitedInformation = 0x1000;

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

        /// <summary>
        /// Lists the executable names of every running process started from inside
        /// <paramref name="folderPath"/>. 
        /// Scans all processes to find the final process for the game.
        /// Safely tries matching file names of processes that can't be opened.
        /// </summary>
        public static List<string> FindProcessesRunningFrom(string folderPath)
        {
            var executableNames = new List<string>();
            if (!Directory.Exists(folderPath))
                return executableNames;

            var buffer = new char[32768]; // Longest possible extended-length path
            HashSet<string>? folderExecutableNames = null; // Only listed if some process can't be opened

            foreach (var process in Process.GetProcesses())
            {
                using (process)
                {
                    // Check for processes that can be opened
                    var imagePath = TryGetImagePath(process.Id, buffer);
                    if (imagePath is not null)
                    {
                        if (PathHelper.IsPathInsideDirectory(imagePath, folderPath))
                            executableNames.Add(Path.GetFileName(imagePath));

                        continue;
                    }

                    // Check for processes that can't be opened
                    var processName = TryGetProcessName(process);
                    folderExecutableNames ??= ListExecutableNames(folderPath);
                    if (processName is not null && folderExecutableNames.Contains(processName))
                        executableNames.Add(processName + ".exe");
                }
            }

            return executableNames;
        }

        /// <summary>Names (without ".exe") of every executable inside <paramref name="folderPath"/>, at any depth.</summary>
        private static HashSet<string> ListExecutableNames(string folderPath)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            try
            {
                foreach (var filePath in Directory.EnumerateFiles(folderPath, "*.exe", SearchOption.AllDirectories))
                    names.Add(Path.GetFileNameWithoutExtension(filePath));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Whatever was listed before the failure still counts
            }

            return names;
        }

        private static string? TryGetProcessName(Process process)
        {
            try
            {
                return process.ProcessName;
            }
            catch (InvalidOperationException)
            {
                // Process has likely exited
                return null;
            }
        }

        /// <summary>
        /// Reads a process's executable path with the least access right that allows it.
        /// Returns null for processes that can't be opened.
        /// </summary>
        private static string? TryGetImagePath(int processId, char[] buffer)
        {
            using var handle = OpenProcess(ProcessQueryLimitedInformation, false, processId);
            if (handle.IsInvalid)
                return null;

            var length = (uint)buffer.Length;
            return QueryFullProcessImageNameW(handle, 0, buffer, ref length)
                ? new string(buffer, 0, (int)length)
                : null;
        }
    }
}
