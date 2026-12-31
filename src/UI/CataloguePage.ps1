# Catalogue pages (Optimize's sections, ADR 0005; the prototype's section pages): Settings cards whose controls act right away. Pages, search and the
# waiting list come from UI\Catalogue.ps1. States are read in the background when a page opens; changes queue and run
# one at a time in the background job; Safe Mode changes wait in a bar for one restart; Explorer and PC restarts are
# collected in a bar. Dot-sourced by Akari.ps1 after UI\Rows.ps1.

# id -> card: @{ Tweak; Card; Control; StateText; State; Current; Busy ('' / Reading / Waiting / Running); Error; Muted }
$script:CatCards = @{}
# changes waiting for the job: @{ Id; Mode; Value }
$script:CatQueue = [Collections.Generic.List[object]]::new()
# Safe Mode changes waiting for "Restart and apply": id -> Apply / Revert
$script:SafePending = @{}
# ids of applied changes that need Explorer restarted / a PC restart
$script:CatExplorer = [Collections.Generic.HashSet[string]]::new()
$script:CatReboot = [Collections.Generic.HashSet[string]]::new()

# ---- cards

function New-AkariCatalogueCard($t) {
    $e = @{ Tweak = $t; State = 'Unknown'; Current = $null; Busy = ''; Error = ''; Muted = $false; Done = $false }
    # the control (the prototype's control()): a ToggleSwitch for a Toggle, a ComboBox with "Recommended" and "Windows
    # default" beside those options for a Choice, Run / Open for an Action
    switch ($t.Kind) {
        'Toggle' {
            $ctl = [Windows.Controls.Primitives.ToggleButton]::new()
            $ctl.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'CatSwitch')
            $ctl.Add_Click({
                param($s, $a)
                $x = $script:CatCards[[string]$s.Tag]
                if ($x) { Invoke-AkariCatalogueChange ([string]$s.Tag) (Get-AkariToggleMode $x.Tweak ($s.IsChecked -eq $true)) $null }
            })
        }
        'Choice' {
            $ctl = [Windows.Controls.ComboBox]::new()
            $ctl.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Combo')
            $ctl.MinWidth = 200
            $def = Resolve-AkariDefault $t.Default
            foreach ($c in $t.Choices) {
                $it = [Windows.Controls.ComboBoxItem]::new()
                $label = if ($c.Label) { $c.Label } else { "$($c.Value)" }
                # the drop-down says Recommended / Windows default on the right of the row (the ComboItem template shows
                # the item's Uid there); the closed box shows the value alone
                if (Test-AkariRegMatch $c.Value $t.Recommended) { $it.Uid = 'Recommended' }
                elseif (Test-AkariRegMatch $c.Value $def) { $it.Uid = 'Windows default' }
                $it.Content = $label
                $it.Tag = $c.Value
                [void]$ctl.Items.Add($it)
            }
            $ctl.Add_SelectionChanged({
                param($s, $a)
                $e = $script:CatCards[[string]$s.Tag]
                if ($e.Muted -or -not $s.SelectedItem) { return }
                $v = $s.SelectedItem.Tag
                $t = $e.Tweak
                if (Test-AkariRegMatch $v (Resolve-AkariDefault $t.Default)) { Invoke-AkariCatalogueChange $t.Id 'Revert' $null }
                elseif (Test-AkariRegMatch $v $t.Recommended) { Invoke-AkariCatalogueChange $t.Id 'Apply' $null }
                else { Invoke-AkariCatalogueChange $t.Id 'Apply' $v }
            })
        }
        default {
            $ctl = [Windows.Controls.Button]::new()
            $ctl.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Btn')
            $ctl.Content = $t.Button
            $ctl.MinWidth = 80
            $ctl.Add_Click({ param($s, $a) Invoke-AkariCatalogueChange ([string]$s.Tag) 'Apply' $null })
        }
    }
    $ctl.Tag = $t.Id
    $ctl.VerticalAlignment = 'Center'
    # the card (the native TweakCard): the Category's icon, the name and the info button; the description, the id; the
    # control on a row of its own; the pill, the badges and the marks; the State line
    $card = [Windows.Controls.Border]::new()
    $card.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'HoverCard')
    $card.MinHeight = 140
    $card.Tag = $t.Id
    $sp = [Windows.Controls.StackPanel]::new()
    $top = [Windows.Controls.DockPanel]::new()
    $ic = New-AkariIcon (Get-AkariCategoryIcon $t.Category) 20 'Tx'
    $ic.Margin = [Windows.Thickness]::new(0, 2, 12, 0); $ic.VerticalAlignment = 'Top'
    [Windows.Controls.DockPanel]::SetDock($ic, 'Left'); [void]$top.Children.Add($ic)
    # what it changes, and Undo (Core\Originals.ps1): Toggles and Choices
    if ($t.Kind -ne 'Action') {
        $info = New-AkariDetailsButton $t.Id
        $info.VerticalAlignment = 'Top'; $info.Margin = [Windows.Thickness]::new(8, 0, 0, 0)
        [Windows.Controls.DockPanel]::SetDock($info, 'Right'); [void]$top.Children.Add($info)
    }
    $name = New-AkariText $t.Name 15 'Tx' 'SemiBold'
    Set-AkariFont $name 'Display'; $name.VerticalAlignment = 'Center'
    [void]$top.Children.Add($name)
    [void]$sp.Children.Add($top)
    if ($t.Description) { $d = New-AkariText $t.Description 13 'Mu'; $d.Margin = [Windows.Thickness]::new(0, 8, 0, 0); [void]$sp.Children.Add($d) }
    $id = New-AkariText $t.Id 12 'Ter'
    Set-AkariFont $id 'Mono'; $id.Margin = [Windows.Thickness]::new(0, 4, 0, 0)
    [void]$sp.Children.Add($id)
    $act = [Windows.Controls.Grid]::new(); $act.Margin = [Windows.Thickness]::new(0, 10, 0, 0)
    if ($t.Kind -eq 'Choice') { $ctl.MinWidth = 0; $ctl.HorizontalAlignment = 'Stretch' }
    else { $ctl.HorizontalAlignment = 'Left' }
    if ($t.Kind -eq 'Action') { $ctl.MinHeight = 34; $ctl.Padding = [Windows.Thickness]::new(14, 5, 14, 5) }
    [void]$act.Children.Add($ctl)
    $ring = [Windows.Controls.StackPanel]::new(); $ring.Orientation = 'Horizontal'; $ring.Visibility = 'Collapsed'; $ring.HorizontalAlignment = 'Left'
    [void]$ring.Children.Add((New-AkariRing 16))
    $rt = New-AkariText 'Running' 12 'Mu'; $rt.Margin = [Windows.Thickness]::new(8, 0, 0, 0); $rt.VerticalAlignment = 'Center'
    [void]$ring.Children.Add($rt)
    [void]$act.Children.Add($ring)
    [void]$sp.Children.Add($act)
    $foot = [Windows.Controls.WrapPanel]::new(); $foot.Margin = [Windows.Thickness]::new(0, 10, 0, 0)
    $e.Pill = New-AkariPill
    $e.PillKind = ''
    [void]$foot.Children.Add($e.Pill)
    [void]$foot.Children.Add((New-AkariBadges $t))
    if ($t.Reboot) { [void]$foot.Children.Add((New-AkariMarkText 'rotate-cw' 'Restart' 'Mu' 'Restart required')) }
    if ($t.SafeMode) { [void]$foot.Children.Add((New-AkariMarkText 'shield' 'Safe Mode' 'Mu' 'Runs in Safe Mode: Akari restarts into it and back')) }
    [void]$sp.Children.Add($foot)
    # the State line: reading, waiting, running, failed, waiting for Safe Mode (empty at rest)
    $e.StateText = New-AkariText '' 12 'Ter'
    $e.StateText.Margin = [Windows.Thickness]::new(0, 6, 0, 0)
    [void]$sp.Children.Add($e.StateText)
    $card.Child = $sp
    $e.Card = $card; $e.Control = $ctl; $e.Ring = $ring; $e.Name = $name
    $e
}

