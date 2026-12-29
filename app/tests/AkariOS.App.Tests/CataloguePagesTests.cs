using System.Windows;
using System.Windows.Controls;
using AkariOS.App.Pages;
using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Tests;

/// <summary>The Phase 2 pages build in memory (XAML resources, templates, bindings) from their view models.</summary>
public sealed class CataloguePagesTests
{
    private sealed class Nav : IShellNavigator
    {
        public void Open(string key) { }
    }

    [Fact]
    public void Catalogue_quick_toggles_and_optimize_pages_build()
    {
        using var h = new AppHarness();
        var t = h.Make(AppHarness.Fixtures());
        Wpf.Run(() =>
        {
            var pages = new FrameworkElement[]
            {
                new CataloguePage(t.Page("Catalogue:Optimize/Test")),
                new CataloguePage(t.Page("Catalogue:Optimize")),
                new CataloguePage(t.Page("", "fixture")),
            };
            var quick = new QuickTogglesViewModel(t.Catalogue, new Nav());
            quick.OnNavigatedTo(null);
            pages = [.. pages, new QuickTogglesPage(quick)];

            foreach (var page in pages)
            {
                var panel = new StackPanel { Width = 1100 };
                panel.Children.Add(page);
                panel.Measure(new Size(1100, 3000));
                panel.Arrange(new Rect(0, 0, 1100, 3000));
                page.UpdateLayout();
                Assert.True(page.ActualWidth > 0);
            }
        });
    }
}
