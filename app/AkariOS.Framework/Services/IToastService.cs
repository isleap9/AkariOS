using System.Collections.ObjectModel;
using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using System.Windows;

namespace AkariOS.Framework.Services;

public enum ToastSeverity
{
    Informational,
    Success,
    Warning,
    Error,
}

/// <summary>One toast shown by the shell. Immutable; commands are created when the toast is shown.</summary>
public sealed class ToastItem
{
    public ToastItem(
        Guid id,
        string title,
        string message,
        ToastSeverity severity,
        string? actionText,
        ICommand? actionCommand,
        ICommand dismissCommand)
    {
        Id = id;
        Title = title;
        Message = message;
        Severity = severity;
        ActionText = actionText;
        ActionCommand = actionCommand;
        DismissCommand = dismissCommand;
    }

    public Guid Id { get; }
    public string Title { get; }
    public string Message { get; }
    public ToastSeverity Severity { get; }
    public string? ActionText { get; }
    public ICommand? ActionCommand { get; }
    public ICommand DismissCommand { get; }

    public bool HasAction => ActionCommand is not null && !string.IsNullOrWhiteSpace(ActionText);
    public Visibility ActionVisibility => HasAction ? Visibility.Visible : Visibility.Collapsed;
    public Visibility MessageVisibility => string.IsNullOrWhiteSpace(Message) ? Visibility.Collapsed : Visibility.Visible;
}

/// <summary>Observable toast queue driven by the app shell. Toasts may carry one action (for example Undo).</summary>
public interface IToastService
{
    ObservableCollection<ToastItem> Toasts { get; }

    ToastItem Show(
        string title,
        string message = "",
        ToastSeverity severity = ToastSeverity.Informational,
        string? actionText = null,
        Action? action = null,
        TimeSpan? lifetime = null);

    void Dismiss(ToastItem item);

    void Clear();
}

/// <summary>
/// Default toast queue. The dispatch callback lets the shell marshal timer callbacks onto the UI
/// thread; tests can pass an immediate callback and a zero lifetime to disable auto-dismiss.
/// </summary>
public sealed class ToastService : IToastService
{
    private static readonly TimeSpan DefaultLifetime = TimeSpan.FromSeconds(7);

    private readonly Action<Action> _dispatch;
    private readonly int _maxVisible;
    private readonly TimeSpan _defaultLifetime;

    public ToastService(Action<Action>? dispatch = null, int maxVisible = 4, TimeSpan? defaultLifetime = null)
    {
        _dispatch = dispatch ?? (action => action());
        _maxVisible = Math.Max(1, maxVisible);
        _defaultLifetime = defaultLifetime ?? DefaultLifetime;
    }

    public ObservableCollection<ToastItem> Toasts { get; } = [];

    public ToastItem Show(
        string title,
        string message = "",
        ToastSeverity severity = ToastSeverity.Informational,
        string? actionText = null,
        Action? action = null,
        TimeSpan? lifetime = null)
    {
        ToastItem? item = null;
        ICommand? actionCommand = null;
        if (action is not null || !string.IsNullOrWhiteSpace(actionText))
        {
            actionCommand = new RelayCommand(() =>
            {
                if (item is not null)
                {
                    Dismiss(item);
                }

                action?.Invoke();
            });
        }

        var dismissCommand = new RelayCommand(() =>
        {
            if (item is not null)
            {
                Dismiss(item);
            }
        });

        item = new ToastItem(Guid.NewGuid(), title, message, severity, actionText, actionCommand, dismissCommand);

        while (Toasts.Count >= _maxVisible)
        {
            Toasts.RemoveAt(0);
        }

        Toasts.Add(item);

        var life = lifetime ?? _defaultLifetime;
        if (life > TimeSpan.Zero)
        {
            var captured = item;
            _ = Task.Delay(life).ContinueWith(_ => _dispatch(() => Dismiss(captured)), TaskScheduler.Default);
        }

        return item;
    }

    public void Dismiss(ToastItem item) => Toasts.Remove(item);

    public void Clear() => Toasts.Clear();
}