# the details button of a card or row (the native card's): an info icon, What it changes
function New-AkariDetailsButton([string]$Id) {
    $b = [Windows.Controls.Button]::new()
    $b.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'IconButton')
    $b.VerticalAlignment = 'Center'
    $b.Content = New-AkariIcon 'info' 14 'Mu'
    $b.ToolTip = 'What it changes'
    [Windows.Automation.AutomationProperties]::SetName($b, 'What it changes')
    $b.Tag = $Id
    $b.Add_Click({ param($s, $a) Show-AkariTweakDetails ([string]$s.Tag) })
    $b
}

# the job's step for Undo (Start-AkariCatalogueNext)
$script:CatUndoCode = @'
try {
    Invoke-AkariOriginalUndo $t.Id
    Write-Log "Reverted: $($t.Name) (as it was before AkariOS)"
    $AkariShared.Outcome = New-AkariOutcome $t.Id 'Revert' 'Reverted' $t.Reboot 'as it was before AkariOS'
} catch {
    Write-Log "Failed: $($t.Name): $($_.Exception.Message)"
    $AkariShared.Outcome = New-AkariOutcome $t.Id 'Revert' 'Failed' $false $_.Exception.Message
}
'@

# ---- "What it changes" and Undo for one Tweak (the native TweakDetails, Core\Originals.ps1)

# (pure) the line above the values when Undo can put them back
function Get-AkariUndoLine($When) {
    if ($When -is [datetime] -and $When -gt [datetime]::MinValue) { "Undo puts back the values this PC had before AkariOS first changed it, on $($When.ToShortDateString())." }
    else { 'Undo puts back the values this PC had before AkariOS first changed it.' }
}

# the dialog's body: the id, the Undo line, the note, then each value: Now, Optimized, Windows default, Before AkariOS
function New-AkariDetailsBody($Details) {
    $sv = [Windows.Controls.ScrollViewer]::new()
    $sv.MaxHeight = 420; $sv.VerticalScrollBarVisibility = 'Auto'; $sv.HorizontalScrollBarVisibility = 'Disabled'
    $sp = [Windows.Controls.StackPanel]::new()
    $id = New-AkariText $Details.Id 12 'Ter'
    Set-AkariFont $id Mono
    [void]$sp.Children.Add($id)
    if ($Details.UndoWhen) { $u = New-AkariText (Get-AkariUndoLine $Details.UndoWhen) 14; $u.TextWrapping = 'Wrap'; $u.Margin = [Windows.Thickness]::new(0, 8, 0, 0); [void]$sp.Children.Add($u) }
    if ($Details.Note) { $n = New-AkariText $Details.Note 14 'Mu'; $n.TextWrapping = 'Wrap'; $n.Margin = [Windows.Thickness]::new(0, 8, 0, 0); [void]$sp.Children.Add($n) }
    $applied = if ($Details.IsChoice) { 'Recommended' } else { 'Optimized' }
    foreach ($r in @($Details.Rows)) {
        $box = [Windows.Controls.Border]::new()
        $box.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Panel')
        $box.Padding = [Windows.Thickness]::new(12); $box.Margin = [Windows.Thickness]::new(0, 8, 0, 0)
        $in = [Windows.Controls.StackPanel]::new()
        $name = New-AkariText $r.Name 14 'Tx' 'SemiBold'; $name.TextWrapping = 'Wrap'
        [void]$in.Children.Add($name)
        $path = New-AkariText $r.Path 11 'Ter'; $path.TextWrapping = 'Wrap'
        Set-AkariFont $path Mono
        [void]$in.Children.Add($path)
        $g = [Windows.Controls.Grid]::new(); $g.Margin = [Windows.Thickness]::new(0, 8, 0, 0)
        $cols = @(@('Now', $r.Now), @($applied, $r.Applied), @('Windows default', $r.Default))
        if ($null -ne $r.Before) { $cols += , @('Before AkariOS', $r.Before) }
        for ($i = 0; $i -lt 4; $i++) { [void]$g.ColumnDefinitions.Add([Windows.Controls.ColumnDefinition]::new()) }
        for ($i = 0; $i -lt $cols.Count; $i++) {
            $c = [Windows.Controls.StackPanel]::new(); $c.Margin = [Windows.Thickness]::new(0, 0, 12, 0)
            [void]$c.Children.Add((New-AkariText $cols[$i][0] 12 'Mu'))
            $v = New-AkariText ([string]$cols[$i][1]) 14; $v.TextWrapping = 'Wrap'
            [void]$c.Children.Add($v)
            [Windows.Controls.Grid]::SetColumn($c, $i)
            [void]$g.Children.Add($c)
        }
        [void]$in.Children.Add($g)
        $box.Child = $in
        [void]$sp.Children.Add($box)
    }
    $sv.Content = $sp
    $sv
}

# a card's details button: the values read now (a few registry reads), then the dialog; Undo queues as any change
function Show-AkariTweakDetails([string]$Id) {
    $e = $script:CatCards[$Id]
    if (-not $e) { return }
    $d = Get-AkariTweakDetails $e.Tweak
    $buttons = if ($d.UndoWhen -and -not $e.Busy) { @('Close', 'Undo my change') } else { @('Close') }
    try { $r = Invoke-AkariDialog (New-AkariDialog '' 'What it changes' $buttons 'None' -Content (New-AkariDetailsBody $d) -Width 640) }
    catch { Write-ErrLog "Dialog: $($_.Exception.Message)"; return }
    if ($r -eq 'Undo my change') { Invoke-AkariCatalogueUndo $Id }
}

# the values from before AkariOS first changed the Tweak, queued as any change (a restore point first)
function Invoke-AkariCatalogueUndo([string]$Id) {
    $e = $script:CatCards[$Id]
    if (-not $e -or $e.Busy) { return }
    $e.Error = ''
    $e.Busy = 'Waiting'
    Set-AkariCatalogueCard $e
    $script:CatQueue.Add(@{ Id = $Id; Mode = 'Revert'; Value = $null; Kind = 'Undo' })
    Start-AkariCatalogueNext
}

