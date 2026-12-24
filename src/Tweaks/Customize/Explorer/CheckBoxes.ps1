# From the native app (ADR 0014, N5). From Sophia Script for Windows (MIT, farag2) CheckBoxes; the Default profile holds 0.
@{
    Id          = 'explorer-check-boxes'
    Name        = 'Check boxes to select files'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Shows a check box beside every file and folder in File Explorer so several items can be selected without holding Ctrl or Shift.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'AutoCheckSelect'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
