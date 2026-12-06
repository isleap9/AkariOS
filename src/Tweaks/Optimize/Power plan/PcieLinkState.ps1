# From the native app (ADR 0014, N8; C#: AkariOS.Tweaks/Optimize/Power/PowerSettings.cs). Windows' own power setting
# ASPM, "Link State Power Management" (501a4d13-42af-4429-9fd1-a8218c268e20\ee12f906-d277-404b-b6da-e5fa1a576df5; its options and range as powercfg /qh prints them), on the active plan, plugged in and on
# battery alike. Default = the plan's own defaults (Balanced's for a copied plan, such as AkariOS's Ultimate Performance).
@{
    Id          = 'power-pcie-link-state'
    Name        = 'PCI Express power saving'
    Section     = 'Optimize'
    Category    = 'Power plan'
    Kind        = 'Choice'
    Risk        = 'Safe'
    Description = 'Power saving on the PCI Express links to the graphics card and NVMe drives. Off avoids the delay as they wake. Current power plan, plugged in and on battery.'
    Choices     = @(
        @{ Value = '0'; Label = 'Off' }
        @{ Value = '1'; Label = 'Moderate' }
        @{ Value = '2'; Label = 'Maximum' }
        @{ Value = 'Default'; Label = 'The plan''s default' }
    )
    Recommended = '0'
    Default     = 'Default'
    Value       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Get-PowerSettingChoice '501a4d13-42af-4429-9fd1-a8218c268e20' 'ee12f906-d277-404b-b6da-e5fa1a576df5' @('0', '1', '2') }
    Apply       = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '501a4d13-42af-4429-9fd1-a8218c268e20' 'ee12f906-d277-404b-b6da-e5fa1a576df5' $AkariValue }
    Revert      = { . "$AkariTweakDir\Files\PowerSetting.ps1"; Set-PowerSettingChoice '501a4d13-42af-4429-9fd1-a8218c268e20' 'ee12f906-d277-404b-b6da-e5fa1a576df5' 'Default' }
}