# a card's name and description with $Query highlighted (the prototype's <mark>: AccText, SemiBold), or plain
function Set-AkariCardHighlight($e, [string]$Query) {
    $tb = $e.Name
    $tb.Inlines.Clear()
    $name = [string]$e.Tweak.Name
    if (-not $Query) { [void]$tb.Inlines.Add([Windows.Documents.Run]::new($name)); return }
    $parts = [regex]::Split($name, '(' + [regex]::Escape($Query) + ')', 'IgnoreCase')
    foreach ($p in $parts) {
        if (-not $p) { continue }
        $r = [Windows.Documents.Run]::new($p)
        if ($p -ieq $Query) { $r.FontWeight = 'SemiBold'; $r.SetResourceReference([Windows.Documents.TextElement]::ForegroundProperty, 'AccText') }
        [void]$tb.Inlines.Add($r)
    }
}

# the card's State line and control after a change of State, Busy, Error or the waiting list. An Action shows its
# ring while it runs, then Done (the prototype's runAction)
function Set-AkariCatalogueCard($e) {
    $t = $e.Tweak
    $pending = $script:SafePending.ContainsKey($t.Id)
    if ($e.Error) {
        $e.StateText.Text = "Failed: $($e.Error)"
        $e.StateText.SetResourceReference([Windows.Controls.TextBlock]::ForegroundProperty, 'Bad')
    } else {
        $e.StateText.Text = Get-AkariCatalogueStateText $t $e.State $e.Busy $pending
        # at rest the switch or combobox says it all: only Custom / Unknown, and the busy states, keep a line
        if (-not $e.Busy -and -not $pending -and $e.State -in 'Optimized', 'Default') { $e.StateText.Text = '' }
        $e.StateText.SetResourceReference([Windows.Controls.TextBlock]::ForegroundProperty, $(if ($pending) { 'Warn' } else { 'Ter' }))
    }
    # the pill says where it stands at rest; the State line then only for what it can't (Custom's line goes)
    $e.PillKind = Get-AkariSettingPill $t $e.State $e.Busy $pending $e.Error
    Set-AkariPill $e.Pill $e.PillKind
    if ($e.PillKind) { $e.StateText.Text = '' }
    $e.StateText.Visibility = if ($e.StateText.Text) { 'Visible' } else { 'Collapsed' }
    $e.Control.IsEnabled = -not $e.Busy
    $running = ($e.Busy -eq 'Running' -and $t.Kind -eq 'Action')
    $e.Ring.Visibility = if ($running) { 'Visible' } else { 'Collapsed' }
    $e.Control.Visibility = if ($running) { 'Hidden' } else { 'Visible' }
    if ($t.Kind -eq 'Action') {
        if ($e.Done -and -not $e.Busy) {
            $c = [Windows.Controls.StackPanel]::new(); $c.Orientation = 'Horizontal'
            $i = New-AkariIcon 'circle-check' 16 'Ok'; $i.Margin = [Windows.Thickness]::new(0, 0, 6, 0)
            [void]$c.Children.Add($i); [void]$c.Children.Add((New-AkariText 'Done' 14 'Ok'))
            $e.Control.Content = $c
        } else { $e.Control.Content = $t.Button }
    }
    $e.Muted = $true
    try {
        switch ($t.Kind) {
            'Toggle' {
                if ($pending) {
                    $p = $script:SafePending[$t.Id]
                    $onMode = if (Test-AkariVisualEffectToggle $t) { Get-AkariToggleMode $t $true } else { 'Apply' }
                    $e.Control.IsChecked = ($p.Mode -eq $onMode)
                }
                elseif ($e.State -in 'Optimized', 'Default') { $e.Control.IsChecked = Get-AkariToggleOn $t $e.State }
                else { $e.Control.IsChecked = $null }
            }
            'Choice' {
                # waiting for Safe Mode: the value it will get, else the current one
                $show = $e.Current
                if ($pending) {
                    $p = $script:SafePending[$t.Id]
                    $show = if ($null -ne $p.Value) { $p.Value } elseif ($p.Mode -eq 'Apply') { $t.Recommended } else { Resolve-AkariDefault $t.Default }
                }
                $it = if ($null -ne $show) { $e.Control.Items | Where-Object { Test-AkariRegMatch $_.Tag $show } | Select-Object -First 1 }
                if ($it) { $e.Control.SelectedItem = $it } else { $e.Control.SelectedIndex = -1 }
            }
        }
    } finally { $e.Muted = $false }
    # its row on the Quick toggles page (UI\QuickPage.ps1), its page's Apply recommended
    if ($e.Quick) { Set-AkariQuickRow $e }
    if ($e.Section) { Update-AkariSettingSection $e.Section }
    if ($script:PresetTiles.Count -and $t.Category -eq 'Power plan') { Update-AkariPowerPresets }
}

# a cached card into $Panel (a card grid: Update-AkariCardGrid lays it out), taken out of the page it was on first
function Add-AkariCard($Panel, $e) {
    if ($e.Card.Parent) { $e.Card.Parent.Children.Remove($e.Card) }
    # a setting page's Apply recommended takes it again (Show-AkariCataloguePage)
    $e.Section = $null
    if ($Panel.Tag -is [hashtable] -and $Panel.Tag.ContainsKey('Cards')) { Add-AkariGridCard $Panel $e.Card } else { [void]$Panel.Children.Add($e.Card) }
}

function Get-AkariCatalogueCard($t) {
    if (-not $script:CatCards.ContainsKey($t.Id)) { $script:CatCards[$t.Id] = New-AkariCatalogueCard $t }
    $script:CatCards[$t.Id]
}

# ---- the pages (the native app's): Section chips, the Section's Category chips, then a Category's cards in a grid
# ('Catalogue:<Section>/<Category>'; Services, Scheduled tasks... their lists too), or the search results. The Legacy
# scripts' pages are the last Section chip.

# each Category's order in its Section (its group and line too) (shared with the native app's Shell/CategoryInfo)
$script:CategoryInfo = @((Import-PowerShellDataFile "$Root\UI\Categories.psd1").Categories)

# each Category's titled sections (shared with the native app's Shell/SettingGroups)
$script:SettingGroups = @((Import-PowerShellDataFile "$Root\UI\SettingGroups.psd1").Groups)

# Optimize > Power plan's presets (UI\PowerPresets.psd1, shared with the native app)
$script:PowerPresets = Import-PowerShellDataFile "$Root\UI\PowerPresets.psd1"
$script:PresetTiles = @{}
$script:PresetList = @()

