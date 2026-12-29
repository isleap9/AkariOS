using System.Collections.ObjectModel;
using System.ComponentModel;
using AkariOS.App.Shell;
using AkariOS.Core.Tweaks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AkariOS.App.ViewModels;

/// <summary>A power preset tile on Optimize > Power (src/UI/PowerPresets.psd1): its name, line, icon, and In use when
/// every power plan Choice is on the preset's values.</summary>
public sealed partial class PowerPresetItem(string name, string line, string glyph, Func<Task> use) : ObservableObject
{
    public string Name { get; } = name;
    public string Line { get; } = line;
    public string Glyph { get; } = glyph;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FootText))]
    public partial bool InUse { get; set; }

    public string FootText => InUse ? "In use" : "Use this preset";

    [RelayCommand]
    private Task Use() => use();
}

/// <summary>
/// Optimize > Power's preset tiles (src/UI/PowerPresets.psd1, shared with the PowerShell app): AkariOS, Balanced and
/// Battery saver. A tile says In use when every Choice of the page reads as the preset's value; clicking one asks,
/// then queues each Choice still off its value through the Catalogue's one queue.
/// </summary>
public sealed partial class PowerPresetsViewModel : ObservableObject
{
    private static readonly IReadOnlyDictionary<string, string> Glyphs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["zap"] = "\uE945", ["gauge"] = "\uE9D2", ["power"] = "\uE945",
    };

    private readonly CatalogueViewModel _catalogue;
    private readonly IReadOnlyList<TweakCardViewModel> _cards;

    public PowerPresetsViewModel(CatalogueViewModel catalogue, IReadOnlyList<TweakCardViewModel> cards)
    {
        _catalogue = catalogue;
        _cards = cards;
        foreach (var preset in PowerPresets.All)
        {
            var p = preset;
            Items.Add(new PowerPresetItem(p.Name, p.Line, Glyphs.GetValueOrDefault(p.Icon, "\uE945"), () => UseAsync(p)));
        }
        foreach (var c in _cards) c.PropertyChanged += OnCardChanged;
        _catalogue.Applied += OnChanged;
        _catalogue.PowerPlanChanged += OnChanged;
        Refresh();
    }

    public ObservableCollection<PowerPresetItem> Items { get; } = [];

    private IReadOnlyList<PowerChoice> Choices()
    {
        var choices = new List<PowerChoice>();
        foreach (var c in _cards)
        {
            if (c.Tweak.Kind != TweakKind.Choice) continue;
            var read = c.Known && c.Busy == CatalogueBusy.None && c.Error.Length == 0 && c.State != TweakState.Unknown && c.Current is not null;
            choices.Add(new PowerChoice(c.Id, c.Tweak.Recommended, c.WindowsDefault, c.Current, read));
        }
        return choices;
    }

    public void Refresh()
    {
        var active = PowerPresets.Active(PowerPresets.All, Choices());
        foreach (var item in Items)
            item.InUse = string.Equals(item.Name, active, StringComparison.OrdinalIgnoreCase);
    }

    private async Task UseAsync(PowerPreset preset)
    {
        var plan = PowerPresets.Plan(preset, Choices());
        var changes = new List<(TweakCardViewModel Card, PowerChange Change)>();
        foreach (var change in plan)
        {
            var card = _cards.FirstOrDefault(c => string.Equals(c.Id, change.Id, StringComparison.OrdinalIgnoreCase));
            if (card is not null && card.Busy == CatalogueBusy.None) changes.Add((card, change));
        }
        await _catalogue.ApplyPresetAsync(preset, changes);
    }

    private void OnCardChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TweakCardViewModel.Pill) or nameof(TweakCardViewModel.ShowRowLine)) Refresh();
    }

    private void OnChanged() => Refresh();

    /// <summary>Lets the page go.</summary>
    public void Detach()
    {
        foreach (var c in _cards) c.PropertyChanged -= OnCardChanged;
        _catalogue.Applied -= OnChanged;
        _catalogue.PowerPlanChanged -= OnChanged;
    }
}
