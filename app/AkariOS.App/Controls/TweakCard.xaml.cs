using System.Windows;
using System.Windows.Controls;

namespace AkariOS.App.Controls;

public partial class TweakCard : UserControl
{
    public static readonly RoutedEvent DetailsRequestedEvent = EventManager.RegisterRoutedEvent(
        nameof(DetailsRequested), RoutingStrategy.Bubble, typeof(RoutedEventHandler), typeof(TweakCard));

    public event RoutedEventHandler DetailsRequested
    {
        add => AddHandler(DetailsRequestedEvent, value);
        remove => RemoveHandler(DetailsRequestedEvent, value);
    }

    public TweakCard() => InitializeComponent();

    private void OnDetailsClick(object sender, RoutedEventArgs e) =>
        RaiseEvent(new RoutedEventArgs(DetailsRequestedEvent, this));
}
