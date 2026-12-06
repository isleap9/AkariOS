# Optimize > Tools > Cleanup's Disk space (plan docs/plans/2026-12-06-port-native-features.md part 2; the native
# DiskSpaceViewModel / DiskSpaceView): what fills a drive, its biggest folders and files (Core\DiskUsage.ps1). Read
# only: nothing is deleted here; Open shows the folder in Explorer. The scan runs in a runspace of its own (as the
# startup list's read), so other changes and installs go on meanwhile; Stop keeps what was read. Dot-sourced by
# Akari.ps1 after GamesPage.ps1; pure helpers first (tests/DiskUsage.Tests.ps1 dot-sources it).

# (pure) the line under the toolbar
function Get-AkariDiskStatus($Scan, [string]$Root, [long]$Seen, [bool]$Scanning, [string]$Err) {
    if ($Scanning) { return "Scanning $Root$([char]0x2026)$(if ($Seen) { " $($Seen.ToString('N0')) files so far" })" }
    if ($Err) { return "$Root couldn't be scanned: $Err" }
    if (-not $Scan) { return 'Pick a drive and scan it to see what takes its space.' }
    "$(if ($Scan.Stopped) { 'Stopped: what was read so far. ' })$(Format-AkariBytes $Scan.Bytes) in $(([long]$Scan.Files).ToString('N0')) files on $($Scan.Root), read in $([Math]::Round($Scan.Seconds)) s. Folders Windows keeps to itself are left out."
}

# (pure) a row's second line: a folder's file count, a file's folder
function Get-AkariDiskDetail($Entry) {
    if ($Entry.IsFolder) { "$(([long]$Entry.Files).ToString('N0')) files" } else { [IO.Path]::GetDirectoryName($Entry.Path) }
}

# ---- the page

$script:Disk = @{ Drive = ''; Scan = $null; Scanning = $false; Shared = $null; Error = ''; Parts = $null }

# the toolbar, the status line and the two panels (built once)
function Get-AkariDiskParts {
    if ($script:Disk.Parts) { return $script:Disk.Parts }
    $p = @{}
    $wrap = [Windows.Controls.StackPanel]::new()
    $wrap.Margin = [Windows.Thickness]::new(0, 18, 0, 0)
    [void]$wrap.Children.Add((New-AkariText 'Disk space' 14 'Tx' 'SemiBold'))
    $bar = [Windows.Controls.DockPanel]::new()
    $bar.Margin = [Windows.Thickness]::new(0, 8, 0, 8)
    $drive = [Windows.Controls.ComboBox]::new(); $drive.MinWidth = 120
    $drive.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Combo')
    $drive.Margin = [Windows.Thickness]::new(0, 0, 8, 0)
    $drive.Add_SelectionChanged({ param($s, $a) if ($s.SelectedItem) { $script:Disk.Drive = [string]$s.SelectedItem } })
    [Windows.Controls.DockPanel]::SetDock($drive, 'Left'); [void]$bar.Children.Add($drive)
    $scan = New-AkariBarButton 'Scan' { Start-AkariDiskScan } 'BtnP'
    $scan.Margin = [Windows.Thickness]::new(0, 0, 8, 0)
    [Windows.Controls.DockPanel]::SetDock($scan, 'Left'); [void]$bar.Children.Add($scan)
    $stop = New-AkariBarButton 'Stop' { if ($script:Disk.Shared) { $script:Disk.Shared.Stop = $true } }
    [Windows.Controls.DockPanel]::SetDock($stop, 'Left'); [void]$bar.Children.Add($stop)
    [void]$bar.Children.Add([Windows.Controls.Border]::new())
    [void]$wrap.Children.Add($bar)
    $status = New-AkariText '' 13 'Mu'; $status.TextWrapping = 'Wrap'
    [void]$wrap.Children.Add($status)
    $folders = New-AkariListPanel 'folder' 'Biggest folders' 'Right under the drive, with everything in them'
    $folders.Card.Margin = [Windows.Thickness]::new(0, 12, 0, 0)
    $files = New-AkariListPanel 'document' 'Biggest files' 'Anywhere on the drive'
    $files.Card.Margin = [Windows.Thickness]::new(0, 12, 0, 0)
    [void]$wrap.Children.Add($folders.Card); [void]$wrap.Children.Add($files.Card)
    $p.Wrap = $wrap; $p.Drive = $drive; $p.Scan = $scan; $p.Stop = $stop; $p.Status = $status; $p.Folders = $folders; $p.Files = $files
    $script:Disk.Parts = $p
    $p
}

