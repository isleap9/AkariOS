# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
# Action: nothing to put back.
@{
    Id          = 'lite-disk-cleanup'
    Name        = 'Lite: Disk Cleanup'
    Section     = 'OneClick'
    Category    = 'Lite'
    Kind        = 'Action'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s Disk Cleanup run.'
    Apply       = {
        # not waited for, as in the lite script: it shows its own window when it is done
        Start-Process -FilePath "$env:SystemRoot\System32\cleanmgr.exe" -ArgumentList "/d $env:SystemDrive /VERYLOWDISK"
    }
}
