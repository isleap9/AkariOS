using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using AkariOS.App.ViewModels;

namespace AkariOS.App.Pages;

/// <summary>
/// The install screen's glue: the step's cross-fade when the Tweak changes, the liquid's splash when the Run
/// reports a phase done or the install done, and the screen's entrance. The state lives in InstallRunViewModel.
/// </summary>
public sealed partial class InstallRunView : UserControl
{
    private InstallRunViewModel? _vm;

    public InstallRunView()
    {
        InitializeComponent();
        Stage.RenderTransform = new TranslateTransform();
        DataContextChanged += (_, _) => Attach(DataContext as InstallRunViewModel);
        Loaded += (_, _) => Attach(DataContext as InstallRunViewModel);
        IsVisibleChanged += (_, _) =>
        {
            if (IsVisible) PlayEntrance();
        };
    }

    private void Attach(InstallRunViewModel? vm)
    {
        if (ReferenceEquals(vm, _vm)) return;
        if (_vm is not null)
        {
            _vm.Splash -= PlaySplash;
            _vm.PropertyChanged -= OnVmChanged;
        }
        _vm = vm;
        if (_vm is not null)
        {
            _vm.Splash += PlaySplash;
            _vm.PropertyChanged += OnVmChanged;
        }
    }

    private void PlaySplash(double strength) => Gauge.Splash(strength);

    private void OnVmChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(InstallRunViewModel.Step)) FadeStep();
    }

    private void FadeStep()
    {
        // fast Tweaks change the step many times a second: a light dip (never to invisible) keeps it readable
        if (!SystemParameters.ClientAreaAnimation)
        {
            StepText.BeginAnimation(OpacityProperty, null);
            StepText.Opacity = 1;
            return;
        }
        var duration = TryFindResource("Motion.Fast") is Duration d ? d : new Duration(TimeSpan.FromMilliseconds(150));
        var ease = TryFindResource("Motion.Ease") as IEasingFunction ?? new CubicEase { EasingMode = EasingMode.EaseOut };
        StepText.BeginAnimation(OpacityProperty, new DoubleAnimation(0.55, 1, duration) { EasingFunction = ease });
    }

    private void PlayEntrance()
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            Stage.BeginAnimation(OpacityProperty, null);
            Stage.Opacity = 1;
            if (Stage.RenderTransform is TranslateTransform rest) rest.Y = 0;
            return;
        }
        var duration = TryFindResource("Motion.Slow") is Duration d ? d : new Duration(TimeSpan.FromMilliseconds(500));
        var ease = TryFindResource("Motion.Ease") as IEasingFunction ?? new CubicEase { EasingMode = EasingMode.EaseOut };
        Stage.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        if (Stage.RenderTransform is TranslateTransform move)
        {
            move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, duration) { EasingFunction = ease });
        }
    }
}
