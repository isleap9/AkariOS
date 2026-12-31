using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using AkariOS.Core;
using AkariOS.Framework.Services;

namespace AkariOS.App.Shell;

/// <summary>
/// Work off the UI thread and back on it. View models use only this, so tests run everything at once (in order).
/// </summary>
public interface IBackground
{
    /// <summary>Runs work off the UI thread; done gets its result back on the UI thread.</summary>
    void Run(Func<object?> work, Action<object?> done);

    /// <summary>Runs an action on the UI thread after the current one (out of a binding's setter, say).</summary>
    void Post(Action action);
}

/// <summary>Repeating timers on the UI thread (the ISO Builder's Massgrave watch): disposing one stops it. Tests tick
/// them by hand.</summary>
public interface ITimers
{
    IDisposable Every(TimeSpan interval, Action tick);
}

/// <summary>The real one: a DispatcherTimer on the UI thread.</summary>
public sealed class DispatcherTimers(Dispatcher dispatcher) : ITimers
{
    public IDisposable Every(TimeSpan interval, Action tick)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Normal, dispatcher) { Interval = interval };
        timer.Tick += (_, _) => tick();
        timer.Start();
        return new Stop(timer);
    }

    private sealed class Stop(DispatcherTimer timer) : IDisposable
    {
        public void Dispose() => timer.Stop();
    }
}

/// <summary>A Run's progress, handed to the UI thread.</summary>
public sealed class PostedProgress(IBackground background, Action<Core.Runs.RunProgress> show) : IProgress<Core.Runs.RunProgress>
{
    public void Report(Core.Runs.RunProgress value) => background.Post(() => show(value));
}

/// <summary>The real one: the thread pool, then the UI thread's dispatcher.</summary>
public sealed class DispatcherBackground(Dispatcher dispatcher) : IBackground
{
    public void Run(Func<object?> work, Action<object?> done) =>
        Task.Run(work).ContinueWith(t => dispatcher.BeginInvoke(() => done(t.IsCompletedSuccessfully ? t.Result : null)), TaskScheduler.Default);

    public void Post(Action action) => dispatcher.BeginInvoke(action);
}

/// <summary>
/// The restore point rule: Downloads never; the rest once per session. When an AkariOS restore point exists already it
/// is reused, with no question. False with no System Restore (tests).
/// </summary>
public sealed class RestoreRule(Engine engine)
{
    /// <summary>The session's restore point is made, or an earlier one was reused.</summary>
    public bool Done { get; set; }

    public bool Choose(string flow)
    {
        if (flow == "Downloads" || Done || engine.RestorePoints is not { } points) return false;
        if (points.Latest() is not null)
        {
            Done = true;
            return false;
        }
        return true;
    }
}

/// <summary>A dialog that asks for a line of text (Read-AkariText): the trimmed text, or null when cancelled.</summary>
public interface ITextDialog
{
    Task<string?> AskAsync(string title, string message, string button);
}

/// <summary>The real one: a WPF dialog with a text box, over the window.</summary>
public sealed class TextDialog(IDialogService dialogs) : ITextDialog
{
    public async Task<string?> AskAsync(string title, string message, string button)
    {
        var box = new TextBox { MinWidth = 380 };
        if (Application.Current?.TryFindResource("InputBox") is Style style) box.Style = style;
        var panel = new StackPanel();
        panel.Children.Add(Label(message));
        panel.Children.Add(box);
        var r = await dialogs.ShowDialogAsync(panel, title, button, cancelText: "Cancel");
        return r == ContentDialogResult.Primary && box.Text.Trim().Length > 0 ? box.Text.Trim() : null;
    }

    internal static TextBlock Label(string message) => new()
    {
        Text = message,
        TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 0, 0, 10),
        FontSize = 12.5,
    };
}

/// <summary>A question with one answer from a list (One-click's browser): the picked index, null = cancelled.</summary>
public interface IChoiceDialog
{
    Task<int?> PickAsync(string title, string message, IReadOnlyList<string> options, int selected, string button);

