using System.Windows.Data;

namespace AkariOS.Framework.Converters;

/// <summary>
/// Passes the value through unchanged (an explicit no-op converter).
/// Useful as a placeholder or to document intent.
/// </summary>
public sealed class PassthroughConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value;

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value;
}
