# Mouse hover delay: how long the pointer must hover before tooltips and hover effects appear.
@{
    Id          = 'input-mouse-hover-time'
    Name        = 'Mouse hover delay'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Reboot      = $true
    Explorer    = $true
    Description = 'Set how long the pointer must hover over an element before it activates, in milliseconds. Lower values make tooltips, menus and hover effects appear faster; the default is 400 ms.'
    Registry    = @{ Path = 'HKCU:\Control Panel\Mouse'; Name = 'MouseHoverTime'; Type = 'String' }
    Choices     = @(
        @{ Value = '1'; Label = '1 ms (immediate)' }
        @{ Value = '10'; Label = '10 ms (very quick)' }
        @{ Value = '50'; Label = '50 ms (quick)' }
        @{ Value = '100'; Label = '100 ms (moderate)' }
        @{ Value = '200'; Label = '200 ms' }
        @{ Value = '400'; Label = '400 ms' }
    )
    Recommended = '1'
    Default     = '400'
}