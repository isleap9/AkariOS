# The file name starts with 0: a Category lists its Tweaks in file name order, and this dropdown goes first.
# Performance Options > Visual Effects' four choices in one dropdown. Every effect has its own Toggle on this page
# (rows ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\22 Control Panel Settings); this sets them all at once
# through Files\VisualEffects.ps1, and VisualFXSetting as the dialog does (0 Windows, 1 appearance, 2 performance,
# 3 custom). The AkariOS pick = One-click's reg.reg. It was the Toggle "Lighter visual effects": its id is kept.
@{
    Id          = 'performance-visual-effects'
    Name        = 'Visual effects'
    Section     = 'Optimize'
    Category    = 'Visual effects'
    Kind        = 'Choice'
    Risk        = 'Safe'
    AkariOS     = $true
    Explorer    = $true
    Description = 'All of Windows'' visual effects at once, as in Performance Options. AkariOS: animations, fades and window shadows off, while controls animating inside windows, smooth fonts, thumbnails, the translucent selection rectangle and window contents while dragging stay. Best performance turns every effect off; Best appearance turns them all on. Some effects take effect after you sign out and back in.'
    Choices     = @(
        @{ Value = 'AkariOS'; Label = 'AkariOS' }
        @{ Value = 'Default'; Label = 'Let Windows choose what''s best for my computer' }
        @{ Value = 'Appearance'; Label = 'Adjust for best appearance' }
        @{ Value = 'Performance'; Label = 'Adjust for best performance' }
    )
    Recommended = 'AkariOS'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\VisualEffects.ps1"; Get-VisualEffectsMode }
    Apply       = { . "$AkariTweakDir\Files\VisualEffects.ps1"; Set-VisualEffectsMode $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\VisualEffects.ps1"; Set-VisualEffectsMode 'Default' }
}
