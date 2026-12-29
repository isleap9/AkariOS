using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using AkariOS.App.ViewModels;
using AkariOS.Core.Unattend;
using AkariOS.Framework.Navigation;

namespace AkariOS.App.Pages;

/// <summary>The Install USB page: the form's sections built in code from the Core form model (Update-AkariForm).</summary>
public sealed partial class UnattendPage : PageView
{
    private static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public UnattendViewModel ViewModel { get; }
    private readonly List<(UIElement Element, Func<bool> Visible)> _visibility = [];
    private readonly HashSet<FormBinding> _hooked = [];
    private readonly HashSet<FormRows> _hookedRows = [];
    private bool _sync;
    private bool _built;

    public UnattendPage(UnattendViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        Loaded += (_, _) =>
        {
            viewModel.Shown();
            if (!_built) Build();
        };
    }

    private void Build()
    {
        _built = true;
        SectionsHost.Children.Clear();
        for (var i = 0; i < ViewModel.Sections.Count; i++)
        {
            var model = ViewModel.Sections[i];
            var section = model.Section;
            var body = new StackPanel { Margin = new Thickness(0, 12, 0, 2) };
            foreach (var item in section.Items) body.Children.Add(BuildItem(item, Array.Empty<FormGate>()));

            var header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var glyph = new TextBlock
            {
                Text = model.Glyph,
                FontFamily = IconFont,
                FontSize = 15,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
            };
            glyph.SetResourceReference(TextBlock.ForegroundProperty, "AccText");
            Grid.SetColumn(glyph, 0);
            header.Children.Add(glyph);

            var title = new TextBlock
            {
                Text = model.Title,
                Style = (Style)FindResource("RowTitle"),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(title, 1);
            header.Children.Add(title);

            var status = new TextBlock
            {
                Style = (Style)FindResource("Caption"),
                VerticalAlignment = VerticalAlignment.Center,
                Text = model.Status,
            };
            var pill = new Border
            {
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 3, 9, 3),
                Margin = new Thickness(12, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = status,
            };
            Grid.SetColumn(pill, 2);
            header.Children.Add(pill);

            void UpdateStatus()
            {
                status.Text = model.Status;
                pill.SetResourceReference(Border.BackgroundProperty, model.Changed ? "AccSoft" : "S2");
                status.SetResourceReference(TextBlock.ForegroundProperty, model.Changed ? "AccText" : "Mu");
            }
            UpdateStatus();
            model.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName is nameof(UaSectionViewModel.Changed) or nameof(UaSectionViewModel.Status)) UpdateStatus();
            };

            var expander = new Expander
            {
                Header = header,
                Content = body,
                IsExpanded = i == 0,
                Background = Brushes.Transparent,
            };
            var card = new Border
            {
                Background = (Brush)FindResource("Card"),
                BorderBrush = (Brush)FindResource("CardBd"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(16, 12, 16, 10),
                Margin = new Thickness(0, 0, 0, 10),
                Child = expander,
            };
            card.SetResourceReference(Border.BackgroundProperty, "Card");
            card.SetResourceReference(Border.BorderBrushProperty, "CardBd");
            SectionsHost.Children.Add(card);
        }
        HookAll(ViewModel.Form.Bindings);
        RefreshVisibility();
    }

    private void HookAll(IEnumerable<FormBinding> bindings)
    {
        foreach (var b in bindings)
        {
            if (!_hooked.Add(b)) continue;
            b.Changed += () => { RefreshVisibility(); if (!_sync) RefreshRowsFor(b); };
        }
    }

    private void RefreshRowsFor(FormBinding b)
    {
        foreach (var r in _hookedRows) r.Refresh();
    }

