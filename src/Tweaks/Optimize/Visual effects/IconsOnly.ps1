# From the native app (ADR 0014, N5). From Microsoft's Group Policy Preferences spec (MS-GPPREF, GlobalFolderOptionsVista: alwaysShowIcons = Explorer\Advanced\IconsOnly, 1 / 0); the Default profile holds 0.
@{
    Id          = 'explorer-icons-only'
    Name        = 'Icons, never thumbnails'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'File Explorer shows each file''s icon instead of a picture or video preview: faster in big folders, no thumbnails made.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'IconsOnly'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
