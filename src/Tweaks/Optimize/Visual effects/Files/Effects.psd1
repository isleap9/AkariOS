# performance-visual-effects' data (VisualEffects.ps1): Performance Options' Visual Effects checkboxes, each
# its Toggle's id and registry row (a test keeps them equal to the Toggle files). Off = the Toggle's Mode that turns the
# effect off; AkariOff = the effect is off in the AkariOS pick (One-click's reg.reg).
@{
    Effects = @(
        @{ Id = 'visual-animate-controls-off'; Off = 'Apply'; AkariOff = $false; Row = @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '00,00,00,00,02'; Value = '00,00,00,00,00'; Default = '9e,3e,07,80,12,00,00,00' } }
        @{ Id = 'visual-minimize-animation-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Control Panel\Desktop\WindowMetrics'; Name = 'MinAnimate'; Type = 'String'; Value = '0'; Default = '1' } }
        @{ Id = 'visual-taskbar-animations-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'TaskbarAnimations'; Type = 'DWord'; Value = 0; Default = 1 } }
        @{ Id = 'visual-peek-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Software\Microsoft\Windows\DWM'; Name = 'EnableAeroPeek'; Type = 'DWord'; Value = 0; Default = 1 } }
        @{ Id = 'visual-menu-animation-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '02'; Value = '00'; Default = '9e,3e,07,80,12,00,00,00' } }
        @{ Id = 'visual-tooltip-animation-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '00,08'; Value = '00,00'; Default = '9e,3e,07,80,12,00,00,00' } }
        @{ Id = 'visual-menu-fade-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '00,04'; Value = '00,00'; Default = '9e,3e,07,80,12,00,00,00' } }
        @{ Id = 'visual-save-thumbnails'; Off = 'Revert'; AkariOff = $true; Row = @{ Path = 'HKCU:\Software\Microsoft\Windows\DWM'; Name = 'AlwaysHibernateThumbnails'; Type = 'DWord'; Value = 1; Default = $null } }
        @{ Id = 'visual-cursor-shadow-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '00,20'; Value = '00,00'; Default = '9e,3e,07,80,12,00,00,00' } }
        @{ Id = 'visual-window-shadows-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '00,00,04'; Value = '00,00,00'; Default = '9e,3e,07,80,12,00,00,00' } }
        @{ Id = 'visual-selection-rectangle-off'; Off = 'Apply'; AkariOff = $false; Row = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ListviewAlphaSelect'; Type = 'DWord'; Value = 0; Default = 1 } }
        @{ Id = 'visual-drag-contents-off'; Off = 'Apply'; AkariOff = $false; Row = @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'DragFullWindows'; Type = 'String'; Value = '0'; Default = '1' } }
        @{ Id = 'visual-combo-animation-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '04'; Value = '00'; Default = '9e,3e,07,80,12,00,00,00' } }
        @{ Id = 'visual-font-smoothing-off'; Off = 'Apply'; AkariOff = $false; Row = @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'FontSmoothing'; Type = 'String'; Value = '0'; Default = '2' } }
        @{ Id = 'visual-smooth-scroll-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Control Panel\Desktop'; Name = 'UserPreferencesMask'; Type = 'Binary'; Mask = '08'; Value = '00'; Default = '9e,3e,07,80,12,00,00,00' } }
        @{ Id = 'visual-icon-shadows-off'; Off = 'Apply'; AkariOff = $true; Row = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'ListviewShadow'; Type = 'DWord'; Value = 0; Default = 1 } }
        @{ Id = 'explorer-icons-only'; Off = 'Apply'; AkariOff = $false; Row = @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced'; Name = 'IconsOnly'; Type = 'DWord'; Value = 1; Default = 0 } }
    )
}
