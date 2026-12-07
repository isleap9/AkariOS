# One-click's steptwo.ps1 (isleap9/Akari-OS): imports OneClick\reg.reg, the AkariOS settings file. Most of its values
# have one-file Tweaks (marked AkariOS); this covers the rest (notification blobs, setup intents, a few Control Panel
# values). One-click's picks leave some AkariOS Tweaks out: the saved Run's RegSkip names their values, which the import
# leaves out too (Remove-AkariRegTextValues).
# Action: a whole settings file, no single Default.
@{
    Id          = 'oneclick-registry'
    Name        = 'AkariOS registry settings (reg.reg)'
    Section     = 'OneClick'
    Category    = 'Finish'
    Kind        = 'Action'
    Risk        = 'Caution'
    Description = 'Imports AkariOS''s reg.reg; its HKEY_CURRENT_USER keys go to the signed-in user.'
    Apply       = {
        $file = Join-Path $AkariRoot 'OneClick\reg.reg'
        $text = Get-Content -LiteralPath $file -Raw
        $run = Get-AkariRun
        if ($run -and @($run.RegSkip).Count) { $text = Remove-AkariRegTextValues $text $run.RegSkip }
        if ((Import-AkariRegText $text) -ne 0) {
            # the rest of the file is in: say which keys are not
            $no = @(Get-AkariRegRefused $text)
            throw "reg.exe could not import reg.reg$(if ($no.Count) { ': Windows refused ' + ($no -join ', ') })"
        }
    }
}
