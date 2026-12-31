# Pages: Home and the Optimize landing page (plan docs/plans/2026-11-19-winui-3.md decision 6, the prototype
# docs/design/akarios-prototype.html's PAGES.home and PAGES.optimize), the page helpers they and the others share (the
# lead line, the empty state) and Recent activity. Dot-sourced by Akari.ps1 after UI\Steps.ps1, before UI\Shell.ps1;
# functions only (they run once the window is up).

# the line under a page's title (.lead): Mu, at most 760 px, 20 px above the content
function New-AkariLead([string]$Text) {
    $t = New-AkariText $Text 14 'Mu'
    $t.MaxWidth = 760; $t.HorizontalAlignment = 'Left'
    $t.Margin = [Windows.Thickness]::new(0, -12, 0, 20)
    $t
}

# an empty state (.empty): a 40 px Ter icon, a line in Tx (SemiBold) and one in Mu, centred. Tag = the first line
function New-AkariEmpty([string]$Icon, [string]$Title, [string]$Text) {
    $sp = [Windows.Controls.StackPanel]::new()
    $sp.Margin = [Windows.Thickness]::new(0, 48, 0, 48)
    $sp.HorizontalAlignment = 'Center'
    $i = New-AkariIcon $Icon 40 'Ter'; $i.Margin = [Windows.Thickness]::new(0, 0, 0, 12)
    [void]$sp.Children.Add($i)
    $t = New-AkariText $Title 14 'Tx' 'SemiBold'; $t.TextAlignment = 'Center'
    [void]$sp.Children.Add($t)
    $d = New-AkariText $Text 14 'Mu'; $d.TextAlignment = 'Center'
    if (-not $Text) { $d.Visibility = 'Collapsed' }
    [void]$sp.Children.Add($d)
    $sp.Tag = $t
    $sp
}

# ---- Recent activity: the last runs (One-click, Guided, Optimize, Downloads, Remove apps), each with its count of
# changes, kept in activity.json next to akari.log (at most 20)
if (-not $AkariActivityPath) { $AkariActivityPath = Join-Path (Split-Path $AkariLogFile) 'activity.json' }
function Get-AkariActivity {
    try { @((Get-Content $AkariActivityPath -Raw -ErrorAction Stop | ConvertFrom-Json) | Where-Object { $_ }) } catch { @() }
}
function Add-AkariActivity([string]$Title, [string]$Where, [int]$Count, [string]$Icon = 'sliders-horizontal') {
    $list = @([pscustomobject]@{ Title = $Title; Where = $Where; Count = $Count; Icon = $Icon; When = (Get-Date).ToString('o') }) + @(Get-AkariActivity | Select-Object -First 19)
    try { New-Item (Split-Path $AkariActivityPath) -ItemType Directory -Force | Out-Null; ConvertTo-Json @($list) -Depth 3 | Set-Content $AkariActivityPath -Encoding UTF8 }
    catch { Write-ErrLog "Could not save the activity: $_" }
}

# when an activity happened, in words: "Just now", "12 minutes ago", "Today 14:05", "Yesterday", or the date. Pure.
function Get-AkariWhenText([datetime]$When, [datetime]$Now = (Get-Date)) {
    $d = $Now - $When
    if ($d.TotalMinutes -lt 1) { return 'Just now' }
    if ($d.TotalMinutes -lt 60) { $m = [int][Math]::Floor($d.TotalMinutes); return "$m minute$(if ($m -ne 1) { 's' }) ago" }
    if ($When.Date -eq $Now.Date) { return 'Today ' + $When.ToString('HH:mm') }
    if ($When.Date -eq $Now.Date.AddDays(-1)) { return 'Yesterday' }
    $When.ToString('d MMM yyyy', [Globalization.CultureInfo]::InvariantCulture)
}

# ---- Home: the update InfoBar, the hero card (logo, headline, One-click and Choose changes, the facts), Get started
# tiles, Quick settings (four AkariOS Tweaks as Settings cards) and Recent activity
$AkariQuickSettings = 'disable-game-dvr', 'gaming-game-mode', 'performance-background-apps-off', 'privacy-ads'
$script:HomeStat = @{}

