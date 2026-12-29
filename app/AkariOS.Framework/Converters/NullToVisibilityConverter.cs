using System.Windows;
using System.Windows.Data;

namespace AkariOS.Framework.Converters;

/// <summary>Collapses the target when the bound value is null.</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    /// <summary>When true, a null value produces Visible instead of Collapsed.</summary>
    public bool Invert { get; set; }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isNull = value is null;
        return isNull == Invert ? Visibility.Visible : Visibility.Collapsed;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
