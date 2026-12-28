# Ported from AkariOS-Ultimate (FR33THY Ultimate) 6 Windows\33 Defender Optimize and One-click's stepone.ps1. Defender
# guards these keys, so they are written in Safe Mode as TrustedInstaller (SafeMode: Akari takes the PC there and back).
# The values: Files\defender-settings.psd1. SmartScreen for Edge and Store apps and Defender's five scheduled tasks
# (formerly security-defender-tasks-off) are part of this Tweak too. The tasks change in Prepare (normal mode): Task
# Scheduler doesn't run in Safe Mode (Get-ScheduledTask fails with 0x80070032), so they are set before the restart.
# Turning off virtualization-based security (bcdedit) has no Revert: Windows turns it back on with memory integrity.
@{
    Id          = 'security-defender-settings'
    Name        = 'Windows Security: protections, notifications, scans and SmartScreen off'
    Section     = 'Advanced'
    Category    = 'Security'
    Risk        = 'Advanced'
    AkariOS     = $true
    SafeMode    = $true
    Reboot      = $true
    Description = 'Tamper, cloud and ransomware protection, Smart App Control, SmartScreen for Edge and Store apps, phishing protection, exploit protection, LSA protection and the driver blocklist off; Defender''s scheduled scans, cleanup and verification tasks off; no security notifications. Needs Safe Mode: Akari restarts into it and back.'
    # Windows bumps the firewall's notification Epoch value itself: not part of the State check
    Detect      = {
        $rows = @((Import-PowerShellDataFile "$AkariTweakDir\Files\defender-settings.psd1").Registry | Where-Object { $_.Path -notlike '*\Services\SharedAccess\Epoch' })
        Get-AkariRegistryState $rows
    }
    # Defender's scheduled tasks: Task Scheduler isn't available in Safe Mode, so they are changed in normal mode before
    # the restart ($AkariMode = the Run's mode)
    Prepare     = {
        $tasks = @(
            ,@('\Microsoft\Windows\ExploitGuard\', 'ExploitGuard MDM policy Refresh')
            ,@('\Microsoft\Windows\Windows Defender\', 'Windows Defender Cache Maintenance')
            ,@('\Microsoft\Windows\Windows Defender\', 'Windows Defender Cleanup')
            ,@('\Microsoft\Windows\Windows Defender\', 'Windows Defender Scheduled Scan')
            ,@('\Microsoft\Windows\Windows Defender\', 'Windows Defender Verification')
        )
        foreach ($t in $tasks) { [void](Set-AkariScheduledTask $t[0] $t[1] ($AkariMode -ne 'Apply')) }
    }
    Apply       = {
        $rows = @((Import-PowerShellDataFile "$AkariTweakDir\Files\defender-settings.psd1").Registry)
        Invoke-AkariRegistryTrusted $rows Apply
        # then as admin too (the HKCU rows are the real user's); a value Windows still guards is only logged
        foreach ($r in $rows) { try { Invoke-AkariRegistry @($r) Apply } catch { "Kept by Windows: $($r.Name) ($($_.Exception.Message))" } }
        # virtualization-based security (some anti-cheats force it on and leave it)
        Remove-Reg 'HKLM:\SYSTEM\CurrentControlSet\Control\DeviceGuard' 'EnableVirtualizationBasedSecurity'
        foreach ($v in 'allowedinmemorysettings', 'isolatedcontext', 'hypervisorlaunchtype') { [void](Invoke-AkariBcdEdit "/deletevalue $v") }
    }
    Revert      = {
        $rows = @((Import-PowerShellDataFile "$AkariTweakDir\Files\defender-settings.psd1").Registry)
        Invoke-AkariRegistryTrusted $rows Revert
        foreach ($r in $rows) { try { Invoke-AkariRegistry @($r) Revert } catch { "Kept by Windows: $($r.Name) ($($_.Exception.Message))" } }
    }
}