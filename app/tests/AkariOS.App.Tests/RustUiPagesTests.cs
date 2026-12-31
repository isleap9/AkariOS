using System.Windows;
using System.Windows.Controls;
using AkariOS.App.Pages;
using AkariOS.App.ViewModels;

namespace AkariOS.App.Tests;

/// <summary>The Rust UI's pages build in memory (XAML, styles, form controls) without a window.</summary>
public sealed class RustUiPagesTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    [Fact]
    public void Home_Downloads_Install_Unattend_and_Iso_pages_build()
    {
        var t = _h.Make(AppHarness.Fixtures());
        Wpf.Run(() =>
        {
            var marker = new Core.Gpus.GpuTryMarker(Path.Combine(_h.Dir, "gpu-try.txt"));
            var store = new Core.Gpus.GpuProfileStore(Path.Combine(_h.Dir, "gpu-profiles.json"));
            var pages = new FrameworkElement[]
            {
                new HomePage(t.Home(), t.Catalogue),
                new DownloadsPage(t.Downloads),
                new InstallPage(t.Install),
                new UnattendPage(t.Unattend),
                new IsoPage(t.Iso),
                new GraphicsPage(t.GraphicsPage(marker, store)),
                new CataloguePage(t.Page("Catalogue:Advanced/Services")),
                new CataloguePage(t.Page("Catalogue:Optimize")),
                new CataloguePage(t.Page("Catalogue:Optimize/Gaming")),
                new CataloguePage(t.Page("Catalogue:Customize")),
                new CataloguePage(t.Page("Catalogue:Hardware")),
                new CataloguePage(t.Page("Catalogue:Advanced")),
                new CataloguePage(t.Page("Catalogue:Tools")),
                new CataloguePage(t.Page("Catalogue:Tools/Startup")),
                new CataloguePage(t.Page("Catalogue:Tools/Cleanup")),
                new CataloguePage(t.Page("Catalogue:Tools/Drivers")),
            };
            foreach (var page in pages)
            {
                var panel = new StackPanel { Width = 1000 };
                panel.Children.Add(page);
                panel.Measure(new Size(1000, 2000));
                panel.Arrange(new Rect(0, 0, 1000, 2000));
                page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                page.UpdateLayout();
                Assert.True(page.ActualHeight > 0, $"{page.GetType().Name} has no height");
            }
        });
    }

    [Fact]
    public void Install_run_view_builds_with_a_finished_install()
    {
        var t = _h.Make(AppHarness.Fixtures().Add("src/Presets/AkariOS.json",
            """{ "Name": "AkariOS", "Description": "The setup", "Tweaks": [ "fix-plain", "fix-dark" ] }"""));
        t.InstallRun.Start(t.Engine.Presets.Find("AkariOS")!);
        Wpf.Run(() =>
        {
            var view = new InstallRunView { DataContext = t.InstallRun };
            var panel = new StackPanel { Width = 1000 };
            panel.Children.Add(view);
            panel.Measure(new Size(1000, 800));
            panel.Arrange(new Rect(0, 0, 1000, 800));
            view.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            view.UpdateLayout();
            Assert.True(view.ActualHeight > 0);
        });
    }

    [Fact]
    public void Install_page_Customize_renders_its_grouped_rows()
    {
        var t = _h.Make(AppHarness.Fixtures());
        t.Install.OpenCustomize(OneClickTier.Standard);
        Wpf.Run(() =>
        {
            var page = new InstallPage(t.Install);
            var panel = new StackPanel { Width = 1000 };
            panel.Children.Add(page);
            panel.Measure(new Size(1000, 4000));
            panel.Arrange(new Rect(0, 0, 1000, 4000));
            page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            page.UpdateLayout();
            Assert.True(page.ActualHeight > 0);
        });
    }
}
