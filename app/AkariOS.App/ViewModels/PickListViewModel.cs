using AkariOS.App.Shell;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AkariOS.App.ViewModels;

/// <summary>A row of a list to pick from: its box, icon (a file, else a glyph), name, a grey line, a small line, a badge, and
/// what is happening to it.</summary>
public sealed partial class PickRow : ObservableObject
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public string Detail { get; init; } = "";
    public string Extra { get; init; } = "";
    public string Badge { get; init; } = "";
    public string Glyph { get; init; } = "";
    public string? IconFile { get; init; }

    /// <summary>What a filter and the list's own work read.</summary>
    public required object Model { get; init; }

    internal Action? Picked { get; set; }

    public bool HasExtra => Extra.Length > 0;
    public bool HasBadge => Badge.Length > 0;

    [ObservableProperty] public partial bool IsChecked { get; set; }

    partial void OnIsCheckedChanged(bool value) => Picked?.Invoke();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLine))]
    public partial string Line { get; private set; } = "";

    [ObservableProperty] public partial bool IsError { get; private set; }
    [ObservableProperty] public partial bool IsIdle { get; private set; } = true;

    public bool HasLine => Line.Length > 0;

    /// <summary>Waiting or running: the box is off.</summary>
    public void Busy(string line) => (Line, IsError, IsIdle) = (line, false, false);

    public void Rest(string line = "", bool error = false) => (Line, IsError, IsIdle) = (line, error, true);
}

/// <summary>
/// A list to pick from and act on (native only): installed apps, drivers, disconnected devices. Read once in the background
/// (Refresh reads again; a row being worked on is kept); filters, a search, the count; the picked rows go through the
/// Catalogue's queue one at a time.
/// </summary>
public abstract partial class PickListViewModel(IBackground background, CatalogueViewModel catalogue) : ObservableObject
{
    private List<PickRow> _rows = [];
    private bool _read;

    public abstract string Heading { get; }
    public abstract string SearchHint { get; }

    /// <summary>"app", "driver": the count's word.</summary>
    protected abstract string Noun { get; }

    protected abstract string Verb { get; }

    /// <summary>A second button (Export), "" = none.</summary>
    protected virtual string SecondVerb => "";

    public virtual bool CanSelectAll => false;

    public virtual IReadOnlyList<ChoiceItem> FilterChoices => [];
    public bool HasFilters => FilterChoices.Count > 0;
    public bool HasSecond => SecondVerb.Length > 0;
    public bool HasHeading => Heading.Length > 0;

    /// <summary>The rows, off the UI thread.</summary>
    protected abstract IReadOnlyList<PickRow> ReadRows();

    protected virtual bool InFilter(PickRow row, string filter) => true;

    protected abstract Task ActAsync(IReadOnlyList<PickRow> rows);

    protected virtual Task SecondAsync(IReadOnlyList<PickRow> rows) => Task.CompletedTask;

