using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using AkariOS.App.Shell;

namespace AkariOS.App.Controls;

/// <summary>
/// An app's icon as the engine's AppIcon describes it: its picture (a black-or-white one masked and tinted in the
/// text colour), or the fallback Segoe Fluent glyph. Used by the store cards, Remove apps and Guided's app rows.
/// </summary>
public sealed class AppIconView : Grid
{
    public static readonly DependencyProperty IconProperty = DependencyProperty.Register(
        nameof(Icon), typeof(AppIcon), typeof(AppIconView), new PropertyMetadata(null, (d, _) => ((AppIconView)d).Rebuild()));

    public static readonly DependencyProperty SizeProperty = DependencyProperty.Register(
        nameof(Size), typeof(double), typeof(AppIconView), new PropertyMetadata(28d, (d, _) => ((AppIconView)d).Rebuild()));

    public AppIconView()
    {
        SnapsToDevicePixels = true;
        UseLayoutRounding = true;
    }

    public AppIcon? Icon
    {
        get => (AppIcon?)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public double Size
    {
        get => (double)GetValue(SizeProperty);
        set => SetValue(SizeProperty, value);
    }

    private void Rebuild()
    {
        Children.Clear();
        var size = Math.Max(8, Size);
        Width = size;
        Height = size;
        var icon = Icon;
        if (icon is null) return;

        if (icon.Image is not null)
        {
            try
            {
                var bitmap = new BitmapImage(icon.Image);
                if (icon.Mono)
                {
                    var mask = new Rectangle
                    {
                        Width = size,
                        Height = size,
                        RadiusX = size * 0.16,
                        RadiusY = size * 0.16,
                        OpacityMask = new ImageBrush(bitmap) { Stretch = Stretch.Uniform },
                    };
                    mask.SetResourceReference(Shape.FillProperty, "AccText");
                    Children.Add(mask);
                }
                else
                {
                    var image = new Image { Source = bitmap, Width = size, Height = size, Stretch = Stretch.Uniform };
                    RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                    Children.Add(image);
                }
                return;
            }
            catch
            {
                // a bad picture falls back to the glyph below
            }
        }

        var text = new TextBlock
        {
            Text = string.IsNullOrEmpty(icon.Glyph) ? "\uE7B8" : icon.Glyph,
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            FontSize = Math.Round(size * 0.72),
            Width = size,
            TextAlignment = TextAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        text.SetResourceReference(TextBlock.ForegroundProperty, "AccText");
        Children.Add(text);
    }
}
