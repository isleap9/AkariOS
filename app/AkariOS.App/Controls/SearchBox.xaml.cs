using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using AkariOS.App.Shell;

namespace AkariOS.App.Controls;

/// <summary>The banner search: type, pick a suggestion (its Tweak, opened and flashed) or press Enter (all results).</summary>
public partial class SearchBox : UserControl
{
    public Func<string, IReadOnlyList<SearchSuggestion>>? Suggest { get; set; }

    public event Action<string>? SearchSubmitted;
    public event Action<SearchSuggestion>? SuggestionPicked;

    public SearchBox() => InitializeComponent();

    public string Query
    {
        get => Box.Text;
        set => Box.Text = value;
    }

    private void OnTextChanged(object sender, TextChangedEventArgs e)
    {
        Hint.Visibility = Box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        var items = string.IsNullOrWhiteSpace(Box.Text) ? [] : Suggest?.Invoke(Box.Text) ?? [];
        SuggestionList.ItemsSource = items;
        SuggestPopup.IsOpen = items.Count > 0 && Box.IsKeyboardFocused && Box.Text.Trim().Length > 0;
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            SuggestPopup.IsOpen = false;
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && Box.Text.Trim().Length > 0)
        {
            var query = Box.Text.Trim();
            SuggestPopup.IsOpen = false;
            SearchSubmitted?.Invoke(query);
            e.Handled = true;
        }
    }

    private void OnSuggestionClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: SearchSuggestion s })
        {
            SuggestPopup.IsOpen = false;
            SuggestionPicked?.Invoke(s);
        }
    }

    /// <summary>Focuses the field (Ctrl+F / Ctrl+E from the shell).</summary>
    public void FocusBox()
    {
        Box.Focus();
        Keyboard.Focus(Box);
    }
}
