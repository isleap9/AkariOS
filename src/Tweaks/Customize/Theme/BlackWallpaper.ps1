# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\6 Signout Lockscreen Wallpaper Black (the desktop part;
# theme-black-lock-screen has the lock screen part): a black image the size of the main screen as the wallpaper. Its
# own file, not the lock screen's Black.jpg, so reverting one leaves the other. One-click's wallpaper question picks
# it in place of theme-akarios-wallpaper (they set the same value). Revert = Windows' own wallpaper (img0.jpg).
@{
    Id          = 'theme-black-wallpaper'
    Name        = 'Black wallpaper'
    Section     = 'Customize'
    Category    = 'Theme'
    Risk        = 'Safe'
    Description = 'Sets a plain black picture, sized to the primary display, as the desktop wallpaper and refreshes the desktop.'
    Detect      = {
        $w = Get-AkariRegValue 'HKCU:\Control Panel\Desktop' 'Wallpaper'
        $file = "$env:SystemRoot\Web\AkariBlack\black.jpg"
        if ($w -eq $file -and (Test-Path -LiteralPath $file)) { 'Optimized' }
        elseif ($w -eq "$env:SystemRoot\Web\Wallpaper\Windows\img0.jpg") { 'Default' }
        else { 'Custom' }
    }
    Apply       = {
        Add-Type -AssemblyName System.Windows.Forms, System.Drawing
        $size = [System.Windows.Forms.SystemInformation]::PrimaryMonitorSize
        $file = "$env:SystemRoot\Web\AkariBlack\black.jpg"
        New-Item (Split-Path $file) -ItemType Directory -Force | Out-Null
        $bmp = New-Object System.Drawing.Bitmap $size.Width, $size.Height
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        try { $g.Clear([System.Drawing.Color]::Black) } finally { $g.Dispose() }
        try { $bmp.Save($file, [System.Drawing.Imaging.ImageFormat]::Jpeg) } finally { $bmp.Dispose() }
        Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers' 'BackgroundType' 0
        Set-Reg 'HKCU:\Control Panel\Desktop' 'WallpaperStyle' '10' 'String'
        Set-Reg 'HKCU:\Control Panel\Desktop' 'TileWallpaper' '0' 'String'
        Set-Reg 'HKCU:\Control Panel\Desktop' 'Wallpaper' $file 'String'
        Set-AkariDesktopWallpaper $file
    }
    Revert      = {
        $img0 = "$env:SystemRoot\Web\Wallpaper\Windows\img0.jpg"
        Set-Reg 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers' 'BackgroundType' 0
        Set-Reg 'HKCU:\Control Panel\Desktop' 'WallpaperStyle' '10' 'String'
        Set-Reg 'HKCU:\Control Panel\Desktop' 'TileWallpaper' '0' 'String'
        Set-Reg 'HKCU:\Control Panel\Desktop' 'Wallpaper' $img0 'String'
        Set-AkariDesktopWallpaper $img0
        Remove-Item "$env:SystemRoot\Web\AkariBlack" -Recurse -Force -ErrorAction SilentlyContinue
    }
}
