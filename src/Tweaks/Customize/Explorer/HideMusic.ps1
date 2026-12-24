# Ported from Raphire's Win11Debloat (MIT) Regfiles/Hide_Music_Folder: the Music folder's NameSpace key removed.
# Windows 11 has no such key (Win11Debloat caps it at build 21999), so the Tweak is Windows 10 only.
@{
    Id          = 'explorer-hide-music'
    Name        = 'Hide Music'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Requires    = 'Win10'
    Explorer    = $true
    Description = 'Removes the Music folder from This PC. The folder remains on disk and can still be opened by its path.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{3dfdf296-dbec-4fb4-81d1-6a3438bcf4de}'; Value = $null; Default = 'Key' }
        @{ Path = 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Explorer\MyComputer\NameSpace\{3dfdf296-dbec-4fb4-81d1-6a3438bcf4de}'; Value = $null; Default = 'Key' }
    )
}
