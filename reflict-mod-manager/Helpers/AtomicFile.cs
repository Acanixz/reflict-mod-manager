using System;
using System.IO;
using System.Text;

namespace reflict_mod_manager.Helpers
{
    /// <summary>
    /// Writes files atomically, temporary data first, then overwrite the target
    /// prevents truncated/corrupted files if app crashes or PC hangs
    /// </summary>
    public static class AtomicFile
    {
        /// <summary>
        /// Similar signature to File.WriteAllText,
        /// but writes to a temporary file in the same folder, flushes
        /// it to disk and only then renames it over <paramref name="path"/>.
        /// </summary>
        public static void WriteAllText(string path, string contents)
        {
            var temporaryPath = $"{path}.{Guid.NewGuid():N}.tmp";

            try
            {
                using (var stream = new FileStream(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    var bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(contents);
                    stream.Write(bytes);
                    stream.Flush(flushToDisk: true);
                }

                File.Move(temporaryPath, path, overwrite: true);
            }
            finally
            {
                TryDelete(temporaryPath);
            }
        }

        /// <summary>
        /// Tries to delete a file, ignores any exceptions.
        /// </summary>
        /// <param name="path"></param>
        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