# the presets above the page's sections: a tile each, the one the plan is on now says so
function New-AkariPowerPresets($List) {
    $script:PresetTiles = @{}
    $script:PresetList = @($List)
    $sp = [Windows.Controls.StackPanel]::new()
    [void]$sp.Children.Add((New-AkariSection 'Presets' -First))
    $grid = [Windows.Controls.WrapPanel]::new()
    foreach ($p in @($script:PowerPresets.Presets)) {
        $tile = [Windows.Controls.Button]::new()
        $tile.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'CardButton')
        $tile.Width = 238; $tile.Margin = [Windows.Thickness]::new(0, 0, 12, 12)
        $tile.Tag = $p.Name
        $tile.Add_Click({ param($s, $a) Invoke-AkariPowerPreset ([string]$s.Tag) })
        $in = [Windows.Controls.StackPanel]::new()
        # its foot first, so Update-AkariPowerPresets finds it: Use this preset / In use
        $foot = New-AkariText 'Use this preset' 12 'AccText'; $foot.Margin = [Windows.Thickness]::new(0, 8, 0, 0)
        $hd = [Windows.Controls.StackPanel]::new(); $hd.Orientation = 'Horizontal'; $hd.Margin = [Windows.Thickness]::new(0, 0, 0, 6)
        $ic = New-AkariIcon $p.Icon 16 'Tx'; $ic.Margin = [Windows.Thickness]::new(0, 0, 8, 0); $ic.VerticalAlignment = 'Center'
        [void]$hd.Children.Add($ic)
        $nm = New-AkariText $p.Name 15 'Tx' 'SemiBold'; Set-AkariFont $nm 'Display'; $nm.VerticalAlignment = 'Center'
        [void]$hd.Children.Add($nm)
        $ln = New-AkariText $p.Line 13 'Mu'; $ln.MaxHeight = 42; $ln.TextTrimming = 'CharacterEllipsis'; $ln.ToolTip = $p.Line
        foreach ($x in $hd, $ln, $foot) { [void]$in.Children.Add($x) }
        $in.Tag = $foot
        $tile.Content = $in
        [void]$grid.Children.Add($tile)
        $script:PresetTiles[$p.Name] = $tile
    }
    [void]$sp.Children.Add($grid)
    $hint = New-AkariText 'Or build your own below: each setting applies right away.' 12 'Mu'
    $hint.Margin = [Windows.Thickness]::new(1, 0, 0, 18)
    [void]$sp.Children.Add($hint)
    Update-AkariPowerPresets
    $sp
}

# the page's Choice values as read (id -> value; $null = not read yet, busy or failed)
function Get-AkariPowerCurrent {
    $cur = @{}
    foreach ($t in $script:PresetList) {
        $e = $script:CatCards[$t.Id]
        $cur[$t.Id] = if ($e -and -not $e.Busy -and -not $e.Error -and $e.State -ne 'Unknown') { $e.Current } else { $null }
    }
    $cur
}

# the tiles after a card changed: the preset in use says In use, with the accent outline
function Update-AkariPowerPresets {
    $on = Get-AkariPowerPresetActive $script:PowerPresets.Presets $script:PresetList (Get-AkariPowerCurrent)
    foreach ($name in @($script:PresetTiles.Keys)) {
        $tile = $script:PresetTiles[$name]
        $tile.Content.Tag.Text = if ($name -eq $on) { 'In use' } else { 'Use this preset' }
        if ($name -eq $on) { $tile.SetResourceReference([Windows.Controls.Control]::BorderBrushProperty, 'Acc') }
        else { $tile.ClearValue([Windows.Controls.Control]::BorderBrushProperty) }
    }
}

# a preset's tile: one question naming how many settings change, then each queued as its own change
function Invoke-AkariPowerPreset([string]$Name) {
    $p = @($script:PowerPresets.Presets | Where-Object { $_.Name -eq $Name })[0]
    if (-not $p) { return }
    $plan = @(Get-AkariPowerPresetPlan $p $script:PresetList (Get-AkariPowerCurrent) | Where-Object { $script:CatCards[$_.Id] -and -not $script:CatCards[$_.Id].Busy })
    if (-not $plan.Count) { Show-AkariToast "$Name preset" 'Every power plan setting already has its value.'; return }
    $n = $plan.Count
    if (-not (Confirm-AkariDialog "$n power plan setting$(if ($n -ne 1) { 's' }) change to the $Name preset's values. Each applies to the current power plan, plugged in and on battery." "Apply $n" 'Cancel' 'Question' "Use the $Name preset?")) { return }
    foreach ($it in $plan) {
        $e = $script:CatCards[$it.Id]
        $e.Error = ''; $e.Busy = 'Waiting'
        Set-AkariCatalogueCard $e
        $script:CatQueue.Add(@{ Id = $it.Id; Mode = $it.Mode; Value = $it.Value })
    }
    Start-AkariCatalogueNext
}

# a page's Apply recommended (the native app's, one a page): a button on the right that sets the AkariOS settings of the
# page that differ from AkariOS's value; Row = $null when it has none it may set -> @{ Page; Ids; Row; Button }
function New-AkariSettingSection($Tweaks, [string]$Page) {
    $s = @{ Page = $Page; Ids = @($Tweaks | ForEach-Object { $_.Id }); Row = $null; Button = $null }
    # one that could differ at all (the native HasApplyRecommended)
    if (-not @($Tweaks | Where-Object { $_.Kind -ne 'Action' -and (Test-AkariApplyRecommended $_ 'Custom') }).Count) { return $s }
    $s.Button = [Windows.Controls.Button]::new()
    $s.Button.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Btn')
    $c = [Windows.Controls.StackPanel]::new(); $c.Orientation = 'Horizontal'
    $ic = New-AkariIcon 'check' 13 'AccText'; $ic.Margin = [Windows.Thickness]::new(0, 0, 7, 0); $ic.VerticalAlignment = 'Center'
    [void]$c.Children.Add($ic)
    $tx = [Windows.Controls.TextBlock]::new(); $tx.Text = 'Apply recommended'; $tx.VerticalAlignment = 'Center'
    [void]$c.Children.Add($tx)
    $s.Button.Content = $c
    $s.Button.HorizontalAlignment = 'Right'; $s.Button.Margin = [Windows.Thickness]::new(0, 0, 0, 14)
    $s.Button.Tag = $s
    $s.Button.Add_Click({ param($x, $a) Invoke-AkariApplyRecommended $x.Tag })
    $s.Row = $s.Button
    $s
}

# the page's button after a card changed: on while a setting differs, its tooltip saying how many
function Update-AkariSettingSection($s) {
    if (-not $s.Button) { return }
    $cards = @($s.Ids | ForEach-Object { $script:CatCards[$_] } | Where-Object { $_ })
    $differ = @($cards | Where-Object { Test-AkariApplyRecommended $_.Tweak $_.PillKind }).Count
    $s.Button.IsEnabled = $differ -gt 0
    $s.Button.ToolTip = "Set only the AkariOS settings on this page that differ to AkariOS's recommended value (Advanced and Safe Mode ones stay as they are). $(Get-AkariDifferText @($cards | Where-Object { $_.PillKind }).Count $differ)".Trim()
}

