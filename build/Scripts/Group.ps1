param(
    # no menu: remove everything on this PC that AkariOS removes (the AkariOS preset's '<group>/*': all but the keep-list)
    [switch]$All
)
#<AkariOS:Common>
#<AkariOS:Embed>

# ---- what this script does
$Group = ConvertTo-AkariTweak (& $AkariTweakFile) $PSCommandPath $false
$Host.UI.RawUI.WindowTitle = "$($Group.Name) (Administrator)"
if (-not $All) { Clear-Host; Write-Host $Group.Name -ForegroundColor White; Write-Host $Group.Description -ForegroundColor Gray }
Write-Log 'Reading what is on this PC'
$names = switch ([string]$Group.EntryKind) {
    'AppxRemove' { Get-AkariAppxInstalled }
    'CapabilityRemove' { Get-AkariCapabilitiesInstalled }
    'FeatureDisable' { Get-AkariFeaturesEnabled }
}
# each one as its Entry (named and rated from the data file, Keep from the row or the keep-list), as AkariOS lists it
$entries = @(foreach ($n in @($names)) { if ($n) { New-AkariEntry $Group @{ Name = $n } } })

if ($All) { $picked = @($entries | Where-Object { -not $_.Keep }) }
else {
    $pickList = @($entries | Where-Object { -not $_.Keep }) + @($entries | Where-Object { $_.Keep })
    Write-Host ''
    if (-not $pickList.Count) { Write-Host 'Nothing to remove here.'; Exit-AkariScript $false }
    for ($i = 0; $i -lt $pickList.Count; $i++) {
        $e = $pickList[$i]
        $mark = if ($e.Keep) { ' (AkariOS keeps it)' } elseif ($e.Risk -ne 'Safe') { " ($($e.Risk))" } else { '' }
        Write-Host ("{0,3}. {1}{2}" -f ($i + 1), $e.Name, $mark)
    }
    $akariCount = @($entries | Where-Object { -not $_.Keep }).Count
    Write-Host "`nA. Remove what AkariOS removes ($akariCount, every one not marked 'AkariOS keeps it')"
    Write-Host 'Or type the numbers to remove, e.g. 1,4,7-9. Enter = cancel.'
    $r = "$(Read-Host ' ')".Trim()
    if (-not $r) { exit 0 }
    $picked = if ($r -match '^(a|all)$') { @($entries | Where-Object { -not $_.Keep }) }
    else {
        @(foreach ($part in $r -split '[,\s]+') {
            if ($part -match '^(\d+)-(\d+)$') { foreach ($x in [int]$Matches[1]..[int]$Matches[2]) { if ($x -ge 1 -and $x -le $pickList.Count) { $pickList[$x - 1] } } }
            elseif ($part -match '^\d+$' -and [int]$part -ge 1 -and [int]$part -le $pickList.Count) { $pickList[[int]$part - 1] }
        }) | Sort-Object Id -Unique
    }
    if (-not $picked.Count) { exit 0 }
    $advanced = @($picked | Where-Object { $_.Keep -or $_.Risk -eq 'Advanced' })
    if ($advanced.Count -and -not (Confirm-AkariScript "$($advanced.Count) of these are on AkariOS's keep-list or Advanced. Remove them anyway?")) { exit 0 }
}

# what is on the PC read once for the whole list, the removed Store apps' provisioned copies in one go (Core\Appx.ps1)
$out = [Collections.Generic.List[object]]::new()
try {
    $packages = @($picked | ForEach-Object { $_.Package })
    $features = if ($Group.EntryKind -eq 'FeatureDisable') { $packages } else { @() }
    $capabilities = if ($Group.EntryKind -eq 'CapabilityRemove') { $packages } else { @() }
    Start-AkariAppBatch @([string]$Group.EntryKind) $features $capabilities
    foreach ($e in $picked) { $out.Add((Invoke-AkariTweak $e 'Apply')) }
} finally { Stop-AkariAppBatch }
Exit-AkariScript $All $out
