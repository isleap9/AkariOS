using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Xml.Linq;

namespace AkariOS.App.Tests;

/// <summary>ADR 0018's look rules: the theme keys, no hex outside the theme files, and the resources load in XAML.</summary>
public sealed class LookTests
{
    private static string AppDir => Path.Combine(Core.Tests.Repo.Root, "app", "AkariOS.App");
    private static string LookDir => Path.Combine(AppDir, "Look");

    private static HashSet<string> Keys(string file) =>
        XDocument.Load(file).Root!.Elements().Select(e => (string?)e.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))).OfType<string>().ToHashSet();

    [Fact]
    public void Dark_and_light_themes_have_the_same_keys()
    {
        var dark = Keys(Path.Combine(LookDir, "Theme.Dark.xaml"));
        var light = Keys(Path.Combine(LookDir, "Theme.Light.xaml"));
        Assert.NotEmpty(dark);
        Assert.Equal(dark.OrderBy(k => k), light.OrderBy(k => k));
    }

    [Fact]
    public void Hex_colours_live_only_in_the_theme_files()
    {
        var hex = new Regex("#[0-9A-Fa-f]{6,8}\\b");
        var files = Directory.GetFiles(LookDir, "*.*", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Path.Combine(AppDir, "Pages"), "*.*", SearchOption.AllDirectories))
            .Concat(Directory.GetFiles(Path.Combine(AppDir, "Controls"), "*.*", SearchOption.AllDirectories))
            .Concat(Directory.GetFiles(AppDir, "MainWindow.xaml*"))
            .Where(f => f.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}"))
            .Where(f => !Path.GetFileName(f).StartsWith("Theme.Dark", StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(f).StartsWith("Theme.Light", StringComparison.OrdinalIgnoreCase));
        foreach (var file in files)
        {
            Assert.False(hex.IsMatch(File.ReadAllText(file)), $"hex colour outside the themes: {file}");
        }
    }

    [Fact]
    public void Every_icon_geometry_parses()
    {
        Wpf.Run(() =>
        {
            var dict = Application.Current!.Resources.MergedDictionaries
                .First(d => (d.Source?.OriginalString ?? "").Contains("Icons.xaml", StringComparison.OrdinalIgnoreCase));
            var keys = dict.Keys.Cast<object>().OfType<string>().Where(k => k.StartsWith("Ic.", StringComparison.Ordinal)).ToList();
            Assert.NotEmpty(keys);
            foreach (var key in keys) Assert.NotNull(dict[key]);
        });
    }

    [Fact]
    public void Every_StaticResource_in_the_shell_and_pages_exists()
    {
        Wpf.Run(() =>
        {
            var app = Application.Current!;
            var keys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var dict in app.Resources.MergedDictionaries)
                foreach (var key in dict.Keys) if (key is string s) keys.Add(s);

            var xaml = Directory.GetFiles(Path.Combine(AppDir, "Pages"), "*.xaml")
                .Append(Path.Combine(AppDir, "MainWindow.xaml"));
            var use = new Regex(@"\{StaticResource\s+([^\s\}]+)\}");
            foreach (var file in xaml)
            {
                var text = File.ReadAllText(file);
                var local = new HashSet<string>(StringComparer.Ordinal);
                foreach (System.Text.RegularExpressions.Match m in Regex.Matches(text, @"x:Key=""([^""]+)""")) local.Add(m.Groups[1].Value);
                foreach (System.Text.RegularExpressions.Match m in use.Matches(text))
                {
                    var key = m.Groups[1].Value;
                    Assert.True(keys.Contains(key) || local.Contains(key), $"{Path.GetFileName(file)}: StaticResource '{key}' not found");
                }
            }
        });
    }

    [Fact]
    public void Reduced_motion_zeroes_every_motion_token()
    {
        Wpf.Run(() =>
        {
            var normal = Look.AppLook.Motion(animate: true);
            var instant = Look.AppLook.Motion(animate: false);
            foreach (var key in new[] { "Motion.Fast", "Motion.Base", "Motion.Slow", "Motion.Pill", "Motion.Stagger" })
            {
                Assert.True(((Duration)normal[key]).HasTimeSpan && ((Duration)normal[key]).TimeSpan > TimeSpan.Zero, key);
                Assert.Equal(TimeSpan.Zero, ((Duration)instant[key]).TimeSpan);
            }
        });
    }

    [Fact]
    public void The_look_loads_in_dark_and_light_and_the_core_controls_template()
    {
        Wpf.Run(() =>
        {
            var app = Application.Current!;
            foreach (var dark in new[] { true, false })
            {
                Look.ThemeLook.Apply(app.Resources, dark ? AkariOS.Framework.Services.AppTheme.Dark : AkariOS.Framework.Services.AppTheme.Light, Shell.Accent.Akari);
                var resources = app.Resources;

                var panel = new StackPanel();
                panel.Resources = resources;
                var button = new Button { Style = (Style)resources["PrimaryButton"], Content = "Install" };
                var secondary = new Button { Style = (Style)resources["SecondaryButton"], Content = "Refresh" };
                var toggle = new ToggleButton { Style = (Style)resources["CatSwitch"], IsChecked = true };
                var check = new CheckBox { Style = (Style)resources["Check"], Content = "Select", IsChecked = true };
                var radio = new RadioButton { Style = (Style)resources["Radio"], Content = "One", IsChecked = true };
                var input = new TextBox { Style = (Style)resources["InputBox"], Text = "Search" };
                var card = new Border { Style = (Style)resources["CardBorder"], Width = 200, Height = 100, Child = button };
                panel.Children.Add(card);
                panel.Children.Add(secondary);
                panel.Children.Add(toggle);
                panel.Children.Add(check);
                panel.Children.Add(radio);
                panel.Children.Add(input);
                panel.Measure(new Size(600, 600));
                panel.Arrange(new Rect(0, 0, 600, 600));
                panel.UpdateLayout();
                Assert.True(button.IsArrangeValid);
                Assert.True(toggle.IsArrangeValid);
                Assert.NotEmpty(resources.MergedDictionaries);
                Assert.NotNull(resources["Bg"]);
                Assert.NotNull(resources["Ic.home"]);
                Assert.NotNull(resources["FontText"]);
                var page = new Pages.PlaceholderPage(new ViewModels.PlaceholderViewModel());
                page.ViewModel.OnNavigatedTo(new ViewModels.Placeholder("Home", null));
                page.Width = 800;
                panel.Children.Add(page);
                panel.Measure(new Size(800, 800));
                panel.Arrange(new Rect(0, 0, 800, 800));
                page.UpdateLayout();
                Assert.True(page.ActualHeight > 0);
            }
        });
    }
}
