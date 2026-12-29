using System.ComponentModel;
using AkariOS.App.Shell;
using AkariOS.Core.Catalog;
using AkariOS.Core.Data;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;
using AkariOS.Framework.Navigation;
using AkariOS.Framework.ViewModels;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AkariOS.App.ViewModels;

/// <summary>A panel of the Quick toggles page as src/UI/QuickToggles.psd1 has it.</summary>
public sealed record QuickGroupData(string Name, string Glyph, int Column, IReadOnlyList<string> Ids);

/// <summary>A panel: its name, icon, the Catalogue's own cards and how many are on.</summary>
public sealed partial class QuickGroup(QuickGroupData data, IReadOnlyList<TweakCardViewModel> cards) : ObservableObject
{
    public string Name => data.Name;
    public string Glyph => data.Glyph;
    public int Column => data.Column;
    public IReadOnlyList<TweakCardViewModel> Cards => cards;

    [ObservableProperty]
    public partial string CountText { get; private set; } = "";

    public void Count() => CountText = $"{cards.Count(c => c.IsOn)} of {cards.Count} on";
}

/// <summary>
/// The Quick toggles page (src/UI/QuickPage.ps1): the Toggles people reach for most, in panels, from
/// src/UI/QuickToggles.psd1. Each row is the Catalogue's card of that Tweak in a compact look, so a change acts, waits for
/// Safe Mode and asks exactly as on its own page; a click on its name opens it there.
/// </summary>
public sealed partial class QuickTogglesViewModel : ViewModelBase, INavigationAware
{
    public const string File = "src/UI/QuickToggles.psd1";
    public const string Lead = "The switches people reach for most. Each one acts right away, and you can switch it back the same way.";

    private readonly IShellNavigator _navigator;

    public QuickTogglesViewModel(CatalogueViewModel catalogue, IShellNavigator navigator)
    {
        (Catalogue, _navigator) = (catalogue, navigator);
        Title = NavTable.Quick;
        var tweaks = catalogue.Tweaks.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
        var groups = Read(new EmbeddedSourceFiles())
            .Select(g => new QuickGroup(g, [.. g.Ids.Where(tweaks.ContainsKey).Select(id => catalogue.Card(tweaks[id]))]))
            .Where(g => g.Cards.Count > 0).ToList();
        foreach (var g in groups) g.Count();
        Left = [.. groups.Where(g => g.Column == 0)];
        Right = [.. groups.Where(g => g.Column != 0)];
        UpdateSummary();
    }

    [ObservableProperty]
    public partial string SummaryText { get; private set; } = "";

    private void UpdateSummary()
    {
        var cards = Groups.SelectMany(g => g.Cards).ToList();
        SummaryText = $"{cards.Count(c => c.IsOn)} of {cards.Count} on";
    }

    /// <summary>The rows of <see cref="File"/>.</summary>
    public static IReadOnlyList<QuickGroupData> Read(ISourceFiles files)
    {
        var h = CatalogData.File(File);
        static string S(DataMap t, string k) => DataValues.Text(t.Get(k)) ?? "";
        return [.. DataValues.AsList(h.Get("Groups")).OfType<DataMap>().Select(g => new QuickGroupData(S(g, "Name"),
            char.ConvertFromUtf32(Convert.ToInt32(S(g, "Glyph"), 16)), Convert.ToInt32(g.Get("Column"), System.Globalization.CultureInfo.InvariantCulture),
            [.. DataValues.AsList(g.Get("Tweaks")).Select(t => DataValues.Text(t)!)]))];
    }

    /// <summary>The restart and Safe Mode bars.</summary>
    public CatalogueViewModel Catalogue { get; }

    public IReadOnlyList<QuickGroup> Left { get; }
    public IReadOnlyList<QuickGroup> Right { get; }

    private IEnumerable<QuickGroup> Groups => Left.Concat(Right);

    public void OnNavigatedTo(object? parameter)
    {
        Catalogue.Highlight([], "");
        foreach (var c in Groups.SelectMany(g => g.Cards)) c.PropertyChanged += OnCard;
        Refresh();
    }

    public void OnNavigatedFrom()
    {
        foreach (var c in Groups.SelectMany(g => g.Cards)) c.PropertyChanged -= OnCard;
    }

    private void OnCard(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(TweakCardViewModel.IsOn) || sender is not TweakCardViewModel c) return;
        foreach (var g in Groups.Where(g => g.Cards.Contains(c))) g.Count();
        UpdateSummary();
    }

    [RelayCommand]
    private void Refresh() => Catalogue.ReadStates(Groups.SelectMany(g => g.Cards).Select(c => c.Tweak));

    /// <summary>A row's name: the Tweak's full card on its own page.</summary>
    [RelayCommand]
    public void OpenCard(TweakCardViewModel card) => _navigator.OpenTweak(card.Tweak);
}