    /// <summary>One step of a question flow (One-click's): Next (the primary button, named <paramref name="next"/>),
    /// Back when <paramref name="back"/>, Cancel. Null = cancelled; else the button and the picked option (-1 with none).</summary>
    Task<(StepButton Button, int Index)?> StepAsync(string title, string message, IReadOnlyList<string> options, int selected, bool back, string next);
}

public enum StepButton { Next, Back }

/// <summary>The real one: a WPF dialog with radio buttons, over the window.</summary>
public sealed class ChoiceDialog(IDialogService dialogs) : IChoiceDialog
{
    private static StackPanel Radios(string message, IReadOnlyList<string> options, int selected, out IReadOnlyList<RadioButton> radios)
    {
        var list = new List<RadioButton>();
        var panel = new StackPanel();
        if (message.Length > 0) panel.Children.Add(TextDialog.Label(message));
        for (var i = 0; i < options.Count; i++)
        {
            var rb = new RadioButton { Content = options[i], GroupName = "choice", IsChecked = i == selected, Margin = new Thickness(0, 4, 0, 4) };
            if (Application.Current?.TryFindResource("Radio") is Style s) rb.Style = s;
            list.Add(rb);
            panel.Children.Add(rb);
        }
        radios = list;
        return panel;
    }

    private static int? Picked(IReadOnlyList<RadioButton> radios)
    {
        for (var i = 0; i < radios.Count; i++) if (radios[i].IsChecked == true) return i;
        return null;
    }

    public async Task<int?> PickAsync(string title, string message, IReadOnlyList<string> options, int selected, string button)
    {
        var panel = Radios(message, options, selected, out var radios);
        var r = await dialogs.ShowDialogAsync(panel, title, button, cancelText: "Cancel");
        return r == ContentDialogResult.Primary ? Picked(radios) : null;
    }

    public async Task<(StepButton Button, int Index)?> StepAsync(string title, string message, IReadOnlyList<string> options, int selected, bool back, string next)
    {
        StackPanel panel;
        IReadOnlyList<RadioButton> radios;
        if (options.Count > 0)
        {
            panel = Radios(message, options, selected, out radios);
        }
        else
        {
            radios = [];
            panel = new StackPanel();
            foreach (var b in DialogText.Blocks(message))
                panel.Children.Add(new TextBlock
                {
                    Text = b.Item ? "\u2022  " + b.Text : b.Text,
                    TextWrapping = TextWrapping.Wrap,
                    Margin = b.Item ? new Thickness(6, 2, 0, 2) : new Thickness(0, 0, 0, 8),
                    FontSize = 12.5,
                });
        }
        var r = await dialogs.ShowDialogAsync(panel, title, next, back ? "Back" : null, "Cancel");
        var index = Picked(radios) ?? -1;
        return r switch
        {
            ContentDialogResult.Primary => (StepButton.Next, index),
            ContentDialogResult.Secondary => (StepButton.Back, index),
            _ => null,
        };
    }
}

/// <summary>"What it changes" (TweakDetails): true when the user asked to undo.</summary>
public interface ITweakDetailsDialog
{
    Task<bool> ShowAsync(Core.Tweaks.TweakDetails details);
}

/// <summary>The real one: a WPF dialog over the window with the details view.</summary>
public sealed class ContentDetailsDialog(IDialogService dialogs) : ITweakDetailsDialog
{
    public async Task<bool> ShowAsync(Core.Tweaks.TweakDetails details)
    {
        var content = new Pages.TweakDetailsView { DataContext = details };
        var r = await dialogs.ShowDialogAsync(content, details.Name, details.CanUndo ? "Undo to my values" : "", cancelText: "Close");
        return r == ContentDialogResult.Primary;
    }
}

/// <summary>One-click's hand-off (Start-AkariOneClick): the preset the window's install screen runs (InstallRunViewModel).</summary>
public sealed class OneClickHandoff(Action<Core.Presets.Preset> start)
{
    public void Start(Core.Presets.Preset preset) => start(preset);
}
