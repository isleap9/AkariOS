# System Protection for the system drive: off (Optimized) or on (Default).
@{
    Id          = 'gaming-system-restore'
    Name        = 'System Protection off (no restore points)'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Caution'
    Confirm     = 'Turning off System Protection stops Windows creating restore points. Select it anyway?'
    Description = 'Turns off System Protection for the system drive so Windows stops creating restore points automatically. Saves a little disk and background work; AkariOS restore points need it on.'
    Detect      = {
        $p = 'HKLM:\SOFTWARE\Policies\Microsoft\Windows NT\SystemRestore'
        if ((Get-AkariRegValue $p 'DisableSR') -eq 1) { 'Optimized' } else { 'Default' }
    }
    Apply       = { Disable-ComputerRestore -Drive "$env:SystemDrive\" -ErrorAction Stop }
    Revert      = { Enable-ComputerRestore -Drive "$env:SystemDrive\" -ErrorAction Stop }
}