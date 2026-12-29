using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace AkariOS.App.Controls;

/// <summary>The page banner (Sparkle's header card): outline icon, two-tone title, lead, and an optional right slot.</summary>
public partial class Banner : UserControl
{
    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(nameof(Title), typeof(string), typeof(Banner), new PropertyMetadata(""));

    public static readonly DependencyProperty AccentTitleProperty =
        DependencyProperty.Register(nameof(AccentTitle), typeof(string), typeof(Banner), new PropertyMetadata(""));

    public static readonly DependencyProperty LeadProperty =
        DependencyProperty.Register(nameof(Lead), typeof(string), typeof(Banner), new PropertyMetadata(""));

    public static readonly DependencyProperty IconProperty =
        DependencyProperty.Register(nameof(Icon), typeof(Geometry), typeof(Banner), new PropertyMetadata(null));

    public static readonly DependencyProperty RightProperty =
        DependencyProperty.Register(nameof(Right), typeof(object), typeof(Banner), new PropertyMetadata(null));

    public Banner() => InitializeComponent();

    public string Title { get => (string)GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string AccentTitle { get => (string)GetValue(AccentTitleProperty); set => SetValue(AccentTitleProperty, value); }
    public string Lead { get => (string)GetValue(LeadProperty); set => SetValue(LeadProperty, value); }
    public Geometry? Icon { get => (Geometry?)GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public object? Right { get => GetValue(RightProperty); set => SetValue(RightProperty, value); }
}
