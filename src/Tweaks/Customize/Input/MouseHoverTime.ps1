# AkariOS's own. HKCU\Control Panel\Mouse MouseHoverTime: the milliseconds the pointer rests on a control before its
# tooltip shows. Windows writes 400; 0 shows the tooltip at once. Explorer and most apps read it at the next sign-in.
@{
    Id          = 'input-mouse-hover-time'
    Name        = 'Tooltip delay'
    Section     = 'Customize'
    Category    = 'Input'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Explorer    = $true
    Description = 'How long the pointer rests on a button before its tooltip appears. Instant feels best with a tooltip-driven app such as a launcher; Windows default is 400 ms.'
    Registry    = @{ Path = 'HKCU:\Control Panel\Mouse'; Name = 'MouseHoverTime'; Type = 'String' }
    Choices     = @(
        @{ Value = '400'; Label = 'Windows default (400 ms)' }
        @{ Value = '100'; Label = 'Fast (100 ms)' }
        @{ Value = '0'; Label = 'Instant' }
    )
    Recommended = '400'
    Default     = '400'
}
