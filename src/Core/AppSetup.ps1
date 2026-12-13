# AppSetup: helpers for app installs and removals (Tweaks\Apps): downloads, autostart, background updaters, shortcuts,
# MSI uninstalls and self-uninstalling Windows tools. No app-specific logic here. HKCU and user folders go to the real
# user (rule 6).

# files not on winget still come from the AkariOS-Files release (plan section 11 step 6 moves them to this repo's Releases)
$AkariFilesUrl = 'https://github.com/isleap9/AkariOS-Files/releases/download/Files'

# downloads $Name from AkariOS-Files to $OutFile (its folder is created); returns $OutFile
function Save-AkariFile([string]$Name, [string]$OutFile) {
    New-Item (Split-Path $OutFile) -ItemType Directory -Force -ErrorAction SilentlyContinue | Out-Null
    Save-AkariUrl "$AkariFilesUrl/$Name" $OutFile
    $OutFile
}

# downloads $Url to $OutFile. In a console Run (One-click, -Resume) it streams with a live progress bar at the last
# line (ZOICWARE's download bar, ideas only; Core\Console.ps1), drawn over the Run's bar and cleared at the end;
# anywhere else (the GUI, tests, a redirected CLI) a plain Invoke-WebRequest. Throws on failure.
function Save-AkariUrl([string]$Url, [string]$OutFile, [string]$Label = 'Downloading') {
    $bars = (Get-Command Test-AkariConsoleBars -ErrorAction SilentlyContinue) -and (Test-AkariConsoleBars)
    if (-not $bars) {
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest $Url -OutFile $OutFile -UseBasicParsing -ErrorAction Stop
        return
    }
    try {
        $req = [Net.HttpWebRequest]::Create($Url)
        $req.UserAgent = 'AkariOS'
        $resp = $req.GetResponse()
        $total = [double]$resp.ContentLength
        $in = $resp.GetResponseStream()
        $out = [IO.File]::Create($OutFile)
        try {
            $buf = New-Object byte[] 131072
            $done = 0.0; $last = -1
            while (($n = $in.Read($buf, 0, $buf.Length)) -gt 0) {
                $out.Write($buf, 0, $n); $done += $n
                $pct = if ($total -gt 0) { [int](100 * $done / $total) } else { [int]($done / 1MB) }
                if ($pct -ne $last) { Show-AkariConsoleBar 'Download' $Label $done $total (Format-AkariDownloaded $done $total); $last = $pct }
            }
        } finally { $out.Close(); $in.Close(); $resp.Close() }
        Clear-AkariConsoleBar 'Download'
    } catch {
        Clear-AkariConsoleBar 'Download'
        $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest $Url -OutFile $OutFile -UseBasicParsing -ErrorAction Stop
    }
}

