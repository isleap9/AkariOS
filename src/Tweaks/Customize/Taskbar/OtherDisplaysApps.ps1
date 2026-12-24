# From the native app (ADR 0014, N6). From Win11Debloat (MIT, Raphire) MMTaskbarMode_All / _Main_Active / _Active.reg: Explorer\Advanced\MMTaskbarMode,
# All taskbars 0 / Main taskbar and where the window is open 1 / Where the window is open 2.
# Missing (Windows' default) is the Default: Revert deletes the value; 0 behaves the same as missing.
@{
    Id          = 'taskbar-other-displays-apps'
    Name        = 'Show taskbar apps on'
    Section     = 'Customize'
    Category    = 'Taskbar'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Chooses which taskbars show an app''s button when you have more than one display: all taskbars, the main one plus the app''s display, or only the app''s display.'
    Registry    = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'MMTaskbarMode'; Type = 'DWord' }
    Choices     = @(
        @{ Value = 0; Label = 'All taskbars' }
        @{ Value = 1; Label = 'Main taskbar and where the window is open' }
        @{ Value = 2; Label = 'Taskbar where the window is open' }
    )
    Recommended = 2
    Default     = $null
}
