# From the native app (ADR 0014, N5). From Sophia Script for Windows (MIT, farag2) CheckBoxes; the Default profile holds 0.
@{
    Id          = 'explorer-check-boxes'
    Name        = 'Check boxes to select files'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'A check box beside each file and folder in File Explorer, to pick several without holding Ctrl.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'AutoCheckSelect'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
