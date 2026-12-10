# From Winhance (PolyForm Shield, ideas only): its Context menu catalogue's "Rebuild Icon Cache" entry.
# Windows has no such key, so Revert deletes it.
$k = 'HKLM:\SOFTWARE\Classes\DesktopBackground\Shell\AkariIconCache'
@{
    Id          = 'context-icon-cache'
    Name        = 'Add Rebuild icon cache to the desktop menu'
    Section     = 'Customize'
    Category    = 'Context menu'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Right-clicking the desktop shows Rebuild icon cache: it restarts Explorer and deletes the icon database, for icons that show the wrong picture or a white box. The taskbar disappears for a second while it runs.'
    Registry    = @(
        @{ Path = $k; Name = 'MUIVerb'; Type = 'String'; Value = 'Rebuild icon cache'; Default = $null }
        @{ Path = $k; Name = 'Icon'; Type = 'String'; Value = 'explorer.exe'; Default = $null }
        @{ Path = "$k\command"; Name = '(default)'; Type = 'String'; Default = $null
           Value = 'cmd.exe /c taskkill /f /im explorer.exe & del /f /q "%LOCALAPPDATA%\IconCache.db" & del /f /q "%LOCALAPPDATA%\Microsoft\Windows\Explorer\iconcache_*.db" & start explorer.exe' }
        @{ Path = $k; Value = 'Key'; Default = $null }
    )
}