# adds Disk space under the Cleanup Tweaks (the Catalogue page calls it; the search doesn't filter it)
function Show-AkariDiskList([string]$Query) {
    $p = Get-AkariDiskParts
    if (-not $p.Drive.Items.Count) {
        $drives = @(try { Get-AkariDiskDrives } catch { @() }) | Sort-Object
        foreach ($d in $drives) { [void]$p.Drive.Items.Add($d) }
        $sys = "$env:SystemDrive\"
        $p.Drive.SelectedItem = if ($drives -contains $sys) { $sys } elseif ($drives.Count) { $drives[0] } else { $null }
    }
    if ($p.Wrap.Parent) { $p.Wrap.Parent.Children.Remove($p.Wrap) }
    [void]$Rows.Children.Add($p.Wrap)
    Update-AkariDiskPage
}

# the toolbar's state, the status line and the rows from the last scan
function Update-AkariDiskPage {
    $p = $script:Disk.Parts
    if (-not $p) { return }
    $d = $script:Disk
    $p.Scan.IsEnabled = -not $d.Scanning -and [bool]$d.Drive
    $p.Drive.IsEnabled = -not $d.Scanning
    $p.Stop.Visibility = if ($d.Scanning) { 'Visible' } else { 'Collapsed' }
    $seen = if ($d.Shared -and $d.Shared.Seen) { [long]$d.Shared.Seen } else { 0 }
    $p.Status.Text = Get-AkariDiskStatus $d.Scan $d.Drive $seen $d.Scanning $d.Error
    $has = [bool]$d.Scan -and -not $d.Scanning
    foreach ($x in $p.Folders, $p.Files) { $x.Card.Visibility = if ($has) { 'Visible' } else { 'Collapsed' } }
    if (-not $has -or $p.Shown -eq $d.Scan) { return }
    $p.Shown = $d.Scan
    foreach ($x in $p.Folders, $p.Files) { $x.Body.Children.Clear() }
    foreach ($f in @($d.Scan.Folders | Select-Object -First 25)) { Add-AkariListRow $p.Folders (New-AkariDiskRow $f $d.Scan.Bytes) }
    foreach ($f in @($d.Scan.LargestFiles)) { Add-AkariListRow $p.Files (New-AkariDiskRow $f $d.Scan.Bytes) }
    if (-not @($d.Scan.Folders).Count) { Add-AkariListRow $p.Folders (New-AkariDiskEmpty 'No folders were read.') }
    if (-not @($d.Scan.LargestFiles).Count) { Add-AkariListRow $p.Files (New-AkariDiskEmpty 'No files were read.') }
}

function New-AkariDiskEmpty([string]$Text) {
    $b = [Windows.Controls.Border]::new(); $b.Padding = [Windows.Thickness]::new(16, 12, 16, 12)
    $b.Child = New-AkariText $Text 13 'Mu'
    $b
}

