# Akari's console, polished (dot-sourced by Log.ps1): the palette, the segment writer, the launch banner's system
# facts beside the logo (after winfetch / fastfetch, as ZOICWARE shows them) and the progress bar at the console's last
# line (after ZOICWARE's download bar). Ideas only; the code is Akari's. Non-ASCII through [char] codes (no BOM).
#
# A segment is @{ Text; Color }, '' Text = a line break (ConvertTo-AkariConsoleLine's shape). Color is a ConsoleColor
# name or one of the palette's own names (Logo, LogoWhite). A console with virtual terminal sequences gets the
# palette's 24-bit colours (WinUI's, the logo's red); any other one the ConsoleColor of the same name.

$AkariConsolePalette = @{
    Logo = @(255, 45, 58); LogoWhite = @(243, 243, 243)
    White = @(243, 243, 243); Gray = @(197, 197, 197); DarkGray = @(124, 124, 124); Black = @(12, 12, 12)
    Red = @(255, 95, 109); DarkRed = @(200, 16, 46); Green = @(108, 203, 95); DarkGreen = @(16, 124, 16)
    Yellow = @(252, 225, 0); DarkYellow = @(157, 93, 0); Cyan = @(96, 205, 255); DarkCyan = @(58, 150, 221)
    Blue = @(76, 194, 255); DarkBlue = @(0, 95, 184); Magenta = @(216, 59, 1); DarkMagenta = @(136, 23, 152)
}
# without 24-bit colour: the palette's own names as ConsoleColors
$AkariConsoleFallback = @{ Logo = 'Red'; LogoWhite = 'White' }
$AkariBlockFull = [string][char]0x2588
$AkariBlockLight = [string][char]0x2591

# $true when the console takes virtual terminal sequences (Windows Terminal; conhost with PowerShell 5.1 on Windows 10
# and 11). $env:AKARI_CONSOLE_VT = 0 / 1 forces it. Read once.
function Test-AkariConsoleVt {
    if ($null -ne $script:AkariConsoleVt) { return $script:AkariConsoleVt }
    $v = if ($env:AKARI_CONSOLE_VT -eq '0') { $false } elseif ($env:AKARI_CONSOLE_VT -eq '1') { $true }
         else { try { (-not [Console]::IsOutputRedirected) -and [bool]$Host.UI.SupportsVirtualTerminal } catch { $false } }
    $script:AkariConsoleVt = $v
    $v
}

# the escape sequence for a colour name (24-bit), '' for an unknown one. Pure.
function Get-AkariConsoleEscape([string]$Color) {
    $c = $AkariConsolePalette[$Color]
    if (-not $c) { return '' }
    "$([char]27)[38;2;$($c[0]);$($c[1]);$($c[2])m"
}

# writes segments (no line break at the end unless the last is ''); never throws. Only the foreground is set: the
# background stays the console's (Write-AkariBanner makes it black), so a reset never brings back PowerShell's dark
# blue. VT reset is ESC[39m (default foreground, not ESC[0m, which would also reset the background).
$AkariFgReset = "$([char]27)[39m"
function Write-AkariSegments($Segments) {
    $vt = Test-AkariConsoleVt
    try {
        foreach ($s in @($Segments)) {
            if ($s.Text -eq '') { if ($vt) { [Console]::Out.Write($AkariFgReset) }; [Console]::Out.WriteLine(); continue }
            if ($vt) { [Console]::Out.Write((Get-AkariConsoleEscape $s.Color) + $s.Text) }
            else {
                $c = if ($AkariConsoleFallback[$s.Color]) { $AkariConsoleFallback[$s.Color] } else { $s.Color }
                try { [Console]::ForegroundColor = $c } catch { }
                [Console]::Out.Write($s.Text)
            }
        }
        if ($vt) { [Console]::Out.Write($AkariFgReset) } else { try { [Console]::ForegroundColor = 'Gray' } catch { } }
    } catch { }
}

# ---- the fetch: this PC's facts beside the logo

