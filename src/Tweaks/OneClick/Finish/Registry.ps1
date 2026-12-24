# One-click's steptwo.ps1 (isleap9/Akari-OS): imports OneClick\reg.reg, the AkariOS settings file. Most of its values
# have one-file Tweaks (marked AkariOS); this covers the rest (notification blobs, setup intents, a few Control Panel
# values). One-click's picks leave some AkariOS Tweaks out: the saved Run's RegSkip names their values, which the import
# leaves out too (Remove-AkariRegTextValues). Windows refuses some policy keys an admin's import of reg.reg; their values
# are written as TrustedInstaller instead (Core\Trusted.ps1).
# Action: a whole settings file, no single Default.
@{
    Id          = 'oneclick-registry'
    Name        = 'AkariOS registry settings (reg.reg)'
    Section     = 'OneClick'
    Category    = 'Finish'
    Kind        = 'Action'
    Risk        = 'Caution'
    Description = 'Imports AkariOS''s OneClick reg.reg settings and maps its HKEY_CURRENT_USER keys to the signed-in user''s hive.'
    Apply       = {
        $file = Join-Path $AkariRoot 'OneClick\reg.reg'
        $text = Get-Content -LiteralPath $file -Raw
        $run = Get-AkariRun
        if ($run -and @($run.RegSkip).Count) { $text = Remove-AkariRegTextValues $text $run.RegSkip }
        if ((Import-AkariRegText $text) -eq 0) { return }
        # the rest of the file is in: some keys Windows refuses an admin's import. Their values go in as
        # TrustedInstaller (HKLM: a policy key) or the real user (HKCU); a key whose values are all there now is done
        $refused = @(Get-AkariRegRefused $text)
        if ($refused.Count) {
            $rows = @(ConvertTo-AkariRegRows $text $refused)
            $trusted = @($rows | Where-Object { $_.Path -like 'HKLM:\*' })
            $rest = @($rows | Where-Object { $_.Path -notlike 'HKLM:\*' })
            if ($trusted.Count) { Invoke-AkariRegistryTrusted $trusted Apply }
            if ($rest.Count) { Invoke-AkariRegistry $rest Apply }
            $refused = @(foreach ($k in $refused) {
                $mine = @($rows | Where-Object { (ConvertTo-AkariRegKeyText $_.Path) -eq (ConvertTo-AkariRegKeyText $k) })
                if (-not $mine.Count -or (Get-AkariRegistryState $mine) -ne 'Optimized') { $k }
            })
            if (-not $refused.Count) { return }
        }
        throw "reg.exe could not import reg.reg$(if ($refused.Count) { ': Windows refused ' + ($refused -join ', ') })"
    }
}
