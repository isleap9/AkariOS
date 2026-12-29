using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using AkariOS.App.ViewModels;
using AkariOS.Core.Presets;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Pages;

public sealed partial class InstallPage : PageView
{
    public InstallViewModel ViewModel { get; }
    private bool _fillingPresets;
    private TweaksStepViewModel? _presetsFor;

    public InstallPage(InstallViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        viewModel.PropertyChanged += OnViewModelChanged;
        Loaded += (_, _) =>
        {
            viewModel.Shown();
            FillPresets();
        };
        Unloaded += (_, _) => viewModel.PropertyChanged -= OnViewModelChanged;
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(InstallViewModel.Tweaks) or nameof(InstallViewModel.IsGuided) or nameof(InstallViewModel.TweaksShown))
            FillPresets();
    }

    private sealed record PresetChoice(Preset Preset, string Label)
    {
        public override string ToString() => Label;
    }

    private void FillPresets()
    {
        var tweaks = ViewModel.Tweaks;
        if (_presetsFor == tweaks && QuickPresets.Items.Count > 0) return;
        _fillingPresets = true;
        try
        {
            _presetsFor = tweaks;
            QuickPresets.Items.Clear();
            foreach (var p in tweaks.Presets()) QuickPresets.Items.Add(new PresetChoice(p, TweaksStepViewModel.PresetLabel(p)));
            QuickPresets.SelectedIndex = -1;
        }
        finally { _fillingPresets = false; }
    }

    private void OnPresetPicked(object sender, SelectionChangedEventArgs e)
    {
        if (_fillingPresets || QuickPresets.SelectedItem is not PresetChoice choice) return;
        ViewModel.Tweaks.QuickSelect(choice.Preset);
    }

    private void OnAppsTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tab }) ViewModel.Apps.ShowTab(tab);
    }
}
