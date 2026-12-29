using System.Windows;
using AkariOS.App.ViewModels;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Pages;

public sealed partial class IsoPage : PageView
{
    public IsoBuilderViewModel ViewModel { get; }

    public IsoPage(IsoBuilderViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => viewModel.UpdateWizard();
    }
}
