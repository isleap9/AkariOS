using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using AkariOS.App.Controls;
using AkariOS.App.Look;
using AkariOS.App.Pages;
using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Core;
using AkariOS.Framework.Messaging;
using AkariOS.Framework.Navigation;
using AkariOS.Framework.Services;
using CommunityToolkit.Mvvm.Messaging;

namespace AkariOS.App;

/// <summary>
/// The Rust UI's shell (ADR 0020): a 42 px title bar, a floating 232 px sidebar (account, search, grouped nav over a
/// sliding crimson pill, Restore point card), the content area with the page header and pages, a slim status line,
/// dialogs and toasts. The pages live in Pages/ and are hosted in PageHost.
/// </summary>
public sealed partial class MainWindow : Window, IShellNavigator, IDialogHost
{
    private readonly INavigationService _navigation;
    private readonly IThemeService _theme;
    private readonly CatalogueViewModel _catalogue;
    private readonly ClosingGuard _closingGuard;
    private readonly FirstRunRestore _firstRunRestore;
    private readonly Dictionary<string, RadioButton> _tabs = new(StringComparer.OrdinalIgnoreCase);
    private string _current = "";
    private string _animatedKey = "";
    private string? _navKey;
    private RadioButton? _currentNav;
    private readonly Queue<string> _trail = new();
    private IReadOnlyList<SearchSuggestion> _searchHits = [];
    private bool _closing;
    private bool _closingCheck;
    private TaskCompletionSource<ContentDialogResult>? _dialogTcs;

    // The Rust UI's sidebar: Home / Dashboard, Tweaks, Tools, App; each item's key is a NavTable route.
    private static readonly (string Title, (string Key, string Icon, string Label)[] Items)[] NavGroups =
    [
        ("Home", [("Home", "house", "Dashboard")]),
        ("Tweaks",
        [
            ("Install AkariOS", "zap", "Install AkariOS"),
            ("Optimize", "sliders-horizontal", "Optimize"),
            ("Quick toggles", "toggle-left", "Quick toggles"),
        ]),
        ("Tools",
        [
            ("Software", "download", "Downloads"),
            ("Graphics cards", "monitor", "Graphics cards"),
            ("Install USB", "usb", "Install USB"),
            ("ISO Builder", "disc-3", "ISO Builder"),
        ]),
        ("App", [("Settings", "settings", "Settings")]),
    ];

