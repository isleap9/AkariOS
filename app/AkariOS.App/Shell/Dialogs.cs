using System.Windows;
using System.Windows.Controls;
using AkariOS.Framework.Services;

namespace AkariOS.App.Shell;

/// <summary>A dialog message's paragraphs and its "- " lines (a list of consequences).</summary>
public sealed record DialogBlock(bool Item, string Text);

/// <summary>Dialog.ps1's pure parts.</summary>
public static class DialogText
{
    /// <summary>Get-AkariDialogBlocks: "- " or bullet lines are list items, other non-empty lines paragraphs.</summary>
    public static IReadOnlyList<DialogBlock> Blocks(string message)
    {
        var blocks = new List<DialogBlock>();
        foreach (var raw in message.Replace("\r", "", StringComparison.Ordinal).Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length > 1 && (line[0] == '-' || line[0] == '\u2022') && char.IsWhiteSpace(line[1])) blocks.Add(new(true, line[2..].Trim()));
            else if (line.Length > 0) blocks.Add(new(false, line));
        }
        return blocks;
    }
}

/// <summary>The pieces of a dialog for the window's overlay: title, body, buttons.</summary>
public sealed record DialogSpec(string Title, object Content, string PrimaryText, string? SecondaryText, string? CancelText);

/// <summary>The window's side of dialogs: shows one over the page and waits for the button.</summary>
public interface IDialogHost
{
    Task<ContentDialogResult> ShowDialogAsync(DialogSpec spec);
}

/// <summary>
/// Akari's dialogs: one at a time (requests wait their turn), the main action first and accent (Enter), the cancel
/// one last (Esc), "- " lines shown as a list of consequences under their paragraph.
/// </summary>
public sealed class AkariDialogs(Func<IDialogHost?> host) : IDialogService
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public static UIElement Content(string message)
    {
        var panel = new StackPanel { MaxWidth = 460 };
        foreach (var b in DialogText.Blocks(message))
        {
            if (!b.Item)
            {
                var p = new TextBlock { Text = b.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8), FontSize = 12.5 };
                p.SetResourceReference(TextBlock.ForegroundProperty, "Tx");
                panel.Children.Add(p);
                continue;
            }
            var row = new Grid { Margin = new Thickness(4, 0, 0, 6) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var bullet = new TextBlock { Text = "\u2022", Margin = new Thickness(0, 0, 8, 0), FontSize = 12.5 };
            bullet.SetResourceReference(TextBlock.ForegroundProperty, "AccText");
            row.Children.Add(bullet);
            var text = new TextBlock { Text = b.Text, TextWrapping = TextWrapping.Wrap, FontSize = 12.5 };
            text.SetResourceReference(TextBlock.ForegroundProperty, "Tx");
            Grid.SetColumn(text, 1);
            row.Children.Add(text);
            panel.Children.Add(row);
        }
        return panel;
    }

    private async Task<ContentDialogResult> ShowCoreAsync(DialogSpec spec)
    {
        if (host() is not { } h) return ContentDialogResult.None;
        await _gate.WaitAsync();
        try
        {
            return await h.ShowDialogAsync(spec);
        }
        finally
        {
            _gate.Release();
        }
    }

    public Task<ContentDialogResult> ShowAsync(string title, string content, string primaryText = "OK", string? secondaryText = null, string? cancelText = null) =>
        ShowCoreAsync(new DialogSpec(title, Content(content), primaryText, secondaryText, cancelText));

    public async Task<bool> ConfirmAsync(string title, string message, string confirmText = "Confirm", string? cancelText = "Cancel") =>
        await ShowAsync(title, message, confirmText, cancelText: cancelText ?? "Cancel") == ContentDialogResult.Primary;

    public Task ShowInfoAsync(string title, string message) => ShowAsync(title, message);

    public Task ShowErrorAsync(string title, string message) => ShowAsync(title, message);

    public Task<ContentDialogResult> ShowDialogAsync(object content, string title, string primaryText = "OK", string? secondaryText = null, string? cancelText = null) =>
        ShowCoreAsync(new DialogSpec(title, content, primaryText, secondaryText, cancelText));

    public Task<ContentDialogResult> ShowDialogAsync<T>(object viewModel, string title, string primaryText, string? secondaryText = null, string? cancelText = null)
        where T : FrameworkElement, new()
    {
        var content = new T { DataContext = viewModel };
        return ShowDialogAsync(content, title, primaryText, secondaryText, cancelText);
    }
}
