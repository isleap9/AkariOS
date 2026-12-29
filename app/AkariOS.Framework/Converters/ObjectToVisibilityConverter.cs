using System.Windows;
using System.Windows.Data;

namespace AkariOS.Framework.Converters;

/// <summary>Shows the target when the bound value is not null.</summary>
public sealed class ObjectToVisibilityConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is null ? Visibility.Collapsed : Visibility.Visible;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
