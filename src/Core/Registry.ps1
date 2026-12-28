# Registry helpers. HKCU paths always resolve to the real logged-in user's hive (AGENTS.md rule 6),
# so an Akari elevated with another admin account still changes the user sitting at the desk.

# $script:AkariUserSid overrides the detected user (set by Phases when resuming as SYSTEM, and by tests)
function Get-AkariUserSid {
    if ($script:AkariUserSid) { return $script:AkariUserSid }
    if (-not $script:AkariDetectedSid) {
        $sid = $null
        try {
            $session = (Get-Process -Id $PID).SessionId
            $explorer = Get-CimInstance Win32_Process -Filter "Name='explorer.exe' AND SessionId=$session" -ErrorAction Stop | Select-Object -First 1
            if ($explorer) { $sid = (Invoke-CimMethod -InputObject $explorer -MethodName GetOwnerSid -ErrorAction Stop).Sid }
        } catch { }
        if (-not $sid) { $sid = [Security.Principal.WindowsIdentity]::GetCurrent().User.Value }
        $script:AkariDetectedSid = $sid
    }
    $script:AkariDetectedSid
}

function Resolve-AkariRegPath([string]$Path) {
    if ($Path -match '^(HKCU:|HKEY_CURRENT_USER)\\?(.*)$') {
        return "Registry::HKEY_USERS\$(Get-AkariUserSid)\$($Matches[2])"
    }
    $Path
}

# a folder of the real logged-in user (rule 6: not the elevated account's), e.g. 'AppData', 'Local AppData', 'Desktop',
# 'Programs' (their Start menu programs), 'Downloads': read from their Shell Folders, else built from their profile path
function Get-AkariUserFolder([string]$Name) {
    # Shell Folders names Downloads by its known-folder GUID
    $value = if ($Name -eq 'Downloads') { '{374DE290-123F-4565-9164-39C4925E467B}' } else { $Name }
    $p = Get-AkariRegValue 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders' $value
    if ($p) { return $p }
    $profile = Get-AkariRegValue "HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\$(Get-AkariUserSid)" 'ProfileImagePath'
    if (-not $profile) { $profile = $env:USERPROFILE }
    switch ($Name) {
        'AppData' { "$profile\AppData\Roaming" }
        'Local AppData' { "$profile\AppData\Local" }
        'Programs' { "$profile\AppData\Roaming\Microsoft\Windows\Start Menu\Programs" }
        default { "$profile\$Name" }
    }
}

# Paths are literal everywhere (-LiteralPath): a key named '*' (HKEY_CLASSES_ROOT\* = all files) must never act as a
# wildcard. A key's unnamed value is Name '(default)'.

# Reads go through .NET's registry API: the PowerShell provider takes ~0.4 s per read under HKLM:\SOFTWARE\Classes
# (the context menu Tweaks), .NET ~1 ms. Same results: ExpandStrings come back expanded, a missing key or value is
# $null. Any other path form, or a key .NET can't open, is read through the provider as before.

# a provider path (HKLM:\..., Registry::<hive>\...) -> @{ Hive (a RegistryHive name); Sub (the subkey, '' = the hive) },
# or $null for any other form. Pure.
function Split-AkariRegPath([string]$Path) {
    $hives = @{
        HKLM = 'LocalMachine'; HKEY_LOCAL_MACHINE = 'LocalMachine'; HKCU = 'CurrentUser'; HKEY_CURRENT_USER = 'CurrentUser'
        HKU = 'Users'; HKEY_USERS = 'Users'; HKCR = 'ClassesRoot'; HKEY_CLASSES_ROOT = 'ClassesRoot'
        HKCC = 'CurrentConfig'; HKEY_CURRENT_CONFIG = 'CurrentConfig'
    }
    if ($Path -match '^(?:Registry::(?<h>[A-Z_]+)|(?<h>HKLM):)(?:\\+(?<s>.*?))?\\*$' -and $hives.ContainsKey($Matches.h)) {
        @{ Hive = $hives[$Matches.h]; Sub = [string]$Matches.s }
    }
}

# runs $Read with the opened key (read only; $null when it is missing) -> its result; throws when .NET can't open it
function Use-AkariRegKey($Parts, [scriptblock]$Read) {
    $base = [Microsoft.Win32.RegistryKey]::OpenBaseKey($Parts.Hive, [Microsoft.Win32.RegistryView]::Default)
    try {
        $k = if ($Parts.Sub) { $base.OpenSubKey($Parts.Sub) } else { $base }
        try { , (& $Read $k) } finally { if ($k -and $k -ne $base) { $k.Dispose() } }
    } finally { $base.Dispose() }
}

