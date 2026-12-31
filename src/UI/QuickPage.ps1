# The Quick toggles page: the Toggles people reach for most, in list panels (UI\QuickToggles.psd1, shared with the native
# app). A row is the Catalogue's card of that Tweak in a compact look: its switch goes through Invoke-AkariCatalogueChange,
# so a change acts, queues, asks and waits for Safe Mode exactly as on its own page. Home shows four of them. Dot-sourced
# by Akari.ps1 after UI\CataloguePage.ps1; the pure helpers come first.

# the panels with this PC's Toggles: @{ Name; Icon; Column; Tweaks }, an empty panel left out. Pure.
function Get-AkariQuickGroups($Groups, $Tweaks) {
    $index = @{}
    foreach ($t in $Tweaks) { if ($t) { $index[[string]$t.Id] = $t } }
    foreach ($g in $Groups) {
        $list = @($g.Tweaks | ForEach-Object { $index[[string]$_] } | Where-Object { $_ -and $_.Kind -eq 'Toggle' })
        if ($list.Count) { @{ Name = [string]$g.Name; Icon = [string]$g.Icon; Column = [int]$g.Column; Tweaks = $list } }
    }
}

# "2 of 6 on" from the cards' States. Pure.
function Get-AkariQuickCount($States) {
    $s = @($States)
    "$(@($s | Where-Object { $_ -eq 'Optimized' }).Count) of $($s.Count) on"
}

# whether a row says its State: only when the switch can't (a custom value, one that can't be read), never while busy. Pure.
function Test-AkariQuickState([string]$State, [string]$Busy, [bool]$Pending, [string]$ErrorText) {
    if ($ErrorText -or $Pending) { return $true }
    -not $Busy -and $State -in 'Custom', 'Unknown'
}

# ---- rows

$script:QuickPanels = @()   # @{ Count (the TextBlock); Ids; On } of the page shown
$script:QuickTotal = $null  # the page's own count
$script:QuickGrid = $null

# a Tweak's quick row, kept with its card: @{ Row; Control; State; Pill }
function Get-AkariQuickRow($t) {
    $e = Get-AkariCatalogueCard $t
    if ($e.Quick) { return $e }
    $row = [Windows.Controls.Border]::new()
    $row.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'ListRow')
    $row.Padding = [Windows.Thickness]::new(16, 13, 16, 13)
    $row.Tag = $t.Id
    $dp = [Windows.Controls.DockPanel]::new()
    $end = [Windows.Controls.StackPanel]::new(); $end.Orientation = 'Horizontal'; $end.VerticalAlignment = 'Center'
    $end.Margin = [Windows.Thickness]::new(12, 0, 0, 0)
    $pill = New-AkariPill
    [void]$end.Children.Add($pill)
    $sw = [Windows.Controls.Primitives.ToggleButton]::new()
    $sw.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'CatSwitch')
    $sw.Tag = $t.Id; $sw.VerticalAlignment = 'Center'
    [Windows.Automation.AutomationProperties]::SetName($sw, $t.Name)
    $sw.Add_Click({ param($s, $a) $x = $script:CatCards[[string]$s.Tag]; if ($x) { Invoke-AkariCatalogueChange ([string]$s.Tag) (Get-AkariToggleMode $x.Tweak ($s.IsChecked -eq $true)) $null } })
    [void]$end.Children.Add($sw)
    [Windows.Controls.DockPanel]::SetDock($end, 'Right'); [void]$dp.Children.Add($end)
    $tx = [Windows.Controls.StackPanel]::new(); $tx.VerticalAlignment = 'Center'
    # the name opens the Tweak's own card, as a search suggestion does
    $name = [Windows.Controls.Button]::new()
    $name.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Link')
    $name.SetResourceReference([Windows.Controls.Control]::ForegroundProperty, 'Tx')
    $name.FontWeight = 'SemiBold'; $name.FontSize = 14; Set-AkariFont $name 'Display'; $name.Content = $t.Name; $name.Tag = $t.Id; $name.HorizontalAlignment = 'Left'
    $name.ToolTip = 'Open this tweak''s own card'
    $name.Add_Click({ param($s, $a) Open-AkariSuggestion ([string]$s.Tag) })
    [void]$tx.Children.Add($name)
    [void]$tx.Children.Add((New-AkariText ([string]$t.Description) 12 'Mu'))
    # part of the AkariOS setup, its Risk, a restart, Safe Mode
    $marks = [Windows.Controls.WrapPanel]::new(); $marks.Margin = [Windows.Thickness]::new(0, 8, 0, 0)
    if ($t.AkariOS) { [void]$marks.Children.Add((New-AkariMarkText 'star' 'AkariOS' 'AccText' 'Part of the AkariOS setup')) }
    if ($t.Risk -in 'Caution', 'Advanced') { [void]$marks.Children.Add((New-AkariBadge $t.Risk)) }
    if ($t.Reboot) { [void]$marks.Children.Add((New-AkariMarkText 'rotate-cw' 'Restart' 'Mu' 'Restart required')) }
    if ($t.SafeMode) { [void]$marks.Children.Add((New-AkariMarkText 'shield' 'Safe Mode' 'Mu' 'Runs in Safe Mode: Akari restarts into it and back')) }
    if ($marks.Children.Count) { [void]$tx.Children.Add($marks) }
    $st = New-AkariText '' 12 'Ter'
    [void]$tx.Children.Add($st)
    [void]$dp.Children.Add($tx)
    $row.Child = $dp
    $e.Quick = @{ Row = $row; Control = $sw; State = $st; Pill = $pill }
    $e
}

