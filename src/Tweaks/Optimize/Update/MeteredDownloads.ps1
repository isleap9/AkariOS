# From the native app. Settings > Windows Update > Advanced options' "Download updates over metered connections" (through
# Akari Dash).
@{
    Id          = 'update-metered-downloads'
    Name        = 'Download updates over metered connections'
    Section     = 'Optimize'
    Category    = 'Update'
    Risk        = 'Caution'
    Guided      = $false
    Description = 'Windows downloads updates also on a connection marked as metered, such as a phone hotspot, which can use up a data plan. Off, a PC that is only ever on a metered connection gets no updates.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings'; Name = 'AllowAutoWindowsUpdateDownloadOverMeteredNetwork'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
