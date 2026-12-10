# Helpers for Customize\Region (dot-sourced by its blocks). The format Tweaks change Control Panel\International
# values, whose Windows default is this PC's own region: dd/MM/yyyy here, M/d/yyyy there. So "Default" is the value
# a fresh CultureInfo for the user's locale reports (the locale's own, not the one this user edited), never one
# country's pattern. Windows stores every one of them as REG_SZ.
$AkariRegionKey = 'HKCU:\Control Panel\International'

# This PC's user locale ('en-US'), $null when it can't be read.
function Get-AkariRegionLocale {
    $v = Get-AkariRegValue $AkariRegionKey 'LocaleName'
    if ($v) { [string]$v } else { $null }
}

# A fresh CultureInfo for that locale: its patterns are the locale's, not the user's edited ones.
function Get-AkariRegionCulture {
    $name = Get-AkariRegionLocale
    if (-not $name) { return $null }
    try { return [Globalization.CultureInfo]::new($name) } catch { return $null }
}

# The locale's own value for one International value name ('' when the locale doesn't say).
function Get-AkariRegionDefault([string]$Name) {
    $c = Get-AkariRegionCulture
    if (-not $c) { return '' }
    switch ($Name) {
        'sShortTime' { $c.DateTimeFormat.ShortTimePattern }
        'sTimeFormat' { $c.DateTimeFormat.LongTimePattern }
        'sShortDate' { $c.DateTimeFormat.ShortDatePattern }
        'sDecimal' { $c.NumberFormat.NumberDecimalSeparator }
        'sList' { $c.TextInfo.ListSeparator }
        # .NET counts Sunday as 0; Windows' iFirstDayOfWeek counts Monday as 0 and Sunday as 6
        'iFirstDayOfWeek' { [string]((([int]$c.DateTimeFormat.FirstDayOfWeek) + 6) % 7) }
        default { '' }
    }
}

# One value as this user has it ('' when missing).
function Get-AkariRegionValue([string]$Name) { [string](Get-AkariRegValue $AkariRegionKey $Name) }

# Writes one value: a value, or 'Default' for the locale's own. The locale has no value for it = removed.
function Set-AkariRegionValue([string]$Name, [string]$Value) {
    if ($Value -eq 'Default') { $Value = Get-AkariRegionDefault $Name }
    if ($Value) { Set-Reg $AkariRegionKey $Name $Value 'String' } else { Remove-Reg $AkariRegionKey $Name }
}
