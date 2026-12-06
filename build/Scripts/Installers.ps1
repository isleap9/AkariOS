param(
    # no menu: these apps' ids (as the menu shows them), comma-separated
    [string[]]$Install
)
#<AkariOS:Common>
#<AkariOS:Embed>

# ---- what this script does
$Host.UI.RawUI.WindowTitle = 'Installers (Administrator)'
# each app as AkariOS loads it: a Winget app's install and Detect come from its ids (Core\Loader.ps1)
$apps = @(foreach ($k in $AkariTweakFiles.Keys) {
    $t = ConvertTo-AkariTweak (& $AkariTweakFiles[$k]) $PSCommandPath $false
    if ($t.Winget) { Add-AkariWingetBlocks $t $k }
    $t
}) | Sort-Object @{ e = { "$($_.AppType)" } }, Name

$ids = @($Install | ForEach-Object { "$_" -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
if ($ids.Count) {
    $picked = @(foreach ($id in $ids) { $a = @($apps | Where-Object { $_.Id -eq $id }) | Select-Object -First 1; if ($a) { $a } else { Write-Log "Failed: $id (no such app)" } })
} else {
    Clear-Host
    $type = $null
    for ($i = 0; $i -lt $apps.Count; $i++) {
        if ("$($apps[$i].AppType)" -ne $type) { $type = "$($apps[$i].AppType)"; Write-Host "`n$(if ($type) { $type } else { 'Other' })" -ForegroundColor White }
        $mark = if ($apps[$i].Risk -ne 'Safe') { " ($($apps[$i].Risk))" } else { '' }
        Write-Host ("{0,4}. {1}{2}" -f ($i + 1), $apps[$i].Name, $mark)
    }
    Write-Host "`nType the numbers to install, e.g. 1,4,7-9. Enter = cancel."
    $r = "$(Read-Host ' ')".Trim()
    if (-not $r) { exit 0 }
    $picked = @(foreach ($part in $r -split '[,\s]+') {
        if ($part -match '^(\d+)-(\d+)$') { foreach ($x in [int]$Matches[1]..[int]$Matches[2]) { if ($x -ge 1 -and $x -le $apps.Count) { $apps[$x - 1] } } }
        elseif ($part -match '^\d+$' -and [int]$part -ge 1 -and [int]$part -le $apps.Count) { $apps[[int]$part - 1] }
    })
    $caution = @($picked | Where-Object { $_.Risk -ne 'Safe' })
    foreach ($c in $caution) { Write-Host "$($c.Name): $($c.Description)" -ForegroundColor Yellow }
    if ($caution.Count -and -not (Confirm-AkariScript 'Install anyway?')) { exit 0 }
}

$out = @(foreach ($a in $picked) { Invoke-AkariTweak $a 'Apply' })
Exit-AkariScript ([bool]$ids.Count) $out
