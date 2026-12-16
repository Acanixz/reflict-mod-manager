using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using System;
using System.Globalization;
using System.IO;

namespace reflict_mod_manager.Converters
{
    /// <summary>
    /// Converts a filesystem path to a Bitmap for use in an Image control.
    /// When the path is empty, the file is missing or the image cannot be decoded, returns
    /// the Bitmap passed as ConverterParameter (see Helpers/AppImages), or null when none
    /// was given, in which case a placeholder Image underneath shows through instead.
    /// </summary>
    public class PathToBitmapConverter : IValueConverter
    {
        public static readonly PathToBitmapConverter Instance = new();

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            if (value is string path && !string.IsNullOrWhiteSpace(path) && File.Exists(path))
            {
                try
                {
                    return new Bitmap(path);
                }
                catch (Exception)
                {
                    // Truncated file, or an image Skia cannot decode. Throwing here would turn
                    // every render pass into a binding error, so fall through to the placeholder.
                }
            }

            return parameter as Bitmap;
        }

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