# Apply recommended: every AkariOS setting of the page off AkariOS's value that can go with the others, after one question
# naming them; each queues as its own change (the native CatalogueViewModel.ApplyRecommendedAsync)
function Invoke-AkariApplyRecommended($s) {
    $targets = @($s.Ids | ForEach-Object { $script:CatCards[$_] } | Where-Object { $_ -and -not $_.Busy -and (Test-AkariApplyRecommended $_.Tweak $_.PillKind) })
    if (-not $targets.Count) { return }
    $text = Get-AkariApplyRecommendedText @($targets | ForEach-Object { $_.Tweak })
    if (-not (Confirm-AkariDialog $text "Apply $($targets.Count)" 'Cancel' 'Question' "Apply recommended: $($s.Page)")) { return }
    foreach ($e in $targets) {
        $e.Error = ''; $e.Busy = 'Waiting'
        Set-AkariCatalogueCard $e
        $script:CatQueue.Add(@{ Id = $e.Tweak.Id; Mode = (Get-AkariApplyRecommendedMode $e.Tweak); Value = $null })
    }
    Start-AkariCatalogueNext
}

# the section and category of a Catalogue page key. Pure.
function Split-AkariCatalogueKey([string]$Key) {
    $rest = $Key.Substring($AkariCataloguePrefix.Length)
    $sec, $cat = $rest.Split('/', 2)
    @{ Section = $sec; Category = $cat }
}

# six card-sized placeholders in the same grid that shimmer while a page's States load (.sk)
function New-AkariSkeletons {
    $grid = New-AkariCardGrid 300 14 3
    for ($i = 0; $i -lt 6; $i++) {
        $b = [Windows.Controls.Border]::new()
        $b.Height = 168
        $b.CornerRadius = [Windows.CornerRadius]::new(16); $b.BorderThickness = [Windows.Thickness]::new(1)
        $b.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Card')
        $b.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'CardBd')
        $b.ClipToBounds = $true
        # the shimmer: a Sub band, faded at both ends by its mask, sliding across once every 1.2 s (a busy loop)
        $r = [Windows.Shapes.Rectangle]::new()
        $r.SetResourceReference([Windows.Shapes.Shape]::FillProperty, 'Sub')
        $m = [Windows.Media.LinearGradientBrush]::new()
        $m.StartPoint = [Windows.Point]::new(0, 0); $m.EndPoint = [Windows.Point]::new(1, 0)
        foreach ($s in @(@(0, 0), @(0.5, 255), @(1, 0))) { [void]$m.GradientStops.Add([Windows.Media.GradientStop]::new([Windows.Media.Color]::FromArgb([byte]$s[1], 0, 0, 0), $s[0])) }
        $r.OpacityMask = $m
        $tt = [Windows.Media.TranslateTransform]::new()
        $r.RenderTransform = $tt
        $b.Child = $r
        $b.Add_SizeChanged({
            param($s, $a)
            Start-AkariLoop $s.Child.RenderTransform ([Windows.Media.TranslateTransform]::XProperty) (-$a.NewSize.Width) $a.NewSize.Width 1.2
        })
        Add-AkariGridCard $grid $b
    }
    Update-AkariCardGrid $grid
    $grid
}

# the category pages whose States were read once this session: they open with cards, not skeletons
$script:SectionsRead = @{}

# the chips over a page: the Sections (and Legacy, when there is any), then the picked Section's pages. A pick opens its
# page. $Category: the page shown
$AkariLegacySection = 'Legacy'
function Add-AkariSectionChips([string]$Section, [string]$Page) {
    $cat = Get-AkariCatalogueOf $script:Tweaks
    $legacy = @($AkariLegacyPages | Where-Object { $_ -ne 'Downloads' -and @(Get-AkariLegacyList $script:Tweaks $_ '').Count })
    $keys = @($cat.Pages | ForEach-Object { [string]$_.Section })
    if ($legacy.Count) { $keys += $AkariLegacySection }
    $labels = $keys
    $bar = New-AkariSelectorBar $keys $Section {
        param($v)
        if ($v -eq $AkariLegacySection) { Select-AkariPage @($AkariLegacyPages | Where-Object { $_ -ne 'Downloads' -and @(Get-AkariLegacyList $script:Tweaks $_ '').Count })[0] }
        else { Select-AkariPage "$AkariCataloguePrefix$v" }
    } $labels
    [void]$Rows.Children.Add($bar.Bar)
    if ($Section -eq $AkariLegacySection) { $keys = $legacy; $labels = $legacy }
    else {
        $list = @(Get-AkariCategoryRows $cat $Section $script:CategoryInfo)
        $keys = @($list | ForEach-Object { [string]$_.Key }); $labels = @($list | ForEach-Object { [string]$_.Category })
    }
    if (-not $keys.Count) { return }
    $sub = New-AkariSelectorBar $keys $Page { param($v) Select-AkariPage $v } $labels
    $sub.Bar.Margin = [Windows.Thickness]::new(0, 0, 0, 12)
    [void]$Rows.Children.Add($sub.Bar)
}

function Show-AkariCataloguePage([string]$Query) {
    $StepsPanel.Visibility = 'Collapsed'; $StepFooter.Visibility = 'Collapsed'; $HomePanel.Visibility = 'Collapsed'
    $Rows.Children.Clear()
    $cat = Get-AkariCatalogueOf $script:Tweaks
    if ($Query) { Show-AkariSearchResults $Query; return }
    if ($script:Cat -notlike '*/*') { $script:Cat = Get-AkariSectionTarget (Split-AkariCatalogueKey $script:Cat).Section }
    $k = Split-AkariCatalogueKey $script:Cat
    $sec = $k.Section
    $script:CatShown = $script:Cat
    $hs = if ($AkariCatalogueHeaders.ContainsKey($sec)) { $AkariCatalogueHeaders[$sec] } else { $sec }
    $key = "$AkariCataloguePrefix$sec/$($k.Category)"
    $list = @(Find-AkariCatalogueList $cat $key '')
    $extra = $AkariCatalogueLists[$key]
    Set-AkariHeader @(@{ First = "$hs "; Accent = [string]$k.Category }) "$($list.Count) tweak$(if ($list.Count -ne 1) { 's' })"
    Add-AkariSectionChips $sec $key
    if (-not $list.Count -and -not $extra) { [void]$Rows.Children.Add((New-AkariEmpty 'search' 'Nothing here yet' '')); return }
    $body = [Windows.Controls.StackPanel]::new()
    $s = New-AkariSettingSection $list $k.Category
    if ($s.Row) { [void]$body.Children.Add($s.Row) }
    # Power plan: its presets first
    if ($key -eq "$AkariCataloguePrefix$($script:PowerPresets.Page)") { [void]$body.Children.Add((New-AkariPowerPresets $list)) }
    # its sections (UI\SettingGroups.psd1), each a title and a grid of cards
    $first = $true
    foreach ($part in @(Get-AkariSettingSections $list $key $script:SettingGroups)) {
        if ($part.Title) { [void]$body.Children.Add((New-AkariSection $part.Title -First:$first)) }
        $first = $false
        $grid = New-AkariCardGrid 300 14 3
        foreach ($t in @($part.Tweaks)) { $e = Get-AkariCatalogueCard $t; Set-AkariCardHighlight $e ''; Add-AkariCard $grid $e; $e.Section = $s; Set-AkariCatalogueCard $e }
        Update-AkariCardGrid $grid
        [void]$body.Children.Add($grid)
    }
    Update-AkariSettingSection $s
    # Services, Scheduled tasks: the category's Tweaks, then its list ($AkariCatalogueLists)
    if ($extra) {
        $hold = $Rows
        $Rows = $body
        try { & $extra.Show '' } finally { $Rows = $hold }
    }
    [void]$Rows.Children.Add($body)
    # the States: skeletons until the first ones arrive (the first time this session), then the cards come in
    if (-not $script:SectionsRead[$key] -and @($list | Where-Object { $_.Kind -ne 'Action' }).Count) {
        $script:Skeletons = New-AkariSkeletons
        [void]$Rows.Children.Add($script:Skeletons)
        $body.Visibility = 'Collapsed'
        $script:SectionBody = $body
        $script:SectionLoading = $key
    } else { $script:SectionLoading = '' }
    if ($script:PageMoved -or -not $script:SectionsRead[$key]) { Start-AkariCatalogueStates $list }
    Update-AkariCatalogueBars
}

