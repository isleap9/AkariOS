using System.Windows.Controls;
using AkariOS.App.ViewModels;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Pages;

public sealed partial class InstallPage : PageView
{
    public InstallViewModel ViewModel { get; }

    public InstallPage(InstallViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }
}
