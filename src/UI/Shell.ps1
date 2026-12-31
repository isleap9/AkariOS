# Shell: the window, the native app's (ADR 0022): the title bar and its caption buttons, the theme (Set-AkariTheme) and
# accent (Set-AkariAccent), the sidebar (the pages in groups, the sliding red pill), the search with its suggestions,
# the hero every page starts with (Set-AkariHeader), page switching and history, toasts, the status line, the background
# job and the timer that drains the log queue. Dot-sourced by Akari.ps1 after UI\Pages.ps1.

# ---- settings.json (next to akari.log): Theme (System / Dark / Light), Accent (Akari / Windows), Animations (On /
# Off), SearchTip (seen)
if (-not $AkariSettingsPath) { $AkariSettingsPath = Join-Path (Split-Path $AkariLogFile) 'settings.json' }
function Read-AkariSettings {
    $s = @{}
    try { (Get-Content $AkariSettingsPath -Raw -ErrorAction Stop | ConvertFrom-Json).PSObject.Properties | ForEach-Object { $s[$_.Name] = $_.Value } } catch { }
    $s
}
function Save-AkariSetting([string]$Name, $Value) {
    $s = Read-AkariSettings
    $s[$Name] = $Value
    try { New-Item (Split-Path $AkariSettingsPath) -ItemType Directory -Force | Out-Null; ($s | ConvertTo-Json) | Set-Content $AkariSettingsPath }
    catch { Write-ErrLog "Could not save the setting ${Name}: $_" }
}
function Save-AkariThemeSetting([string]$Theme) { Save-AkariSetting 'Theme' $Theme }

# Settings › Animation effects off: every animation of this window off, whatever Windows says (read before any XAML)
if ([string](Read-AkariSettings).Animations -eq 'Off') {
    $script:AkariMotionOn = $false
    $script:AkariMotionText = Get-AkariMotionEntries (Get-Content "$Root\UI\Motion.xaml" -Raw) $false
    $AkariMotion = [Windows.Markup.XamlReader]::Parse('<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" ' +
        'xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">' + $script:AkariMotionText + '</ResourceDictionary>')
}

# ---- window
$window = Get-AkariXaml "$Root\UI\MainWindow.xaml"
# the controls and the fonts (UI\Controls.xaml), the Lucide icons (Ic.<name>, built by build\LucideIcons.ps1)
$window.Resources.MergedDictionaries.Add((Get-AkariXaml "$Root\UI\Controls.xaml"))
$window.Resources.MergedDictionaries.Add((Get-AkariXaml "$Root\UI\Icons.xaml"))
# the Rust UI's type (ADR 0022): Inter for text, Space Grotesk for headings, the TTFs in Assets\Fonts
$akariFontUri = ([Uri](Join-Path $Root 'Assets\Fonts')).AbsoluteUri
$window.Resources['FontDisplay'] = [Windows.Media.FontFamily]::new("$akariFontUri/#Space Grotesk")
$window.Resources['FontText'] = [Windows.Media.FontFamily]::new("$akariFontUri/#Inter")
$window.Resources['FontSmall'] = [Windows.Media.FontFamily]::new("$akariFontUri/#Inter")
$window.Resources['FontMono'] = [Windows.Media.FontFamily]::new('Consolas')
foreach ($n in 'Shell', 'Body', 'TopBar', 'Logo', 'TitleText', 'CapMin', 'CapMax', 'CapMaxIcon', 'CapClose', 'PaneHead', 'AccountName', 'AccountInitials', 'AccountPicture',
               'Nav', 'SearchBox', 'Search', 'SearchHint', 'NavFoot', 'NavList', 'NavLayer', 'NavPill', 'Layer', 'PageScroll', 'Page',
               'PageHeader', 'HeroTile', 'HeroGlyph', 'Crumbs', 'Heading', 'HeaderLead', 'HeaderActions', 'CatBars', 'StepsPanel', 'StepBody', 'HomePanel', 'Rows', 'StepFooter', 'StepBack', 'StepNext',
               'StepLabel', 'StepBar', 'StepFill', 'Toasts', 'StatusLine', 'StatusDot', 'StatusRing', 'StatusText', 'StatusBar', 'StatusFill', 'StatusLoop', 'AppVersion', 'AppVersionText',
               'ModalOverlay') { Set-Variable $n $window.FindName($n) }
$AppVersionText.Text = "AkariOS $AkariVersion"
$AppVersion.Add_Click({ Select-AkariPage 'Settings' })