# $null when the key or value is absent; DWords come back unsigned. A key Windows denies reading sets
# $script:AkariRegReadDenied (Get-AkariRegistryState leaves the row out).
function Get-AkariRegValue([string]$Path, [string]$Name) {
    $script:AkariRegReadDenied = $false
    $p = Resolve-AkariRegPath $Path
    $parts = Split-AkariRegPath $p
    $read = $false
    if ($parts) {
        try {
            $v = Use-AkariRegKey $parts { param($k) if ($k) { , $k.GetValue($(if ($Name -eq '(default)') { '' } else { $Name })) } }
            $read = $true
        } catch {
            $e = $_.Exception
            while ($e.InnerException) { $e = $e.InnerException }
            if ($e -is [System.UnauthorizedAccessException] -or $e -is [System.Security.SecurityException]) { $script:AkariRegReadDenied = $true }
        }
    }
    if (-not $read -and -not $script:AkariRegReadDenied) { $v = (Get-ItemProperty -LiteralPath $p -Name $Name -ErrorAction SilentlyContinue).$Name }
    if ($v -is [int] -and $v -lt 0) { return [BitConverter]::ToUInt32([BitConverter]::GetBytes($v), 0) }
    $v
}

function Set-Reg($Path, $Name, $Value, $Type = 'DWord') {
    $p = Resolve-AkariRegPath $Path
    # New-Item takes the path literally (no wildcards)
    if (-not (Test-Path -LiteralPath $p)) { New-Item -Path $p -Force | Out-Null }
    # the registry provider wants a signed Int32 for DWords above 2^31
    if ($Type -eq 'DWord' -and [double]$Value -gt [int]::MaxValue) { $Value = [BitConverter]::ToInt32([BitConverter]::GetBytes([uint32]$Value), 0) }
    New-ItemProperty -LiteralPath $p -Name $Name -Value $Value -PropertyType $Type -Force | Out-Null
}

function Remove-Reg($Path, $Name) {
    $p = Resolve-AkariRegPath $Path
    if ($Name -eq '(default)') {
        # Remove-ItemProperty can't remove a key's unnamed value
        $k = Get-Item -LiteralPath $p -ErrorAction SilentlyContinue
        if ($k) { $w = $k.OpenSubKey('', $true); try { $w.DeleteValue('', $false) } finally { $w.Close() } }
        return
    }
    Remove-ItemProperty -LiteralPath $p -Name $Name -ErrorAction SilentlyContinue
}

# 'ab,01,ff' -> [byte[]] (a data .psd1 can't hold [byte[]], so binary values are kept as .reg-style hex text). Pure.
function ConvertFrom-AkariHex([string]$Hex) {
    , [byte[]]@(if ($Hex) { $Hex.Split(',') | ForEach-Object { [Convert]::ToByte($_.Trim(), 16) } })
}

# a Default may be a per-OS map: @{ Win10 = 1; Win11 = 0 }
function Resolve-AkariDefault($Default) {
    if ($Default -is [hashtable] -and ($Default.ContainsKey('Win10') -or $Default.ContainsKey('Win11'))) {
        if ([Environment]::OSVersion.Version.Build -ge 22000) { return $Default['Win11'] }
        return $Default['Win10']
    }
    $Default
}

# $null expected = the value must be absent
function Test-AkariRegMatch($Current, $Expected) {
    if ($null -eq $Expected) { return $null -eq $Current }
    if ($null -eq $Current) { return $false }
    # "$_" per item: -join would use the source text of a number passed as an argument ('0x28', not '40'). A negative
    # Int32 is a DWord written as a hex literal (0xffc06700 parses as -4167936): compare it unsigned, as it is read back.
    $text = { param($x) if ($x -is [int] -and $x -lt 0) { "$([BitConverter]::ToUInt32([BitConverter]::GetBytes($x), 0))" } else { "$x" } }
    (@($Current | ForEach-Object { & $text $_ }) -join ',') -eq (@($Expected | ForEach-Object { & $text $_ }) -join ',')
}

# a key row has no Name: it is about the whole key. Its Value and Default are 'Key' (the key exists, created empty
# if missing) or $null (the key is deleted with everything in it).
function Test-AkariKeyRow([hashtable]$Entry) { -not $Entry.ContainsKey('Name') }

