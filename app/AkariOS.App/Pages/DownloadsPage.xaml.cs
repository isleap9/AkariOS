using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using AkariOS.App.ViewModels;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Pages;

public sealed partial class DownloadsPage : PageView
{
    public DownloadsViewModel ViewModel { get; }

    public DownloadsPage(DownloadsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
    }

    private void OnSectionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string section }) ViewModel.Section = section;
    }

    private void OnRemoveListClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string list }) ViewModel.Windows.Apps.RemoveList = list;
    }

    // A click on an external app card picks it (the checkbox and buttons keep their own clicks).
    private void OnExtCardClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: AppCardViewModel card } && !FromInteractive(e.OriginalSource as DependencyObject) && card.CanSelect)
            card.IsSelected = !card.IsSelected;
    }

    // A click on a Windows app card ticks it (the checkbox and buttons keep their own clicks).
    private void OnWinCardClick(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: AppRowViewModel row } && !FromInteractive(e.OriginalSource as DependencyObject))
            row.IsChecked = !row.IsChecked;
    }

    private static bool FromInteractive(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is ButtonBase or ComboBox or TextBoxBase or Slider or ListBoxItem) return true;
            source = source is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(source)
                : LogicalTreeHelper.GetParent(source);
        }
        return false;
    }
}
