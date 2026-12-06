# From the native app (ADR 0014, N6). From Win11Debloat (MIT, Raphire) Combine_MMTaskbar_Always / _When_Full / _Never.reg:
# Explorer\Advanced\MMTaskbarGlomLevel, Always 0 / When full 1 / Never 2.
# Missing (Windows' default) is the Default: Revert deletes the value; 0 behaves the same as missing.
@{
    Id          = 'taskbar-combine-other-displays'
    Name        = 'Combine buttons on other displays'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'The same, for the taskbars on your other displays. Only matters with more than one display.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'MMTaskbarGlomLevel'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 0; Label = 'Always, hide labels' }
        @{ Value = 1; Label = 'When the taskbar is full' }
        @{ Value = 2; Label = 'Never' }
    )
    Recommended = 1
    Default     = $null
}
