using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace reflict_mod_manager.Helpers
{
    /// <summary>
    /// Extracts an executable's icon data.
    /// </summary>
    public static class ExecutableIcon
    {
        private delegate bool EnumResNameProc(IntPtr hModule, IntPtr lpType, IntPtr lpName, IntPtr lParam);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr LoadLibraryExW(string lpLibFileName, IntPtr hFile, uint dwFlags);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool FreeLibrary(IntPtr hLibModule);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool EnumResourceNamesW(IntPtr hModule, IntPtr lpType, EnumResNameProc lpEnumFunc, IntPtr lParam);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr FindResourceW(IntPtr hModule, IntPtr lpName, IntPtr lpType);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "FindResourceW")]
        private static extern IntPtr FindResourceByNameW(IntPtr hModule, string lpName, IntPtr lpType);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LoadResource(IntPtr hModule, IntPtr hResInfo);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LockResource(IntPtr hResData);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint SizeofResource(IntPtr hModule, IntPtr hResInfo);

        private const uint LoadLibraryAsDatafile = 0x00000002;
        private const uint LoadLibraryAsImageResource = 0x00000020;

        private static readonly IntPtr RtIcon = 3;
        private static readonly IntPtr RtGroupIcon = 14;

        // GRPICONDIR is a 6-byte header (reserved, type, count) followed by 14-byte GRPICONDIRENTRYs
        // (width, height, colors, reserved, planes, bit count, size, RT_ICON id). An .ico file uses the
        // same header and the same first 8 entry bytes, but its entries are 16 bytes: size + file offset.
        private const int IconDirSize = 6;
        private const int GroupEntrySize = 14;
        private const int FileEntrySize = 16;
        private const int SharedEntryBytes = 8;
        private const int GroupEntryIdOffset = 12;

        /// <summary>Folder for icons extracted before a game is saved; GameEntryService then copies them into the game's folder.</summary>
        private static string TempFolderPath => Path.Combine(Path.GetTempPath(), "Reflict");

        /// <summary>
        /// Builds an .ico file from the executable's first icon group, the one Explorer shows.
        /// </summary>
        /// <returns>The .ico bytes, or null if the file has no icon or can't be read as a Windows executable.</returns>
        public static byte[]? ExtractIco(string executablePath)
        {
            var module = LoadLibraryExW(executablePath, IntPtr.Zero, LoadLibraryAsDatafile | LoadLibraryAsImageResource);
            if (module == IntPtr.Zero)
            {
                Debug.WriteLine($"ExecutableIcon: couldn't map {executablePath} (Win32 error {Marshal.GetLastWin32Error()})");
                return null;
            }

            try
            {
                var groupResource = FindFirstIconGroup(module);
                var group = ReadResource(module, groupResource);
                if (group is null || group.Length < IconDirSize)
                    return null;

                var count = BitConverter.ToUInt16(group, 4);
                // Check if data size is valid, returns null if out of bounds.
                if (group.Length < IconDirSize + count * GroupEntrySize)
                    return null;

                var images = new List<(int EntryOffset, byte[] Data)>(count);
                for (var i = 0; i < count; i++)
                {
                    var entryOffset = IconDirSize + i * GroupEntrySize;
                    var iconId = BitConverter.ToUInt16(group, entryOffset + GroupEntryIdOffset);
                    var data = ReadResource(module, FindResourceW(module, iconId, RtIcon));
                    if (data is not null)
                        images.Add((entryOffset, data));
                }

                return images.Count == 0 ? null : BuildIcoFile(group, images);
            }
            finally
            {
                FreeLibrary(module);
            }
        }

        /// <summary>
        /// Extracts the executable's icon into a temporary .ico file.
        /// </summary>
        /// <returns>The temporary file's path, or null if the executable has no icon.</returns>
        public static string? ExtractToTempFile(string executablePath)
        {
            var ico = ExtractIco(executablePath);
            if (ico is null)
                return null;

            try
            {
                Directory.CreateDirectory(TempFolderPath);
                var path = Path.Combine(TempFolderPath, $"exe-icon-{Guid.NewGuid():N}.ico");
                File.WriteAllBytes(path, ico);
                return path;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"ExecutableIcon: couldn't write the extracted icon: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// Deletes a temporary file made by <see cref="ExtractToTempFile"/>.
        public static void DeleteTempFile(string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !PathHelper.IsPathInsideDirectory(path, TempFolderPath))
                return;

            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Debug.WriteLine($"ExecutableIcon: couldn't delete {path}: {ex.Message}");
            }
        }

        /// <summary>Finds the first RT_GROUP_ICON, whose name is either a numeric id or a string.</summary>
        private static IntPtr FindFirstIconGroup(IntPtr module)
        {
            IntPtr? firstId = null;
            string? firstName = null;

            // Returning false stops the enumeration, so only the first group is visited.
            // A string name is only valid inside the callback, hence the copy.
            EnumResourceNamesW(module, RtGroupIcon, (_, _, name, _) =>
            {
                if (IsIntResource(name))
                    firstId = name;
                else
                    firstName = Marshal.PtrToStringUni(name);
                return false;
            }, IntPtr.Zero);

            if (firstId is not null)
                return FindResourceW(module, firstId.Value, RtGroupIcon);

            return firstName is not null ? FindResourceByNameW(module, firstName, RtGroupIcon) : IntPtr.Zero;
        }

        private static bool IsIntResource(IntPtr name) => ((ulong)name >> 16) == 0;

        private static byte[]? ReadResource(IntPtr module, IntPtr resourceInfo)
        {
            if (resourceInfo == IntPtr.Zero)
                return null;

            var size = SizeofResource(module, resourceInfo);
            var handle = LoadResource(module, resourceInfo);
            if (size == 0 || handle == IntPtr.Zero)
                return null;

            var data = LockResource(handle);
            if (data == IntPtr.Zero)
                return null;

            var bytes = new byte[size];
            Marshal.Copy(data, bytes, 0, bytes.Length);
            return bytes;
        }

        /// <summary>Re-frames the group's images as an .ico file; the image bytes themselves are copied unchanged.</summary>
        private static byte[] BuildIcoFile(byte[] group, List<(int EntryOffset, byte[] Data)> images)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);

            writer.Write((ushort)0);            // reserved
            writer.Write((ushort)1);            // type: icon
            writer.Write((ushort)images.Count);

            var dataOffset = IconDirSize + FileEntrySize * images.Count;
            foreach (var (entryOffset, data) in images)
            {
                writer.Write(group, entryOffset, SharedEntryBytes);
                writer.Write(data.Length);      // the actual size, rather than trusting the group's copy of it
                writer.Write(dataOffset);
                dataOffset += data.Length;
            }

            foreach (var (_, data) in images)
                writer.Write(data);

            writer.Flush();
            return stream.ToArray();
        }
    }
}
