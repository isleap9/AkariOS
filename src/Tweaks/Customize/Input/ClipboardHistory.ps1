# A quick toggle of AkariOS's own: Settings > System > Clipboard > Clipboard history.
@{
    Id          = 'input-clipboard-history'
    Name        = 'Clipboard history (Win+V)'
    Section     = 'Customize'
    Category    = 'Input'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Win+V shows what you copied before. Off in Windows until you turn it on.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Clipboard'; Name = 'EnableClipboardHistory'; Type = 'DWord'; Value = 1; Default = $null }
}
