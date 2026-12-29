using AkariOS.App.ViewModels;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Pages;

public sealed partial class GraphicsPage : PageView
{
    public GraphicsViewModel ViewModel { get; }

    public GraphicsPage(GraphicsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }
}