# a fact of the hero (.facts): the number (Subtitle, right-aligned), its label (Caption, Mu)
function Add-AkariHeroFact($Grid, [string]$Key, [string]$Label) {
    $r = $Grid.RowDefinitions.Count
    [void]$Grid.RowDefinitions.Add([Windows.Controls.RowDefinition]::new())
    $n = New-AkariText ([string][char]0x2014) 20
    $n.TextAlignment = 'Right'; $n.TextWrapping = 'NoWrap'; $n.Margin = [Windows.Thickness]::new(0, 1, 14, 1)
    $l = New-AkariText $Label 12 'Mu'
    $l.LineHeight = 28; $l.TextWrapping = 'NoWrap'; $l.VerticalAlignment = 'Center'
    [Windows.Controls.Grid]::SetRow($n, $r); [Windows.Controls.Grid]::SetRow($l, $r); [Windows.Controls.Grid]::SetColumn($l, 1)
    [void]$Grid.Children.Add($n); [void]$Grid.Children.Add($l)
    $script:HomeStat[$Key] = $n
}

# the hero card (.hero): the soft AccSoft light in its top-right corner, the 76 px logo, "Windows, tuned for games",
# the lead, Start One-click (accent) and Choose changes, the facts on the right behind a Div rule
function New-AkariHero {
    $b = [Windows.Controls.Border]::new()
    $b.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Panel')
    $b.Padding = [Windows.Thickness]::new(24)
    $b.ClipToBounds = $true
    $g = [Windows.Controls.Grid]::new()
    # the corner light: an AccSoft disc faded at its edge by a radial mask (380 px, 80 px past the right, 120 above)
    $c = [Windows.Controls.Canvas]::new(); $c.IsHitTestVisible = $false
    $glow = [Windows.Shapes.Ellipse]::new()
    $glow.Width = 380; $glow.Height = 380
    $glow.SetResourceReference([Windows.Shapes.Shape]::FillProperty, 'AccSoft')
    $m = [Windows.Media.RadialGradientBrush]::new()
    [void]$m.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.Color]::FromArgb(255, 0, 0, 0), 0))
    [void]$m.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.Color]::FromArgb(0, 0, 0, 0), 1))
    $glow.OpacityMask = $m
    [Windows.Controls.Canvas]::SetTop($glow, -144)
    [void]$c.Children.Add($glow)
    $c.Add_SizeChanged({ param($s, $a) [Windows.Controls.Canvas]::SetLeft($s.Children[0], $a.NewSize.Width - 300 + 24) })
    [void]$g.Children.Add($c)
    $dp = [Windows.Controls.DockPanel]::new()
    $logo = New-AkariLogoImage 76
    $logo.Margin = [Windows.Thickness]::new(0, 0, 24, 0); $logo.VerticalAlignment = 'Center'
    [Windows.Controls.DockPanel]::SetDock($logo, 'Left'); [void]$dp.Children.Add($logo)
    # the facts: Tweaks, apps you can remove, changes applied
    $facts = [Windows.Controls.Border]::new()
    $facts.BorderThickness = [Windows.Thickness]::new(1, 0, 0, 0)
    $facts.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Div')
    $facts.Padding = [Windows.Thickness]::new(24, 0, 0, 0); $facts.Margin = [Windows.Thickness]::new(24, 0, 0, 0)
    $facts.VerticalAlignment = 'Center'
    $fg = [Windows.Controls.Grid]::new()
    foreach ($w in 'Auto', 'Auto') { [void]$fg.ColumnDefinitions.Add([Windows.Controls.ColumnDefinition]::new()); $fg.ColumnDefinitions[-1].Width = [Windows.GridLength]::Auto }
    Add-AkariHeroFact $fg 'Tweaks' 'Tweaks'
    Add-AkariHeroFact $fg 'Apps' 'Apps you can remove'
    Add-AkariHeroFact $fg 'Applied' 'Changes applied'
    $facts.Child = $fg
    [Windows.Controls.DockPanel]::SetDock($facts, 'Right'); [void]$dp.Children.Add($facts)
    $script:HeroFacts = $facts
    $tx = [Windows.Controls.StackPanel]::new(); $tx.VerticalAlignment = 'Center'
    [void]$tx.Children.Add((New-AkariText 'Windows, tuned for games' 28))
    [void]$tx.Children.Add((New-AkariText 'Debloat and optimize Windows in one click, or pick every change yourself.' 14 'Mu'))
    $bt = [Windows.Controls.WrapPanel]::new(); $bt.Margin = [Windows.Thickness]::new(0, 16, 0, 0)
    $one = [Windows.Controls.Button]::new()
    $one.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Accent')
    $oc = [Windows.Controls.StackPanel]::new(); $oc.Orientation = 'Horizontal'
    $oi = New-AkariIcon 'zap' 16 'AccT'; $oi.Margin = [Windows.Thickness]::new(0, 0, 8, 0)
    [void]$oc.Children.Add($oi); $ot = [Windows.Controls.TextBlock]::new(); $ot.Text = 'Start One-click'; [void]$oc.Children.Add($ot)
    $one.Content = $oc
    $one.Margin = [Windows.Thickness]::new(0, 0, 8, 0)
    $one.ToolTip = 'The full AkariOS setup in one go, with restarts handled for you'
    $one.Add_Click({ Start-AkariOneClick })
    $choose = [Windows.Controls.Button]::new()
    $choose.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Btn')
    $choose.Content = 'Choose changes'
    $choose.ToolTip = 'Pick the apps and Tweaks yourself, review them, then apply them in one go'
    $choose.Add_Click({ Start-AkariGuided })
    [void]$bt.Children.Add($one); [void]$bt.Children.Add($choose)
    [void]$tx.Children.Add($bt)
    [void]$dp.Children.Add($tx)
    [void]$g.Children.Add($dp)
    $b.Child = $g
    $script:HeroOneClick = $one; $script:HeroChoose = $choose
    $b
}

