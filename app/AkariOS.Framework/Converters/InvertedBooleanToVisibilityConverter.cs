using System.Windows;
using System.Windows.Data;

namespace AkariOS.Framework.Converters;

/// <summary>Converts a bool to <see cref="Visibility"/> (true = Collapsed, false = Visible).</summary>
public sealed class InvertedBooleanToVisibilityConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is true ? Visibility.Collapsed : Visibility.Visible;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is not Visibility.Visible;
}
