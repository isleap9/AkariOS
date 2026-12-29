using System.Windows;
using System.Windows.Data;

namespace AkariOS.Framework.Converters;

/// <summary>Converts a bool to <see cref="Visibility"/> (true = Visible, false = Collapsed).</summary>
public sealed class BooleanToVisibilityConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? Visibility.Visible : Visibility.Collapsed;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is Visibility.Visible;
}
