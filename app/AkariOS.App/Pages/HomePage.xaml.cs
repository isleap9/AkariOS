using System.Windows;
using System.Windows.Threading;
using AkariOS.App.Controls;
using AkariOS.App.ViewModels;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Pages;

public sealed partial class HomePage : PageView
{
    public HomeViewModel ViewModel { get; }
    private readonly CatalogueViewModel _catalogue;
    private readonly DispatcherTimer _timer;

    public HomePage(HomeViewModel viewModel, CatalogueViewModel catalogue)
    {
        _catalogue = catalogue;
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        AddHandler(TweakCard.DetailsRequestedEvent, new RoutedEventHandler(OnDetails));
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => viewModel.SampleStats();
        Loaded += (_, _) =>
        {
            viewModel.SampleStats();
            _timer.Start();
        };
        Unloaded += (_, _) => _timer.Stop();
    }

    private void OnDetails(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is TweakCard { DataContext: TweakCardViewModel card }) _catalogue.ShowDetails(card);
    }
}
