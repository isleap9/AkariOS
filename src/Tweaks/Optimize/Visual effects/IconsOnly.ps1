# From the native app (ADR 0014, N5). From Microsoft's Group Policy Preferences spec (MS-GPPREF, GlobalFolderOptionsVista: alwaysShowIcons = Explorer\Advanced\IconsOnly, 1 / 0); the Default profile holds 0.
@{
    Id          = 'explorer-icons-only'
    Name        = 'Show thumbnails instead of icons'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Risk        = 'Safe'
    Guided      = $false
    Explorer    = $true
    Description = 'Shows thumbnails instead of icons in File Explorer. Turning it off shows only each file type icon, which is faster in big folders; AkariOS keeps thumbnails on.''s icon instead of a picture or video preview: faster in big folders, no thumbnails made.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'IconsOnly'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