# a folder or file: its icon, name and second line, its share as a bar, its size and share, Open
function New-AkariDiskRow($Entry, [long]$Whole) {
    $b = [Windows.Controls.Border]::new()
    $b.Padding = [Windows.Thickness]::new(16, 10, 12, 10)
    $g = [Windows.Controls.Grid]::new()
    foreach ($w in 'Auto', '*', '160', 'Auto', 'Auto') {
        $c = [Windows.Controls.ColumnDefinition]::new()
        $c.Width = if ($w -eq 'Auto') { [Windows.GridLength]::Auto } elseif ($w -eq '*') { [Windows.GridLength]::new(1, 'Star') } else { [Windows.GridLength]::new([double]$w) }
        [void]$g.ColumnDefinitions.Add($c)
    }
    $ic = New-AkariIcon $(if ($Entry.IsFolder) { 'folder' } else { 'document' }) 16 'Mu'
    $ic.Margin = [Windows.Thickness]::new(0, 0, 12, 0); $ic.VerticalAlignment = 'Center'
    [void]$g.Children.Add($ic)
    $tx = [Windows.Controls.StackPanel]::new(); $tx.VerticalAlignment = 'Center'; $tx.Margin = [Windows.Thickness]::new(0, 0, 12, 0)
    $n = New-AkariText $Entry.Name 14; $n.TextTrimming = 'CharacterEllipsis'; $n.ToolTip = $Entry.Path
    [void]$tx.Children.Add($n)
    $dt = New-AkariText (Get-AkariDiskDetail $Entry) 12 'Mu'; $dt.TextTrimming = 'CharacterEllipsis'
    [void]$tx.Children.Add($dt)
    [Windows.Controls.Grid]::SetColumn($tx, 1); [void]$g.Children.Add($tx)
    # the share as a bar: a track with the Acc fill over its part
    $track = [Windows.Controls.Grid]::new(); $track.Height = 4; $track.VerticalAlignment = 'Center'; $track.Margin = [Windows.Thickness]::new(0, 0, 12, 0)
    $share = if ($Whole -gt 0) { [Math]::Max(0.0, [Math]::Min(1.0, [double]$Entry.Bytes / $Whole)) } else { 0.0 }
    $c1 = [Windows.Controls.ColumnDefinition]::new(); $c1.Width = [Windows.GridLength]::new([Math]::Max($share, 0.0001), 'Star')
    $c2 = [Windows.Controls.ColumnDefinition]::new(); $c2.Width = [Windows.GridLength]::new([Math]::Max(1 - $share, 0.0001), 'Star')
    [void]$track.ColumnDefinitions.Add($c1); [void]$track.ColumnDefinitions.Add($c2)
    $bg = [Windows.Controls.Border]::new(); $bg.CornerRadius = [Windows.CornerRadius]::new(2)
    $bg.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Div')
    [Windows.Controls.Grid]::SetColumnSpan($bg, 2); [void]$track.Children.Add($bg)
    $fill = [Windows.Controls.Border]::new(); $fill.CornerRadius = [Windows.CornerRadius]::new(2)
    $fill.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'Acc')
    [void]$track.Children.Add($fill)
    [Windows.Controls.Grid]::SetColumn($track, 2); [void]$g.Children.Add($track)
    $sz = [Windows.Controls.StackPanel]::new(); $sz.VerticalAlignment = 'Center'; $sz.MinWidth = 72; $sz.Margin = [Windows.Thickness]::new(0, 0, 8, 0)
    $st = New-AkariText (Format-AkariBytes $Entry.Bytes) 14; $st.HorizontalAlignment = 'Right'
    [void]$sz.Children.Add($st)
    $sh = New-AkariText (Get-AkariDiskShare $Entry.Bytes $Whole) 12 'Mu'; $sh.HorizontalAlignment = 'Right'
    [void]$sz.Children.Add($sh)
    [Windows.Controls.Grid]::SetColumn($sz, 3); [void]$g.Children.Add($sz)
    $open = New-AkariBarButton 'Open' { param($s, $a) Open-AkariFolder ([string]$s.Tag) } 'Ghost'
    $open.Tag = if ($Entry.IsFolder) { $Entry.Path } else { [IO.Path]::GetDirectoryName($Entry.Path) }
    $open.ToolTip = 'Show it in File Explorer'
    $open.VerticalAlignment = 'Center'
    [Windows.Controls.Grid]::SetColumn($open, 4); [void]$g.Children.Add($open)
    $b.Child = $g
    $b
}

# the scan in a runspace of its own; a timer follows its count and shows the result
function Start-AkariDiskScan {
    $d = $script:Disk
    if ($d.Scanning -or -not $d.Drive) { return }
    $d.Scanning = $true; $d.Error = ''
    $d.Shared = [hashtable]::Synchronized(@{ Root = $d.Drive; Stop = $false; Seen = 0 })
    Update-AkariDiskPage
    $job = Start-AkariJob 'try { $AkariShared.Scan = Get-AkariDiskUsage $AkariShared.Root $AkariShared } catch { $AkariShared.Error = $_.Exception.Message }' $script:Queue "$Root\Core" $d.Shared
    $tm = [Windows.Threading.DispatcherTimer]::new()
    $tm.Interval = [TimeSpan]::FromMilliseconds(300)
    $tm.Tag = $job
    $tm.Add_Tick({
        param($s, $a)
        $j = $s.Tag
        if (-not $j.Handle.IsCompleted) { Update-AkariDiskPage; return }
        $s.Stop()
        try { [void]$j.Ps.EndInvoke($j.Handle) } catch { }
        $j.Ps.Dispose(); $j.Rs.Dispose()
        Complete-AkariDiskScan $j.Shared
    })
    $tm.Start()
}

function Complete-AkariDiskScan($Shared) {
    $d = $script:Disk
    $d.Scanning = $false
    $d.Error = [string]$Shared.Error
    if ($Shared.Scan) { $d.Scan = $Shared.Scan } elseif (-not $d.Error) { $d.Error = 'it stopped' }
    Update-AkariDiskPage
}
