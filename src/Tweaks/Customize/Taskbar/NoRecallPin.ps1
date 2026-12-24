# From WinMint's Customize catalog (ported for AkariOS).
@{
    Id          = 'taskbar-no-recall-pin'
    Name        = 'No pinned Recall taskbar button'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Hides the pinned Recall shortcut from the taskbar on PCs where the Recall app is available.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'RecallPin'; Type = 'DWord'; Value = 0; Default = $null }
    )
}
