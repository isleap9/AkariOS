using System.Windows;

namespace AkariOS.Framework.Services;

/// <summary>Which button closed a dialog; None = cancelled (the cancel button, Esc).</summary>
public enum ContentDialogResult { None, Primary, Secondary }

/// <summary>Shows dialogs from view models, one at a time (a request made meanwhile waits its turn).</summary>
public interface IDialogService
{
    /// <summary>Shows a simple text dialog with an optional primary / secondary / cancel button.</summary>
    Task<ContentDialogResult> ShowAsync(string title, string content, string primaryText = "OK", string? secondaryText = null, string? cancelText = null);

    /// <summary>Shows a confirm/cancel dialog; true when the primary button was pressed.</summary>
    Task<bool> ConfirmAsync(string title, string message, string confirmText = "Confirm", string? cancelText = "Cancel");

    /// <summary>Shows an informational dialog.</summary>
    Task ShowInfoAsync(string title, string message);

    /// <summary>Shows an error dialog.</summary>
    Task ShowErrorAsync(string title, string message);

    /// <summary>Shows a dialog whose content is already built (a WPF element).</summary>
    Task<ContentDialogResult> ShowDialogAsync(object content, string title, string primaryText = "OK", string? secondaryText = null, string? cancelText = null);

    /// <summary>Shows a dialog whose content is a view-model-bound element of type <typeparamref name="T"/>.</summary>
    Task<ContentDialogResult> ShowDialogAsync<T>(object viewModel, string title, string primaryText, string? secondaryText = null, string? cancelText = null)
        where T : FrameworkElement, new();
}