# a Legacy page: the legacy Tweaks of $Page under the same chips, each row acting right away
function Show-AkariLegacyPage([string]$Page) {
    $list = @(Get-AkariLegacyList $script:Tweaks $Page '')
    Set-AkariHeader @(@{ First = 'Legacy '; Accent = $Page }) "$($list.Count) script$(if ($list.Count -ne 1) { 's' }) from the old AkariOS-Ultimate pack, being retired as the other sections take them over"
    Add-AkariSectionChips $AkariLegacySection $Page
    foreach ($t in $list) {
        if (-not $script:RowCache.ContainsKey($t.Id)) { $script:RowCache[$t.Id] = New-Row $t }
        [void]$Rows.Children.Add($script:RowCache[$t.Id])
        Update-Row $t
    }
    if (-not $list.Count) { [void]$Rows.Children.Add((New-AkariEmpty 'search' 'Nothing here yet' '')) }
}

# the first States of the category are in: the skeletons give way to the cards, which come in (Start-AkariPageEntrance)
function Show-AkariSectionBody {
    if (-not $script:SectionLoading) { return }
    $script:SectionsRead[$script:SectionLoading] = $true
    $script:SectionLoading = ''
    if ($script:Skeletons -and $script:Skeletons.Parent) { $script:Skeletons.Parent.Children.Remove($script:Skeletons) }
    $script:SectionBody.Visibility = 'Visible'
    Start-AkariPageEntrance @($script:SectionBody.Children)
}

