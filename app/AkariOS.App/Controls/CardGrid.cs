using System.Windows;
using System.Windows.Controls;

namespace AkariOS.App.Controls;

/// <summary>
/// The Sparkle-style card grid: as many columns of at least <see cref="MinItemWidth"/> as fit (at most
/// <see cref="MaxColumns"/>), equal widths, each row as tall as its tallest child.
/// </summary>
public sealed class CardGrid : Panel
{
    public static readonly DependencyProperty MinItemWidthProperty =
        DependencyProperty.Register(nameof(MinItemWidth), typeof(double), typeof(CardGrid), new FrameworkPropertyMetadata(300.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty SpacingProperty =
        DependencyProperty.Register(nameof(Spacing), typeof(double), typeof(CardGrid), new FrameworkPropertyMetadata(14.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty MaxColumnsProperty =
        DependencyProperty.Register(nameof(MaxColumns), typeof(int), typeof(CardGrid), new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double MinItemWidth { get => (double)GetValue(MinItemWidthProperty); set => SetValue(MinItemWidthProperty, value); }
    public double Spacing { get => (double)GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }
    public int MaxColumns { get => (int)GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }

    private (int Columns, double ItemWidth) Layout(double width)
    {
        var visible = 0;
        foreach (UIElement c in InternalChildren) if (c.Visibility != Visibility.Collapsed) visible++;
        var columns = Shell.CardGrid.Columns(width, MinItemWidth, Spacing, MaxColumns, visible);
        var itemWidth = Shell.CardGrid.ItemWidth(width, MinItemWidth, Spacing, columns);
        return (columns, itemWidth);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? MinItemWidth * 3 + Spacing * 2 : availableSize.Width;
        var (columns, itemWidth) = Layout(width);
        var heights = new List<double>();
        var i = 0;
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) { child.Measure(new Size(0, 0)); continue; }
            child.Measure(new Size(itemWidth, double.PositiveInfinity));
            if (i % columns == 0) heights.Add(0);
            heights[^1] = Math.Max(heights[^1], child.DesiredSize.Height);
            i++;
        }
        var total = heights.Sum() + Spacing * Math.Max(0, heights.Count - 1);
        return new Size(width, total);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (columns, itemWidth) = Layout(finalSize.Width);
        var tops = new List<double>();
        var i = 0;
        // measure heights in this width to place each row
        var heights = new List<double>();
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            child.Measure(new Size(itemWidth, double.PositiveInfinity));
            if (i % columns == 0) heights.Add(0);
            heights[^1] = Math.Max(heights[^1], child.DesiredSize.Height);
            i++;
        }
        var y = 0.0;
        foreach (var h in heights) { tops.Add(y); y += h + Spacing; }

        i = 0;
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) { child.Arrange(new Rect(0, 0, 0, 0)); continue; }
            var row = i / columns;
            var col = i % columns;
            child.Arrange(new Rect(col * (itemWidth + Spacing), tops[row], itemWidth, heights[row]));
            i++;
        }
        return finalSize;
    }
}
