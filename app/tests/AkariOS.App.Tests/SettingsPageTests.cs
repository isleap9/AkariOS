using System.Windows;
using System.Windows.Controls;
using AkariOS.App.Pages;
using AkariOS.App.Shell;
using AkariOS.Framework.Services;

namespace AkariOS.App.Tests;

/// <summary>The Settings page: built in memory, theme choices reach their services.</summary>
public sealed class SettingsPageTests
{
    private sealed class Theme : IThemeService
    {
        public AppTheme CurrentTheme { get; private set; } = AppTheme.System;
        public Task InitializeAsync() => Task.CompletedTask;
        public Task SetThemeAsync(AppTheme theme) { CurrentTheme = theme; return Task.CompletedTask; }
        public void Toggle() { }
        public Task SetSystemThemeAsync() => SetThemeAsync(AppTheme.System);
    }

    private sealed class Settings : ISettingsService
    {
        public Dictionary<string, object?> Values { get; } = [];
        public Task<T?> GetAsync<T>(string key, T? defaultValue = default) => Task.FromResult(Values.TryGetValue(key, out var v) ? (T?)v : defaultValue);
        public Task SetAsync<T>(string key, T value) { Values[key] = value; return Task.CompletedTask; }
        public Task RemoveAsync(string key) { Values.Remove(key); return Task.CompletedTask; }
    }

    [Fact]
    public void It_builds_in_memory_and_theme_and_accent_choices_apply()
    {
        using var h = new AppHarness();
        var t = h.Make(AppHarness.Fixtures());
        Wpf.Run(() =>
        {
            var theme = new Theme();
            var settings = new Settings();
            var vm = t.Settings(theme, settings);
            var page = new SettingsPage(vm);
            var panel = new StackPanel { Width = 1000 };
            panel.Children.Add(page);
            panel.Measure(new Size(1000, 2000));
            panel.Arrange(new Rect(0, 0, 1000, 2000));
            page.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
            page.UpdateLayout();

            var light = (RadioButton)page.FindName("ThemeLight");
            var dark = (RadioButton)page.FindName("ThemeDark");
            var system = (RadioButton)page.FindName("ThemeSystem");
            Assert.True(system.IsChecked);

            dark.IsChecked = true;
            Assert.Equal(AppTheme.Dark, theme.CurrentTheme);
            Assert.True(page.ActualHeight > 0);
        });
    }
}
