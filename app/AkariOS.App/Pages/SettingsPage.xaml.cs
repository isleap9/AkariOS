using System.Windows;
using System.Windows.Controls;
using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Framework.Navigation;
using AkariOS.Framework.Services;

namespace AkariOS.App.Pages;

public sealed partial class SettingsPage : PageView
{
    private bool _ready;

    public SettingsViewModel ViewModel { get; }

    public SettingsPage(SettingsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) => SyncChoices();
    }

    private void SyncChoices()
    {
        _ready = false;
        ThemeLight.IsChecked = ViewModel.SelectedTheme == AppTheme.Light;
        ThemeDark.IsChecked = ViewModel.SelectedTheme == AppTheme.Dark;
        ThemeSystem.IsChecked = ViewModel.SelectedTheme == AppTheme.System;
        _ready = true;
    }

    private void OnThemeChecked(object sender, RoutedEventArgs e)
    {
        if (!_ready || sender is not RadioButton { Tag: string tag } || !Enum.TryParse<AppTheme>(tag, out var theme)) return;
        ViewModel.SelectedTheme = theme;
    }

}