# the sidebar's account (the native WindowsAccountProfile): the user's name, their Windows account picture, else the
# name's first letter. Read only.
function Get-AkariAccountPicture([string]$Sid) {
    if (-not $Sid) { return $null }
    try {
        $k = Get-ItemProperty -LiteralPath "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\$Sid" -ErrorAction Stop
        foreach ($v in 'Image192', 'Image64', 'Image48', 'Image40', 'Image32') {
            $f = [string]$k.$v
            if ($f -and (Test-Path -LiteralPath $f)) { return $f }
        }
    } catch { }
    $null
}
$akariUser = [string]$env:USERNAME
if (-not $akariUser) { $akariUser = 'AkariOS' }
$AccountName.Text = $akariUser
$AccountInitials.Text = $akariUser.Substring(0, 1).ToUpperInvariant()
try {
    $akariPic = Get-AkariAccountPicture ([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)
    if ($akariPic) { $AccountPicture.Source = Get-AkariBitmap $akariPic 96; $AccountPicture.Visibility = 'Visible' }
} catch { Write-ErrLog "Account picture: $($_.Exception.Message)" }

# the caption buttons, the window's own
$CapMin.Add_Click({ $window.WindowState = 'Minimized' })
$CapMax.Add_Click({ $window.WindowState = if ($window.WindowState -eq 'Maximized') { 'Normal' } else { 'Maximized' } })
$CapClose.Add_Click({ $window.Close() })
# the page glides on the mouse wheel (UI\Motion.ps1)
Enable-AkariSmoothScroll $PageScroll
# ---- theme: UI\Theme.Dark.xaml or UI\Theme.Light.xaml, merged first into the window's resources (every brush is a
# DynamicResource, so swapping the dictionary repaints the window); System follows Windows' app mode and changes with it
$AkariThemes = @('System', 'Dark', 'Light')
$script:ThemeDict = $null; $script:ThemeSetting = 'System'; $script:Theme = 'Dark'

function Get-AkariThemeSetting {
    $t = [string](Read-AkariSettings).Theme
    if ($t -in $AkariThemes) { $t } else { 'System' }
}

# System -> Dark or Light from AppsUseLightTheme (1 = light); Dark when it can't be read
function Resolve-AkariTheme([string]$Theme) {
    if ($Theme -ne 'System') { return $Theme }
    try { $v = Get-ItemPropertyValue 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize' 'AppsUseLightTheme' -ErrorAction Stop }
    catch { return 'Dark' }
    if ($v -eq 1) { 'Light' } else { 'Dark' }
}

# the window's frame: attribute 20 (immersive dark mode) follows the theme, attribute 33 = 2 asks Windows 11 for the
# rounded corners a window with its own title bar doesn't get by itself (Windows 10 has none). No handle yet = before the window opens.
function Update-AkariFrame {
    $h = [Windows.Interop.WindowInteropHelper]::new($window).Handle
    if ($h -ne [IntPtr]::Zero) { $v = [int]($script:Theme -eq 'Dark'); [void][Akari.Dwm]::DwmSetWindowAttribute($h, 20, [ref]$v, 4); $r = 2; [void][Akari.Dwm]::DwmSetWindowAttribute($h, 33, [ref]$r, 4) }
}

# the logo for the theme: Assets\AkariLogo-dark.png (white A) or AkariLogo-light.png (black A), each read once;
# AkariLogo.png when the theme's file is missing. The title bar's and every toast's.
$script:LogoCache = @{}
function Get-AkariLogo {
    $name = $script:Theme
    if (-not $script:LogoCache.ContainsKey($name)) {
        $p = "$Root\Assets\AkariLogo-$($name.ToLowerInvariant()).png"
        if (-not (Test-Path -LiteralPath $p)) { $p = "$Root\Assets\AkariLogo.png" }
        $script:LogoCache[$name] = if (Test-Path -LiteralPath $p) {
            $bmp = [Windows.Media.Imaging.BitmapImage]::new()
            $bmp.BeginInit(); $bmp.UriSource = [Uri]$p; $bmp.CacheOption = 'OnLoad'; $bmp.EndInit(); $bmp.Freeze()
            $bmp
        }
    }
    $script:LogoCache[$name]
}
function Update-AkariLogo {
    $img = Get-AkariLogo
    foreach ($l in @($Logo) + @($script:LogoImages)) { if ($l) { $l.Source = $img } }
}
$script:LogoImages = [Collections.Generic.List[object]]::new()
# an Image of the logo that follows the theme (the hero's, the toasts')
function New-AkariLogoImage([double]$Size) {
    $i = [Windows.Controls.Image]::new()
    $i.Width = $Size; $i.Height = $Size
    [Windows.Media.RenderOptions]::SetBitmapScalingMode($i, 'HighQuality')
    $i.Source = Get-AkariLogo
    $script:LogoImages.Add($i)
    $i
}

# $Theme: System, Dark or Light; -Save keeps it in settings.json. The accent is put back after (Set-AkariAccent).
function Set-AkariTheme([string]$Theme = 'System', [switch]$Save) {
    if ($Theme -notin $AkariThemes) { $Theme = 'System' }
    $name = Resolve-AkariTheme $Theme
    $d = Get-AkariXaml "$Root\UI\Theme.$name.xaml"
    $md = $window.Resources.MergedDictionaries
    if ($script:ThemeDict) { [void]$md.Remove($script:ThemeDict) }
    $md.Insert(0, $d)
    $script:ThemeDict = $d; $script:ThemeSetting = $Theme; $script:Theme = $name
    Set-AkariAccent
    Update-AkariFrame
    Update-AkariLogo
    if ($Save) { Save-AkariThemeSetting $Theme }
}

# Settings' theme radios: a quick cross-fade (the prototype's veil: Bg to 60 % over 120 ms, the theme swapped, then
# faded away over 160 ms); motion off = at once
function Switch-AkariTheme([string]$Theme) {
    if (-not $window.IsVisible) { Set-AkariTheme $Theme -Save; return }
    $script:VeilTheme = $Theme
    Start-AkariVeil $script:ThemeVeil { Set-AkariTheme $script:VeilTheme -Save }
}
$script:ThemeVeil = [Windows.Controls.Border]::new()
$script:ThemeVeil.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Bg')
$script:ThemeVeil.IsHitTestVisible = $false; $script:ThemeVeil.Visibility = 'Collapsed'; $script:ThemeVeil.Opacity = 0
[Windows.Controls.Grid]::SetRowSpan($script:ThemeVeil, 2); [Windows.Controls.Grid]::SetColumnSpan($script:ThemeVeil, 2)
[void]$Shell.Children.Add($script:ThemeVeil)

# ---- accent (decision 2): Akari crimson (the theme files' values), or the Windows accent: the real user's AccentPalette
# (32 bytes, 8 RGBA: Light3, Light2, Light1, Base, Dark1, Dark2, Dark3, unused)
$AkariAccents = @('Akari', 'Windows')
function Get-AkariAccentSetting { $a = [string](Read-AkariSettings).Accent; if ($a -in $AkariAccents) { $a } else { 'Akari' } }

# puts the accent into the current theme dictionary: nothing to do for Akari crimson (the theme's own values)
function Set-AkariAccent {
    $script:Accent = Get-AkariAccentSetting
    if ($script:Accent -ne 'Windows' -or -not $script:ThemeDict) { return }
    $pal = $null
    try { $pal = Get-AkariRegValue 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent' 'AccentPalette' } catch { }
    $cols = Get-AkariAccentColors $pal $script:Theme
    if (-not $cols) { return }
    foreach ($k in $cols.Keys) {
        $v = $cols[$k]
        $b = [Windows.Media.SolidColorBrush]::new([Windows.Media.Color]::FromArgb([byte]$v[0], [byte]$v[1], [byte]$v[2], [byte]$v[3]))
        $b.Freeze()
        $script:ThemeDict[$k] = $b
    }
    # the glows' colour and the hero tile's gradient
    $script:ThemeDict['AccC'] = $script:ThemeDict['Acc'].Color
    $hero = [Windows.Media.LinearGradientBrush]::new($script:ThemeDict['Acc'].Color, $script:ThemeDict['AccP'].Color, 45); $hero.Freeze()
    $script:ThemeDict['HeroIcon'] = $hero
}

Set-AkariTheme (Get-AkariThemeSetting)
Initialize-AkariSteps

# every page: its hero's icon (a UI\Icons.xaml key)
$Pages = [ordered]@{
    Home                = @{ Glyph = 'house' }
    'Install AkariOS'   = @{ Glyph = 'zap' }
    Optimize            = @{ Glyph = 'sliders-horizontal' }
    'Quick toggles'     = @{ Glyph = 'toggle-left' }
    Downloads           = @{ Glyph = 'download' }
    'Install USB'       = @{ Glyph = 'usb' }
    'ISO Builder'       = @{ Glyph = 'disc-3' }
    Settings            = @{ Glyph = 'settings' }
    Search              = @{ Glyph = 'search' }
    # Legacy pages: the frozen AkariOS-Ultimate tweaks (ADR 0004), from the Optimize page
    Check      = @{ Glyph = 'activity' }
    Refresh    = @{ Glyph = 'refresh-cw' }
    Setup      = @{ Glyph = 'wrench' }
    Graphics   = @{ Glyph = 'monitor' }
    Windows    = @{ Glyph = 'app-window' }
    Hardware   = @{ Glyph = 'cpu' }
    Advanced   = @{ Glyph = 'flask-conical' }
}

# opens at the native app's 1280 x 800 when the screen has room, else as big as the screen allows (its smallest size
# gives way too, and the sidebar folds: Update-AkariWidth)
$wa = [Windows.SystemParameters]::WorkArea
$window.MinWidth = [Math]::Min(1100, [Math]::Max(640, $wa.Width - 40)); $window.MinHeight = [Math]::Min(720, [Math]::Max(500, $wa.Height - 40))
$window.Width = [Math]::Max($window.MinWidth, [Math]::Min(1280, $wa.Width - 40))
$window.Height = [Math]::Max($window.MinHeight, [Math]::Min(800, $wa.Height - 40))

# the window and taskbar icon: AkariLogo.ico (the one AkariOS.exe has), else AkariLogo.png
$logoPath = "$Root\Assets\AkariLogo.ico"
if (-not (Test-Path $logoPath)) { $logoPath = "$Root\Assets\AkariLogo.png" }
if (Test-Path $logoPath) {
    $window.Icon = [Windows.Media.Imaging.BitmapFrame]::Create([Uri]$logoPath, 'None', 'OnLoad')
}
$window.Add_SourceInitialized({
    $h = [Windows.Interop.WindowInteropHelper]::new($window).Handle
    Update-AkariFrame
    # follow Windows: its app mode (WM_SETTINGCHANGE "ImmersiveColorSet", Theme = System) and its accent colour
    # (WM_DWMCOLORIZATIONCOLORCHANGED, 0x320, Accent = Windows)
    try {
        [Windows.Interop.HwndSource]::FromHwnd($h).AddHook([Windows.Interop.HwndSourceHook] {
            param($hwnd, $msg, $wParam, $lParam, [ref]$handled)
            if ($msg -eq 0x1A -and $lParam -ne [IntPtr]::Zero -and [Runtime.InteropServices.Marshal]::PtrToStringUni($lParam) -eq 'ImmersiveColorSet') {
                if ($script:ThemeSetting -eq 'System') { Set-AkariTheme 'System' } elseif ($script:Accent -eq 'Windows') { Set-AkariAccent }
            }
            if ($msg -eq 0x320 -and $script:Accent -eq 'Windows') { Set-AkariAccent }
            [IntPtr]::Zero
        })
    } catch { Write-ErrLog "Theme hook: $_" }
})
# maximized, windows pushes the frame past the screen edge: pad it back in
$window.Add_StateChanged({
    $max = ($window.WindowState -eq 'Maximized')
    $Shell.Margin = if ($max) { [Windows.Thickness]::new(8) } else { [Windows.Thickness]::new(0) }
    Set-AkariIcon $CapMaxIcon $(if ($max) { 'copy' } else { 'square' })
    $CapMax.ToolTip = if ($max) { 'Restore' } else { 'Maximize' }
})

# the live log is the console window next to Akari (no log panel in the window); akari.log keeps a copy
function Add-Log([string]$m) {
    # the console's look (Core\Log.ps1): time, status tag, phase headers
    Write-AkariConsoleLine $m -Stamp
    Write-ErrLog $m
}

# ---- the sidebar (the native NavTable): the pages in groups, each a NavItem radio button with its icon and label in the
# item's own colour, over the one red pill (NavPill), which slides to the picked one
$AkariNav = [ordered]@{ Home = 'house'; 'Install AkariOS' = 'zap'; Optimize = 'sliders-horizontal'; 'Quick toggles' = 'toggle-left'; Downloads = 'download'; 'Install USB' = 'usb'; 'ISO Builder' = 'disc-3'; Settings = 'settings' }
$AkariNavLabels = @{ Home = 'Dashboard' }
# the caption above a group's first page
$AkariNavGroups = @{ Home = 'Home'; 'Install AkariOS' = 'Tweaks'; Downloads = 'Tools'; Settings = 'App' }
$script:NavItems = [ordered]@{}
$script:NavCaptions = @()
$script:NavSync = $false

function New-AkariNavGroup([string]$Text) {
    $t = New-AkariText $Text 11 'Ter' 'SemiBold'
    $t.LineHeight = [double]::NaN; $t.Height = 22; $t.Margin = [Windows.Thickness]::new(12, 8, 12, 4)
    $t
}

function New-AkariNavItem([string]$Page, [string]$Label, [string]$Icon) {
    $dp = [Windows.Controls.DockPanel]::new()
    $ic = New-AkariIcon $Icon 18 'Inherit'
    $ic.Margin = [Windows.Thickness]::new(0, 0, 12, 0); $ic.VerticalAlignment = 'Center'
    [Windows.Controls.DockPanel]::SetDock($ic, 'Left'); [void]$dp.Children.Add($ic)
    $lb = [Windows.Controls.TextBlock]::new()
    $lb.Text = $Label; $lb.VerticalAlignment = 'Center'; $lb.TextTrimming = 'CharacterEllipsis'
    [void]$dp.Children.Add($lb)
    $rb = [Windows.Controls.RadioButton]::new()
    $rb.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'NavItem')
    $rb.GroupName = 'nav'
    $rb.Content = $dp
    $rb.Tag = $Page
    [Windows.Automation.AutomationProperties]::SetName($rb, $Label)
    $rb.Add_Click({ param($s, $e) Invoke-AkariNav ([string]$s.Tag) })
    $item = @{ Button = $rb; Icon = $ic; Label = $lb; Page = $Page }
    $script:NavItems[$Page] = $item
    $item
}

foreach ($k in $AkariNav.Keys) {
    if ($AkariNavGroups.ContainsKey($k)) { $cap = New-AkariNavGroup $AkariNavGroups[$k]; $script:NavCaptions += $cap; [void]$NavList.Children.Add($cap) }
    $it = New-AkariNavItem $k $(if ($AkariNavLabels.ContainsKey($k)) { $AkariNavLabels[$k] } else { $k }) $AkariNav[$k]
    [void]$NavList.Children.Add($it.Button)
}
# the Restore point card: when AkariOS makes one
$restoreCard = [Windows.Controls.Border]::new()
$restoreCard.CornerRadius = [Windows.CornerRadius]::new(12); $restoreCard.BorderThickness = [Windows.Thickness]::new(1)
$restoreCard.Margin = [Windows.Thickness]::new(10, 0, 10, 10); $restoreCard.Padding = [Windows.Thickness]::new(12)
$restoreCard.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Line')
$restoreCard.Child = [Windows.Controls.StackPanel]::new()
[void]$restoreCard.Child.Children.Add((New-AkariText 'Restore point' 12 'Mu'))
$rv = New-AkariText 'Before changes' 12 'Tx' 'SemiBold'; $rv.Margin = [Windows.Thickness]::new(0, 2, 0, 0)
[void]$restoreCard.Child.Children.Add($rv)
[void]$NavFoot.Children.Add($restoreCard)

# the nav item a page shows as selected: Optimize for its pages, the search and the Legacy pages; else its own. Pure.
function Get-AkariNavKey([string]$Page) {
    if ($Page -like "$AkariCataloguePrefix*" -or $Page -in 'Search', 'Optimize' -or ($Page -in $AkariLegacyPages -and $Page -ne 'Downloads')) { return 'Optimize' }
    if ($Page -eq 'Unattend Generator') { return 'Install USB' }
    if ($Page -eq 'About') { return 'Settings' }
    $Page
}

# picks the page's item and slides the pill to it
function Update-AkariNav([bool]$Animate = $true) {
    $key = Get-AkariNavKey $script:Cat
    $script:NavSync = $true
    try { foreach ($it in $script:NavItems.Values) { $it.Button.IsChecked = ($it.Page -eq $key) } } finally { $script:NavSync = $false }
    $script:NavKey = $key
    # once the layout is done (an item that just appeared has no place yet)
    [void]$window.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::Loaded, [Action[object]]{ param($a) Move-AkariNavIndicator $a }, $Animate)
}
function Move-AkariNavIndicator([bool]$Animate = $true) {
    $it = $script:NavItems[$script:NavKey]
    if (-not $it -or $it.Button.ActualHeight -le 0) { return }
    $NavPill.Width = $it.Button.ActualWidth
    Move-AkariNavPill $NavPill $it.Button.TranslatePoint([Windows.Point]::new(0, 0), $NavLayer).Y $Animate
}

# a nav item was clicked: its page
function Invoke-AkariNav([string]$Page) {
    if ($script:NavSync) { return }
    Select-AkariPage $Page
}

# ---- the sidebar on a small screen: under 1000 px of window it folds to 60 px of icons, each with a tooltip
$script:Compact = $false
function Set-AkariCompact([bool]$Compact) {
    if ($Compact -eq $script:Compact) { return }
    $script:Compact = $Compact
    Set-AkariSize $Nav Width $(if ($Compact) { 60 } else { 232 }) Slow
    $vis = if ($Compact) { 'Collapsed' } else { 'Visible' }
    foreach ($e in @($PaneHead, $SearchBox, $NavFoot) + $script:NavCaptions) { $e.Visibility = $vis }
    $NavLayer.Margin = if ($Compact) { [Windows.Thickness]::new(7, 12, 7, 8) } else { [Windows.Thickness]::new(10, 0, 10, 8) }
    foreach ($it in $script:NavItems.Values) {
        $it.Label.Visibility = $vis
        $it.Button.ToolTip = if ($Compact) { $it.Label.Text } else { $null }
    }
    Update-AkariNav $false
}
function Update-AkariWidth([double]$Width) { if ($Width -gt 0) { Set-AkariCompact ($Width -lt 1000) } }
$window.Add_SizeChanged({ Update-AkariWidth $window.ActualWidth })
# the pages that fold on a narrow content layer (Home's tiles and facts)
$Layer.Add_SizeChanged({ param($s, $e) Update-AkariHomeWidth $e.NewSize.Width })

# ---- pages and history

# a title's two parts, as the hero shows them: the first in Tx, the last in AccText. "Quick toggles" -> Quick / toggles;
# a title of one word has its own split. Pure.
$AkariHeroSplits = @{ Downloads = 'Down', 'loads'; Settings = 'App ', 'settings' }
function Get-AkariHeroTitle([string]$Title) {
    if ($AkariHeroSplits.ContainsKey($Title)) { return $AkariHeroSplits[$Title] }
    $i = $Title.IndexOf(' ')
    if ($i -lt 0) { return @('', $Title) }
    @($Title.Substring(0, $i + 1), $Title.Substring($i + 1))
}
# the hero's icon: the page's, a Catalogue page's Section's
function Get-AkariHeroIcon([string]$Page) {
    if ($Page -like "$AkariCataloguePrefix*") {
        $k = Split-AkariCatalogueKey $Page
        return $AkariSectionIcons[$k.Section]
    }
    if ($Pages.Contains($Page)) { $Pages[$Page].Glyph } else { 'house' }
}

# the hero at the top of a page (the native app's): the icon tile, the title (the last of $Parts), $Lead under it and
# the page's main actions ($Actions, an element) on its right, under the text below 640 px. The parts before the last
# are a small line of links above the title, for a page with no other way back: strings, or @(label, page).
# The last may be @{ First; Accent }: its own split. $Parts empty = no hero.
function Set-AkariHeader($Parts, [string]$Lead = '', $Actions = $null) {
    $Crumbs.Children.Clear()
    $parts = @($Parts)
    $HeaderLead.Text = $Lead
    $HeaderLead.Visibility = if ($Lead) { 'Visible' } else { 'Collapsed' }
    if ($Actions -and $Actions.Parent) { $Actions.Parent.Content = $null }
    $HeaderActions.Content = $Actions
    $HeaderActions.Visibility = if ($null -ne $Actions) { 'Visible' } else { 'Collapsed' }
    if (-not $parts.Count) { $PageHeader.Visibility = 'Collapsed'; return }
    $PageHeader.Visibility = 'Visible'
    Set-AkariIcon $HeroGlyph (Get-AkariHeroIcon $script:Cat)
    for ($i = 0; $i -lt $parts.Count - 1; $i++) {
        $p = $parts[$i]
        $b = [Windows.Controls.Button]::new()
        $b.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Crumb')
        $b.Content = if ($p -is [array]) { $p[0] } else { $p }
        $b.Tag = if ($p -is [array]) { $p[1] } else { $p }
        $b.Add_Click({ param($s, $e) Open-AkariCrumb ([string]$s.Tag) })
        [void]$Crumbs.Children.Add($b)
        $c = New-AkariIcon 'chevron-right' 12 'Mu'
        $c.Margin = [Windows.Thickness]::new(6, 1, 6, 0); $c.VerticalAlignment = 'Center'
        [void]$Crumbs.Children.Add($c)
    }
    $Crumbs.Visibility = if ($parts.Count -gt 1) { 'Visible' } else { 'Collapsed' }
    $last = $parts[-1]
    $first, $accent = if ($last -is [hashtable]) { $last.First; $last.Accent } else { Get-AkariHeroTitle ([string]$(if ($last -is [array]) { $last[0] } else { $last })) }
    $Heading.Inlines.Clear()
    if ($first) { $Heading.Inlines.Add([Windows.Documents.Run]::new($first)) }
    $run = [Windows.Documents.Run]::new($accent)
    $run.SetResourceReference([Windows.Documents.TextElement]::ForegroundProperty, 'AccText')
    $Heading.Inlines.Add($run)
}
# the hero's actions: on its right, under the text below 640 px
function Update-AkariHeaderLayout([double]$Width) {
    $narrow = $Width -lt 640
    [Windows.Controls.Grid]::SetColumn($HeaderActions, $(if ($narrow) { 1 } else { 2 }))
    [Windows.Controls.Grid]::SetRow($HeaderActions, $(if ($narrow) { 1 } else { 0 }))
    $HeaderActions.HorizontalAlignment = if ($narrow) { 'Left' } else { 'Right' }
    $HeaderActions.Margin = if ($narrow) { [Windows.Thickness]::new(0, 12, 0, 0) } else { [Windows.Thickness]::new(24, 0, 0, 0) }
}
$PageHeader.Add_SizeChanged({ param($s, $e) if ($e.WidthChanged) { Update-AkariHeaderLayout $e.NewSize.Width } })

# a breadcrumb link: Install AkariOS goes back to its chooser
function Open-AkariCrumb([string]$Page) {
    if ($Page -eq 'Install AkariOS') { if ($script:Mode -ne 'Choose' -or $script:OneClickCustom) { Push-AkariHistory }; $script:Mode = 'Choose'; $script:Step = 0; $script:OneClickCustom = $false; Show-Page; return }
    Select-AkariPage $Page
}

# Back (Alt+Left, the mouse's Back button) walks the history: pages, the search, and the steps of a flow
$script:History = [Collections.Generic.List[object]]::new()
function Push-AkariHistory {
    $script:History.Add(@{ Cat = $script:Cat; Mode = $script:Mode; Step = $script:Step; Query = $script:Query })
}
function Step-AkariHistoryBack {
    # not while the page is locked (a Run); a background change leaves it usable
    if (-not $script:History.Count -or -not $Page.IsEnabled) { return }
    $h = $script:History[$script:History.Count - 1]
    $script:History.RemoveAt($script:History.Count - 1)
    $script:Cat = $h.Cat; $script:Query = $h.Query
    if ($h.Cat -eq 'Install AkariOS' -and $h.Mode -in 'Choose', 'Guided' -and $script:Step -ne 3) { $script:Mode = $h.Mode; $script:Step = $h.Step }
    Show-Page
}
$window.Add_PreviewMouseDown({ param($s, $e) if ($e.ChangedButton -eq 'XButton1') { Step-AkariHistoryBack; $e.Handled = $true } })

# shows the current page ($script:Cat); a debug run logs how long each build took
function Show-Page {
    $tm = Start-AkariUiTimer "page $($script:Cat)"
    try { Show-AkariPageNow } finally { Stop-AkariUiTimer $tm }
}

function Show-AkariPageNow {
    if ($script:HomeTimer -and $script:Cat -ne 'Home') { $script:HomeTimer.Stop() }
    # a new page (or another search, or another step of a flow) comes in: scrolled to the top, each top-level child
    # rising from 16 px, staggered (Start-AkariPageEntrance)
    $key = "$($script:Cat)|$($script:Query)|$($script:Mode)|$($script:Step)|$(if ($script:Cat -eq 'ISO Builder') { $script:IsoState.Step })"
    $script:PageMoved = ($key -ne $script:PageMotionKey)
    $script:PageMotionKey = $key
    if ($script:PageMoved) { Reset-AkariScroll $PageScroll }
    Update-AkariNav
    $Rows.Children.Clear(); $StepBody.Children.Clear()
    $StepsPanel.Visibility = 'Collapsed'; $HomePanel.Visibility = 'Collapsed'
    Set-AkariFooter $false
    switch -Wildcard ($script:Cat) {
        'Home' { $HomePanel.Visibility = 'Visible'; Show-AkariHome }
        'Search' { Show-AkariCataloguePage $script:Query }
        "$AkariCataloguePrefix*" { Show-AkariCataloguePage '' }
        'Optimize' { $script:Cat = Get-AkariOptimizeTarget; Show-AkariCataloguePage '' }
        default {
            $StepsPanel.Visibility = 'Visible'
            switch ($script:Cat) {
                'Install AkariOS' { Show-AkariSteps }
                'Quick toggles' { Show-AkariQuick }
                'Downloads' { Show-AkariDownloads }
                'Install USB' { Show-AkariUnattend }
                'ISO Builder' { Show-AkariIsoBuilder }
                'Settings' { Show-AkariSettings }
                default {
                    # Optimize's Legacy pages: the legacy Tweaks of this page, each row acting right away
                    $StepsPanel.Visibility = 'Collapsed'
                    Show-AkariLegacyPage $script:Cat
                }
            }
        }
    }
    Update-AkariCatalogueBars
    if ($script:PageMoved) { Start-AkariPageEntrance (@($PageHeader) + @($CatBars.Children) + @($StepBody.Children) + @($HomePanel.Children) + @($Rows.Children)) }
}

# opens page $Name, remembering the one left (Back)
function Open-AkariPage([string]$Name, [string]$From) {
    if ($Name -eq 'Unattend Generator') { $Name = 'Install USB' }
    if ($Name -eq 'About') { $Name = 'Settings' }
    if ($Name -eq 'Install AkariOS') { $script:OneClickCustom = $false }
    # the Remove apps page is Downloads' Windows apps now
    if ($Name -eq 'Remove apps') { $Name = 'Downloads'; $script:DlSection = 'Windows' }
    # Optimize opens on a Category; a Section alone on its first one
    if ($Name -eq 'Optimize') { $Name = Get-AkariOptimizeTarget }
    if ($Name -like "$AkariCataloguePrefix*" -and $Name -notlike '*/*') { $Name = Get-AkariSectionTarget (Split-AkariCatalogueKey $Name).Section }
    if ($Name -ne $script:Cat -or $script:Query) { Push-AkariHistory }
    $script:Cat = $Name
    $script:Query = ''
    if ($Search.Text -and -not $Search.IsKeyboardFocusWithin) { $script:SearchQuiet = $true; try { $Search.Text = '' } finally { $script:SearchQuiet = $false } }
    Show-Page
}
function Select-AkariPage([string]$Name) { Open-AkariPage $Name $script:Cat }
# where Optimize opens: the Category page seen last this session, else its first one
function Get-AkariOptimizeTarget { if ($script:CatShown) { $script:CatShown } else { Get-AkariSectionTarget $AkariCatalogueSections[0] } }
# a Section's first Category page (its order: UI\Categories.psd1)
function Get-AkariSectionTarget([string]$Section) {
    $first = @(Get-AkariCategoryRows (Get-AkariCatalogueOf $script:Tweaks) $Section $script:CategoryInfo)[0]
    if ($first) { $first.Key } else { "$AkariCataloguePrefix$Section/" }
}

# ---- Guided's footer (.foot): slides up from the bottom when Guided shows, down when it leaves (Motion.Slow)
function Set-AkariFooter([bool]$On) {
    $was = $StepFooter.Visibility -eq 'Visible'
    if ($On -eq $was) { return }
    if ($On) {
        $StepFooter.Visibility = 'Visible'
        $StepFooter.UpdateLayout()
        Start-AkariMotion $StepFooter SlideY ([Math]::Max(72, $StepFooter.ActualHeight)) 0 -Speed Slow
    } else { $StepFooter.Visibility = 'Collapsed' }
}

# ---- toasts (.toast): the logo, a title, a line, a close button; stacking upwards at the bottom right, sliding in 40 px
# from the right (Motion.Page) and out (Motion.Base, the exit curve); they leave after about 4 seconds
function Show-AkariToast([string]$Title, [string]$Text = '') {
    $b = [Windows.Controls.Border]::new()
    $b.Width = 340; $b.Margin = [Windows.Thickness]::new(0, 8, 0, 0); $b.Padding = [Windows.Thickness]::new(16, 14, 16, 14)
    $b.CornerRadius = [Windows.CornerRadius]::new(14); $b.BorderThickness = [Windows.Thickness]::new(1)
    $b.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Elevated')
    $b.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Line')
    $fx = [Windows.Media.Effects.DropShadowEffect]::new(); $fx.BlurRadius = 16; $fx.ShadowDepth = 8; $fx.Direction = 270
    # an Effect is not a FrameworkElement: its colour is the theme's ShadeFly now (a toast lives seconds)
    $fx.Color = $window.FindResource('ShadeFly')
    $b.Effect = $fx
    $dp = [Windows.Controls.DockPanel]::new()
    $lg = New-AkariLogoImage 20
    $lg.Margin = [Windows.Thickness]::new(0, 0, 12, 0); $lg.VerticalAlignment = 'Top'
    [Windows.Controls.DockPanel]::SetDock($lg, 'Left'); [void]$dp.Children.Add($lg)
    $x = [Windows.Controls.Button]::new()
    $x.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Ghost')
    $x.Width = 24; $x.Height = 24; $x.MinHeight = 24; $x.Padding = [Windows.Thickness]::new(0); $x.VerticalAlignment = 'Top'
    $x.Content = New-AkariIcon 'x' 12 'Mu'
    $x.Tag = $b
    $x.Add_Click({ param($s, $e) Hide-AkariToast $s.Tag })
    [Windows.Controls.DockPanel]::SetDock($x, 'Right'); [void]$dp.Children.Add($x)
    $sp = [Windows.Controls.StackPanel]::new()
    [void]$sp.Children.Add((New-AkariText $Title 14 'Tx' 'SemiBold'))
    if ($Text) { $t = New-AkariText $Text 12 'Mu'; $t.Margin = [Windows.Thickness]::new(0, 2, 0, 0); [void]$sp.Children.Add($t) }
    [void]$dp.Children.Add($sp)
    $b.Child = $dp
    $Toasts.Children.Insert(0, $b)
    Start-AkariMotion $b Fade 0 1 -Speed Page
    Start-AkariMotion $b Slide 40 0 -Speed Page
    $tm = [Windows.Threading.DispatcherTimer]::new()
    $tm.Interval = [TimeSpan]::FromMilliseconds(4200)
    $tm.Tag = $b
    $tm.Add_Tick({ param($s, $e) $s.Stop(); Hide-AkariToast $s.Tag })
    $tm.Start()
    $b
}
function Hide-AkariToast($Toast) {
    if (-not $Toast -or -not $Toast.Parent) { return }
    if (-not $script:AkariMotionOn) { $Toasts.Children.Remove($Toast); return }
    $Toast.IsHitTestVisible = $false
    Start-AkariMotion $Toast Fade 1 0 -Speed Base -Easing Exit
    Start-AkariMotion $Toast Slide 0 40 -Speed Base -Easing Exit
    $tm = [Windows.Threading.DispatcherTimer]::new()
    $tm.Interval = $AkariMotion['Motion.Base'].TimeSpan
    $tm.Tag = $Toast
    $tm.Add_Tick({ param($s, $e) $s.Stop(); if ($s.Tag.Parent) { $Toasts.Children.Remove($s.Tag) } })
    $tm.Start()
}

# ---- running actions in a background runspace: the status line says so (a ring, the job's label, its progress, else the
# sliding bar; a green dot and "Ready" at rest). $Lock: the page can't be used meanwhile (the Catalogue keeps it usable:
# its changes queue up). -Quiet: nothing shown (a background read that leaves the page usable)
function Set-Busy([bool]$b, [string]$label = '', [bool]$Lock = $true, [switch]$Quiet) {
    $script:Busy = $b; $Page.IsEnabled = -not ($b -and $Lock); $StepFooter.IsEnabled = $Page.IsEnabled
    $script:BusyLabel = if ($b -and $label) { $label } elseif ($b) { 'Working' + [char]0x2026 } else { 'Ready' }
    $show = $b -and -not $Quiet
    $StatusText.Text = if ($show) { $script:BusyLabel } else { 'Ready' }
    $StatusDot.Visibility = if ($show) { 'Collapsed' } else { 'Visible' }
    $StatusRing.Visibility = if ($show) { 'Visible' } else { 'Collapsed' }
    $StatusBar.Visibility = $StatusRing.Visibility
    Set-AkariStatusProgress $null
}

# the status line's text and bar for a job's progress (Set-AkariProgress in the job: Done, Total, Step): a bar filled to
# Done / Total with "label (n of total): step", or the sliding bar while the job doesn't say
function Get-AkariProgressText([string]$Label, $Shared) {
    if (-not $Shared -or -not $Shared.Total) { return $Label }
    $n = [Math]::Min([int]$Shared.Done + 1, [int]$Shared.Total)
    $t = "$Label ($n of $($Shared.Total))"
    if ($Shared.Step) { $t += ": $($Shared.Step)" }
    $t
}
function Set-AkariStatusProgress($Shared) {
    $on = ($Shared -and $Shared.Total)
    $StatusLoop.Visibility = if ($on) { 'Collapsed' } else { 'Visible' }
    $was = $StatusFill.Visibility -eq 'Visible'
    $StatusFill.Visibility = if ($on) { 'Visible' } else { 'Collapsed' }
    if ($on) {
        $share = [Math]::Min(1, [double]$Shared.Done / [double]$Shared.Total)
        Start-AkariMotion $StatusFill Fill $(if ($was) { $null } else { $share }) $share -Speed Slow
        if ($StatusBar.Visibility -eq 'Visible') { $StatusText.Text = Get-AkariProgressText $script:BusyLabel $Shared }
    }
}

function Invoke-Code([string]$code, [string]$label, $meta = $null) {
    if ($script:Busy) { return }
    Set-Busy $true $label
    Add-Log $label
    $script:Job = Start-AkariJob $code $script:Queue "$Root\Core"
    $script:Job.Label = $label
    $script:Job.Meta = $meta
}

$timer = [Windows.Threading.DispatcherTimer]::new()
$timer.Interval = [TimeSpan]::FromMilliseconds(150)
$timer.Add_Tick({
    $m = $null
    while ($script:Queue.TryDequeue([ref]$m)) { Add-Log $m }
    if ($script:InstallRun) { Update-AkariInstallRun }
    $j = $script:Job
    if ($j -and $j.Shared -and -not $j.Handle.IsCompleted) {
        Set-AkariStatusProgress $j.Shared
        # the run page's rows and the Remove apps rows follow the job (UI\Steps.ps1, UI\Apps.ps1)
        if ($j.Kind -eq 'Apply') { Update-AkariRunPage $j.Shared }
        if ($j.Kind -eq 'Remove') { Update-AkariRemoveProgress $j.Shared }
        # the ISO Builder's Create ISO step: each stage's state (UI\IsoBuilder.ps1)
        if ($j.Kind -eq 'IsoBuild') { Update-AkariIsoStages $j.Shared }
    }
    if ($j -and $j.Handle.IsCompleted) {
        try { [void]$j.Ps.EndInvoke($j.Handle) } catch { Add-Log "Error: $($_.Exception.Message)" }
        foreach ($err in $j.Ps.Streams.Error) { Add-Log "Error: $($err.ToString())" }
        while ($script:Queue.TryDequeue([ref]$m)) { Add-Log $m }
        $j.Ps.Dispose(); $j.Rs.Dispose()
        if ($j.Meta) { Set-AkariRememberedState $j.Meta.Id ($j.Meta.Kind -eq 'Apply') }
        Add-Log "Done: $($j.Label)"
        $script:Job = $null
        Set-Busy $false
        $show = $true
        switch ($j.Kind) {
            'Apply' { Complete-AkariApply $j.Shared }
            'Remove' { Complete-AkariApply $j.Shared -Kind Remove }
            'Install' { Complete-AkariInstall $j.Shared; $show = $false }
            # Downloads' Uninstall and its installed read (UI\Steps.ps1)
            'Uninstall' { Complete-AkariUninstall $j.Shared; $show = $false }
            'AppsInstalled' { Complete-AkariInstalledRead $j.Shared; $show = $false }
            'Export' { Complete-AkariExport $j.Shared; $show = $false }
            'Undo' { Complete-AkariUndo $j.Shared; $show = $false }
            'InstallRun' { Complete-AkariInstallRun $j; $show = $false }
        }
        # the ISO Builder's jobs (UI\IsoBuilder.ps1): after Set-Busy, so a finished step can start the next
        if ("$($j.Kind)" -like 'Iso*') { Complete-AkariIsoJob $j }
        # Home's stats are read again the next time it shows
        $script:StatsFresh = $false
        # a Catalogue change updates its card only (the page stays as it is)
        if ("$($j.Kind)" -like 'Catalogue*') { Complete-AkariCatalogueJob $j } elseif ($show) { Show-Page }
        # what queued up meanwhile: Catalogue changes, installs
        Start-AkariCatalogueNext
        Start-AkariInstallNext
    }
})
$timer.Start()

function Confirm-Run([string]$text) {
    if (-not $text) { return $true }
    return (Confirm-AkariDialog $text 'Continue')
}

# ---- search (the nav's AutoSuggestBox): up to six Tweaks as you type, the match highlighted in AccText with
# "Section › Category" below; arrows move, Enter shows the results page, a suggestion opens its section and flashes the
# row; no match says so. Esc clears. Ctrl+F or Ctrl+E from anywhere.
$script:Suggest = [Windows.Controls.Primitives.Popup]::new()
$script:Suggest.AllowsTransparency = $true
$script:Suggest.PlacementTarget = $SearchBox
$script:Suggest.Placement = 'Bottom'
$script:Suggest.VerticalOffset = -8
$script:Suggest.HorizontalOffset = -16
$script:Suggest.StaysOpen = $false
$script:SuggestHi = 0

# the suggestions for $Query: the first six Tweaks whose name or description holds it. Pure but for the Catalogue.
function Get-AkariSuggestions([string]$Query, [int]$Max = 6) {
    if (-not $Query) { return @() }
    @(@((Get-AkariCatalogueOf $script:Tweaks).Tweaks) | Where-Object { "$($_.Name) $($_.Description)" -like "*$Query*" } | Select-Object -First $Max)
}

function Show-AkariSuggestions([string]$Query) {
    if (-not $Query) { $script:Suggest.IsOpen = $false; return }
    $hits = Get-AkariSuggestions $Query
    $outer = [Windows.Controls.Border]::new()
    $outer.Margin = [Windows.Thickness]::new(16, 12, 16, 24)
    $b = [Windows.Controls.Border]::new()
    $b.Width = 360; $b.MaxHeight = 420; $b.Padding = [Windows.Thickness]::new(0, 4, 0, 4)
    $b.CornerRadius = [Windows.CornerRadius]::new(14); $b.BorderThickness = [Windows.Thickness]::new(1)
    $b.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Elevated')
    $b.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Line')
    $sp = [Windows.Controls.StackPanel]::new()
    $script:SuggestRows = @()
    foreach ($t in $hits) {
        $r = [Windows.Controls.Border]::new()
        $r.Margin = [Windows.Thickness]::new(4, 2, 4, 2); $r.Padding = [Windows.Thickness]::new(12, 8, 12, 8)
        $r.CornerRadius = [Windows.CornerRadius]::new(10)
        $r.Background = [Windows.Media.Brushes]::Transparent
        $r.Tag = $t.Id
        $dp = [Windows.Controls.DockPanel]::new()
        $ic = New-AkariIcon (Get-AkariCategoryIcon $t.Category) 16 'Tx'
        $ic.Margin = [Windows.Thickness]::new(0, 0, 12, 0); $ic.VerticalAlignment = 'Center'
        [Windows.Controls.DockPanel]::SetDock($ic, 'Left'); [void]$dp.Children.Add($ic)
        $tx = [Windows.Controls.StackPanel]::new()
        $nm = [Windows.Controls.TextBlock]::new(); $nm.TextTrimming = 'CharacterEllipsis'
        foreach ($p in [regex]::Split([string]$t.Name, '(' + [regex]::Escape($Query) + ')', 'IgnoreCase')) {
            if (-not $p) { continue }
            $run = [Windows.Documents.Run]::new($p)
            if ($p -ieq $Query) { $run.FontWeight = 'SemiBold'; $run.SetResourceReference([Windows.Documents.TextElement]::ForegroundProperty, 'AccText') }
            [void]$nm.Inlines.Add($run)
        }
        [void]$tx.Children.Add($nm)
        $hs = if ($AkariCatalogueHeaders.ContainsKey($t.Section)) { $AkariCatalogueHeaders[$t.Section] } else { $t.Section }
        $where = New-AkariText "$hs $([char]0x203A) $($t.Category)" 12 'Ter'; $where.TextWrapping = 'NoWrap'; $where.TextTrimming = 'CharacterEllipsis'
        [void]$tx.Children.Add($where)
        [void]$dp.Children.Add($tx)
        $r.Child = $dp
        $r.Add_MouseEnter({ param($s, $e) $s.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'CtlH') })
        $r.Add_MouseLeave({ param($s, $e) if ($script:SuggestRows[$script:SuggestHi] -ne $s) { $s.Background = [Windows.Media.Brushes]::Transparent } })
        $r.Add_MouseLeftButtonUp({ param($s, $e) Open-AkariSuggestion ([string]$s.Tag) })
        [void]$sp.Children.Add($r)
        $script:SuggestRows += $r
    }
    $more = New-AkariText $(if ($hits.Count) { 'Press Enter to see every result' } else { "No Tweaks match `"$Query`"" }) 12 $(if ($hits.Count) { 'AccText' } else { 'Mu' })
    $more.Margin = [Windows.Thickness]::new(16, 8, 16, 8)
    [void]$sp.Children.Add($more)
    $b.Child = [Windows.Controls.ScrollViewer]::new()
    $b.Child.VerticalScrollBarVisibility = 'Auto'
    $b.Child.Content = $sp
    $outer.Child = $b
    $script:Suggest.Child = $outer
    $script:SuggestHi = 0
    Set-AkariSuggestHi 0
    $script:Suggest.IsOpen = $true
    Start-AkariMotion $outer Fade 0 1 -Speed Slow
    Start-AkariMotion $outer SlideY -12 0 -Speed Slow
}
function Set-AkariSuggestHi([int]$i) {
    $rows = @($script:SuggestRows)
    if (-not $rows.Count) { return }
    $script:SuggestHi = ($i + $rows.Count) % $rows.Count
    for ($n = 0; $n -lt $rows.Count; $n++) {
        if ($n -eq $script:SuggestHi) { $rows[$n].SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'CtlH') } else { $rows[$n].Background = [Windows.Media.Brushes]::Transparent }
    }
}

# a suggestion: its section opens, scrolls to the row and flashes it
function Open-AkariSuggestion([string]$Id) {
    $script:Suggest.IsOpen = $false
    $t = Find-AkariTweak $Id
    if (-not $t) { return }
    $script:SearchQuiet = $true; try { $Search.Text = '' } finally { $script:SearchQuiet = $false }
    Select-AkariPage "$AkariCataloguePrefix$($t.Section)/$($t.Category)"
    $script:FlashId = $Id
    [void]$window.Dispatcher.BeginInvoke([Windows.Threading.DispatcherPriority]::ContextIdle, [Action]{
        $e = $script:CatCards[$script:FlashId]
        if (-not $e -or -not $e.Card.IsVisible) { return }
        $p = $e.Card.TranslatePoint([Windows.Point]::new(0, 0), $PageScroll)
        Start-AkariScrollTo $PageScroll ($PageScroll.VerticalOffset + $p.Y - ($PageScroll.ActualHeight - $e.Card.ActualHeight) / 2)
        # the flash: the card dims and comes back twice (the prototype's highlight)
        Start-AkariFlash $e.Card
    })
}

# Enter: the results page for the text
function Open-AkariSearch([string]$Query) {
    $script:Suggest.IsOpen = $false
    if (-not $Query) { return }
    Push-AkariHistory
    $script:Cat = 'Search'; $script:Query = $Query
    Show-Page
}

if ($null -eq $AkariSearchDelay) { $AkariSearchDelay = 0 }
$Search.Add_TextChanged({
    if ($script:SearchQuiet) { return }
    Hide-AkariSearchTip
    Show-AkariSuggestions $Search.Text.Trim()
})
$Search.Add_PreviewKeyDown({
    param($s, $e)
    switch ($e.Key) {
        'Down' { Set-AkariSuggestHi ($script:SuggestHi + 1); $e.Handled = $true }
        'Up' { Set-AkariSuggestHi ($script:SuggestHi - 1); $e.Handled = $true }
        'Return' { Open-AkariSearch $Search.Text.Trim(); $e.Handled = $true }
        'Escape' { $script:SearchQuiet = $true; try { $Search.Text = '' } finally { $script:SearchQuiet = $false }; $script:Suggest.IsOpen = $false; [void]$PageScroll.Focus(); $e.Handled = $true }
    }
})
function Enter-AkariSearch {
    if ($script:Compact) { Set-AkariCompact $false }
    [void]$Search.Focus()
    $Search.SelectAll()
}
$window.Add_PreviewKeyDown({
    param($s, $e)
    $ctrl = [Windows.Input.Keyboard]::Modifiers -eq 'Control'
    if ($ctrl -and $e.Key -in 'F', 'E') { Enter-AkariSearch; $e.Handled = $true }
    if ([Windows.Input.Keyboard]::Modifiers -eq 'Alt' -and $e.SystemKey -eq 'Left') { Step-AkariHistoryBack; $e.Handled = $true }
})

# the first run: a TeachingTip next to the search box ("Search every Tweak", Ctrl+F), gone on Got it or any click
$script:SearchTip = $null
function Show-AkariSearchTip {
    if ([string](Read-AkariSettings).SearchTip -eq 'Seen' -or $script:Compact) { return }
    $n = @((Get-AkariCatalogueOf $script:Tweaks).Tweaks).Count
    $p = [Windows.Controls.Primitives.Popup]::new()
    $p.AllowsTransparency = $true; $p.PlacementTarget = $SearchBox; $p.Placement = 'Right'; $p.HorizontalOffset = 0; $p.VerticalOffset = -20
    $b = [Windows.Controls.Border]::new()
    $b.Width = 300; $b.Padding = [Windows.Thickness]::new(16); $b.Margin = [Windows.Thickness]::new(14, 12, 16, 24)
    $b.CornerRadius = [Windows.CornerRadius]::new(14); $b.BorderThickness = [Windows.Thickness]::new(1)
    $b.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Elevated')
    $b.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Line')
    $sp = [Windows.Controls.StackPanel]::new()
    $t = New-AkariText 'Search every Tweak' 14 'Tx' 'SemiBold'; $t.Margin = [Windows.Thickness]::new(0, 0, 0, 4)
    [void]$sp.Children.Add($t)
    [void]$sp.Children.Add((New-AkariText "$n Tweaks across Optimize, Customize, Hardware, Advanced and Tools. Press Ctrl+F from anywhere." 12 'Mu'))
    $ok = [Windows.Controls.Button]::new()
    $ok.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Accent')
    $ok.MinWidth = 0; $ok.Content = 'Got it'; $ok.HorizontalAlignment = 'Right'; $ok.Margin = [Windows.Thickness]::new(0, 12, 0, 0)
    $ok.Add_Click({ Hide-AkariSearchTip })
    [void]$sp.Children.Add($ok)
    $b.Child = $sp
    $p.Child = $b
    $script:SearchTip = $p
    $p.IsOpen = $true
    Start-AkariMotion $b Fade 0 1 -Speed Slow
    Start-AkariMotion $b SlideY -12 0 -Speed Slow
}
function Hide-AkariSearchTip {
    if (-not $script:SearchTip) { return }
    $script:SearchTip.IsOpen = $false
    $script:SearchTip = $null
    Save-AkariSetting 'SearchTip' 'Seen'
}
$window.Add_PreviewMouseDown({ param($s, $e) if ($script:SearchTip -and -not $script:SearchTip.IsMouseOver) { Hide-AkariSearchTip } })

# ---- go
$window.Add_Loaded({
    # a debug run ($env:AKARI_UI_TIMING): launch time and UI-thread stalls to akari.log (UI\Motion.ps1)
    Start-AkariStallWatch { $script:Cat }
    Update-AkariWidth $window.ActualWidth
    Show-Page
    Write-AkariProblems $loaded.Problems { param($m) Add-Log $m }
    Add-Log 'Ready.'
    $script:Busy = $false
    # first opening: the restore point offer, once the window is painted
    $fr = [Windows.Threading.DispatcherTimer]::new()
    $fr.Interval = [TimeSpan]::FromMilliseconds(350)
    $fr.Add_Tick({ param($s, $e) $s.Stop(); Start-AkariFirstRunRestore })
    $fr.Start()
    # the first-run tip, once the page is in
    $tt = [Windows.Threading.DispatcherTimer]::new()
    $tt.Interval = [TimeSpan]::FromMilliseconds(1400)
    $tt.Add_Tick({ param($s, $e) $s.Stop(); if ($script:Cat -eq 'Home') { Show-AkariSearchTip } })
    $tt.Start()
})
# errors inside button handlers: show them in the console (and akari.log) instead of losing them
$window.Dispatcher.Add_UnhandledException({
    param($s, $ev)
    $ev.Handled = $true
    Add-Log "Error: UI: $($ev.Exception.Message)"
    Set-Busy $false
})
# ---- closing while something runs or waits: one question naming it all (the native app's ClosingGuard), then, with
# nothing running, the Safe Mode changes waiting (Request-AkariSafeModeClose, UI\CataloguePage.ps1)
function Get-AkariRunningLines {
    @(
        if ($script:Job -and "$($script:Job.Kind)" -ne 'AppsInstalled') { if ($script:Job.Label) { [string]$script:Job.Label } else { [string]$script:BusyLabel } }
        $w = @($script:InstallQueue).Count - $(if ($script:Installing) { 1 } else { 0 })
        if ($w -gt 0) { "$w app$(if ($w -ne 1) { 's' }) waiting to install" }
        $c = @($script:CatQueue).Count
        if ($c -gt 0) { "$c change$(if ($c -ne 1) { 's' }) from Optimize waiting" }
    )
}
# the question's text (pure)
function Get-AkariClosingText([string[]]$Lines) {
    "These are still running:`n" + ((@($Lines) | ForEach-Object { "- $_" }) -join "`n") +
        "`n`nClose AkariOS anyway? What is running may be left half done, and what waits won't run."
}
$window.Add_Closing({
    param($s, $ev)
    if ($script:InstallRun -and $script:InstallRun.Active -and -not $script:InstallRun.Shared.Complete) { $ev.Cancel = $true; return }
    $lines = @(Get-AkariRunningLines)
    if ($lines.Count) {
        if (-not (Confirm-AkariDialog (Get-AkariClosingText $lines) 'Close anyway' 'Wait' 'Warning' 'Close AkariOS?')) { $ev.Cancel = $true; return }
    } elseif (Get-Command Request-AkariSafeModeClose -ErrorAction SilentlyContinue) {
        if (Request-AkariSafeModeClose) { $ev.Cancel = $true; return }
    }
    $timer.Stop()
})