# the row after a change of its card (Set-AkariCatalogueCard calls it)
function Set-AkariQuickRow($e) {
    $q = $e.Quick
    $pending = $script:SafePending.ContainsKey($e.Tweak.Id)
    $q.Control.IsChecked = $e.Control.IsChecked
    $q.Control.IsEnabled = $e.Control.IsEnabled
    $q.State.Text = $e.StateText.Text
    Set-AkariPill $q.Pill $e.PillKind
    $q.State.SetResourceReference([Windows.Controls.TextBlock]::ForegroundProperty, $(if ($e.Error) { 'Bad' } elseif ($pending) { 'Warn' } else { 'Ter' }))
    $q.State.Visibility = if (Test-AkariQuickState $e.State $e.Busy $pending $e.Error) { 'Visible' } else { 'Collapsed' }
    foreach ($p in $script:QuickPanels) { if ($e.Tweak.Id -in $p.Ids) { Set-AkariQuickCount $p } }
}

function Set-AkariQuickCount($Panel) {
    $on = 0
    foreach ($id in $Panel.Ids) { $c = $script:CatCards[$id]; if ($c -and (Get-AkariToggleOn $c.Tweak $c.State)) { $on++ } }
    $Panel.On = $on
    $Panel.Count.Text = "$on of $(@($Panel.Ids).Count) on"
    if ($script:QuickTotal) {
        $sum = 0; $all = 0
        foreach ($p in $script:QuickPanels) { $sum += $p.On; $all += @($p.Ids).Count }
        $script:QuickTotal.Text = "$sum of $all on"
    }
}

# a Tweak's row into a list panel, taken out of the page it was on first
function Add-AkariQuickRow($Panel, $t) {
    $e = Get-AkariQuickRow $t
    if ($e.Quick.Row.Parent) { $e.Quick.Row.Parent.Children.Remove($e.Quick.Row) }
    Add-AkariListRow $Panel $e.Quick.Row -Hover
    Set-AkariCatalogueCard $e
}

# ---- the page

$script:QuickData = @((Import-PowerShellDataFile "$Root\UI\QuickToggles.psd1").Groups)