    [ObservableProperty] public partial IReadOnlyList<PickRow> Shown { get; private set; } = [];
    [ObservableProperty] public partial string CountText { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = "";

    public bool HasMessage => Message.Length > 0;

    [ObservableProperty] public partial bool IsReading { get; private set; }
    [ObservableProperty] public partial string Filter { get; set; } = "All";
    [ObservableProperty] public partial string Query { get; set; } = "";

    partial void OnFilterChanged(string value) => Fill();
    partial void OnQueryChanged(string value) => Fill();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ActText), nameof(SecondText))]
    [NotifyCanExecuteChangedFor(nameof(ActCommand), nameof(SecondCommand), nameof(ClearCommand))]
    public partial int SelectedCount { get; private set; }

    private bool HasSelection => SelectedCount > 0;
    public string ActText => SelectedCount > 0 ? $"{Verb} ({SelectedCount})" : Verb;
    public string SecondText => SelectedCount > 0 ? $"{SecondVerb} ({SelectedCount})" : SecondVerb;

    public IReadOnlyList<PickRow> Rows => _rows;

    /// <summary>The page was opened: read the first time.</summary>
    public void Show()
    {
        if (!_read) Refresh();
    }

    [RelayCommand]
    public void Refresh()
    {
        if (IsReading) return;
        _read = IsReading = true;
        Message = "";
        CountText = $"Reading the {Noun}s…";
        background.Run(() =>
        {
            try { return ReadRows(); }
            catch (Exception e) { return e; }
        }, r =>
        {
            IsReading = false;
            if (r is not IReadOnlyList<PickRow> rows)
            {
                (_rows, Shown, CountText, Message) = ([], [], "", $"Couldn't read the {Noun}s: {(r as Exception)?.Message}");
                Count();
                return;
            }
            var before = _rows.ToDictionary(x => x.Key, StringComparer.OrdinalIgnoreCase);
            _rows = [.. rows.DistinctBy(x => x.Key, StringComparer.OrdinalIgnoreCase).Select(x =>
            {
                // a row being worked on stays the same object; a pick survives a Refresh
                var old = before.GetValueOrDefault(x.Key);
                if (old is { IsIdle: false }) return old;
                if (old is not null) x.IsChecked = old.IsChecked;
                x.Picked = Count;
                return x;
            })];
            Count();
            Fill();
        });
    }

    private void Count() => SelectedCount = _rows.Count(r => r.IsChecked && r.IsIdle);

    private void Fill()
    {
        if (IsReading || !_read) return;
        var q = Query.Trim();
        Shown = [.. _rows.Where(r => InFilter(r, Filter ?? "All") && (q.Length == 0 || new[] { r.Title, r.Detail, r.Extra, r.Badge }.Any(t => t.Contains(q, StringComparison.CurrentCultureIgnoreCase))))];
        CountText = Shown.Count == _rows.Count ? $"{_rows.Count} {Noun}{(_rows.Count == 1 ? "" : "s")}" : $"{Shown.Count} of {_rows.Count} {Noun}s";
        Message = Shown.Count > 0 ? "" : _rows.Count > 0 ? $"No {Noun} matches." : $"No {Noun}s found.";
    }

    [RelayCommand]
    private void SelectAll()
    {
        var on = Shown.Any(r => r.IsIdle && !r.IsChecked);
        foreach (var r in Shown.Where(r => r.IsIdle)) r.IsChecked = on;
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void Clear()
    {
        foreach (var r in _rows) r.IsChecked = false;
    }

    private IReadOnlyList<PickRow> Selected() => [.. _rows.Where(r => r.IsChecked && r.IsIdle)];

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task Act() => ActAsync(Selected());

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private Task Second() => SecondAsync(Selected());

    /// <summary>The names as a dialog's list, the first 15.</summary>
    protected static string Names(IReadOnlyList<PickRow> rows) =>
        string.Join('\n', rows.Take(15).Select(r => $"- {r.Title}")) + (rows.Count > 15 ? $"\n- and {rows.Count - 15} more" : "");

    protected string Plural(int n) => $"{n} {Noun}{(n == 1 ? "" : "s")}";

    /// <summary>One row's work in the Catalogue's queue. done: what its result shows; true = the row is gone.</summary>
    protected void Queue<T>(PickRow row, string verb, bool restore, Func<T> work, Func<T, bool> done) where T : class
    {
        row.IsChecked = false;
        row.Busy("Waiting…");
        catalogue.Enqueue($"{row.Title}: {verb}", restore, () => row.Busy("Working…"), () =>
        {
            try { return work(); }
            catch (Exception e) { return e; }
        }, r =>
        {
            row.Rest();
            if (r is T result)
            {
                if (done(result)) _rows.Remove(row);
            }
            else row.Rest($"Failed: {(r as Exception)?.Message ?? "it stopped (see the log)"}", error: true);
            Count();
            Fill();
        });
    }
}