    private UIElement BuildItem(FormItem item, IReadOnlyList<FormGate> gates)
    {
        switch (item)
        {
            case FormNote n:
            {
                var tb = new TextBlock { Text = n.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
                if (FindResource("CardDesc") is Style s) tb.Style = s;
                return Gate(tb, gates);
            }
            case FormRadio r:
                return BuildRadio(r, gates);
            case FormCheck c:
                return BuildCheck(c, gates);
            case FormInput input:
                return BuildInput(input.Binding, input.Label, input.Kind, gates);
            case FormSelect sel:
                return BuildSelect(sel.Binding, sel.Label, gates);
            case FormChecks checks:
                return BuildChecks(checks.Binding, checks.Label, gates);
            case FormAccounts accounts:
                return BuildRows(accounts.Rows, gates, (row, index) => RowLabels("Account", index, row, ["Name", "Display name", "Password", "Group"]));
            case FormScripts scripts:
                return BuildRows(scripts.Rows, gates, (row, index) => RowLabels("Script", index, row, ["Type", "Script"]));
            case FormComponents comps:
                return BuildRows(comps.Rows, gates, (row, index) => RowLabels("Component", index, row, ["Component and pass", "XML"]));
            case FormBloatware bloat:
            {
                var panel = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
                foreach (var (binding, label) in bloat.Items)
                {
                    var cb = new CheckBox { Style = (Style)FindResource("Check"), Content = label, Margin = new Thickness(0, 0, 16, 8), IsChecked = binding.On };
                    cb.Checked += (_, _) => { if (!_sync) binding.SetOn(true); };
                    cb.Unchecked += (_, _) => { if (!_sync) binding.SetOn(false); };
                    HookAll([binding]);
                    binding.Changed += () => { _sync = true; try { cb.IsChecked = binding.On; } finally { _sync = false; } };
                    panel.Children.Add(cb);
                }
                return Gate(panel, gates);
            }
            default:
                return new StackPanel();
        }
    }

    private TextBlock LabelFor(string text) => new()
    {
        Text = text,
        Style = (Style)FindResource("Caption"),
        Margin = new Thickness(0, 0, 0, 5),
    };

    private UIElement Gate(UIElement element, IReadOnlyList<FormGate> gates)
    {
        if (gates.Count == 0) return element;
        _visibility.Add((element, () => gates.All(g => g.Open)));
        return element;
    }

    private UIElement BuildRadio(FormRadio radio, IReadOnlyList<FormGate> gates)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
        var b = radio.Binding;
        HookAll([b]);
        var group = "ua_" + b.Field;
        foreach (var option in radio.Options)
        {
            var rb = new RadioButton
            {
                Style = (Style)FindResource("Radio"),
                Content = option.Label,
                GroupName = group,
                IsChecked = b.Value == option.Value,
                Margin = new Thickness(0, 0, 0, 4),
            };
            rb.Checked += (_, _) => { if (!_sync) b.Pick(option.Value); };
            b.Changed += () => { _sync = true; try { rb.IsChecked = b.Value == option.Value; } finally { _sync = false; } };
            panel.Children.Add(Gate(rb, gates));
            if (option.Items.Count > 0)
            {
                var nest = new StackPanel { Margin = new Thickness(24, 4, 0, 4) };
                foreach (var child in option.Items) nest.Children.Add(BuildItem(child, []));
                var optionValue = option.Value;
                _visibility.Add((nest, () => gates.All(g => g.Open) && b.Value == optionValue));
                panel.Children.Add(nest);
            }
        }
        return panel;
    }

