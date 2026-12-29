using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using AkariOS.App.Controls;
using AkariOS.App.ViewModels;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Pages;

/// <summary>The Rust UI's Optimize page: a Hero with the Section and Category, Section and Category chips, and the
/// Category's cards (Tweak cards and the built-in catalog settings), or the search results.</summary>
public sealed partial class CataloguePage : PageView
{
    public CataloguePageViewModel ViewModel { get; }

    public CataloguePage(CataloguePageViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        AddHandler(TweakCard.DetailsRequestedEvent, new RoutedEventHandler(OnDetails));
        Loaded += (_, _) =>
        {
            Scroller.ScrollToTop();
            if (viewModel.Flash.Length > 0) FindCard(this, viewModel.Flash)?.BringIntoView();
        };
    }

    private static TweakCard? FindCard(DependencyObject root, string id)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is TweakCard card && card.DataContext is TweakCardViewModel c && c.Id == id) return card;
            if (FindCard(child, id) is { } hit) return hit;
        }
        return null;
    }

    private void OnSectionChipClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string key }) ViewModel.OpenSection(key);
    }

    private void OnCategoryChipClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string key }) ViewModel.OpenCategory(key);
    }

    private void OnDetails(object sender, RoutedEventArgs e)
    {
        if (e.OriginalSource is TweakCard { DataContext: TweakCardViewModel card }) ViewModel.Catalogue.ShowDetails(card);
    }
}
