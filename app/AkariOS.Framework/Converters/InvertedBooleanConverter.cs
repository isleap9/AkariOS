using System.Windows.Data;

namespace AkariOS.Framework.Converters;

/// <summary>Negates a bool value.</summary>
public sealed class InvertedBooleanConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is not true;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is not true;
}