    private UIElement BuildCheck(FormCheck check, IReadOnlyList<FormGate> gates)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        var b = check.Binding;
        var cb = new CheckBox
        {
            Style = (Style)FindResource("Check"),
            Content = check.Label,
            IsChecked = b.On,
            IsEnabled = b.Counts,
        };
        cb.Checked += (_, _) => { if (!_sync) b.SetOn(true); };
        cb.Unchecked += (_, _) => { if (!_sync) b.SetOn(false); };
        HookAll([b]);
        b.Changed += () => { _sync = true; try { cb.IsChecked = b.On; cb.IsEnabled = b.Counts; } finally { _sync = false; } };
        panel.Children.Add(Gate(cb, gates));
        if (check.Items.Count > 0)
        {
            var nest = new StackPanel { Margin = new Thickness(24, 6, 0, 6) };
            foreach (var child in check.Items) nest.Children.Add(BuildItem(child, []));
            _visibility.Add((nest, () => gates.All(g => g.Open) && b.On));
            panel.Children.Add(nest);
        }
        return panel;
    }

    private UIElement BuildBindingControl(FormBinding b, string label)
    {
        HookAll([b]);
        switch (b.Kind)
        {
            case FormKind.Input:
                return BuildInput(b, label, b.Field.Contains("Password", StringComparison.OrdinalIgnoreCase) ? "Password" : "Text", []);
            case FormKind.Select:
                return BuildSelect(b, label, []);
            case FormKind.Checks:
                return BuildChecks(b, label, []);
            case FormKind.Check:
            {
                var cb = new CheckBox { Style = (Style)FindResource("Check"), Content = label, IsChecked = b.On, Margin = new Thickness(0, 4, 0, 4) };
                cb.Checked += (_, _) => { if (!_sync) b.SetOn(true); };
                cb.Unchecked += (_, _) => { if (!_sync) b.SetOn(false); };
                b.Changed += () => { _sync = true; try { cb.IsChecked = b.On; } finally { _sync = false; } };
                return cb;
            }
            default:
                return new StackPanel();
        }
    }

    private UIElement BuildInput(FormBinding b, string label, string kind, IReadOnlyList<FormGate> gates)
    {
        HookAll([b]);
        var panel = new StackPanel { Margin = new Thickness(0, 0, 14, 10), MinWidth = 220 };
        panel.Children.Add(LabelFor(label));
        var tb = new TextBox
        {
            Style = (Style)FindResource("InputBox"),
            Text = b.Value ?? "",
            MinWidth = 220,
        };
        if (kind == "Multi")
        {
            tb.AcceptsReturn = true;
            tb.TextWrapping = TextWrapping.Wrap;
            tb.MinWidth = 420;
            tb.MinHeight = 90;
        }
        tb.TextChanged += (_, _) => { if (!_sync) b.Pick(tb.Text); };
        b.Changed += () => { _sync = true; try { if (tb.Text != (b.Value ?? "")) tb.Text = b.Value ?? ""; } finally { _sync = false; } };
        panel.Children.Add(tb);
        return Gate(panel, gates);
    }

    private UIElement BuildSelect(FormBinding b, string label, IReadOnlyList<FormGate> gates)
    {
        HookAll([b]);
        var panel = new StackPanel { Margin = new Thickness(0, 0, 14, 10), MinWidth = 220 };
        panel.Children.Add(LabelFor(label));
        var combo = new ComboBox { Style = (Style)FindResource("Combo"), ItemsSource = b.Choices, DisplayMemberPath = "Name", SelectedValuePath = "Id", MinWidth = 220, HorizontalAlignment = HorizontalAlignment.Stretch };
        void Select() => combo.SelectedValue = b.Value ?? b.Choices.FirstOrDefault()?.Id;
        Select();
        combo.SelectionChanged += (_, _) => { if (!_sync && combo.SelectedValue is string v) b.Pick(v); };
        b.Changed += () =>
        {
            _sync = true;
            try
            {
                if (!ReferenceEquals(combo.ItemsSource, b.Choices)) { combo.ItemsSource = null; combo.ItemsSource = b.Choices; }
                combo.SelectedValue = b.Value;
            }
            finally { _sync = false; }
        };
        panel.Children.Add(combo);
        return Gate(panel, gates);
    }

    private UIElement BuildChecks(FormBinding b, string label, IReadOnlyList<FormGate> gates)
    {
        HookAll([b]);
        var panel = new StackPanel { Margin = new Thickness(0, 0, 14, 10) };
        panel.Children.Add(LabelFor(label));
        var boxes = new List<(CheckBox Box, string Id)>();
        foreach (var c in b.Choices)
        {
            var cb = new CheckBox { Style = (Style)FindResource("Check"), Content = c.Name, IsChecked = b.Picked.Contains(c.Id), Margin = new Thickness(0, 3, 0, 3) };
            var id = c.Id;
            cb.Checked += (_, _) => { if (!_sync) b.SetPicked([.. b.Picked, id]); };
            cb.Unchecked += (_, _) => { if (!_sync) b.SetPicked(b.Picked.Where(x => x != id)); };
            boxes.Add((cb, id));
            panel.Children.Add(cb);
        }
        b.Changed += () =>
        {
            _sync = true;
            try { foreach (var (box, id) in boxes) box.IsChecked = b.Picked.Contains(id); }
            finally { _sync = false; }
        };
        return Gate(panel, gates);
    }

    private UIElement BuildRows(FormRows rows, IReadOnlyList<FormGate> gates, Func<IReadOnlyList<FormBinding>, int, IReadOnlyList<string>> labels)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        void Rebuild()
        {
            panel.Children.Clear();
            for (var i = 0; i < rows.Shown && i < rows.Rows.Count; i++)
            {
                var row = rows.Rows[i];
                var line = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
                var names = labels(row, i + 1);
                for (var j = 0; j < row.Count; j++) line.Children.Add(BuildBindingControl(row[j], j < names.Count ? names[j] : row[j].Field));
                panel.Children.Add(line);
            }
            HookAll(rows.Rows.SelectMany(r => r));
            HookRows(rows, Rebuild);
            if (rows.Shown < rows.Rows.Count)
            {
                var add = new Button { Style = (Style)FindResource("SecondaryButton"), Content = "Add another", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 4) };
                add.Click += (_, _) => rows.Add();
                panel.Children.Add(add);
            }
        }
        Rebuild();
        HookRows(rows, Rebuild);
        return Gate(panel, gates);
    }

    private void HookRows(FormRows rows, Action rebuild)
    {
        if (_hookedRows.Add(rows)) rows.Changed += rebuild;
    }

    private static IReadOnlyList<string> RowLabels(string kind, int n, IReadOnlyList<FormBinding> row, string[] names) => names;

    private void RefreshVisibility()
    {
        foreach (var (element, visible) in _visibility) element.Visibility = visible() ? Visibility.Visible : Visibility.Collapsed;
        foreach (var r in _hookedRows) r.Refresh();
    }
}
