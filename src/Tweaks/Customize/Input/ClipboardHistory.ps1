# A quick toggle of AkariOS's own: Settings > System > Clipboard > Clipboard history.
@{
    Id          = 'input-clipboard-history'
    Name        = 'Clipboard history (Win+V)'
    Section     = 'Customize'
    Category    = 'Input'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Turns on clipboard history, so Win+V lists things you copied earlier. Enabled now and kept on for the user; it is off by default in a fresh Windows install.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Clipboard'; Name = 'EnableClipboardHistory'; Type = 'DWord'; Value = 1; Default = $null }
}