# a tile (.tile: Get started, the Install AkariOS chooser): the 40 px icon square (48 with -Big), the title, its text,
# a footer line in AccText; -Rec = the recommended one, an Acc stroke
function New-AkariTile([string]$Icon, [string]$Title, [string]$Text, [string]$Foot, [scriptblock]$Click, [switch]$Rec, [switch]$Big) {
    $b = [Windows.Controls.Button]::new()
    $b.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'ModeCard')
    if ($Rec) { $b.SetResourceReference([Windows.Controls.Control]::BorderBrushProperty, 'Acc') }
    if ($Big) { $b.MinHeight = 200; $b.Padding = [Windows.Thickness]::new(20) }
    $dp = [Windows.Controls.DockPanel]::new()
    $f = [Windows.Controls.StackPanel]::new(); $f.Orientation = 'Horizontal'; $f.Margin = [Windows.Thickness]::new(0, 10, 0, 0)
    $ft = New-AkariText $Foot 12 'AccText'
    [void]$f.Children.Add($ft)
    [Windows.Controls.DockPanel]::SetDock($f, 'Bottom'); [void]$dp.Children.Add($f)
    $sp = [Windows.Controls.StackPanel]::new()
    $ic = New-AkariBlob $Icon $(if ($Big) { 48 } else { 40 })
    $ic.HorizontalAlignment = 'Left'; $ic.Margin = [Windows.Thickness]::new(0, 0, 0, 10)
    [void]$sp.Children.Add($ic)
    $tt = if ($Big) { New-AkariText $Title 20 } else { New-AkariText $Title 14 'Tx' 'SemiBold' }
    $tt.Margin = [Windows.Thickness]::new(0, 0, 0, 6)
    [void]$sp.Children.Add($tt)
    [void]$sp.Children.Add((New-AkariText $Text $(if ($Big) { 14 } else { 12 }) 'Mu'))
    [void]$dp.Children.Add($sp)
    $b.Content = $dp
    $b.Margin = [Windows.Thickness]::new(4)
    $b.Add_Click($Click)
    $b
}

# Choose changes / the Guided tile: Install AkariOS on Guided's first step
function Start-AkariGuided {
    if ($script:Cat -ne 'Install AkariOS') { Push-AkariHistory }
    $script:Cat = 'Install AkariOS'; $script:Query = ''
    if ($script:Mode -ne 'Guided' -or $script:Step -ge 3) { Clear-AkariSteps }
    $script:Mode = 'Guided'; $script:Step = 0
    Show-Page
}