# removes autostart Run values whose name matches one of $Names (wildcards allowed): the real user's, and the
# machine's 64- and 32-bit ones ($Keys: for tests)
function Remove-AkariStartup([string[]]$Names, [string[]]$Keys = @('HKCU:\Software\Microsoft\Windows\CurrentVersion\Run',
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run')) {
    foreach ($k in $Keys) {
        $key = Get-Item (Resolve-AkariRegPath $k) -ErrorAction SilentlyContinue
        if (-not $key) { continue }
        foreach ($v in $key.GetValueNames()) {
            if (@($Names | Where-Object { $v -like $_ }).Count) { Remove-Reg $k $v }
        }
    }
}

# sc.exe delete, behind a function (rule 12)
function Remove-AkariService([string]$Name) { & sc.exe delete $Name 2>&1 | Out-Null }

# an app's background updaters: services and scheduled tasks named like *$Name*, and Active Setup entries (they
# re-run setup at every sign-in) whose title is like *$ActiveSetup*
function Remove-AkariUpdaters([string]$Name, [string]$ActiveSetup = $Name) {
    foreach ($s in @(Get-Service -ErrorAction SilentlyContinue | Where-Object { $_.Name -like "*$Name*" })) {
        Stop-Service $s.Name -Force -ErrorAction SilentlyContinue
        Remove-AkariService $s.Name
    }
    Get-ScheduledTask -ErrorAction SilentlyContinue | Where-Object { $_.TaskName -like "*$Name*" } |
        Unregister-ScheduledTask -Confirm:$false -ErrorAction SilentlyContinue
    Get-ChildItem 'HKLM:\Software\Microsoft\Active Setup\Installed Components' -ErrorAction SilentlyContinue |
        Where-Object { "$((Get-ItemProperty $_.PSPath -ErrorAction SilentlyContinue).'(default)')" -like "*$ActiveSetup*" } |
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
}

# a Start-menu shortcut for every user (for apps that are only an .exe in a folder)
function New-AkariShortcut([string]$Name, [string]$Target) {
    $s = (New-Object -ComObject WScript.Shell).CreateShortcut("$env:ProgramData\Microsoft\Windows\Start Menu\Programs\$Name.lnk")
    $s.TargetPath = $Target
    $s.WorkingDirectory = Split-Path $Target
    $s.Save()
}

# MSI products whose display name is like $Name (both registry views): @{ Name; Code }
function Get-AkariMsi([string]$Name) {
    foreach ($k in 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\*') {
        Get-ItemProperty $k -ErrorAction SilentlyContinue | Where-Object { $_.DisplayName -like $Name } |
            ForEach-Object { [pscustomobject]@{ Name = $_.DisplayName; Code = $_.PSChildName } }
    }
}

# uninstalls every MSI product like $Name, silently, no restart (msiexec behind a function, rule 12)
function Uninstall-AkariMsi([string]$Name) {
    foreach ($p in @(Get-AkariMsi $Name)) {
        Write-Log "Uninstalling: $($p.Name)"
        Start-Process 'msiexec.exe' -ArgumentList "/x $($p.Code) /qn /norestart" -Wait -NoNewWindow
    }
}

# a Windows tool that uninstalls itself with /Uninstall (Remote Desktop Connection, Windows 10's Snipping Tool) and
# then shows a window: started, and that window closed once it appears (10 s at most)
function Invoke-AkariSelfUninstall([string]$Exe, [string]$Process) {
    if (-not (Test-Path $Exe)) { return }
    Start-Process $Exe -ArgumentList '/Uninstall' -ErrorAction SilentlyContinue
    for ($i = 0; $i -lt 100; $i++) {
        Start-Sleep -Milliseconds 100
        $p = Get-Process -Name $Process -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 }
        if ($p) { break }
    }
    Stop-Process -Name $Process -Force -ErrorAction SilentlyContinue
    Start-Sleep -Seconds 1
}

# the .exe of a portable winget package (winget unpacks it under WinGet\Packages\<id>_<source>, no Start-menu entry)
function Get-AkariWingetExe([string]$Id, [string]$Filter) {
    foreach ($root in "$env:LOCALAPPDATA\Microsoft\WinGet\Packages", "$env:ProgramFiles\WinGet\Packages") {
        $d = Get-ChildItem $root -Directory -Filter "$($Id)_*" -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($d) {
            $f = Get-ChildItem $d.FullName -Recurse -Filter $Filter -ErrorAction SilentlyContinue | Select-Object -First 1
            if ($f) { return $f.FullName }
        }
    }
    $null
}

# where a program is: the portable winget copy of $Id, else the first $Exe (wildcards allowed) at most two folders
# down in Program Files ($Roots: for tests); $null when it is not there
function Find-AkariProgram([string]$Id, [string]$Exe, [string[]]$Roots = @($env:ProgramFiles, ${env:ProgramFiles(x86)})) {
    $p = Get-AkariWingetExe $Id $Exe
    if ($p) { return $p }
    foreach ($root in @($Roots | Where-Object { $_ })) {
        $f = Get-ChildItem -LiteralPath $root -Recurse -Depth 2 -Filter $Exe -File -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($f) { return $f.FullName }
    }
    $null
}

# opens a tool (a Tools check): installs winget package $Id first when its program $Exe is not on the PC
function Open-AkariWingetTool([string]$Id, [string]$Exe) {
    $path = Find-AkariProgram $Id $Exe
    if (-not $path) {
        Install-AkariWingetPackage $Id
        $path = Find-AkariProgram $Id $Exe
    }
    if (-not $path) { throw "$Id is installed, but $Exe was not found" }
    Start-Process -FilePath $path
}

# reg.exe, for what PowerShell can't do (load / unload a hive, import a .reg file with an app's own value types);
# returns the exit code. Tests mock this.
# An advanced function ([Parameter]) takes the Runner's -ErrorAction Stop, and in 5.1 that turns reg.exe's stderr
# (it prints "The operation completed successfully." there) into a thrown error: Continue here.
function Invoke-AkariRegExe {
    param([Parameter(ValueFromRemainingArguments = $true)][string[]]$Arguments)
    $ErrorActionPreference = 'Continue'
    & "$env:SystemRoot\System32\reg.exe" @Arguments 2>&1 | Out-Null
    $LASTEXITCODE
}

