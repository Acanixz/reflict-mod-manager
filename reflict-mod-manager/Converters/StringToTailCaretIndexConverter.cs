using Avalonia.Data.Converters;
using System;
using System.Globalization;

namespace reflict_mod_manager.Converters
{
    /// <summary>
    /// Converts a string to its length, used to keep a read-only TextBox's caret (and visible tail) at the end.
    /// </summary>
    public class StringToTailCaretIndexConverter : IValueConverter
    {
        public static readonly StringToTailCaretIndexConverter Instance = new();

        public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            value is string text ? text.Length : 0;

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
