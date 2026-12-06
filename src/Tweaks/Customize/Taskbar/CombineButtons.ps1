# From the native app (ADR 0014, N6). From Win11Debloat (MIT, Raphire) Combine_Taskbar_Always / _When_Full / _Never.reg and Sophia Script for
# Windows (MIT, farag2) TaskbarCombine: Explorer\Advanced\TaskbarGlomLevel, Always 0 / When full 1 / Never 2.
# Missing (Windows' default) is the Default: Revert deletes the value; 0 behaves the same as missing.
@{
    Id          = 'taskbar-combine-buttons'
    Name        = 'Combine taskbar buttons'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'When the taskbar joins an app''s windows into one button and hides their labels. Windows always does.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'TaskbarGlomLevel'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 0; Label = 'Always, hide labels' }
        @{ Value = 1; Label = 'When the taskbar is full' }
        @{ Value = 2; Label = 'Never' }
    )
    Recommended = 1
    Default     = $null
}
