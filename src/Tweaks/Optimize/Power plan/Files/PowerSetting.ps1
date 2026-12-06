# From the native app (ADR 0014, N8): what the power setting Choices' blocks do (the native app runs them in C#:
# AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). A setting of the active plan, AC and DC alike, through
# powercfg; "Default" = the plan's own defaults, from where Windows keeps them (Balanced's for a copied plan).
$PowerKey = 'HKLM:\SYSTEM\CurrentControlSet\Control\Power'

function Get-PowerSettingIndexes($Sub, $Set) {
    $v = @(Invoke-AkariPowerCfg '/qh' 'scheme_current' $Sub $Set | ForEach-Object { if ($_ -match ':\s*0x([0-9a-f]{8})\s*$') { [Convert]::ToInt32($Matches[1], 16) } } | Select-Object -Last 2)
    if ($v.Count -lt 2) { throw "powercfg does not know the power setting $Set" }
    , $v
}

function Get-PowerSettingDefaults($Sub, $Set) {
    $plan = Get-AkariRegValue "$PowerKey\User\PowerSchemes" 'ActivePowerScheme'
    if (-not $plan) { $plan = '381b4222-f694-41f0-9685-ff5bb260df2e' }
    foreach ($k in "$PowerKey\User\Default\PowerSchemes\$plan\$Sub\$Set", "$PowerKey\PowerSettings\$Sub\$Set\DefaultPowerSchemeValues\$plan",
                   "$PowerKey\PowerSettings\$Sub\$Set\DefaultPowerSchemeValues\381b4222-f694-41f0-9685-ff5bb260df2e") {
        $ac = Get-AkariRegValue $k 'ACSettingIndex'; $dc = Get-AkariRegValue $k 'DCSettingIndex'
        if ($null -ne $ac -and $null -ne $dc) { return , @([int]$ac, [int]$dc) }
    }
    throw "Windows keeps no default for the power setting $Set"
}

function Set-PowerSetting($Sub, $Set, $Ac, $Dc) {
    [void](Invoke-AkariPowerCfg '/setacvalueindex' 'scheme_current' $Sub $Set $Ac)
    [void](Invoke-AkariPowerCfg '/setdcvalueindex' 'scheme_current' $Sub $Set $Dc)
    [void](Invoke-AkariPowerCfg '/setactive' 'scheme_current')
}

# the Choice's value: the same one of its values AC and DC, 'Default' = the plan's defaults, else $null (Custom)
function Get-PowerSettingChoice($Sub, $Set, $Values) {
    $v = Get-PowerSettingIndexes $Sub $Set
    if ($v[0] -eq $v[1] -and "$($v[0])" -in $Values) { return "$($v[0])" }
    $d = Get-PowerSettingDefaults $Sub $Set
    if ($d[0] -eq $v[0] -and $d[1] -eq $v[1]) { 'Default' } else { $null }
}

function Set-PowerSettingChoice($Sub, $Set, $Value) {
    if ($Value -eq 'Default') { $d = Get-PowerSettingDefaults $Sub $Set; Set-PowerSetting $Sub $Set $d[0] $d[1] }
    else { Set-PowerSetting $Sub $Set ([int]$Value) ([int]$Value) }
}