# 'Key' when the key exists, else $null
function Get-AkariRegKey([string]$Path) {
    $script:AkariRegReadDenied = $false
    $p = Resolve-AkariRegPath $Path
    $parts = Split-AkariRegPath $p
    if ($parts) {
        try { return $(if (Use-AkariRegKey $parts { param($k) $null -ne $k }) { 'Key' } else { $null }) }
        catch {
            $e = $_.Exception
            while ($e.InnerException) { $e = $e.InnerException }
            if ($e -is [System.UnauthorizedAccessException] -or $e -is [System.Security.SecurityException]) { $script:AkariRegReadDenied = $true }
        }
    }
    if (Test-Path -LiteralPath $p) { 'Key' } else { $null }
}

# ---- rows that own part of a value (plan docs/plans/2026-12-02-registry-parts.md). Entry: one 'name=value;' entry of a
# String (DirectXUserGlobalSettings); Value / Default = the entry's text, $null = the entry removed (the value too when
# no entry is left). Mask: some bits of a Binary (UserPreferencesMask); hex text or [byte[]], Value as long, Default at least as long (the whole value a write starts from).
function Test-AkariPartRow([hashtable]$Entry) { $null -ne $Entry.Entry -or $null -ne $Entry.Mask }

# hex text or bytes -> [byte[]] ($null stays $null). Pure.
function ConvertTo-AkariBytes($Data) {
    if ($null -eq $Data) { return $null }
    if ($Data -is [string]) { return , (ConvertFrom-AkariHex $Data) }
    , [byte[]]@($Data)
}

# 'a=1;b=0;' -> the entries in order, @{ Name; Value } (parts trimmed; 'a' alone = Value ''). Pure.
function ConvertFrom-AkariEntryText([string]$Text) {
    $out = [Collections.Generic.List[object]]::new()
    foreach ($part in "$Text".Split(';')) {
        $part = $part.Trim()
        if (-not $part) { continue }
        $nv = $part.Split([char[]]'=', 2)
        $out.Add(@{ Name = $nv[0].Trim(); Value = $(if ($nv.Count -eq 2) { $nv[1].Trim() } else { '' }) })
    }
    , $out.ToArray()
}

# an entry's text in $Text, or $null (names without case). Pure.
function Get-AkariEntryValue([string]$Text, [string]$Entry) {
    foreach ($p in (ConvertFrom-AkariEntryText $Text)) { if ($p.Name -eq $Entry) { return $p.Value } }
    $null
}

# $Text with the entry set to $Value ($null = removed), the others kept in order, a new one last; $null when no entry
# is left. Pure.
function Set-AkariEntryValue([string]$Text, [string]$Entry, $Value) {
    $pairs = [Collections.Generic.List[object]]::new()
    foreach ($p in (ConvertFrom-AkariEntryText $Text)) { $pairs.Add($p) }
    $i = -1
    for ($j = 0; $j -lt $pairs.Count; $j++) { if ($pairs[$j].Name -eq $Entry) { $i = $j; break } }
    if ($null -eq $Value) { if ($i -ge 0) { $pairs.RemoveAt($i) } }
    elseif ($i -ge 0) { $pairs[$i] = @{ Name = $pairs[$i].Name; Value = "$Value" } }
    else { $pairs.Add(@{ Name = $Entry; Value = "$Value" }) }
    if (-not $pairs.Count) { return $null }
    -join @(foreach ($p in $pairs) { "$($p.Name)=$($p.Value);" })
}

# the bytes AND the mask, as long as the mask (missing bytes read 0). Pure.
function Get-AkariMaskedBytes($Bytes, $Mask) {
    $b = ConvertTo-AkariBytes $Bytes; $m = ConvertTo-AkariBytes $Mask
    if ($null -eq $b) { return $null }
    , [byte[]]@(for ($i = 0; $i -lt $m.Length; $i++) { $(if ($i -lt $b.Length) { $b[$i] } else { 0 }) -band $m[$i] })
}

# $Current with the mask's bits taken from $Value, the rest kept; as long as the longer of the two. Pure.
function Merge-AkariMaskBytes($Current, $Value, $Mask) {
    $c = ConvertTo-AkariBytes $Current; $v = ConvertTo-AkariBytes $Value; $m = ConvertTo-AkariBytes $Mask
    if ($null -eq $c) { $c = [byte[]]@() }
    $n = [Math]::Max($c.Length, $m.Length)
    , [byte[]]@(for ($i = 0; $i -lt $n; $i++) {
        $cb = if ($i -lt $c.Length) { $c[$i] } else { 0 }
        $mb = if ($i -lt $m.Length) { $m[$i] } else { 0 }
        $vb = if ($i -lt $v.Length) { $v[$i] } else { 0 }
        ($cb -band (0xFF -bxor $mb)) -bor ($vb -band $mb)
    })
}