$script:HomeView = $null
# ---- Dashboard (ADR 0022): live CPU load with a red line chart, a circular memory gauge, the PC's names and the
# system drive. Windows' own calls (GetSystemTimes, GlobalMemoryStatusEx, GetDiskFreeSpaceEx) through a tiny compiled
# helper (Add-AkariDashType); the chart is plain WPF shapes, the gauge New-AkariLiquidGauge (Cards.ps1).
function Get-AkariDashState {
    Add-AkariDashType $AkariUiDir
    $tb = 1073741824.0
    $cpu = [AkariDash]::CpuTimes()
    $load = 0
    if ($script:DashLastCpu) {
        $di = $cpu[0] - $script:DashLastCpu[0]; $dk = $cpu[1] - $script:DashLastCpu[1]; $du = $cpu[2] - $script:DashLastCpu[2]
        $tot = $dk + $du
        if ($tot -gt 0) { $load = 100.0 * ($tot - $di) / $tot }
    } else {
        $tot = $cpu[1] + $cpu[2]
        if ($tot -gt 0) { $load = 100.0 * ($tot - $cpu[0]) / $tot }
    }
    $script:DashLastCpu = $cpu
    $load = [int][Math]::Round([Math]::Max(0, [Math]::Min(100, $load)))
    $mem = [AkariDash]::Memory()
    $totalGb = $mem[0] / $tb; $usedGb = ($mem[0] - $mem[1]) / $tb
    $ramPct = if ($mem[0] -gt 0) { [int][Math]::Round(100.0 * $usedGb / $totalGb) } else { 0 }
    $proc = 0; try { $proc = @(Get-Process -ErrorAction SilentlyContinue).Count } catch { }
    $disk = [AkariDash]::Disk([IO.Path]::GetPathRoot([Environment]::SystemDirectory))
    $dTotal = $disk[0] / $tb; $dUsed = ($disk[0] - $disk[1]) / $tb; $dFree = $disk[2] / $tb
    $diskPct = if ($dTotal -gt 0) { [int][Math]::Round(100.0 * $dUsed / $dTotal) } else { 0 }
    if (-not $script:DashNames) { $script:DashNames = @{ Os = [AkariDash]::OsName(); Cpu = [AkariDash]::CpuName(); Gpu = [AkariDash]::GpuName() } }
    @{ CpuLoad = $load; RamUsedGb = [Math]::Round($usedGb, 1); RamTotalGb = [Math]::Round($totalGb, 1); RamPercent = $ramPct; Processes = $proc
       Os = $script:DashNames.Os; Cpu = $script:DashNames.Cpu; Gpu = $script:DashNames.Gpu
       DiskUsedGb = [int][Math]::Round($dUsed); DiskFreeGb = [int][Math]::Round($dFree); DiskPercent = $diskPct }
}

