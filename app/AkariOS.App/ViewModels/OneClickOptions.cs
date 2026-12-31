using AkariOS.App.Shell;
using CommunityToolkit.Mvvm.ComponentModel;

namespace AkariOS.App.ViewModels;

/// <summary>One radio chip in One-click's browser row or on its Customize screen.</summary>
public sealed class OneClickOptionItem : ObservableObject
{
    private readonly Action<OneClickOptionItem> _picked;
    private bool _isSelected;

    public OneClickOptionItem(string groupName, string key, string id, int index, string label, bool isSelected, Action<OneClickOptionItem> picked)
    {
        GroupName = groupName;
        Key = key;
        Id = id;
        Index = index;
        Label = label;
        _isSelected = isSelected;
        _picked = picked;
    }

    /// <summary>The RadioButton group: one question's chips (or the shared browser row).</summary>
    public string GroupName { get; }
    public string Key { get; }

    /// <summary>The browser's Tweak id, or "" for a Customize row's answer.</summary>
    public string Id { get; }
    public int Index { get; }
    public string Label { get; }

    /// <summary>The browser's icon in the browser row (null = show the label instead).</summary>
    public AppIcon? Icon { get; init; }
    public bool HasIcon => Icon is not null;
    public bool HasNoIcon => Icon is null;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (!SetProperty(ref _isSelected, value)) return;
            if (value) _picked(this);
        }
    }

    /// <summary>Changes the chip without raising the picked callback (its row or a reset set it).</summary>
    public void Sync(bool selected)
    {
        if (_isSelected == selected) return;
        _isSelected = selected;
        OnPropertyChanged(nameof(IsSelected));
    }
}

/// <summary>One question on Customize (e.g. "Microsoft Edge") and its answer chips.</summary>
public sealed class OneClickOptionRow
{
    public OneClickOptionRow(string key, string title, string text, IReadOnlyList<OneClickOptionItem> options)
    {
        Key = key;
        Title = title;
        Text = text;
        Options = options;
    }

    public string Key { get; }
    public string Title { get; }
    public string Text { get; }
    public IReadOnlyList<OneClickOptionItem> Options { get; }
}

/// <summary>One group of Customize rows under its heading.</summary>
public sealed class OneClickSection
{
    public OneClickSection(string title, IReadOnlyList<OneClickOptionRow> rows)
    {
        Title = title;
        Rows = rows;
    }

    public string Title { get; }
    public IReadOnlyList<OneClickOptionRow> Rows { get; }
}