# writes a Store app's own settings (the real user's Packages\<family>\Settings\settings.dat): the hive is loaded at
# HKLM\AkariAppHive, $RegText (a .reg file whose keys start [HKEY_LOCAL_MACHINE\AkariAppHive) is imported, the hive
# unloaded. The app must not be running; Windows lets go of a just closed app's hive a moment later, so the load (and
# the unload) is tried again for up to 3 seconds. $false when the app has no settings yet or the hive would not load.
function Import-AkariAppSettings([string]$Family, [string]$RegText) {
    $dat = Join-Path (Get-AkariUserFolder 'Local AppData') "Packages\$Family\Settings\settings.dat"
    if (-not (Test-Path -LiteralPath $dat)) { return $false }
    $file = Join-Path $env:TEMP "akari-$Family.reg"
    Set-Content -LiteralPath $file -Value $RegText -Encoding Unicode
    for ($n = 0; (Invoke-AkariRegExe load 'HKLM\AkariAppHive' $dat) -ne 0; $n++) { if ($n -ge 12) { return $false }; Start-Sleep -Milliseconds 250 }
    try { [void](Invoke-AkariRegExe import $file) }
    finally {
        [gc]::Collect()
        for ($n = 0; (Invoke-AkariRegExe unload 'HKLM\AkariAppHive') -ne 0 -and $n -lt 12; $n++) { [gc]::Collect(); Start-Sleep -Milliseconds 250 }
    }
    Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue
    $true
}

# reads a Store app's own settings without touching them: a copy of the real user's settings.dat is loaded at
# HKLM\AkariAppRead, exported with reg.exe (it writes the app's value types as hex(...), which .NET can't read), unloaded.
# 'Key\Name' -> [byte[]]; @{} when the app has no settings yet; $null when they can't be read (the app holds the file).
function Read-AkariAppSettings([string]$Family) {
    $dat = Join-Path (Get-AkariUserFolder 'Local AppData') "Packages\$Family\Settings\settings.dat"
    if (-not (Test-Path -LiteralPath $dat)) { return @{} }
    $dir = Join-Path $env:TEMP "akari-read-$PID"
    try {
        New-Item $dir -ItemType Directory -Force | Out-Null
        try { Copy-Item -LiteralPath $dat -Destination "$dir\settings.dat" -ErrorAction Stop } catch { return $null }
        foreach ($log in 'LOG1', 'LOG2') { Copy-Item -LiteralPath "$dat.$log" -Destination "$dir\settings.dat.$log" -ErrorAction SilentlyContinue }
        if ((Invoke-AkariRegExe load 'HKLM\AkariAppRead' "$dir\settings.dat") -ne 0) { return $null }
        try { $code = Invoke-AkariRegExe export 'HKLM\AkariAppRead' "$dir\settings.reg" /y }
        finally { [void](Invoke-AkariRegExe unload 'HKLM\AkariAppRead') }
        if ($code -ne 0 -or -not (Test-Path -LiteralPath "$dir\settings.reg")) { return $null }
        ConvertFrom-AkariRegExport (Get-Content -LiteralPath "$dir\settings.reg" -Raw) 'HKEY_LOCAL_MACHINE\AkariAppRead'
    } finally { Remove-Item -LiteralPath $dir -Recurse -Force -ErrorAction SilentlyContinue }
}