function Show-AkariQuick {
    $tweaks = (Get-AkariCatalogueOf $script:Tweaks).Tweaks
    $refresh = New-AkariAppsButton 'Refresh' 'Read the current state of these tweaks again' { Start-AkariQuickStates } 'arrow-clockwise'
    $refresh.Margin = [Windows.Thickness]::new(0)
    Set-AkariHeader @('Quick toggles') 'The switches people reach for most. Each one acts right away, and you can switch it back the same way.'
    $script:QuickPanels = @()
    # how many are on in all, Refresh
    $bar = [Windows.Controls.DockPanel]::new(); $bar.Margin = [Windows.Thickness]::new(0, 0, 0, 16)
    [Windows.Controls.DockPanel]::SetDock($refresh, 'Right'); [void]$bar.Children.Add($refresh)
    $tot = [Windows.Controls.Border]::new()
    $tot.CornerRadius = [Windows.CornerRadius]::new(10); $tot.BorderThickness = [Windows.Thickness]::new(1); $tot.Padding = [Windows.Thickness]::new(12, 7, 12, 7)
    $tot.HorizontalAlignment = 'Left'; $tot.VerticalAlignment = 'Center'
    $tot.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'S1')
    $tot.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Line')
    $script:QuickTotal = New-AkariText '' 14 'Tx' 'SemiBold'
    $tot.Child = $script:QuickTotal
    [void]$bar.Children.Add($tot)
    [void]$StepBody.Children.Add($bar)
    $grid = [Windows.Controls.Grid]::new()
    foreach ($i in 0, 1) {
        $c = [Windows.Controls.ColumnDefinition]::new(); [void]$grid.ColumnDefinitions.Add($c)
        $r = [Windows.Controls.RowDefinition]::new(); $r.Height = [Windows.GridLength]::Auto; [void]$grid.RowDefinitions.Add($r)
    }
    $cols = @([Windows.Controls.StackPanel]::new(), [Windows.Controls.StackPanel]::new())
    foreach ($c in $cols) { [void]$grid.Children.Add($c) }
    foreach ($g in @(Get-AkariQuickGroups $script:QuickData $tweaks)) {
        $p = New-AkariListPanel '' $g.Name
        $p.Card.Margin = [Windows.Thickness]::new(0, 0, 0, 16)
        $p.Head.Padding = [Windows.Thickness]::new(16, 13, 16, 13)
        $tt = $p.Head.Child.Children[0].Children[0]; $tt.FontSize = 15; Set-AkariFont $tt 'Display'
        # the head: the tinted icon square, the name, how many are on
        $blob = New-AkariBlob $(if ($g.Name -eq 'Gaming') { 'gamepad-2' } else { $g.Icon }) 38; $blob.Margin = [Windows.Thickness]::new(0, 0, 12, 0)
        [Windows.Controls.DockPanel]::SetDock($blob, 'Left')
        $count = New-AkariText '' 12 'AccText' 'SemiBold'
        $cb = New-AkariCountBadge $count
        [Windows.Controls.DockPanel]::SetDock($cb, 'Right')
        $p.Head.Child.Children.Insert(0, $cb)
        $p.Head.Child.Children.Insert(0, $blob)
        $panel = @{ Count = $count; Ids = @($g.Tweaks | ForEach-Object { $_.Id }); On = 0 }
        foreach ($t in $g.Tweaks) { Add-AkariQuickRow $p $t }
        $script:QuickPanels += $panel
        Set-AkariQuickCount $panel
        [void]$cols[$g.Column].Children.Add($p.Card)
    }
    $grid.Tag = @{ Left = $cols[0]; Right = $cols[1] }
    $script:QuickGrid = $grid
    Set-AkariQuickColumns ($Layer.ActualWidth -gt 0 -and $Layer.ActualWidth -lt 800)
    $grid.Add_SizeChanged({ param($s, $e) if ($e.WidthChanged) { Set-AkariQuickColumns ($s.ActualWidth -lt 728) } })
    [void]$StepBody.Children.Add($grid)
    if ($script:PageMoved) { Start-AkariQuickStates }
}

# the right column beside the left one, or under it when narrow
function Set-AkariQuickColumns([bool]$Narrow) {
    $g = $script:QuickGrid
    $t = $g.Tag
    $g.ColumnDefinitions[1].Width = if ($Narrow) { [Windows.GridLength]::new(0) } else { [Windows.GridLength]::new(1, 'Star') }
    [Windows.Controls.Grid]::SetColumn($t.Right, $(if ($Narrow) { 0 } else { 1 }))
    [Windows.Controls.Grid]::SetRow($t.Right, $(if ($Narrow) { 1 } else { 0 }))
    $t.Left.Margin = [Windows.Thickness]::new(0, 0, $(if ($Narrow) { 0 } else { 8 }), 0)
    $t.Right.Margin = [Windows.Thickness]::new($(if ($Narrow) { 0 } else { 8 }), 0, 0, 0)
}

function Start-AkariQuickStates {
    $list = @($script:QuickPanels | ForEach-Object { $_.Ids } | ForEach-Object { $script:CatCards[$_] } | Where-Object { $_ -and -not $_.Busy } | ForEach-Object { $_.Tweak })
    if ($list.Count) { Start-AkariCatalogueStates $list }
}
