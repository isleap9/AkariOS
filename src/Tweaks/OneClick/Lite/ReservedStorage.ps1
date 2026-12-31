# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
# Action: One-click Lite only; the Toggle with a Revert is system-reserved-storage-off (Optimize > Advanced > System).
@{
    Id          = 'lite-reserved-storage'
    Name        = 'Lite: reserved storage off'
    Section     = 'OneClick'
    Category    = 'Lite'
    Kind        = 'Action'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s reserved storage step (skipped while Windows Update is using it).'
    Detect      = { (Get-AkariReservedStorage) -eq 'Disabled' }
    Apply       = {
        $c = Invoke-AkariDism /Online /Set-ReservedStorageState /State:Disabled
        # 0x800F0975: Windows Update is using it, which is not a failure of the setup
        if ($c -eq -2146498187) { throw 'Skipped: reserved storage is in use by Windows Update; try again after the update finishes' }
        if ($c -ne 0) { throw ('DISM could not disable reserved storage (0x{0:X8})' -f $c) }
    }
}