# the hex values of .reg text (reg export) under the key $Root: 'Key\Name' (relative to $Root) -> [byte[]]. Pure.
function ConvertFrom-AkariRegExport([string]$Text, [string]$Root) {
    $values = @{}
    $key = $null
    foreach ($line in ($Text -replace '\\\r?\n\s*', '') -split '\r?\n') {
        if ($line -match '^\[(.*)\]\s*$') {
            $k = $Matches[1]
            $key = if ($k -eq $Root) { '' } elseif ($k.StartsWith("$Root\", 'OrdinalIgnoreCase')) { $k.Substring($Root.Length + 1) } else { $null }
            continue
        }
        if ($null -eq $key -or $line -notmatch '^"((?:[^"\\]|\\.)*)"=hex(?:\([0-9a-fA-F]+\))?:([0-9a-fA-F,]*)\s*$') { continue }
        $name = $Matches[1] -replace '\\(.)', '$1'
        $hex = $Matches[2]
        $bytes = ConvertFrom-AkariHex $hex
        $values[$(if ($key) { "$key\$name" } else { $name })] = $bytes
    }
    $values
}

# State of a Store app's settings from the first byte of each value. $Rows: @{ Name = 'Key\Name'; Value; Default }.
# Optimized when every value is Value; Default when every value is Default or unset (no settings yet = Default);
# else Custom. Unknown when they can't be read.
function Get-AkariAppSettingState([string]$Family, $Rows) {
    $v = Read-AkariAppSettings $Family
    if ($null -eq $v) { return 'Unknown' }
    $opt = $true; $def = $true
    foreach ($r in $Rows) {
        $b = $v[$r.Name]
        $first = if ($b -and $b.Count) { [int]$b[0] } else { $null }
        if ($first -ne $r.Value) { $opt = $false }
        if ($null -ne $first -and $first -ne $r.Default) { $def = $false }
    }
    if ($opt) { 'Optimized' } elseif ($def) { 'Default' } else { 'Custom' }
}

# imports .reg text with reg.exe; its HKEY_CURRENT_USER keys go to the real user (rule 6). Returns reg.exe's exit code.
# a key as one comparable text: lower case, the .reg hive names as the Tweaks' (HKCU:, HKLM:, HKCR = HKLM:\SOFTWARE\Classes),
# ControlSet001 as CurrentControlSet. Pure.
function ConvertTo-AkariRegKeyText([string]$Key) {
    $k = $Key.Trim().TrimEnd('\')
    foreach ($p in @(@('Registry::', ''), @('HKEY_CURRENT_USER', 'HKCU:'), @('HKEY_LOCAL_MACHINE', 'HKLM:'), @('HKEY_CLASSES_ROOT', 'HKLM:\SOFTWARE\Classes'),
            @('HKCR:', 'HKLM:\SOFTWARE\Classes'), @('HKEY_USERS', 'HKU:'))) {
        if ($k.StartsWith($p[0], [StringComparison]::OrdinalIgnoreCase)) { $k = $p[1] + $k.Substring($p[0].Length) }
    }
    $k.ToLowerInvariant() -replace '\\controlset001\\', '\currentcontrolset\'
}

# a .reg key as a Tweaks path (HKCU:, HKLM:; HKEY_CLASSES_ROOT as HKLM:\SOFTWARE\Classes). Pure.
function ConvertTo-AkariRegPath([string]$Key) {
    $k = $Key.Trim().TrimEnd('\')
    if ($k.StartsWith('Registry::', [StringComparison]::OrdinalIgnoreCase)) { $k = $k.Substring(10) }
    foreach ($p in @(@('HKEY_CURRENT_USER', 'HKCU:'), @('HKEY_LOCAL_MACHINE', 'HKLM:'), @('HKEY_CLASSES_ROOT', 'HKLM:\SOFTWARE\Classes'),
            @('HKEY_USERS', 'HKU:'))) {
        if ($k.StartsWith($p[0], [StringComparison]::OrdinalIgnoreCase)) { return $p[1] + '\' + $k.Substring($p[0].Length).TrimStart('\') }
    }
    $k
}

# one .reg value line as a Registry row (@{ Path; Name; Type; Value; Default }) for Set-Reg / Invoke-AkariRegistry, or
# $null for a type AkariOS has no row for. A Binary is [byte[]], as the hex text has it. Pure.
function ConvertTo-AkariRegRow([string]$Path, [string]$Name, [string]$Data) {
    $type = ''; $value = $null
    if ($Data -match '^"(.*)"$') { $type = 'String'; $value = $Matches[1] -replace '\\\\', '\' -replace '\\"', '"' }
    elseif ($Data -match '^dword:([0-9a-fA-F]{1,8})$') { $type = 'DWord'; $value = [Convert]::ToUInt32($Matches[1], 16) }
    elseif ($Data -match '^hex(?:\(([^)]+)\))?:(.*)$') {
        $t = if ($Matches[1]) { $Matches[1].ToLowerInvariant() } else { '3' }
        $b = ConvertFrom-AkariHex $Matches[2]
        $s = [Text.Encoding]::Unicode.GetString($b).TrimEnd([char]0)
        if ($t -eq '1') { $type = 'String'; $value = $s }
        elseif ($t -eq '2') { $type = 'ExpandString'; $value = $s }
        elseif ($t -eq '3') { $type = 'Binary'; $value = $b }
        elseif ($t -eq '4' -and $b.Length -eq 4) { $type = 'DWord'; $value = [BitConverter]::ToUInt32($b, 0) }
        elseif ($t -eq '7') { $type = 'MultiString'; $value = @($s.Split([char]0) | Where-Object { $_ }) }
        elseif ($t -eq 'b' -and $b.Length -eq 8) { $type = 'QWord'; $value = [BitConverter]::ToInt64($b, 0) }
    }
    if (-not $type) { return $null }
    @{ Path = $Path; Name = $Name; Type = $type; Value = $value; Default = $null }
}

# the sections of a .reg text in $Keys as Registry rows, for the keys Windows refuses an admin's import of them. A
# value's continuation lines join first; a deleted key ([-Key]) and a type with no row give none. Pure.
function ConvertTo-AkariRegRows([string]$Text, $Keys) {
    $want = @{}
    foreach ($k in @($Keys | Where-Object { $_ })) { $want[(ConvertTo-AkariRegKeyText $k)] = $true }
    $rows = [System.Collections.Generic.List[hashtable]]::new()
    if (-not $want.Count) { return }
    $path = $null
    foreach ($line in ($Text -replace "\\\r?\n\s*", '' -split "`r?`n")) {
        $l = $line.Trim()
        if ($l -match '^\[(-?)(.+)\]$') {
            $path = if ($Matches[1] -or -not $want.ContainsKey((ConvertTo-AkariRegKeyText $Matches[2]))) { $null } else { ConvertTo-AkariRegPath $Matches[2] }
            continue
        }
        if (-not $path -or -not $l -or $l.StartsWith(';')) { continue }
        if ($l -notmatch '^(@|"((?:[^"\\]|\\.)*)")=(.*)$') { continue }
        $name = if ($Matches[1] -eq '@') { '(default)' } else { $Matches[2] -replace '\\\\', '\' -replace '\\"', '"' }
        $row = ConvertTo-AkariRegRow $path $name $Matches[3]
        if ($row) { $rows.Add($row) }
    }
    $rows.ToArray()
}

# .reg text without the values in $Skip ('<path>|<name>', the Tweaks' paths; '<path>|' = that whole key section),
# a value's continuation lines with it. One-click's left-out Tweaks (Get-AkariOneClickRegSkip). Pure.
function Remove-AkariRegTextValues([string]$Text, $Skip) {
    $set = @{}
    foreach ($s in @($Skip | Where-Object { $_ })) {
        $i = $s.LastIndexOf('|')
        $set["$(ConvertTo-AkariRegKeyText $s.Substring(0, $i))|$($s.Substring($i + 1).ToLowerInvariant())"] = $true
    }
    if (-not $set.Count) { return $Text }
    $out = [Text.StringBuilder]::new()
    $key = $null; $dropKey = $false; $dropping = $false
    foreach ($line in ($Text -split '(?<=\n)')) {
        $l = $line.Trim()
        if ($l -match '^\[-?(.+)\]$') {
            $key = ConvertTo-AkariRegKeyText $Matches[1]
            $dropKey = $set.ContainsKey("$key|"); $dropping = $false
            if (-not $dropKey) { [void]$out.Append($line) }
            continue
        }
        if ($dropKey) { continue }
        if ($dropping) { $dropping = $l.EndsWith('\'); continue }
        if ($key -and $l -match '^(@|"((?:[^"\\]|\\.)*)")=') {
            $name = if ($Matches[1] -eq '@') { '(default)' } else { $Matches[2] -replace '\\\\', '\' -replace '\\"', '"' }
            if ($set.ContainsKey("$key|$($name.ToLowerInvariant())")) { $dropping = $l.EndsWith('\'); continue }
        }
        [void]$out.Append($line)
    }
    $out.ToString()
}

function Import-AkariRegText([string]$Text) {
    $Text = $Text -replace '\[(-?)HKEY_CURRENT_USER\\', "[`$1HKEY_USERS\$(Get-AkariUserSid)\"
    $file = Join-Path $env:TEMP "akari-import-$PID.reg"
    Set-Content -LiteralPath $file -Value $Text -Encoding Unicode
    try { Invoke-AkariRegExe import $file } finally { Remove-Item -LiteralPath $file -ErrorAction SilentlyContinue }
}

# the keys of a .reg text Windows refuses, after its import failed (reg.exe says only that one did): its keys imported
# again in halves, down to the single ones that fail. At most $Max of them.
function Get-AkariRegRefused([string]$Text, [int]$Max = 5) {
    $keys = @([regex]::Matches($Text, '(?ms)^\[.*?(?=^\[|\z)') | ForEach-Object { $_.Value })
    $todo = [System.Collections.Generic.Stack[object]]::new()
    $todo.Push($keys)
    $found = 0
    while ($todo.Count -and $found -lt $Max) {
        $part = @($todo.Pop())
        if (-not $part.Count -or (Import-AkariRegText ("Windows Registry Editor Version 5.00`r`n`r`n" + ($part -join "`r`n"))) -eq 0) { continue }
        if ($part.Count -eq 1) { $found++; ($part[0] -split "`r?`n")[0].Trim().Trim('[', ']'); continue }
        $half = [int][Math]::Floor($part.Count / 2)
        $todo.Push(@($part[$half..($part.Count - 1)]))
        $todo.Push(@($part[0..($half - 1)]))
    }
}
