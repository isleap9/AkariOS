# The Quick toggles page (UI\QuickPage.ps1; the native app's QuickTogglesViewModel reads it too): its panels in order, each
# with its icon (Icon = UI\Icons.xaml's, Glyph = Segoe Fluent Icons' code for the native app), its column and its Toggles.
# Every id is a one-file Toggle (a test in each app). A Toggle this PC can't use is left out. ASCII only.
@{
    Groups = @(
        @{ Name = 'Gaming'; Icon = 'zap'; Glyph = 'E7FC'; Column = 0; Tweaks = @(
            'gaming-game-mode', 'disable-game-dvr', 'gaming-hags', 'display-mpo-off', 'display-fullscreen-exclusive') }
        @{ Name = 'System'; Icon = 'cpu'; Glyph = 'E950'; Column = 0; Tweaks = @(
            'performance-background-apps-off', 'power-fast-startup-off', 'power-hibernate-off', 'system-mmagent-off') }
        @{ Name = 'Security'; Icon = 'shield'; Glyph = 'EA18'; Column = 0; Tweaks = @(
            'security-vbs-off', 'security-uac-off', 'security-defender-off') }
        @{ Name = 'Connections'; Icon = 'wifi'; Glyph = 'E701'; Column = 1; Tweaks = @(
            'services-wifi-off', 'services-bluetooth-off', 'services-vpn-off', 'services-printing-off') }
        @{ Name = 'Desktop'; Icon = 'monitor'; Glyph = 'E7F4'; Column = 1; Tweaks = @(
            'notifications-off', 'notifications-no-center', 'theme-no-transparency', 'visual-minimize-animation-off',
            'theme-no-lock-screen', 'input-clipboard-history') }
    )
}
