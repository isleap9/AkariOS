# Install AkariOS in the window (ADR 0023, the native InstallRunView): the install screen covers the shell while a
# window Run goes on, with the liquid gauge filled by the overall progress, the phase strip, the counters and the last
# outcomes. One-click starts it after its confirmation (the window stays open); a normal-mode restart resumes it
# through Akari.ps1 -ResumeWindow, a Safe Mode leg resumes in the console (-Resume) like the native app.

$script:InstallRun = $null
$script:InstallOverlay = $null

function New-AkariInstallOverlay {
    $root = [Windows.Controls.Grid]::new()
    $root.SetResourceReference([Windows.Controls.Panel]::BackgroundProperty, 'Bg')
    $root.Visibility = 'Collapsed'
    [Windows.Controls.Grid]::SetRowSpan($root, 2); [Windows.Controls.Grid]::SetColumnSpan($root, 2)
    [Windows.Controls.Panel]::SetZIndex($root, 20)
    $glow = [Windows.Controls.Border]::new(); $glow.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'ContentGlow'); $glow.IsHitTestVisible = $false
    [void]$root.Children.Add($glow)
    $sp = [Windows.Controls.StackPanel]::new(); $sp.MaxWidth = 1000; $sp.HorizontalAlignment = 'Center'; $sp.VerticalAlignment = 'Center'; $sp.Margin = [Windows.Thickness]::new(40, 28, 40, 28)
    $grid = [Windows.Controls.Grid]::new()
    foreach ($w in 'Auto', '*') { $c = [Windows.Controls.ColumnDefinition]::new(); $c.Width = if ($w -eq '*') { [Windows.GridLength]::new(1, 'Star') } else { [Windows.GridLength]::Auto }; [void]$grid.ColumnDefinitions.Add($c) }
    # the liquid gauge (the Dashboard's), its level = the progress
    $gw = [Windows.Controls.Grid]::new(); $gw.Width = 330; $gw.Height = 330; $gw.Margin = [Windows.Thickness]::new(0, 0, 48, 0); $gw.VerticalAlignment = 'Center'
    $gauge = New-AkariLiquidGauge 330; [void]$gw.Children.Add($gauge)
    $gt = [Windows.Controls.StackPanel]::new(); $gt.HorizontalAlignment = 'Center'; $gt.VerticalAlignment = 'Center'; $gt.IsHitTestVisible = $false
    $gaugeText = New-AkariText '0%' 56 'Tx' 'Bold'; $gaugeText.HorizontalAlignment = 'Center'; [void]$gt.Children.Add($gaugeText)
    $gaugeCap = New-AkariText 'installed' 13 'Tx' 'SemiBold'; $gaugeCap.HorizontalAlignment = 'Center'; $gaugeCap.Opacity = 0.85; [void]$gt.Children.Add($gaugeCap)
    [void]$gw.Children.Add($gt); [void]$grid.Children.Add($gw)
    # the right side: overline, heading, lead, now, goal bar, counters, recent outcomes, result/error
    $rs = [Windows.Controls.StackPanel]::new(); $rs.VerticalAlignment = 'Center'; [Windows.Controls.Grid]::SetColumn($rs, 1)
    $overline = New-AkariText 'INSTALL AKARIOS' 12 'AccText' 'SemiBold'; $overline.Margin = [Windows.Thickness]::new(0, 0, 0, 8); [void]$rs.Children.Add($overline)
    $heading = New-AkariText 'Installing AkariOS' 34 'Tx' 'Bold'; $heading.TextWrapping = 'Wrap'; [void]$rs.Children.Add($heading)
    $lead = New-AkariText '' 14 'Mu'; $lead.Margin = [Windows.Thickness]::new(0, 6, 0, 0); [void]$rs.Children.Add($lead)
    $nowLabel = New-AkariText 'Now' 12 'Ter'; $nowLabel.Margin = [Windows.Thickness]::new(0, 20, 0, 0); [void]$rs.Children.Add($nowLabel)
    $stepText = New-AkariText '' 20 'Tx' 'SemiBold'; $stepText.Margin = [Windows.Thickness]::new(0, 3, 0, 0); $stepText.TextTrimming = 'CharacterEllipsis'; $stepText.TextWrapping = 'NoWrap'; [void]$rs.Children.Add($stepText)
    $bar = [Windows.Controls.ProgressBar]::new(); $bar.Minimum = 0; $bar.Maximum = 100; $bar.Height = 8; $bar.Margin = [Windows.Thickness]::new(0, 14, 0, 0)
    $bar.SetResourceReference([Windows.Controls.Control]::ForegroundProperty, 'Acc'); $bar.SetResourceReference([Windows.Controls.Control]::BackgroundProperty, 'Line'); [void]$rs.Children.Add($bar)
    $cnt = [Windows.Controls.StackPanel]::new(); $cnt.Orientation = 'Horizontal'; $cnt.Margin = [Windows.Thickness]::new(0, 18, 0, 0)
    $applied = New-AkariText 'Applied 0' 12 'Tx'; $applied.Margin = [Windows.Thickness]::new(0, 0, 16, 0); [void]$cnt.Children.Add($applied)
    $already = New-AkariText 'Already set 0' 12 'Tx'; $already.Margin = [Windows.Thickness]::new(0, 0, 16, 0); [void]$cnt.Children.Add($already)
    $skipped = New-AkariText 'Skipped 0' 12 'Tx'; $skipped.Margin = [Windows.Thickness]::new(0, 0, 16, 0); [void]$cnt.Children.Add($skipped)
    $failed = New-AkariText 'Failed 0' 12 'Tx'; [void]$cnt.Children.Add($failed); [void]$rs.Children.Add($cnt)
    $recentLabel = New-AkariText 'Recent changes' 12 'Ter'; $recentLabel.Margin = [Windows.Thickness]::new(0, 16, 0, 6); [void]$rs.Children.Add($recentLabel)
    $recent = [Windows.Controls.StackPanel]::new(); [void]$rs.Children.Add($recent)
    $errorText = New-AkariText '' 13 'Bad'; $errorText.Margin = [Windows.Thickness]::new(0, 14, 0, 0); $errorText.Visibility = 'Collapsed'; [void]$rs.Children.Add($errorText)
    $btns = [Windows.Controls.StackPanel]::new(); $btns.Orientation = 'Horizontal'; $btns.Margin = [Windows.Thickness]::new(0, 18, 0, 0)
    $close = New-AkariBarButton 'Open AkariOS' { Close-AkariInstallRun } 'Accent'; $close.Visibility = 'Collapsed'; [void]$btns.Children.Add($close)
    [void]$rs.Children.Add($btns)
    [void]$grid.Children.Add($rs)
    [void]$sp.Children.Add($grid)
    $phases = [Windows.Controls.Primitives.UniformGrid]::new(); $phases.Rows = 1; $phases.Margin = [Windows.Thickness]::new(0, 28, 0, 0); [void]$sp.Children.Add($phases)
    [void]$root.Children.Add($sp)
    @{ Root = $root; Gauge = $gauge; Splashed = -1; SplashedEnd = $false; GaugeText = $gaugeText; GaugeCap = $gaugeCap; Heading = $heading; Lead = $lead; Overline = $overline
       NowLabel = $nowLabel; Step = $stepText; Bar = $bar; Applied = $applied; Already = $already; Skipped = $skipped; Failed = $failed
       Recent = $recent; Phases = $phases; Error = $errorText; Close = $close; PhaseSig = ''; OutcomeSig = '' }
}