# what the banner shows about this PC, each read on its own (a missing one is left out); the only reads (tests mock it)
function Get-AkariFetchFacts {
    $f = @{ User = $env:USERNAME; Computer = $env:COMPUTERNAME; Is64 = [Environment]::Is64BitOperatingSystem; Threads = [Environment]::ProcessorCount }
    $key = { param($p) try { Get-ItemProperty -LiteralPath $p -ErrorAction Stop } catch { $null } }
    $cv = & $key 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion'
    if ($cv) {
        $f.Product = $cv.ProductName; $f.Release = $cv.DisplayVersion; $f.Build = $cv.CurrentBuild; $f.Ubr = $cv.UBR
        if ($cv.InstallDate) { $f.Installed = [DateTimeOffset]::FromUnixTimeSeconds([long]$cv.InstallDate).LocalDateTime }
    }
    $b = & $key 'HKLM:\HARDWARE\DESCRIPTION\System\BIOS'
    if ($b) { $f.Maker = $b.SystemManufacturer; $f.Model = $b.SystemProductName; $f.BoardMaker = $b.BaseBoardManufacturer; $f.Board = $b.BaseBoardProduct }
    $c = & $key 'HKLM:\HARDWARE\DESCRIPTION\System\CentralProcessor\0'
    if ($c) { $f.Cpu = $c.ProcessorNameString; $f.CpuMHz = $c.'~MHz' }
    try {
        $os = Get-CimInstance Win32_OperatingSystem -Property LastBootUpTime, TotalVisibleMemorySize, FreePhysicalMemory -OperationTimeoutSec 3 -ErrorAction Stop
        $f.Boot = $os.LastBootUpTime; $f.MemTotal = 1KB * [double]$os.TotalVisibleMemorySize; $f.MemFree = 1KB * [double]$os.FreePhysicalMemory
    } catch { }
    try {
        $v = @(Get-CimInstance Win32_VideoController -Property Name, CurrentHorizontalResolution, CurrentVerticalResolution -OperationTimeoutSec 3 -ErrorAction Stop)
        $f.Gpus = @($v | ForEach-Object { $_.Name } | Where-Object { $_ })
        $r = $v | Where-Object { $_.CurrentHorizontalResolution } | Select-Object -First 1
        if ($r) { $f.Resolution = "$($r.CurrentHorizontalResolution)x$($r.CurrentVerticalResolution)" }
    } catch { }
    try { $d = [IO.DriveInfo]::new("$env:SystemDrive\"); $f.Drive = $env:SystemDrive; $f.DiskTotal = [double]$d.TotalSize; $f.DiskFree = [double]$d.AvailableFreeSpace } catch { }
    $f
}

# "3.42 GiB / 7.98 GiB (42%)", whatever the PC's language. Pure.
function Format-AkariUsage([double]$Used, [double]$Total) {
    $ci = [Globalization.CultureInfo]::InvariantCulture
    [string]::Format($ci, '{0:0.00} GiB / {1:0.00} GiB ({2:0}%)', $Used / 1GB, $Total / 1GB, $(if ($Total) { 100 * $Used / $Total } else { 0 }))
}

# "2 days, 3 hours, 4 mins". Pure.
function Format-AkariUptime([TimeSpan]$Span) {
    if ($Span.TotalMinutes -lt 1) { return 'less than a minute' }
    $p = @()
    foreach ($x in @(@($Span.Days, 'day'), @($Span.Hours, 'hour'), @($Span.Minutes, 'min'))) {
        if ($x[0]) { $p += "$($x[0]) $($x[1])$(if ($x[0] -ne 1) { 's' })" }
    }
    $p -join ', '
}

# the facts as the banner's lines, @(@{ Label; Value }), in fastfetch's order; a fact that wasn't read is left out, and
# a firmware placeholder name ("System Product Name") too. Pure.
function Get-AkariFetchLines($Facts, [datetime]$Now = [datetime]::Now) {
    $ci = [Globalization.CultureInfo]::InvariantCulture
    $junk = '^(System Product Name|System manufacturer|To be filled by O\.E\.M\.|Default string|O\.E\.M\.|Not Applicable)$'
    $clean = { param($s) $s = ("$s" -replace '\s+', ' ').Trim(); if ($s -match $junk) { '' } else { $s } }
    $out = [Collections.Generic.List[object]]::new()
    $add = { param($l, $v) if ("$v".Trim()) { $out.Add(@{ Label = $l; Value = "$v".Trim() }) } }
    if ($Facts.Product) {
        $name = "$($Facts.Product)"
        # Windows 11 still calls itself Windows 10 in the registry
        if ([int]"0$($Facts.Build)" -ge 22000) { $name = $name -replace '^Windows 10', 'Windows 11' }
        & $add 'OS' "$name $(if ($Facts.Release) { "$($Facts.Release) " })[$(if ($Facts.Is64) { '64' } else { '32' })-bit]"
    }
    if ($Facts.Build) { & $add 'Build' "$($Facts.Build)$(if ($null -ne $Facts.Ubr) { ".$($Facts.Ubr)" })" }
    & $add 'Host' ((@((& $clean $Facts.Maker), (& $clean $Facts.Model)) | Where-Object { $_ }) -join ' ')
    & $add 'Board' ((@((& $clean $Facts.BoardMaker), (& $clean $Facts.Board)) | Where-Object { $_ }) -join ' ')
    if ($Facts.Cpu) {
        $cpu = & $clean $Facts.Cpu
        if ($Facts.CpuMHz -and $cpu -notmatch 'GHz') { $cpu += [string]::Format($ci, ' @ {0:0.0#} GHz', [double]$Facts.CpuMHz / 1000) }
        if ($Facts.Threads) { $cpu += " ($($Facts.Threads) threads)" }
        & $add 'CPU' $cpu
    }
    $g = @($Facts.Gpus | Where-Object { $_ })
    for ($i = 0; $i -lt $g.Count; $i++) { & $add $(if ($i) { "GPU $($i + 1)" } else { 'GPU' }) (& $clean $g[$i]) }
    & $add 'Resolution' $Facts.Resolution
    if ($Facts.MemTotal) { & $add 'Memory' (Format-AkariUsage ($Facts.MemTotal - $Facts.MemFree) $Facts.MemTotal) }
    if ($Facts.DiskTotal) { & $add "Disk ($($Facts.Drive))" (Format-AkariUsage ($Facts.DiskTotal - $Facts.DiskFree) $Facts.DiskTotal) }
    if ($Facts.Boot) { & $add 'Uptime' (Format-AkariUptime ($Now - [datetime]$Facts.Boot)) }
    if ($Facts.Installed) { & $add 'Installed' ([datetime]$Facts.Installed).ToString('d MMM yyyy', $ci) }
    @($out)
}

# the banner's rows as segments, one array per row: the logo (ascii.txt's art: '.' = the white stroke, '+' / '=' =
# the red one, drawn as solid blocks) and beside it user@pc, a rule, each line's label in the logo's red and its value,
# then a strip of the palette, centred on the logo's height. Narrower than $Width = the facts under the logo. Pure.
function ConvertTo-AkariBannerRows($Art, $Lines, [string]$User = '', [string]$Computer = '', [int]$Width = 120) {
    $art = @($Art | ForEach-Object { "$_" })
    $artW = [int]($art | Measure-Object Length -Maximum).Maximum
    $info = [Collections.Generic.List[object]]::new()
    if ($User -or $Computer) {
        $info.Add(@(@{ Text = $User; Color = 'Logo' }, @{ Text = '@'; Color = 'DarkGray' }, @{ Text = $Computer; Color = 'Logo' }))
        $info.Add(@(@{ Text = ([string][char]0x2500) * ($User.Length + 1 + $Computer.Length); Color = 'DarkGray' }))
    }
    $labelW = [int](@($Lines | ForEach-Object { $_.Label.Length }) + 0 | Measure-Object -Maximum).Maximum
    foreach ($l in @($Lines)) { $info.Add(@(@{ Text = $l.Label.PadRight($labelW); Color = 'Logo' }, @{ Text = '  '; Color = 'DarkGray' }, @{ Text = $l.Value; Color = 'White' })) }
    if (@($Lines).Count) {
        $info.Add(@())
        $info.Add(@(foreach ($c in 'DarkRed', 'Logo', 'Red', 'Yellow', 'Green', 'Cyan', 'Gray', 'White') { @{ Text = $AkariBlockFull * 3; Color = $c } }))
    }
    $infoW = [int](@($info | ForEach-Object { (@($_ | ForEach-Object { $_.Text }) -join '').Length }) + 0 | Measure-Object -Maximum).Maximum
    $logo = foreach ($r in $art) {
        , @(foreach ($m in [regex]::Matches($r.PadRight($artW), '[+=]+|\.+| +')) {
            $t = $m.Value
            if ($t[0] -eq ' ') { @{ Text = $t; Color = 'Gray' } }
            elseif ($t[0] -eq '.') { @{ Text = $AkariBlockFull * $t.Length; Color = 'LogoWhite' } }
            else { @{ Text = $AkariBlockFull * $t.Length; Color = 'Logo' } }
        })
    }
    $logo = @($logo)
    $rows = [Collections.Generic.List[object]]::new()
    if (-not $info.Count -or 2 + $artW + 4 + $infoW -gt $Width) {
        foreach ($r in $logo) { $rows.Add(@(@{ Text = '  '; Color = 'Gray' }) + $r) }
        if ($info.Count -and $logo.Count) { $rows.Add(@()) }
        foreach ($r in $info) { $rows.Add(@(@{ Text = '  '; Color = 'Gray' }) + $r) }
        return @($rows)
    }
    $top = [int][Math]::Max(0, [Math]::Floor(($logo.Count - $info.Count) / 2))
    $n = [Math]::Max($logo.Count, $top + $info.Count)
    for ($i = 0; $i -lt $n; $i++) {
        $row = @(@{ Text = '  '; Color = 'Gray' })
        $row += if ($i -lt $logo.Count) { $logo[$i] } else { , @{ Text = ' ' * $artW; Color = 'Gray' } }
        $k = $i - $top
        if ($k -ge 0 -and $k -lt $info.Count -and @($info[$k]).Count) { $row += @(@{ Text = '    '; Color = 'Gray' }) + $info[$k] }
        $rows.Add($row)
    }
    @($rows)
}

# ---- the progress bar: the console's last line, under the log, while a Run or a download goes on. Only where
# Akari.ps1 sets $AkariConsoleBars (its consoles that run changes: One-click, -Resume, -FirstSignIn); never in tests.

# one bar as segments: the label, the bar (filled in the logo's red), the percentage, then the detail cut to fit
# $Width. $Total 0 = no percentage (a download of unknown size). Pure.
function ConvertTo-AkariBarLine([string]$Label, [double]$Done, [double]$Total, [string]$Detail = '', [int]$Width = 100) {
    $barW = [int][Math]::Max(10, [Math]::Min(30, $Width - 50))
    $pct = if ($Total -gt 0) { [Math]::Min(1.0, [Math]::Max(0.0, $Done / $Total)) } else { 0.0 }
    $filled = [int][Math]::Floor($pct * $barW)
    $seg = @(
        @{ Text = '  '; Color = 'Gray' }
        @{ Text = $Label.PadRight(12); Color = 'White' }
        @{ Text = $AkariBlockFull * $filled; Color = 'Logo' }
        @{ Text = $AkariBlockLight * ($barW - $filled); Color = 'DarkGray' }
        @{ Text = $(if ($Total -gt 0) { ' {0,4}%' -f [int][Math]::Floor($pct * 100) } else { '      ' }); Color = 'White' }
    )
    $used = 2 + 12 + $barW + 6
    $room = $Width - $used - 2
    if ($Detail -and $room -gt 3) {
        $d = if ($Detail.Length -gt $room) { $Detail.Substring(0, $room - 1) + [char]0x2026 } else { $Detail }
        $seg += @{ Text = "  $d"; Color = 'DarkGray' }
    }
    $seg
}

# "3.21 MB / 13.13 MB" (or just "3.21 MB" without a size). Pure.
function Format-AkariDownloaded([double]$Done, [double]$Total) {
    $ci = [Globalization.CultureInfo]::InvariantCulture
    if ($Total -gt 0) { [string]::Format($ci, '{0:0.00} MB / {1:0.00} MB', $Done / 1MB, $Total / 1MB) } else { [string]::Format($ci, '{0:0.00} MB', $Done / 1MB) }
}

function Test-AkariConsoleBars {
    [bool](Get-Variable AkariConsoleBars -ValueOnly -ErrorAction SilentlyContinue) -and -not [Console]::IsOutputRedirected -and
        $null -eq (Get-Variable LogQueue -ValueOnly -ErrorAction SilentlyContinue)
}

# sets the Run's ($Kind Run) or a download's (Download, drawn over the Run's while it lasts) bar and draws it
function Show-AkariConsoleBar([string]$Kind, [string]$Label, [double]$Done, [double]$Total, [string]$Detail = '') {
    if (-not (Test-AkariConsoleBars)) { return }
    $b = @{ Label = $Label; Done = $Done; Total = $Total; Detail = $Detail }
    if ($Kind -eq 'Download') { $script:AkariBarDownload = $b } else { $script:AkariBarRun = $b }
    Write-AkariConsoleBarLine
}

# takes a bar away (none named = both) and draws what is left
function Clear-AkariConsoleBar([string]$Kind = '') {
    if ($Kind -ne 'Run') { $script:AkariBarDownload = $null }
    if ($Kind -ne 'Download') { $script:AkariBarRun = $null }
    Hide-AkariConsoleBarLine
    Write-AkariConsoleBarLine
}

# the bar's line drawn again (after a log line), or nothing without a bar
function Write-AkariConsoleBarLine {
    $b = if ($script:AkariBarDownload) { $script:AkariBarDownload } else { $script:AkariBarRun }
    if (-not $b -or -not (Test-AkariConsoleBars)) { return }
    try {
        $w = [Math]::Max(40, [Console]::WindowWidth - 1)
        [Console]::Out.Write("`r")
        Write-AkariSegments (ConvertTo-AkariBarLine $b.Label $b.Done $b.Total $b.Detail $w)
        if (Test-AkariConsoleVt) { [Console]::Out.Write("$([char]27)[K") }
        $script:AkariBarShown = $true
    } catch { }
}

# wipes the bar's line, so a log line can take its place
function Hide-AkariConsoleBarLine {
    if (-not $script:AkariBarShown) { return }
    $script:AkariBarShown = $false
    try {
        if (Test-AkariConsoleVt) { [Console]::Out.Write("`r$([char]27)[K") }
        else { [Console]::Out.Write("`r" + (' ' * [Math]::Max(1, [Console]::WindowWidth - 1)) + "`r") }
    } catch { }
}