    public MainWindow(INavigationService navigation, IThemeService theme, IMessenger messenger, CatalogueViewModel catalogue,
        ClosingGuard closing, ShellState shell, SearchTip searchTip, FirstRunRestore firstRunRestore, InstallRunViewModel installRun)
    {
        InstallRun = installRun;
        InitializeComponent();
        _firstRunRestore = firstRunRestore;
        _closingGuard = closing;
        _navigation = navigation;
        _theme = theme;
        _catalogue = catalogue;
        Shell = shell;
        DataContext = this;
        Title = App.AppName;
        Closing += OnWindowClosing;
        PreviewKeyDown += OnPreviewKey;
        StateChanged += (_, _) =>
        {
            if (CapMaxGlyph is not null)
                CapMaxGlyph.Data = (WindowState == WindowState.Maximized ? FindResource("Ic.copy") : FindResource("Ic.square")) as Geometry;
        };
        SourceInitialized += (_, _) =>
        {
            try { if (new WindowInteropHelper(this).Handle is var hwnd && hwnd != IntPtr.Zero) DwmTitleBar.SetRoundedCorners(hwnd); }
            catch { }
        };

        BuildNav();
        SetAccount();
        UpdateLogo();
        CapMin.Click += (_, _) => WindowState = WindowState.Minimized;
        CapMax.Click += (_, _) => ToggleMaximize();
        CapClose.Click += (_, _) => Close();
        Search.KeyDown += OnSearchKeyDown;
        Search.TextChanged += (_, _) => RefreshSearchSuggestions();
        Search.GotKeyboardFocus += (_, _) => RefreshSearchSuggestions();
        AppVersion.Click += (_, _) => Open(NavTable.Settings);
        AppVersionText.Text = $"AkariOS {AkariInfo.Version}";
        Shell.PropertyChanged += (_, e) => UpdateStatus();
        Shell.Toasts.CollectionChanged += OnToastsChanged;
        UpdateStatus();
        Loaded += (_, _) =>
        {
            _ = _firstRunRestore.OfferAsync();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => PositionNavPill(false)));
        };
        NavList.SizeChanged += (_, _) => PositionNavPill(false);

        _navigation.SetFrame(PageHost);
        _navigation.Navigated += (_, _) => RefreshAfterNavigation();
        Open("Home");
    }

    /// <summary>The busy line's state (bound in the status bar).</summary>
    public ShellState Shell { get; }

    /// <summary>Install AkariOS's install screen (bound by InstallRunHost; covers the window while a window Run goes on).</summary>
    public InstallRunViewModel InstallRun { get; }

    private void SetAccount()
    {
        try
        {
            var account = WindowsAccountProfile.Load();
            AccountName.Text = account.Name;
            AccountInitials.Text = account.Name.Length > 0 ? account.Name[..1].ToUpperInvariant() : "";
            if (account.Picture is not null)
            {
                AccountPicture.Source = account.Picture;
                AccountPicture.Visibility = Visibility.Visible;
                AccountInitials.Visibility = Visibility.Collapsed;
            }
        }
        catch
        {
            AccountName.Text = Environment.UserName;
            AccountInitials.Text = AccountName.Text.Length > 0 ? AccountName.Text[..1].ToUpperInvariant() : "";
        }
    }

    private void BuildNav()
    {
        foreach (var (title, items) in NavGroups)
        {
            NavList.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = (FontFamily)FindResource("FontText"),
                FontSize = 11,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("Ter"),
                Margin = new Thickness(12, 8, 12, 4),
                Height = 22,
                VerticalAlignment = VerticalAlignment.Bottom,
            });
            foreach (var (key, iconName, label) in items)
            {
                var rb = new RadioButton
                {
                    GroupName = "Nav",
                    Style = (Style)FindResource("NavItem"),
                    Uid = key,
                    ToolTip = label,
                    Margin = new Thickness(0, 0, 0, 2),
                };
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                var icon = new System.Windows.Shapes.Path
                {
                    Width = 18, Height = 18, Stretch = Stretch.Uniform, StrokeThickness = 2,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                    Data = (Geometry)FindResource("Ic." + iconName), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0),
                };
                icon.SetBinding(System.Windows.Shapes.Path.StrokeProperty, new System.Windows.Data.Binding("Foreground")
                {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(RadioButton), 1),
                });
                content.Children.Add(icon);
                content.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
                rb.Content = content;
                rb.Click += OnTabClick;
                _tabs[key] = rb;
                NavList.Children.Add(rb);
            }
        }
    }

    private static string NavKeyOf(string? key) => key switch
    {
        null or "" => "",
        NavTable.WindowsApps or NavTable.ExternalApps or "Downloads" or "Remove apps" => NavTable.Software,
        "Unattend Generator" => "Install USB",
        _ => key,
    };

    private void PositionNavPill(bool animate)
    {
        if (_currentNav is null || !_currentNav.IsLoaded || _currentNav.ActualWidth <= 0)
        {
            NavPill.Visibility = Visibility.Collapsed;
            return;
        }
        var p = _currentNav.TranslatePoint(new Point(0, 0), NavList);
        var top = p.Y;
        var oldTop = NavPill.Visibility == Visibility.Visible ? Canvas.GetTop(NavPill) : double.NaN;
        NavPill.Width = _currentNav.ActualWidth;
        NavPill.Height = _currentNav.ActualHeight;
        Canvas.SetLeft(NavPill, p.X);
        NavPill.Visibility = Visibility.Visible;
        if (animate && SystemParameters.ClientAreaAnimation && !double.IsNaN(oldTop) && Math.Abs(oldTop - top) > 0.5)
        {
            var duration = TryFindResource("Motion.Pill") is Duration d ? d : new Duration(TimeSpan.FromMilliseconds(420));
            var animation = new DoubleAnimation(oldTop, top, duration)
            {
                EasingFunction = new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.25 },
                FillBehavior = FillBehavior.HoldEnd,
            };
            NavPill.BeginAnimation(Canvas.TopProperty, animation);
        }
        else
        {
            NavPill.BeginAnimation(Canvas.TopProperty, null);
            Canvas.SetTop(NavPill, top);
        }
    }

    private void SelectKey(string key)
    {
        key = NavKeyOf(key);
        RadioButton? picked = null;
        foreach (var (k, rb) in _tabs)
        {
            var on = string.Equals(k, key, StringComparison.OrdinalIgnoreCase);
            if (rb.IsChecked != on) rb.IsChecked = on;
            if (on) picked = rb;
        }
        _currentNav = picked;
        if (picked is not null) Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => PositionNavPill(true)));
        else
        {
            NavPill.BeginAnimation(Canvas.TopProperty, null);
            NavPill.Visibility = Visibility.Collapsed;
        }
    }

    private void ClearSelection() => SelectKey("");

    private void OnTabClick(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Uid: string key }) Open(key);
    }

    private void OnSearchKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && Search.Text.Trim().Length > 0)
        {
            SearchPopup.IsOpen = false;
            Open(NavTable.SearchPrefix + Search.Text.Trim());
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            SearchPopup.IsOpen = false;
            Search.Clear();
            e.Handled = true;
        }
    }

    private void RefreshSearchSuggestions()
    {
        var query = Search.Text.Trim();
        if (query.Length == 0)
        {
            _searchHits = [];
            SearchResults.ItemsSource = null;
            SearchPopup.IsOpen = false;
            return;
        }
        _searchHits = [.. _catalogue.Suggest(query).Select(m => new SearchSuggestion(m.Tweak, m.Target))];
        SearchResults.ItemsSource = _searchHits;
        var any = _searchHits.Count > 0;
        SearchDivider.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        SearchAll.Visibility = any ? Visibility.Visible : Visibility.Collapsed;
        SearchEmpty.Visibility = any ? Visibility.Collapsed : Visibility.Visible;
        SearchPopup.IsOpen = Search.IsKeyboardFocused || Search.IsFocused;
    }

    private void OnSearchSuggestionClick(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { DataContext: SearchSuggestion hit }) return;
        SearchPopup.IsOpen = false;
        Search.Clear();
        OpenTweak(hit.Tweak);
    }

    private void OnSearchAllClick(object sender, RoutedEventArgs e)
    {
        var query = Search.Text.Trim();
        if (query.Length == 0) return;
        SearchPopup.IsOpen = false;
        Open(NavTable.SearchPrefix + query);
    }

    /// <summary>Opens a page by its key (NavTable.Route), selecting its tab when it has one.</summary>
    public void Open(string key) => Open(key, "");

    /// <summary>A Tweak's card on its Category's page, flashed.</summary>
    public void OpenTweak(Core.Tweaks.Tweak tweak) => Open(Core.Tweaks.Catalogue.Key(tweak), tweak.Id);

    private void Open(string key, string flash)
    {
        var route = NavTable.Route(key);
        var shown = route.Page == NavPage.Catalogue && route.Query.Length > 0 ? NavTable.SearchPrefix + route.Query : route.Key;
        if (flash.Length == 0 && string.Equals(shown, _current, StringComparison.OrdinalIgnoreCase)) return;
        _current = shown;
        Shell.Page = shown;
        Note($"open {shown}");
        var entry = NavTable.Find(string.IsNullOrEmpty(route.NavKey) ? key : route.NavKey);
        switch (route.Page)
        {
            case NavPage.Home: _navigation.NavigateTo<HomePage>(); break;
            case NavPage.Settings: _navigation.NavigateTo<SettingsPage>(); break;
            case NavPage.Catalogue: _navigation.NavigateTo<CataloguePage>(new CatalogueQuery(route.Key, route.Query, flash)); break;
            case NavPage.Quick: _navigation.NavigateTo<QuickTogglesPage>(); break;
            case NavPage.Downloads: _navigation.NavigateTo<DownloadsPage>(route.Query); break;
            case NavPage.Install: _navigation.NavigateTo<InstallPage>(); break;
            case NavPage.Unattend: _navigation.NavigateTo<UnattendPage>(); break;
            case NavPage.Iso: _navigation.NavigateTo<IsoPage>(); break;
            case NavPage.Graphics: _navigation.NavigateTo<GraphicsPage>(); break;
            default:
                _navigation.NavigateTo<PlaceholderPage>(new Placeholder(entry?.Label ?? key, NavTable.ComingWith(key)));
                break;
        }
        _navKey = route.NavKey;
        if (route.NavKey is null) ClearSelection();
        else SelectKey(route.NavKey);
    }

    private void Note(string what)
    {
        if (_trail.Count == 12) _trail.Dequeue();
        _trail.Enqueue($"{DateTime.Now:HH:mm:ss} {what}");
    }

    /// <summary>The window's state and its last steps, for akari.log when a UI error happens.</summary>
    public string Describe()
    {
        try
        {
            var tab = _tabs.FirstOrDefault(kv => kv.Value.IsChecked == true).Key ?? "none";
            return $"page {_current}, tab {tab}, width {(int)ActualWidth}; last steps: {string.Join(" / ", _trail)}";
        }
        catch (Exception e) { return $"(the window's state could not be read: {e.Message})"; }
    }

    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Show();
        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    /// <summary>Called when the theme or accent changed: the logo's variant follows the theme.</summary>
    public void RefreshTheme() => UpdateLogo();

    private void UpdateLogo()
    {
        try
        {
            // the white logo on the dark theme, the dark one on the light theme ("dark"/"light" = the background it is for)
            var dark = TryFindResource("Bg") is SolidColorBrush b && (0.2126 * b.Color.R + 0.7152 * b.Color.G + 0.0722 * b.Color.B) / 255.0 < 0.5;
            var path = AssetFiles.Default.File(dark ? "AkariLogo-dark.png" : "AkariLogo-light.png")
                       ?? AssetFiles.Default.File("AkariLogo.png");
            if (path is not null) Logo.Source = new BitmapImage(new Uri(path));
        }
        catch
        {
            // the logo is decoration: a missing asset never stops the window
        }
    }

    private void UpdateStatus()
    {
        var busy = Shell.IsBusy;
        StatusDot.Visibility = busy ? Visibility.Collapsed : Visibility.Visible;
        StatusRing.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        StatusText.Text = busy ? Shell.BusyText : "Ready";
        StatusBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        if (!busy) return;
        if (Shell.Indeterminate)
        {
            StatusFill.Visibility = Visibility.Collapsed;
            StatusLoop.Visibility = Visibility.Visible;
        }
        else
        {
            StatusFill.Visibility = Visibility.Visible;
            StatusLoop.Visibility = Visibility.Collapsed;
            StatusFill.Width = Math.Max(0, 160 * Shell.ProgressValue / 100);
        }
    }

    private void UpdateHeader()
    {
        string title, lead;
        Geometry? icon = null;
        var page = PageHost.Content as FrameworkElement;
        var ownHeader = false;
        switch (page?.DataContext)
        {
            case HomeViewModel:
                title = "Home";
                lead = "";
                ownHeader = true;
                break;
            case CataloguePageViewModel cvm:
                title = cvm.Title ?? "";
                lead = cvm.Subtitle;
                icon = CategoryIconConverter.For(cvm.IsSearch ? "Search" : cvm.HeroIconKey);
                ownHeader = true;
                break;
            case QuickTogglesViewModel:
                title = "Quick toggles";
                lead = QuickTogglesViewModel.Lead;
                icon = CategoryIconConverter.For("Quick toggles");
                ownHeader = true; // the page's own hero banner shows the title and lead
                break;
            case SettingsViewModel:
                title = "Settings";
                lead = "How AkariOS looks, your settings files, recovery and updates.";
                icon = (Geometry)FindResource("Ic.settings");
                ownHeader = true; // the page's own hero banner shows the title and lead
                break;
            case DownloadsViewModel dvm:
                title = "Downloads";
                lead = dvm.Lead;
                icon = CategoryIconConverter.For("Apps");
                ownHeader = true; // the page's own hero banner shows the title and lead
                break;
            case InstallViewModel:
                title = "Install AkariOS";
                lead = "";
                ownHeader = true;
                break;
            case UnattendViewModel:
                title = "Install USB";
                lead = "Christoph Schneegans' Unattend Generator: make an autounattend.xml for a Windows install USB or a folder.";
                icon = CategoryIconConverter.For("Setup");
                ownHeader = true; // the page's own hero banner shows the title and lead
                break;
            case IsoBuilderViewModel:
                title = IsoBuilderViewModel.Title;
                lead = "";
                ownHeader = true;
                break;
            case GraphicsViewModel:
                title = NavTable.Graphics;
                lead = GraphicsViewModel.Lead;
                icon = CategoryIconConverter.For("Graphics");
                ownHeader = true; // the page's own hero banner shows the title and lead
                break;
            default:
                title = _current == "Home" ? "Home" : _current;
                lead = "";
                icon = CategoryIconConverter.For(title);
                break;
        }
        PageHeader.Visibility = ownHeader || title.Length == 0 || title == "Home" ? Visibility.Collapsed : Visibility.Visible;
        Heading.Text = title;
        HeaderSub.Text = lead;
        HeaderSub.Visibility = lead.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        HeaderIcon.Data = icon ?? (Geometry)FindResource("Ic.settings");
    }

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnToastsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var t in e.NewItems?.OfType<Toast>() ?? [])
        {
            var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(t.Seconds) };
            timer.Tick += (_, _) =>
            {
                timer.Stop();
                Shell.Dismiss(t);
            };
            timer.Start();
        }
    }

    // ---- closing

    private async void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_closing) return;
        e.Cancel = true;
        if (_closingCheck) return;
        _closingCheck = true;
        try
        {
            if (await _closingGuard.CanCloseAsync())
            {
                // Closing from inside this event is not allowed (WPF is still closing the window): close on the next turn.
                _closing = true;
                _ = Dispatcher.BeginInvoke(new Action(Close));
            }
        }
        finally
        {
            _closingCheck = false;
        }
    }

    // ---- dialogs (IDialogHost)

    public Task<ContentDialogResult> ShowDialogAsync(DialogSpec spec)
    {
        _dialogTcs?.TrySetResult(ContentDialogResult.None);
        _dialogTcs = new TaskCompletionSource<ContentDialogResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        DialogTitle.Text = spec.Title;
        DialogContentPresenter.Content = spec.Content;
        DialogPrimary.Content = spec.PrimaryText;
        DialogPrimary.Visibility = string.IsNullOrWhiteSpace(spec.PrimaryText) ? Visibility.Collapsed : Visibility.Visible;
        DialogSecondary.Content = spec.SecondaryText ?? "";
        DialogSecondary.Visibility = string.IsNullOrWhiteSpace(spec.SecondaryText) ? Visibility.Collapsed : Visibility.Visible;
        DialogCancel.Content = spec.CancelText ?? "";
        DialogCancel.Visibility = string.IsNullOrWhiteSpace(spec.CancelText) ? Visibility.Collapsed : Visibility.Visible;
        ModalOverlay.Visibility = Visibility.Visible;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() =>
        {
            if (DialogPrimary.Visibility == Visibility.Visible) DialogPrimary.Focus();
            else if (DialogCancel.Visibility == Visibility.Visible) DialogCancel.Focus();
            else if (DialogSecondary.Visibility == Visibility.Visible) DialogSecondary.Focus();
        }));
        return _dialogTcs.Task;
    }

    private void CompleteDialog(ContentDialogResult result)
    {
        var tcs = _dialogTcs;
        _dialogTcs = null;
        ModalOverlay.Visibility = Visibility.Collapsed;
        DialogContentPresenter.Content = null;
        tcs?.TrySetResult(result);
    }

    private void OnDialogPrimary(object sender, RoutedEventArgs e) => CompleteDialog(ContentDialogResult.Primary);
    private void OnDialogSecondary(object sender, RoutedEventArgs e) => CompleteDialog(ContentDialogResult.Secondary);
    private void OnDialogCancel(object sender, RoutedEventArgs e) => CompleteDialog(ContentDialogResult.None);
    private void OnDialogScrimDown(object sender, MouseButtonEventArgs e)
    {
        if (ReferenceEquals(e.OriginalSource, ModalOverlay)) CompleteDialog(ContentDialogResult.None);
    }
    private void OnDialogCardDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

    private void RefreshAfterNavigation()
    {
        var key = CurrentPageKey();
        if (key.Length == 0) return;
        _current = key;
        var route = NavTable.Route(key);
        _navKey = route.NavKey;
        if (!string.Equals(Shell.Page, key, StringComparison.OrdinalIgnoreCase)) Shell.Page = key;
        if (route.NavKey is not null) SelectKey(route.NavKey);
        else ClearSelection();
        UpdateHeader();
        AnimatePageIn(key);
    }

    /// <summary>The Rust UI's page enter: opacity 0 → 1 and 16 px rise over 500 ms, unless Windows has animations off.</summary>
    private void AnimatePageIn(string key)
    {
        if (string.Equals(_animatedKey, key, StringComparison.OrdinalIgnoreCase)) return;
        _animatedKey = key;
        if (!SystemParameters.ClientAreaAnimation)
        {
            PageHost.BeginAnimation(OpacityProperty, null);
            PageHost.Opacity = 1;
            PageHost.RenderTransform = Transform.Identity;
            return;
        }
        var move = new TranslateTransform(0, 16);
        PageHost.RenderTransform = move;
        PageHost.Opacity = 0;
        var duration = TryFindResource("Motion.Slow") is Duration d ? d : new Duration(TimeSpan.FromMilliseconds(500));
        var ease = TryFindResource("Motion.Ease") as IEasingFunction ?? new CubicEase { EasingMode = EasingMode.EaseOut };
        PageHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        move.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, duration) { EasingFunction = ease });
    }

    private string CurrentPageKey()
    {
        if (_navigation.CurrentPageType == typeof(CataloguePage) && _navigation.CurrentParameter is CatalogueQuery q)
            return q.Query.Trim().Length > 0 ? NavTable.SearchPrefix + q.Query.Trim() : q.Key;
        if (_navigation.CurrentPageType == typeof(HomePage)) return "Home";
        if (_navigation.CurrentPageType == typeof(SettingsPage)) return NavTable.Settings;
        if (_navigation.CurrentPageType == typeof(QuickTogglesPage)) return NavTable.Quick;
        if (_navigation.CurrentPageType == typeof(DownloadsPage)) return NavTable.Software;
        if (_navigation.CurrentPageType == typeof(InstallPage)) return NavTable.Install;
        if (_navigation.CurrentPageType == typeof(UnattendPage)) return "Install USB";
        if (_navigation.CurrentPageType == typeof(IsoPage)) return "ISO Builder";
        if (_navigation.CurrentPageType == typeof(GraphicsPage)) return NavTable.Graphics;
        return _current;
    }

    private void OnPreviewKey(object sender, KeyEventArgs e)
    {
        if (_dialogTcs is not null)
        {
            if (e.Key == Key.Escape)
            {
                CompleteDialog(ContentDialogResult.None);
                e.Handled = true;
            }
            else if (e.Key == Key.Enter && Keyboard.FocusedElement is not Button)
            {
                if (DialogPrimary.Visibility == Visibility.Visible) CompleteDialog(ContentDialogResult.Primary);
                e.Handled = true;
            }
            return;
        }
        // the install screen covers the shell: its keys stay its own
        if (InstallRun.IsActive) return;
        if ((e.Key == Key.K || e.Key == Key.F || e.Key == Key.E) && Keyboard.Modifiers == ModifierKeys.Control)
        {
            Search.Focus();
            Keyboard.Focus(Search);
            e.Handled = true;
        }
        else if (e.Key == Key.Left && Keyboard.Modifiers == ModifierKeys.Alt)
        {
            if (_navigation.CanGoBack) _navigation.GoBack();
            e.Handled = true;
        }
    }
}