function Set-AkariInstallRunHeading([string]$Heading, [string]$Lead = '') {
    if (-not $script:InstallOverlay) { return }
    $script:InstallOverlay.Heading.Text = $Heading
    $script:InstallOverlay.Lead.Text = $Lead
}

function Start-AkariInstallRun([string]$Path, $Picks = $null, [bool]$Restore = $true, [switch]$Resume) {
    if ($script:Busy -or $script:InstallRun) { return }
    if (-not $script:InstallOverlay) { $script:InstallOverlay = New-AkariInstallOverlay }
    if (-not $script:InstallOverlay.Root.Parent) { [void]$Shell.Children.Add($script:InstallOverlay.Root) }
    $ui = $script:InstallOverlay
    $ui.Root.Visibility = 'Visible'; $ui.Close.Visibility = 'Collapsed'; $ui.Error.Visibility = 'Collapsed'; $ui.Error.Text = ''
    $ui.PhaseSig = ''; $ui.OutcomeSig = ''; $ui.Recent.Children.Clear(); $ui.Phases.Children.Clear()
    $ui.Gauge.Percent = 0; $ui.Splashed = -1; $ui.SplashedEnd = $false
    $ui.Step.Text = 'Preparing...'; $ui.GaugeText.Text = '0%'; $ui.GaugeCap.Text = 'installed'; $ui.Bar.Value = 0
    foreach ($t in @($ui.Applied, $ui.Already, $ui.Skipped, $ui.Failed)) { $t.Text = $t.Text -replace ' \d+$', ' 0' }
    $shared = [hashtable]::Synchronized(@{
        Path = $Path; Picks = $Picks; SkipRestore = (-not $Restore); AkariPath = "$Root\Akari.ps1"; Resume = [bool]$Resume
        Phase = -1; PhaseName = ''; PhaseBoot = 'Normal'; PhaseTotal = 0; Done = 0; Total = 0; Step = ''; Restarting = 0; RestartingAt = [DateTime]::MinValue
        Run = $null; Status = ''; Error = ''; Complete = $false
    })
    $script:InstallRun = @{ Shared = $shared; Ui = $ui; Active = $true }
    if ($Resume) { Set-AkariInstallRunHeading 'Continuing AkariOS' 'Picking up the setup where it left off.' }
    else { Set-AkariInstallRunHeading 'Installing AkariOS' 'Applying the AkariOS setup. AkariOS restarts the PC when it needs to.' }
    Set-Busy $true 'Installing AkariOS'
    $q = { param($s) "'" + ([string]$s -replace "'", "''") + "'" }
    $code = @"
`$root = $(& $q "$Root\Tweaks")
`$loaded = Get-AkariTweaks `$root
try {
    if (`$AkariShared.Resume) {
        `$run = Get-AkariRun
        if (-not `$run) { `$AkariShared.Error = 'Nothing to continue.'; return }
        if (-not `$run.Window) { `$run.Window = `$true; Save-AkariRun `$run }
        `$tweaks = @(Get-AkariRunTweaks `$run `$loaded)
        `$AkariShared.Run = `$run
        `$res = @(Start-AkariPhases `$run `$tweaks `$AkariShared.AkariPath)
    } else {
        `$preset = Read-AkariPreset `$AkariShared.Path `$true
        if (-not `$preset) { `$AkariShared.Error = 'One-click: the AkariOS preset could not be read.'; return }
        `$preset = if (`$AkariShared.Picks.Lite) { Get-AkariLitePreset `$preset `$AkariShared.Picks } else { Get-AkariOneClickPreset `$preset `$AkariShared.Picks }
        `$AkariShared.Picks = `$null
        `$r = New-AkariPresetRun `$preset `$loaded
        `$r.Run.RegSkip = @(Get-AkariOneClickRegSkip `$preset.Skip `$r.Tweaks)
        if (-not `$AkariShared.SkipRestore) {
            `$rp = New-AkariRestorePoint 'AkariOS'
            if (-not `$rp.Ok) { `$AkariShared.Error = "Could not create a restore point: `$(`$rp.Message)"; return }
        }
        `$r.Run.Window = `$true
        Save-AkariRun `$r.Run
        `$AkariShared.Run = `$r.Run
        `$res = @(Start-AkariPhases `$r.Run `$r.Tweaks `$AkariShared.AkariPath)
    }
    `$AkariShared.Status = [string](@(`$res | Where-Object { `$_ -is [string] }) | Select-Object -Last 1)
} catch { `$AkariShared.Error = `$_.Exception.Message } finally { `$AkariShared.Complete = `$true }
"@
    $script:Job = Start-AkariJob $code $script:Queue "$Root\Core" $shared
    $script:Job.Label = 'Installing AkariOS'; $script:Job.Kind = 'InstallRun'
}

function Update-AkariInstallRun {
    $ir = $script:InstallRun
    if (-not $ir) { return }
    $s = $ir.Shared; $ui = $ir.Ui; $run = $s.Run
    $phases = @(); if ($run) { $phases = @($run.Phases) }
    $total = 0; foreach ($p in $phases) { $total += @($p.Items).Count }
    $cur = [int]$s.Phase
    $done = 0
    if ($run) {
        $next = [int]$run.Next
        $completed = 0
        for ($i = 0; $i -lt [Math]::Min($next, $phases.Count); $i++) { if ($i -lt $next - 1) { $completed += @($phases[$i].Items).Count } }
        $done = $completed + [int]$s.Done
        if ($s.Complete) { $done = $total }
    }
    if ($total -lt $done) { $total = $done }
    $pct = if ($total -gt 0) { [int][Math]::Round(100.0 * $done / $total) } else { 0 }
    $rem = 0
    if ($s.Restarting -gt 0 -and $s.RestartingAt -gt [DateTime]::MinValue) { $rem = [int][Math]::Ceiling(($s.RestartingAt - [DateTime]::UtcNow).TotalSeconds); if ($rem -lt 0) { $rem = 0 } }
    $shown = if ($rem -gt 0) { $rem } else { $pct }
    $ui.Gauge.Percent = $shown
    # a drop into the liquid: a small one for each phase done, a bigger one when the install is done
    if ($cur -gt $ui.Splashed) { if ($ui.Splashed -ge 0) { $ui.Gauge.Splash(1) }; $ui.Splashed = $cur }
    if ($s.Complete -and -not $s.Error -and [string]$s.Status -eq 'Done' -and -not $ui.SplashedEnd) { $ui.SplashedEnd = $true; $ui.Gauge.Splash(2) }
    $ui.GaugeText.Text = if ($rem -gt 0) { "$rem" } else { "$pct%" }
    $ui.GaugeCap.Text = if ($rem -gt 0) { 'Restarting' } else { if ($s.Complete) { 'Done' } else { 'installed' } }
    $ui.Bar.Value = $pct
    # the current phase and step
    $phaseName = [string]$s.PhaseName
    $step = [string]$s.Step
    if ($s.Error) { $step = 'Stopped' }
    elseif ($s.Complete) { $step = switch ([string]$s.Status) { 'Done' { 'All done' } 'Restarting' { 'Restarting the PC...' } 'Stopped' { 'Stopped in Safe Mode' } default { 'Finished' } } }
    elseif ($rem -gt 0) { $step = "Restarting in $rem seconds..." }
    elseif (-not $step) { $step = $(if ($phaseName) { $phaseName } else { 'Preparing...' }) }
    if ($ui.Step.Text -ne $step) { $ui.Step.Text = $step }
    # the phase strip: one pill per phase (done tick, current Acc, to come outline)
    $sig = "$cur|$((@($phases | ForEach-Object { $_.Name }) -join ','))"
    if ($ui.PhaseSig -ne $sig) {
        $ui.PhaseSig = $sig; $ui.Phases.Children.Clear()
        for ($i = 0; $i -lt $phases.Count; $i++) {
            $b = [Windows.Controls.Border]::new(); $b.Margin = [Windows.Thickness]::new(0, 0, 8, 0); $b.Padding = [Windows.Thickness]::new(12, 10, 12, 10); $b.CornerRadius = [Windows.CornerRadius]::new(12); $b.BorderThickness = [Windows.Thickness]::new(1)
            if ($i -lt $cur -or ($s.Complete -and -not $s.Error)) { $b.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'AccSoft'); $b.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'AccBd2') }
            elseif ($i -eq $cur -and -not $s.Complete) { $b.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Selected'); $b.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Acc') }
            else { $b.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'S1'); $b.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Line') }
            $sp = [Windows.Controls.StackPanel]::new()
            $nm = New-AkariText ([string]$phases[$i].Name) 13 'Tx' 'SemiBold'; $nm.TextWrapping = 'NoWrap'; [void]$sp.Children.Add($nm)
            $dt = "$(@($phases[$i].Items).Count) change$(if (@($phases[$i].Items).Count -ne 1) { 's' })$(if ([string]$phases[$i].Boot -eq 'SafeMode') { ' ' + [char]0x00B7 + ' Safe Mode' } else { '' })"
            $dl = New-AkariText $dt 11 'Mu'; [void]$sp.Children.Add($dl)
            $b.Child = $sp; [void]$ui.Phases.Children.Add($b)
        }
    }
    # counters and recent outcomes from the Run's Outcomes
    $outs = if ($run) { @($run.Outcomes) } else { @() }
    $ap = @($outs | Where-Object { $_.Outcome -eq 'Applied' }).Count
    $al = @($outs | Where-Object { $_.Outcome -eq 'Already' }).Count
    $sk = @($outs | Where-Object { $_.Outcome -eq 'Skipped' }).Count
    $fa = @($outs | Where-Object { $_.Outcome -eq 'Failed' }).Count
    $ui.Applied.Text = "Applied $ap"; $ui.Already.Text = "Already set $al"; $ui.Skipped.Text = "Skipped $sk"; $ui.Failed.Text = "Failed $fa"
    $osig = "$($outs.Count)|$($s.Complete)|$($s.Error)"
    if ($ui.OutcomeSig -ne $osig) {
        $ui.OutcomeSig = $osig; $ui.Recent.Children.Clear()
        $rev = @($outs); [array]::Reverse($rev)
        $n = 0
        foreach ($o in $rev) {
            if ($n -ge 5) { break }; $n++
            $t = Find-AkariTweak ([string]$o.Id)
            $name = if ($t) { [string]$t.Name } else { [string]$o.Id }
            $row = New-AkariText "$name  $([char]0x00B7)  $($o.Outcome)" 12 'Tx'
            $row.TextTrimming = 'CharacterEllipsis'; $row.TextWrapping = 'NoWrap'; $row.SetResourceReference([Windows.Controls.TextBlock]::ForegroundProperty, $(if ($o.Outcome -eq 'Failed') { 'Bad' } elseif ($o.Outcome -eq 'Applied') { 'Ok' } else { 'Mu' }))
            $row.Margin = [Windows.Thickness]::new(0, 0, 0, 4); [void]$ui.Recent.Children.Add($row)
        }
    }
    # the last outcomes are the newest first: above we walked Outcomes backwards, but the ids printed keep the Run order
    if ($s.Complete) {
        $ir.Active = $false
        if ($s.Error) {
            $ui.Heading.Text = 'Not started'; $ui.Lead.Text = 'AkariOS could not start the install.'
            $ui.Error.Text = [string]$s.Error; $ui.Error.Visibility = 'Visible'
            $ui.Close.Content = 'Back'; $ui.Close.Visibility = 'Visible'
        } elseif ([string]$s.Status -eq 'Stopped') {
            $ui.Heading.Text = 'Stopped in Safe Mode'; $ui.Lead.Text = 'A change failed in Safe Mode. Safe Mode is off again; restart when you are ready.'
            $bad = @($outs | Where-Object { $_.Outcome -eq 'Failed' } | Select-Object -First 3 | ForEach-Object { $t = Find-AkariTweak ([string]$_.Id); "$(if ($t) { $t.Name } else { $_.Id }): $($_.Message)" })
            $ui.Error.Text = ($bad -join "`n"); $ui.Error.Visibility = if ($bad.Count) { 'Visible' } else { 'Collapsed' }
            $ui.Close.Content = 'Open AkariOS'; $ui.Close.Visibility = 'Visible'
        } elseif ([string]$s.Status -eq 'Restarting') {
            $ui.Heading.Text = 'Restarting'; $ui.Lead.Text = 'AkariOS restarts the PC and continues where it left off.'
            $ui.Close.Visibility = 'Collapsed'
        } else {
            $ui.Heading.Text = 'All done'; $ui.Lead.Text = 'AkariOS finished setting up this PC. Restart Windows if a change asked for it.'
            $ui.Error.Visibility = 'Collapsed'
            $ui.Close.Content = 'Open AkariOS'; $ui.Close.Visibility = 'Visible'
        }
    }
}

function Complete-AkariInstallRun($Job) {
    if ($script:InstallRun) {
        if (-not $script:InstallRun.Shared.Complete) { $script:InstallRun.Shared.Complete = $true }
        if (-not $script:InstallRun.Shared.Error -and -not $script:InstallRun.Shared.SkipRestore) { $script:RestoreDone = $true }
        Update-AkariInstallRun
    }
}

function Close-AkariInstallRun {
    if ($script:InstallOverlay) { $script:InstallOverlay.Root.Visibility = 'Collapsed' }
    $script:InstallRun = $null
    $script:Mode = 'Choose'; $script:Step = 0; $script:OneClickCustom = $false
    Show-Page
}
