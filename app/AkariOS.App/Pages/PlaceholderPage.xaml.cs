using AkariOS.App.ViewModels;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Pages;

public sealed partial class PlaceholderPage : PageView
{
    public PlaceholderViewModel ViewModel { get; }

    public PlaceholderPage(PlaceholderViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }
}