# a Dashboard card (.dash card): CardGradient, a Line stroke, 18 px corners, 18 px padding
function New-AkariDashCard {
    $b = [Windows.Controls.Border]::new()
    $b.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'CardGradient')
    $b.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Line')
    $b.BorderThickness = [Windows.Thickness]::new(1); $b.CornerRadius = [Windows.CornerRadius]::new(18); $b.Padding = [Windows.Thickness]::new(18)
    $b.Add_MouseEnter({ param($s, $e) $s.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Acc') })
    $b.Add_MouseLeave({ param($s, $e) $s.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Line') })
    $b
}

function Update-AkariHomeDash {
    $d = $script:Dash
    if (-not $d -or -not $d.CpuText) { return }
    $st = try { Get-AkariDashState } catch { Write-ErrLog "Dashboard: $($_.Exception.Message)"; return }
    $d.CpuText.Text = "$($st.CpuLoad)%"
    $d.ProcText.Text = "$($st.Processes) processes"
    $d.History.Add([double]$st.CpuLoad); if ($d.History.Count -gt 60) { $d.History.RemoveAt(0) }
    $w = $d.Chart.ActualWidth; if ($w -lt 50) { $w = 620 }
    $h = 150.0
    $pts = [Windows.Media.PointCollection]::new()
    $n = $d.History.Count
    for ($i = 0; $i -lt $n; $i++) {
        $x = if ($n -gt 1) { $w * $i / ($n - 1) } else { $w }
        $v = [Math]::Max(0, [Math]::Min(100, [double]$d.History[$i])) / 100.0
        $y = $h - $h * $v * 0.92 - $h * 0.04
        [void]$pts.Add([Windows.Point]::new($x, $y))
    }
    $d.ChartLine.Points = $pts; $d.ChartBack.Points = $pts.Clone()
    $d.RamText.Text = "$($st.RamPercent)%"
    $d.Gauge.Percent = $st.RamPercent
    $d.RamUsedText.Text = [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0:0.0} GB', $st.RamUsedGb)
    $d.RamFreeText.Text = [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0:0.0} GB', $st.RamTotalGb - $st.RamUsedGb)
    $d.RamTotalText.Text = [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0:0.0} GB', $st.RamTotalGb)
    $d.OsText.Text = $st.Os; $d.OsText.ToolTip = $st.Os
    $d.CpuNameText.Text = $st.Cpu; $d.CpuNameText.ToolTip = $st.Cpu
    $d.GpuText.Text = $st.Gpu; $d.GpuText.ToolTip = $st.Gpu
    $d.DiskPctText.Text = "$($st.DiskPercent)% used"
    $d.DiskShare = [Math]::Max(0, [Math]::Min(100, $st.DiskPercent)) / 100.0
    $d.DiskBar.Child.Width = $d.DiskBar.ActualWidth * $d.DiskShare
    $d.DiskUsageText.Text = [string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0} GB used, {1} GB free', $st.DiskUsedGb, $st.DiskFreeGb)
}

function Start-AkariHomeDash {
    if ($AkariReadInline) { return }
    if (-not $script:HomeTimer) {
        $script:HomeTimer = [Windows.Threading.DispatcherTimer]::new()
        $script:HomeTimer.Interval = [TimeSpan]::FromSeconds(1)
        $script:HomeTimer.Add_Tick({ Update-AkariHomeDash })
    }
    $script:HomeTimer.Start()
}

function Show-AkariHome {
    $HomePanel.Children.Clear()
    Set-AkariHeader @('Welcome back') 'Your system at a glance' (New-AkariBarButton 'Optimize now' { Select-AkariPage 'Optimize' } 'Accent')
    if ($script:HomeTimer) { $script:HomeTimer.Stop() }
    $script:Dash = @{ History = [Collections.Generic.List[double]]::new() }
    # the update InfoBar (About.ps1's check), dismissible
    $s = $script:UpdateStatus
    if ($s -and $s.Kind -in 'Available', 'Blocked' -and -not $script:UpdateDismissed) {
        $up = @()
        if ($s.Kind -eq 'Available') { $up += New-AkariBarButton 'Update' { Start-AkariUpdateInstall } }
        $up += New-AkariBarButton "What's new" { Select-AkariPage 'Settings' }
        $ib = New-AkariInfoBar 'Info' "AkariOS $($s.Release.Version) is available" $(if ($s.Kind -eq 'Blocked') { $s.Message } else { '' }) $up -Close
        $ib.Close.Add_Click({ $script:UpdateDismissed = $true })
        [void]$HomePanel.Children.Add($ib.Bar)
    }
    # the drift check's InfoBar (About.ps1): AkariOS settings Windows changed back, dismissible
    if ($script:Drift -and @($script:Drift).Count -and -not $script:DriftDismissed) {
        $n = @($script:Drift).Count
        $db = New-AkariInfoBar 'Warn' "$n AkariOS setting$(if ($n -ne 1) { 's' }) went back to Windows' values" 'Windows changed them back, most likely with an update. Review them and apply them again.' @(
            (New-AkariBarButton 'Review' { Open-AkariDriftReview })) -Close
        $db.Close.Add_Click({ $script:DriftDismissed = $true })
        [void]$HomePanel.Children.Add($db.Bar)
    }
    # Row 1: CPU load + Memory
    $row1 = [Windows.Controls.Grid]::new(); $row1.Margin = [Windows.Thickness]::new(0, 0, 0, 16)
    $c1 = [Windows.Controls.ColumnDefinition]::new(); $c1.Width = [Windows.GridLength]::new(1, 'Star'); [void]$row1.ColumnDefinitions.Add($c1)
    $c2 = [Windows.Controls.ColumnDefinition]::new(); $c2.Width = [Windows.GridLength]::new(308, 'Pixel'); [void]$row1.ColumnDefinitions.Add($c2)
    $cpuCard = New-AkariDashCard; $cpuCard.Margin = [Windows.Thickness]::new(0, 0, 16, 0)
    $csp = [Windows.Controls.StackPanel]::new()
    $cch = [Windows.Controls.Grid]::new()
    $cl = New-AkariText 'CPU load' 15 'Tx' 'SemiBold'; $cl.VerticalAlignment = 'Center'; [void]$cch.Children.Add($cl)
    $script:Dash.CpuText = New-AkariText '0%' 28 'Tx' 'Bold'; $script:Dash.CpuText.HorizontalAlignment = 'Right'; [void]$cch.Children.Add($script:Dash.CpuText)
    [void]$csp.Children.Add($cch)
    $chart = [Windows.Controls.Canvas]::new(); $chart.Height = 150; $chart.Margin = [Windows.Thickness]::new(0, 4, 0, 4); $chart.ClipToBounds = $true
    $back = [Windows.Shapes.Polyline]::new(); $back.SetResourceReference([Windows.Shapes.Shape]::StrokeProperty, 'Acc'); $back.StrokeThickness = 10; $back.Opacity = 0.25
    $back.StrokeStartLineCap = 'Round'; $back.StrokeEndLineCap = 'Round'; $back.StrokeLineJoin = 'Round'
    $line = [Windows.Shapes.Polyline]::new(); $line.SetResourceReference([Windows.Shapes.Shape]::StrokeProperty, 'Acc'); $line.StrokeThickness = 2.5
    $line.StrokeStartLineCap = 'Round'; $line.StrokeEndLineCap = 'Round'; $line.StrokeLineJoin = 'Round'
    [void]$chart.Children.Add($back); [void]$chart.Children.Add($line)
    $script:Dash.Chart = $chart; $script:Dash.ChartBack = $back; $script:Dash.ChartLine = $line
    $chart.Add_SizeChanged({ param($s, $e) Update-AkariHomeDash })
    [void]$csp.Children.Add($chart)
    $script:Dash.ProcText = New-AkariText '' 14 'Mu'; $script:Dash.ProcText.Margin = [Windows.Thickness]::new(0, 2, 0, 0)
    [void]$csp.Children.Add($script:Dash.ProcText)
    $cpuCard.Child = $csp; [void]$row1.Children.Add($cpuCard)
    $memCard = New-AkariDashCard; [Windows.Controls.Grid]::SetColumn($memCard, 1)
    $msp = [Windows.Controls.StackPanel]::new()
    [void]$msp.Children.Add((New-AkariText 'Memory' 15 'Tx' 'SemiBold'))
    $gwrap = [Windows.Controls.Grid]::new(); $gwrap.Width = 160; $gwrap.Height = 160; $gwrap.HorizontalAlignment = 'Center'; $gwrap.Margin = [Windows.Thickness]::new(0, 4, 0, 4)
    $script:Dash.Gauge = New-AkariLiquidGauge 160; [void]$gwrap.Children.Add($script:Dash.Gauge)
    $gt = [Windows.Controls.StackPanel]::new(); $gt.HorizontalAlignment = 'Center'; $gt.VerticalAlignment = 'Center'
    $script:Dash.RamText = New-AkariText '0%' 30 'Tx' 'Bold'; $script:Dash.RamText.HorizontalAlignment = 'Center'; [void]$gt.Children.Add($script:Dash.RamText)
    $rin = New-AkariText 'In use' 12 'Tx' 'SemiBold'; $rin.HorizontalAlignment = 'Center'; [void]$gt.Children.Add($rin)
    [void]$gwrap.Children.Add($gt); [void]$msp.Children.Add($gwrap)
    foreach ($pair in @(@('In use', 'RamUsedText'), @('Free', 'RamFreeText'), @('Total', 'RamTotalText'))) {
        $rg = [Windows.Controls.Grid]::new(); $rg.Margin = [Windows.Thickness]::new(0, 4, 0, 0)
        $rk = [Windows.Controls.ColumnDefinition]::new(); $rk.Width = [Windows.GridLength]::new(1, 'Star'); [void]$rg.ColumnDefinitions.Add($rk)
        $rv = [Windows.Controls.ColumnDefinition]::new(); $rv.Width = [Windows.GridLength]::Auto; [void]$rg.ColumnDefinitions.Add($rv)
        [void]$rg.Children.Add((New-AkariText $pair[0] 14 'Mu'))
        $tv = New-AkariText '' 14 'Tx' 'SemiBold'; [Windows.Controls.Grid]::SetColumn($tv, 1); [void]$rg.Children.Add($tv)
        $script:Dash[$pair[1]] = $tv; [void]$msp.Children.Add($rg)
    }
    $memCard.Child = $msp; [void]$row1.Children.Add($memCard)
    [void]$HomePanel.Children.Add($row1)
    # Row 2: System + Storage C:
    $row2 = [Windows.Controls.Grid]::new()
    $s1 = [Windows.Controls.ColumnDefinition]::new(); $s1.Width = [Windows.GridLength]::new(1, 'Star'); [void]$row2.ColumnDefinitions.Add($s1)
    $s2 = [Windows.Controls.ColumnDefinition]::new(); $s2.Width = [Windows.GridLength]::new(308, 'Pixel'); [void]$row2.ColumnDefinitions.Add($s2)
    $sysCard = New-AkariDashCard; $sysCard.Margin = [Windows.Thickness]::new(0, 0, 16, 0)
    $ssp = [Windows.Controls.StackPanel]::new()
    $sst = New-AkariText 'System' 15 'Tx' 'SemiBold'; $sst.Margin = [Windows.Thickness]::new(0, 0, 0, 4); [void]$ssp.Children.Add($sst)
    foreach ($pair in @(@('Operating system', 'OsText', 4), @('Processor', 'CpuNameText', 8), @('Graphics', 'GpuText', 8))) {
        $rg = [Windows.Controls.Grid]::new(); $rg.Margin = [Windows.Thickness]::new(0, [double]$pair[2], 0, 0)
        $rk = [Windows.Controls.ColumnDefinition]::new(); $rk.Width = [Windows.GridLength]::Auto; [void]$rg.ColumnDefinitions.Add($rk)
        $rv = [Windows.Controls.ColumnDefinition]::new(); $rv.Width = [Windows.GridLength]::new(1, 'Star'); [void]$rg.ColumnDefinitions.Add($rv)
        $kl = New-AkariText $pair[0] 14 'Mu'; $kl.Margin = [Windows.Thickness]::new(0, 0, 12, 0); [void]$rg.Children.Add($kl)
        $tv = New-AkariText '' 14 'Tx' 'SemiBold'; $tv.TextAlignment = 'Right'; $tv.TextWrapping = 'NoWrap'; $tv.TextTrimming = 'CharacterEllipsis'; $tv.HorizontalAlignment = 'Right'
        [Windows.Controls.Grid]::SetColumn($tv, 1); [void]$rg.Children.Add($tv)
        $script:Dash[$pair[1]] = $tv; [void]$ssp.Children.Add($rg)
    }
    $sysCard.Child = $ssp; [void]$row2.Children.Add($sysCard)
    $diskCard = New-AkariDashCard; [Windows.Controls.Grid]::SetColumn($diskCard, 1)
    $dsp = [Windows.Controls.StackPanel]::new()
    $dh = [Windows.Controls.Grid]::new(); $dh.Margin = [Windows.Thickness]::new(0, 0, 0, 4)
    [void]$dh.Children.Add((New-AkariText 'Storage C:' 15 'Tx' 'SemiBold'))
    $script:Dash.DiskPctText = New-AkariText '0%' 14 'Mu' 'SemiBold'; $script:Dash.DiskPctText.HorizontalAlignment = 'Right'; [void]$dh.Children.Add($script:Dash.DiskPctText)
    [void]$dsp.Children.Add($dh)
    $bar = [Windows.Controls.Border]::new(); $bar.Height = 10; $bar.CornerRadius = [Windows.CornerRadius]::new(5); $bar.Margin = [Windows.Thickness]::new(0, 6, 0, 6)
    $bar.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Track')
    $bf = [Windows.Controls.Border]::new(); $bf.CornerRadius = [Windows.CornerRadius]::new(5); $bf.HorizontalAlignment = 'Left'; $bf.Width = 0
    $bf.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Acc')
    $bar.Child = $bf
    $bar.Add_SizeChanged({ param($s, $e) if ($e.WidthChanged) { $s.Child.Width = $e.NewSize.Width * $script:Dash.DiskShare } })
    $script:Dash.DiskBar = $bar; $script:Dash.DiskShare = 0.0; [void]$dsp.Children.Add($bar)
    $script:Dash.DiskUsageText = New-AkariText '' 14 'Mu'; $script:Dash.DiskUsageText.Margin = [Windows.Thickness]::new(0, 4, 0, 0); [void]$dsp.Children.Add($script:Dash.DiskUsageText)
    $diskCard.Child = $dsp; [void]$row2.Children.Add($diskCard)
    [void]$HomePanel.Children.Add($row2)
    # X6: the numbers before the last Run and after its restart (Core\Metrics.ps1)
    $mr = Get-AkariMetricsShown $script:MetricsRecords
    if ($mr) {
        $card = New-AkariDashCard; $card.Margin = [Windows.Thickness]::new(0, 22, 0, 0)
        $st = [Windows.Controls.StackPanel]::new()
        $tt = New-AkariText 'Since AkariOS' 16 'Tx' 'SemiBold'; Set-AkariFont $tt 'Display'
        [void]$st.Children.Add($tt)
        $note = New-AkariText "Before `"$($mr.Name)`" and after its restart. These numbers change from one boot to the next: read them as a rough guide." 12 'Mu'
        $note.Margin = [Windows.Thickness]::new(0, 4, 0, 12)
        [void]$st.Children.Add($note)
        $ug = [Windows.Controls.Primitives.UniformGrid]::new(); $ug.Columns = 2
        foreach ($row in @(Get-AkariMetricsDiff $mr.Metrics['Before'] $mr.Metrics['After'])) {
            $rg = [Windows.Controls.DockPanel]::new(); $rg.Margin = [Windows.Thickness]::new(0, 0, 20, 8)
            $v = New-AkariText $row.Text 14 'AccText' 'SemiBold'
            [Windows.Controls.DockPanel]::SetDock($v, 'Right'); [void]$rg.Children.Add($v)
            [void]$rg.Children.Add((New-AkariText $row.Name 14 'Mu'))
            [void]$ug.Children.Add($rg)
        }
        [void]$st.Children.Add($ug)
        $card.Child = $st
        [void]$HomePanel.Children.Add($card)
    }
    Update-AkariHomeDash
    Start-AkariHomeDash
    Update-AkariHomeWidth $Layer.ActualWidth
}
# a narrow content layer ($Width): the tiles one under the other, then the facts gone (they are on Optimize too)
function Update-AkariHomeWidth([double]$Width) {
    if ($Width -le 0) { return }
    if ($script:HomeTiles) { $script:HomeTiles.Columns = if ($Width -lt 600) { 1 } else { 3 } }
    # Install AkariOS' chooser tiles: one under the other under 600 px too
    if ($script:ChooserTiles) { $script:ChooserTiles.Columns = if ($Width -lt 600) { 1 } else { 2 } }
    if ($script:HeroFacts) { $script:HeroFacts.Visibility = if ($Width -lt 760) { 'Collapsed' } else { 'Visible' } }
}

# $Stats: @{ Tweaks; Apps; Applied }, each a count or $null (a dash: not read)
function Set-AkariHomeStats($Stats) {
    foreach ($k in @($Stats.Keys)) {
        if (-not $script:HomeStat[$k]) { continue }
        if ($null -eq $Stats[$k]) { $script:HomeStat[$k].Text = [string][char]0x2014 } else { Start-AkariCount $script:HomeStat[$k] ([int]$Stats[$k]) }
    }
}

# the stats, read once and again after a change: Tweaks = the Catalogue's; apps you can remove = the Store apps on the
# PC outside the keep-list; changes applied = what Export would save (Get-AkariExportItems), read in a quiet runspace
$script:StatsJob = $null; $script:StatsFresh = $false; $script:StatsLast = @{}
function Start-AkariHomeStats {
    $cat = @((Get-AkariCatalogueOf $script:Tweaks).Tweaks)
    Set-AkariHomeStats @{ Tweaks = $cat.Count; Apps = $script:StatsLast.Apps; Applied = $script:StatsLast.Applied }
    if ($script:StatsJob -or $script:StatsFresh) { return }
    $script:StatsFresh = $true
    $q = { param($s) "'" + ([string]$s -replace "'", "''") + "'" }
    # the files the job needs, not the whole loader again (a script block must not cross runspaces)
    $shared = [hashtable]::Synchronized(@{
        Groups  = @($script:Groups | ForEach-Object { $_.Source } | Select-Object -Unique)
        Sources = @($cat | Where-Object { $_.Kind -in 'Toggle', 'Choice' -and $_.Section -ne 'Tools' } | ForEach-Object { $_.Source })
    })
    # its log stays quiet, and it runs below normal priority: a minute of reads that must not slow the window
    $code = @"
[Threading.Thread]::CurrentThread.Priority = 'BelowNormal'
`$root = $(& $q "$Root\Tweaks")
`$groups = @(foreach (`$s in `$AkariShared.Groups) { try { Import-AkariTweakFile -Path `$s -TweaksRoot `$root } catch { } })
try { `$AkariShared.Apps = @(Get-AkariAppxInstalled | Where-Object { `$e = Resolve-AkariEntry `$groups "appx/`$_"; `$e -and -not `$e.Keep }).Count } catch { }
`$tweaks = @(foreach (`$s in `$AkariShared.Sources) { try { Import-AkariTweakFile -Path `$s -TweaksRoot `$root } catch { } })
try { `$AkariShared.Applied = @(Get-AkariExportItems `$tweaks).Count } catch { }
"@
    $job = Start-AkariJob $code ([System.Collections.Concurrent.ConcurrentQueue[string]]::new()) "$Root\Core" $shared
    $script:StatsJob = $job
    $tm = [Windows.Threading.DispatcherTimer]::new()
    $tm.Interval = [TimeSpan]::FromMilliseconds(300)
    $tm.Tag = $job
    $tm.Add_Tick({
        param($s, $a)
        $j = $s.Tag
        Complete-AkariHomeStats $j.Shared
        if (-not $j.Handle.IsCompleted) { return }
        $s.Stop()
        try { [void]$j.Ps.EndInvoke($j.Handle) } catch { Write-ErrLog "Home stats: $_" }
        $j.Ps.Dispose(); $j.Rs.Dispose()
        $script:StatsJob = $null
        Complete-AkariHomeStats $j.Shared
    })
    $tm.Start()
}
function Complete-AkariHomeStats($Shared) {
    foreach ($k in 'Apps', 'Applied') { if ($null -ne $Shared.$k -and $script:StatsLast.$k -ne $Shared.$k) { $script:StatsLast[$k] = $Shared.$k; Set-AkariHomeStats @{ $k = $Shared.$k } } }
}
