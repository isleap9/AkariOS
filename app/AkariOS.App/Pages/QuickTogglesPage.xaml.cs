using System.Windows;
using System.Windows.Controls;
using AkariOS.App.ViewModels;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Pages;

public sealed partial class QuickTogglesPage : PageView
{
    public QuickTogglesViewModel ViewModel { get; }

    public QuickTogglesPage(QuickTogglesViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        SizeChanged += (_, e) => Layout(e.NewSize.Width);
    }

    private void Layout(double width)
    {
        var narrow = width < 780;
        Panels.ColumnDefinitions[1].Width = narrow ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        Grid.SetColumn(RightList, narrow ? 0 : 1);
        Grid.SetRow(RightList, narrow ? 1 : 0);
        LeftList.Margin = narrow ? new Thickness(0) : new Thickness(0, 0, 8, 0);
        RightList.Margin = narrow ? new Thickness(0) : new Thickness(8, 0, 0, 0);
    }
}