# the search results page: every match, grouped by Section > Category, each name with the match highlighted; no match =
# an empty state with examples
function Show-AkariSearchResults([string]$Query) {
    $script:CatShown = ''
    $title = @{ First = 'Search '; Accent = "$([char]0x201C)$Query$([char]0x201D)" }
    Set-AkariHeader @($title)
    $list = @(Find-AkariCatalogueList (Get-AkariCatalogueOf $script:Tweaks) $AkariCatalogueSearch $Query)
    if (-not $list.Count) {
        [void]$Rows.Children.Add((New-AkariEmpty 'search' "No Tweaks match `"$Query`"" 'Try another word, like "Defender", "DNS" or "Game Bar".'))
        Update-AkariCatalogueBars
        return
    }
    Set-AkariHeader @($title) "$($list.Count) tweak$(if ($list.Count -ne 1) { 's' })"
    $last = ''
    $grid = $null
    foreach ($t in $list) {
        if ("$($t.Section)/$($t.Category)" -ne $last) {
            $last = "$($t.Section)/$($t.Category)"
            $hs = if ($AkariCatalogueHeaders.ContainsKey($t.Section)) { $AkariCatalogueHeaders[$t.Section] } else { $t.Section }
            [void]$Rows.Children.Add((New-AkariSection "$hs $([char]0x203A) $($t.Category)" -First:($Rows.Children.Count -eq 0)))
            if ($grid) { Update-AkariCardGrid $grid }
            $grid = New-AkariCardGrid 300 14 3
            [void]$Rows.Children.Add($grid)
        }
        $e = Get-AkariCatalogueCard $t
        Set-AkariCardHighlight $e $Query
        Add-AkariCard $grid $e
        Set-AkariCatalogueCard $e
    }
    Update-AkariCardGrid $grid
    Start-AkariCatalogueStates $list
    Update-AkariCatalogueBars
}

# ---- States, read in the background

# reads the States of $Tweaks (Toggles and Choices not busy) in a runspace; cards show "Reading" until theirs arrives
function Start-AkariCatalogueStates($Tweaks) {
    $list = @($Tweaks | Where-Object { $_.Kind -ne 'Action' -and -not (Get-AkariCatalogueCard $_).Busy })
    if (-not $list.Count) { return }
    foreach ($t in $list) { $e = Get-AkariCatalogueCard $t; $e.Busy = 'Reading'; $e.Error = ''; Set-AkariCatalogueCard $e }
    $q = { param($s) "'" + ([string]$s -replace "'", "''") + "'" }
    $shared = [hashtable]::Synchronized(@{ Items = @($list | ForEach-Object { @{ Id = $_.Id; Source = $_.Source } }); States = [hashtable]::Synchronized(@{}) })
    $code = @"
foreach (`$i in `$AkariShared.Items) {
    try {
        `$t = Import-AkariTweakFile -Path `$i.Source -TweaksRoot $(& $q "$Root\Tweaks")
        `$cur = if (`$t.Kind -eq 'Choice') { Get-AkariChoiceValue `$t } else { `$null }
        `$AkariShared.States[`$i.Id] = @{ State = (Get-AkariState `$t); Current = `$cur }
    } catch { `$AkariShared.States[`$i.Id] = @{ State = 'Unknown'; Current = `$null } }
}
"@
    $job = Start-AkariJob $code $script:Queue "$Root\Core" $shared
    $tm = [Windows.Threading.DispatcherTimer]::new()
    $tm.Interval = [TimeSpan]::FromMilliseconds(200)
    $tm.Tag = $job
    $tm.Add_Tick({
        param($s, $a)
        $j = $s.Tag
        # States arrive one by one: show each as soon as it is read
        $got = @{}
        foreach ($k in @($j.Shared.States.Keys)) { $got[$k] = $j.Shared.States[$k] }
        Set-AkariCatalogueStates $got
        if (-not $j.Handle.IsCompleted) { return }
        $s.Stop()
        try { [void]$j.Ps.EndInvoke($j.Handle) } catch { }
        $j.Ps.Dispose(); $j.Rs.Dispose()
        # whatever could not be read
        $rest = @{}
        foreach ($i in $j.Shared.Items) { if (-not $j.Shared.States.ContainsKey($i.Id)) { $rest[$i.Id] = @{ State = 'Unknown'; Current = $null } } }
        Set-AkariCatalogueStates $rest
    })
    $tm.Start()
}

# States read: id -> @{ State; Current }; only cards still reading take them
function Set-AkariCatalogueStates([hashtable]$States) {
    foreach ($id in @($States.Keys)) {
        $e = $script:CatCards[$id]
        if (-not $e -or $e.Busy -ne 'Reading') { continue }
        $e.State = [string]$States[$id].State
        $e.Current = $States[$id].Current
        $e.Busy = ''
        Set-AkariCatalogueCard $e
    }
    if ($States.Count) { Show-AkariSectionBody }
}

# ---- changes: right away, one at a time

# a control was used: confirm when needed, then queue the change (or, for a Safe Mode Tweak, wait for Safe Mode)
function Invoke-AkariCatalogueChange([string]$Id, [string]$Mode, $Value) {
    $e = $script:CatCards[$Id]
    if (-not $e -or $e.Busy) { return }
    $t = $e.Tweak
    if ($Mode -eq 'Apply') {
        $target = if ($t.Kind -eq 'Choice') { if ($null -ne $Value) { $Value } else { $t.Recommended } } else { 'Optimized' }
        $q = Get-AkariConfirmText $t $target
        if ($q -and -not (Confirm-AkariDialog $q 'Continue')) { Set-AkariCatalogueCard $e; return }
    }
    $e.Error = ''
    if ($t.SafeMode -and -not (Test-AkariSafeMode)) {
        # the prototype's: "Restart and apply" now, Later (it waits in the Safe Mode bar), or Cancel
        if ($Mode -eq 'Apply' -and -not $script:SafePending.ContainsKey($Id)) {
            $r = Show-AkariDialog ([string]$t.Description) "$($t.Name)?" @('Cancel', 'Later', 'Restart and apply') 'Question'
            if ($r -notin 'Later', 'Restart and apply') { Set-AkariCatalogueCard $e; return }
            Set-AkariSafePending $script:SafePending $t $e.State $Mode $Value $e.Current
            Set-AkariCatalogueCard $e
            Update-AkariCatalogueBars
            if ($r -eq 'Restart and apply') { Start-AkariCatalogueSafeRun }
            else { Show-AkariToast 'Waiting for Safe Mode' "`"$($t.Name)`" applies the next time Akari restarts into Safe Mode." }
            return
        }
        Set-AkariSafePending $script:SafePending $t $e.State $Mode $Value $e.Current
        Set-AkariCatalogueCard $e
        Update-AkariCatalogueBars
        return
    }
    $e.Busy = 'Waiting'
    Set-AkariCatalogueCard $e
    $script:CatQueue.Add(@{ Id = $Id; Mode = $Mode; Value = $Value })
    Start-AkariCatalogueNext
}

# runs the next queued change when the job is free: the Runner, then the State read back
function Start-AkariCatalogueNext {
    if ($script:Job -or -not $script:CatQueue.Count) { return }
    $it = $script:CatQueue[0]
    $script:CatQueue.RemoveAt(0)
    # a service or a task (the Services and Scheduled tasks lists): UI\ServicesPage.ps1, UI\TasksPage.ps1
    if ($it.Kind -eq 'Service') { Start-AkariServiceJob $it; return }
    if ($it.Kind -eq 'Task') { Start-AkariTaskJob $it; return }
    if ($it.Kind -eq 'Startup') { Start-AkariStartupJob $it; return }
    if ($it.Kind -eq 'Game') { Start-AkariGameJob $it; return }
    $e = $script:CatCards[$it.Id]
    $t = $e.Tweak
    $e.Busy = 'Running'
    Set-AkariCatalogueCard $e
    $q = { param($s) "'" + ([string]$s -replace "'", "''") + "'" }
    # Undo (the details dialog): the values from before AkariOS, not the Tweak's Revert
    $run = if ($it.Kind -eq 'Undo') { $script:CatUndoCode } else { '$AkariShared.Outcome = Invoke-AkariTweak $t $AkariShared.Mode $AkariShared.Value' }
    $code = @"
`$t = Import-AkariTweakFile -Path $(& $q $t.Source) -TweaksRoot $(& $q "$Root\Tweaks")
$run
`$AkariShared.State = Get-AkariState `$t
if (`$t.Kind -eq 'Choice') { `$AkariShared.Current = Get-AkariChoiceValue `$t }
"@
    # the first change of the session gets an AkariOS restore point first (not for Check / Open buttons)
    $code = Add-AkariRestoreFirst $code $(if ($t.Kind -eq 'Action') { $t.Button } else { '' })
    $verb = if ($t.Kind -eq 'Action') { $t.Button.ToLower() } elseif ($it.Kind -eq 'Undo') { 'undo' } elseif ($it.Mode -eq 'Apply') { 'apply' } else { 'revert' }
    $label = "$($t.Name): $verb"
    Set-Busy $true $label $false
    Add-Log $label
    $script:Job = Start-AkariJob $code $script:Queue "$Root\Core" ([hashtable]::Synchronized(@{ Id = $it.Id; Mode = $it.Mode; Value = $it.Value }))
    $script:Job.Label = $label
    $script:Job.Kind = 'Catalogue'
}

# the Shell timer: a Catalogue job ended
function Complete-AkariCatalogueJob($Job) {
    $s = $Job.Shared
    switch ($Job.Kind) {
        'Catalogue' {
            $e = $script:CatCards[$s.Id]
            if (-not $e) { return }
            $e.Busy = ''
            if ($s.State) { $e.State = [string]$s.State }
            if ($s.ContainsKey('Current')) { $e.Current = $s.Current }
            $o = $s.Outcome
            if (-not $o) { $e.Error = 'it stopped before its change (see the log)' }
            elseif ($o.Outcome -eq 'Failed') { $e.Error = [string]$o.Message }
            elseif ($o.Outcome -in 'Applied', 'Reverted') {
                if ($e.Tweak.Explorer) { [void]$script:CatExplorer.Add($s.Id) }
                if ($e.Tweak.Reboot) { [void]$script:CatReboot.Add($s.Id) }
                if ($e.Tweak.Kind -eq 'Action') { $e.Done = $true }
                Add-AkariActivity "$(if ($o.Outcome -eq 'Applied') { 'Applied' } else { 'Reverted' }) `"$($e.Tweak.Name)`"" 'Optimize' 1 (Get-AkariCategoryIcon $e.Tweak.Category)
            }
            Set-AkariCatalogueCard $e
        }
        'CatalogueService' { Complete-AkariServiceJob $s }
        'CatalogueTask' { Complete-AkariTaskJob $s }
        'CatalogueStartup' { Complete-AkariStartupJob $s }
        'CatalogueGame' { Complete-AkariGameJob $s }
        'CatalogueExplorer' { $script:CatExplorer.Clear() }
        'CatalogueRun' { Complete-AkariCatalogueSafeRun $s }
    }
    Update-AkariCatalogueBars
}

# ---- the InfoBars at the top of Optimize's pages: Restart required (Restart now, Restart Explorer), changes waiting
# for Safe Mode (Restart into Safe Mode); each opens and closes by animating its height (ADR 0008)

# made the first time one has something to say (making them took ~0.1 s of the launch)
$script:RestartBar = $null; $script:SafeBar = $null
function Initialize-AkariCatalogueBars {
    if ($script:RestartBar) { return }
    $script:RestartBar = New-AkariInfoBar 'Warn' 'Restart required' '' @(
        (New-AkariBarButton 'Restart Explorer' { Start-AkariCatalogueExplorer }),
        (New-AkariBarButton 'Restart now' { Start-AkariCatalogueRestart } 'Accent'))
    $script:RestartBar.Explorer = $script:RestartBar.Actions.Children[0]
    $script:RestartBar.Reboot = $script:RestartBar.Actions.Children[1]
    $script:SafeBar = New-AkariInfoBar 'Warn' '' 'Akari restarts into Safe Mode, applies them and restarts back.' @(
        (New-AkariBarButton 'Restart into Safe Mode' { Start-AkariCatalogueSafeRun }))
    $script:SafeBar.Apply = $script:SafeBar.Actions.Children[0]
    # the Safe Mode bar's icon is power, not the warning sign
    Set-AkariIcon $script:SafeBar.Bar.Child.Children[0] 'power'
    foreach ($b in $script:RestartBar.Bar, $script:SafeBar.Bar) { $b.Visibility = 'Collapsed'; [void]$CatBars.Children.Add($b) }
}

# shows the bars that have something to say (on Optimize's pages only)
function Update-AkariCatalogueBars {
    $on = ($script:Cat -like "$AkariCataloguePrefix*" -or $script:Cat -eq 'Optimize')
    $n = $script:SafePending.Count
    $lines = @(Get-AkariRestartBarText $script:CatExplorer.Count $script:CatReboot.Count)
    if (-not $script:RestartBar) {
        if (-not $n -and -not $lines.Count) { return }
        Initialize-AkariCatalogueBars
    }
    $script:SafeBar.Title.Text = "$n change$(if ($n -ne 1) { 's wait' } else { ' waits' }) for Safe Mode"
    if ($on -and $n) { Show-AkariInfoBar $script:SafeBar.Bar } else { Hide-AkariInfoBar $script:SafeBar.Bar }
    $script:RestartBar.Text.Text = $lines -join ' '
    if ($on -and $lines.Count) { Show-AkariInfoBar $script:RestartBar.Bar } else { Hide-AkariInfoBar $script:RestartBar.Bar }
    $script:RestartBar.Explorer.Visibility = if ($script:CatExplorer.Count) { 'Visible' } else { 'Collapsed' }
    $script:RestartBar.Reboot.Visibility = if ($script:CatReboot.Count) { 'Visible' } else { 'Collapsed' }
    $CatBars.Visibility = 'Visible'
}

function Start-AkariCatalogueExplorer {
    if ($script:Job) { return }
    Set-Busy $true 'Restarting Explorer' $false
    $script:Job = Start-AkariJob 'Restart-AkariExplorer' $script:Queue "$Root\Core"
    $script:Job.Label = 'Restarting Explorer'
    $script:Job.Kind = 'CatalogueExplorer'
}

function Start-AkariCatalogueRestart {
    if ($script:Job) { return }
    if (-not (Confirm-AkariDialog 'Restart the PC now? Save your work first.' 'Restart now' 'Cancel' 'Warning' 'Restart')) { return }
    Set-Busy $true 'Restarting the PC' $false
    $script:Job = Start-AkariJob 'Restart-AkariPC 0' $script:Queue "$Root\Core"
    $script:Job.Label = 'Restarting the PC'
    $script:Job.Kind = 'CatalogueRestart'
}

# "Restart and apply": one Run of the waiting changes (Invoke-AkariPlan takes the PC into Safe Mode and back,
# Core\Phases.ps1), with the session's restore point first
function Start-AkariCatalogueSafeRun([bool]$SkipRestore = $false) {
    if ($script:Job -or -not $script:SafePending.Count) { return }
    $plan = @($script:SafePending.Keys | ForEach-Object {
        $p = $script:SafePending[$_]
        if ($null -ne $p.Value) { @{ Id = $_; Mode = $p.Mode; Value = $p.Value } } else { @{ Id = $_; Mode = $p.Mode } }
    })
    $skip = $SkipRestore -or -not (Get-AkariRestoreChoice 'Optimize')
    $shared = [hashtable]::Synchronized(@{ Plan = $plan; SkipRestore = $skip })
    $q = { param($s) "'" + ([string]$s -replace "'", "''") + "'" }
    $code = @"
`$all = @((Get-AkariTweaks $(& $q "$Root\Tweaks")).Tweaks)
if (-not `$AkariShared.SkipRestore) {
    `$AkariShared.Restore = New-AkariRestorePoint 'AkariOS'
    if (-not `$AkariShared.Restore.Ok) { return }
}
`$AkariShared.Outcomes = @(Invoke-AkariPlan `$AkariShared.Plan `$all)
"@
    $label = "Applying $($plan.Count) change$(if ($plan.Count -ne 1) { 's' }) in Safe Mode"
    Set-Busy $true $label
    Add-Log $label
    $script:Job = Start-AkariJob $code $script:Queue "$Root\Core" $shared
    $script:Job.Label = $label
    $script:Job.Kind = 'CatalogueRun'
}

function Complete-AkariCatalogueSafeRun($Shared) {
    if ($Shared.Restore -and $Shared.Restore.Ok) { $script:RestoreDone = $true }
    if ($null -eq $Shared.Outcomes) {
        # the restore point failed: ask, then go on without one
        if ($Shared.Restore -and -not $Shared.Restore.Ok -and (Confirm-AkariNoRestore $Shared.Restore.Message)) {
            $script:RestoreDone = $true
            Start-AkariCatalogueSafeRun $true
        }
        return
    }
    # the Run restarts the PC into Safe Mode now (Core\Phases.ps1); nothing waits any more
    $script:SafePending.Clear()
    foreach ($e in $script:CatCards.Values) { Set-AkariCatalogueCard $e }
    Update-AkariCatalogueBars
}

# closing Akari with Safe Mode changes waiting: apply them (one restart) or discard them
# closing with changes waiting for Safe Mode (the Shell's closing question, once nothing runs): Restart and apply them
# now (closing is cancelled: the Run restarts the PC) or discard them. $true = keep the window open
function Request-AkariSafeModeClose {
    if (-not $script:SafePending.Count -or $script:Job) { return $false }
    $n = $script:SafePending.Count
    $r = Show-AkariDialog "$n change$(if ($n -ne 1) { 's are' } else { ' is' }) waiting for Safe Mode. Restart and apply $(if ($n -ne 1) { 'them' } else { 'it' }) now, or discard $(if ($n -ne 1) { 'them' } else { 'it' })?" 'AkariOS' @('Discard', 'Restart and apply') 'Question'
    if ($r -ne 'Restart and apply') { return $false }
    Start-AkariCatalogueSafeRun
    $true
}