# what a part row's whole value becomes with its part set to $V (its Value or Default): the String with the entry set
# ($null: no entry left, delete the value), or the Binary with the mask's bits from $V (a missing value starts from
# the row's Default, which also replaces a value that isn't Binary or is shorter than it: UserPreferencesMask written
# as hex(2) or cut short). Reads the value now; every writer calls it first.
function Resolve-AkariPartValue([hashtable]$Entry, $V) {
    $cur = Get-AkariRegValue $Entry.Path $Entry.Name
    if ($null -ne $Entry.Entry) { return Set-AkariEntryValue $(if ($cur -is [string]) { $cur } else { '' }) $Entry.Entry $V }
    $def = ConvertTo-AkariBytes (Resolve-AkariDefault $Entry.Default)
    $base = if ($null -ne $cur -and $cur -isnot [string] -and @($cur).Count -ge $def.Length) { [byte[]]@($cur) } else { $def }
    , (Merge-AkariMaskBytes $base $V $Entry.Mask)
}

# what a row reads now, as its State compares it: a key row 'Key' / $null, an entry's text, the masked bytes, else the
# value
function Get-AkariRowValue([hashtable]$Entry) {
    if (Test-AkariKeyRow $Entry) { return Get-AkariRegKey $Entry.Path }
    $v = Get-AkariRegValue $Entry.Path $Entry.Name
    if ($null -ne $Entry.Entry) { return Get-AkariEntryValue $(if ($v -is [string]) { $v } else { '' }) $Entry.Entry }
    if ($null -ne $Entry.Mask) {
        if ($null -eq $v -or $v -is [string]) { return $null }
        return , (Get-AkariMaskedBytes ([byte[]]@($v)) $Entry.Mask)
    }
    , $v
}

# what a row reads when it holds $V, as Get-AkariRowValue gives it: an ExpandString expanded (%windir% -> C:\Windows),
# the masked bytes, an entry as text. Pure.
function Get-AkariRowExpected([hashtable]$Entry, $V) {
    if ($null -eq $V) { return $null }
    if ($null -ne $Entry.Mask) { return , (Get-AkariMaskedBytes $V $Entry.Mask) }
    if ($null -ne $Entry.Entry) { return "$V" }
    if ($Entry.Type -eq 'ExpandString' -and $V -is [string]) { return [Environment]::ExpandEnvironmentVariables($V) }
    , $V
}

# Registry entries are @{ Path; Name; Type; Value; Default } (Default $null = delete on Revert), or key rows
# @{ Path; Value; Default } (see Test-AkariKeyRow). Binary values: Type 'Binary', Value a [byte[]]. A row with Entry or
# Mask writes only its part (Test-AkariPartRow).
function Invoke-AkariRegistry([hashtable[]]$Entries, [ValidateSet('Apply', 'Revert')][string]$Mode) {
    foreach ($e in $Entries) {
        $v = if ($Mode -eq 'Apply') { $e.Value } else { Resolve-AkariDefault $e.Default }
        if (Test-AkariKeyRow $e) {
            $p = Resolve-AkariRegPath $e.Path
            if ($null -eq $v) { if (Test-Path -LiteralPath $p) { Remove-Item -LiteralPath $p -Recurse -Force } }
            elseif (-not (Test-Path -LiteralPath $p)) { New-Item -Path $p -Force | Out-Null }
        }
        else {
            if (Test-AkariPartRow $e) { $v = Resolve-AkariPartValue $e $v }
            if ($null -eq $v) { Remove-Reg $e.Path $e.Name } else { Set-Reg $e.Path $e.Name $v $e.Type }
        }
    }
}

function Get-AkariRegistryState([hashtable[]]$Entries) {
    try {
        $opt = $true; $def = $true; $read = 0
        for ($i = 0; $i -lt $Entries.Count; $i++) {
            $cur = Get-AkariRowValue $Entries[$i]
            # a key Windows denies reading can't be compared (Windows Security's WTDS): left out
            if ($null -eq $cur -and $script:AkariRegReadDenied) { continue }
            $read++
            if (-not (Test-AkariRegMatch $cur (Get-AkariRowExpected $Entries[$i] $Entries[$i].Value))) { $opt = $false }
            if (-not (Test-AkariRegMatch $cur (Get-AkariRowExpected $Entries[$i] (Resolve-AkariDefault $Entries[$i].Default)))) { $def = $false }
        }
        if ($Entries.Count -and -not $read) { return 'Unknown' }
        if ($opt) { return 'Optimized' }
        if ($def) { return 'Default' }
        'Custom'
    } catch { 'Unknown' }
}
