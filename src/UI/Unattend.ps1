# Install USB (plan docs/plans/2026-10-29-usb-setup-file.md, the prototype's PAGES.usb): Schneegans' unattend
# generator in AkariOS. The drive bar (Save to USB, Save to a folder), then his sections as expanders (UI\Unattend.psd1,
# built by UI\UnattendForm.ps1); Save writes autounattend.xml (Core\Unattend.ps1). The form is built once per session
# and keeps what was typed. Needs UI\Cards.ps1, UI\Apps.ps1 (New-AkariAppsButton) and UI\UnattendForm.ps1.

$script:UnattendSpec = Import-PowerShellDataFile "$Root\UI\Unattend.psd1"
$AkariUnattendSub = 'An autounattend.xml for a Windows install USB, after Schneegans'' generator'  # kept for older callers

function Open-AkariFolder([string]$Path) { Start-Process explorer.exe $Path }

# the folder picker for "Save to a folder": the chosen path, or $null
function Select-AkariFolder {
    Add-Type -AssemblyName System.Windows.Forms
    $d = [Windows.Forms.FolderBrowserDialog]::new()
    $d.Description = 'Where should autounattend.xml go?'
    if ($d.ShowDialog() -eq 'OK') { $d.SelectedPath } else { $null }
}

# the file picker for "Open file": the chosen path, or $null
function Select-AkariUnattendFile {
    Add-Type -AssemblyName System.Windows.Forms
    $d = [Windows.Forms.OpenFileDialog]::new()
    $d.Filter = 'Answer files (*.xml)|*.xml|All files (*.*)|*.*'
    if ($d.ShowDialog() -eq 'OK') { $d.FileName } else { $null }
}

# the form's starting fields: the defaults, the text areas' samples, then this PC's language, region and time zone
function Get-AkariUnattendStart {
    $f = @{} + $script:UnattendSpec.Defaults
    $s = Get-AkariUnattendSamples
    foreach ($k in $s.Keys) { $f[$k] = $s[$k] }
    $pc = try { Get-AkariUnattendDefaults } catch { @{} }
    $known = { param($list, $id) $id -and @(Get-AkariUaList $list | Where-Object { $_.Id -eq $id }).Count }
    if (& $known 'ImageLanguage' $pc.UILanguage) { $f.UILanguage = $pc.UILanguage }
    if (& $known 'UserLocale' $pc.Locale) { $f.Locale = $pc.Locale }
    if (& $known 'KeyboardIdentifier' $pc.Keyboard) { $f.Keyboard = $pc.Keyboard }
    if (& $known 'GeoId' $pc.GeoLocation) { $f.GeoLocation = $pc.GeoLocation }
    if (& $known 'TimeOffset' $pc.TimeZone) { $f.TimeZone = $pc.TimeZone }
    $f
}

function New-AkariUnattendButton([string]$Text, [string]$Style, [scriptblock]$Click) {
    $b = [Windows.Controls.Button]::new()
    $b.SetResourceReference([Windows.FrameworkElement]::StyleProperty, $Style)
    $b.Content = $Text
    $b.Margin = [Windows.Thickness]::new(0, 0, 8, 0)
    $b.Add_Click($Click)
    $b
}


# builds the page once (the native app's): the drive card (the USB found, Refresh, Save to a folder, the accent Save to
# USB), the generator's checks, Open file and Reset to defaults, then his sections as expanders
function Get-AkariUnattendView {
    if ($script:UnattendView) { return $script:UnattendView }
    $p = @{}
    $stack = [Windows.Controls.StackPanel]::new()
    $bar = [Windows.Controls.Border]::new()
    $bar.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'RowCard')
    $bar.Padding = [Windows.Thickness]::new(18, 16, 18, 16); $bar.Margin = [Windows.Thickness]::new(0, 0, 0, 12)
    $card = [Windows.Controls.StackPanel]::new()
    $dp = [Windows.Controls.DockPanel]::new()
    $ic = New-AkariBlob 'hard-drive' 40; $ic.Margin = [Windows.Thickness]::new(0, 0, 14, 0)
    [void]$dp.Children.Add($ic)
    $p.Drive = [Windows.Controls.ComboBox]::new()
    $p.Drive.SetResourceReference([Windows.FrameworkElement]::StyleProperty, 'Combo')
    $p.Drive.Width = 260; $p.Drive.VerticalAlignment = 'Center'; $p.Drive.Margin = [Windows.Thickness]::new(16, 0, 0, 0)
    $p.Drive.Add_SelectionChanged({ Update-AkariUnattendDriveText })
    [Windows.Controls.DockPanel]::SetDock($p.Drive, 'Right'); [void]$dp.Children.Add($p.Drive)
    $tx = [Windows.Controls.StackPanel]::new(); $tx.VerticalAlignment = 'Center'
    $p.DriveName = New-AkariText 'No Windows setup USB found' 15 'Tx' 'SemiBold'; Set-AkariFont $p.DriveName 'Display'
    $p.DriveNote = New-AkariText 'Plug one in, then refresh' 12 'Mu'
    foreach ($x in (New-AkariText 'Install USB drive' 12 'Mu'), $p.DriveName, $p.DriveNote) { [void]$tx.Children.Add($x) }
    $p.DriveName.Margin = [Windows.Thickness]::new(0, 2, 0, 2)
    [void]$dp.Children.Add($tx)
    [void]$card.Children.Add($dp)
    $btns = [Windows.Controls.WrapPanel]::new(); $btns.Margin = [Windows.Thickness]::new(0, 14, 0, 0)
    $p.Refresh = New-AkariAppsButton 'Refresh' 'Look for a Windows setup USB again' { Update-AkariUnattendDrives }
    $p.Folder = New-AkariAppsButton "Save to a folder$([char]0x2026)" 'Save autounattend.xml anywhere, to copy it to a USB later' { Invoke-AkariUnattendFolder }
    $p.Usb = New-AkariUnattendButton 'Save to USB' 'Accent' { Invoke-AkariUnattendUsb }
    foreach ($x in $p.Refresh, $p.Folder, $p.Usb) { $x.Margin = [Windows.Thickness]::new(0, 0, 8, 0); [void]$btns.Children.Add($x) }
    [void]$card.Children.Add($btns)
    $bar.Child = $card
    [void]$stack.Children.Add($bar)
    # the generator's own checks show here
    $p.Error = New-AkariText '' 13 'Bad'
    $p.ErrorBox = [Windows.Controls.Border]::new()
    $p.ErrorBox.CornerRadius = [Windows.CornerRadius]::new(12); $p.ErrorBox.BorderThickness = [Windows.Thickness]::new(1)
    $p.ErrorBox.Padding = [Windows.Thickness]::new(14, 10, 14, 10); $p.ErrorBox.Margin = [Windows.Thickness]::new(0, 0, 0, 12)
    $p.ErrorBox.SetResourceReference([Windows.Controls.Border]::BackgroundProperty, 'BadSoft')
    $p.ErrorBox.SetResourceReference([Windows.Controls.Border]::BorderBrushProperty, 'Bad')
    $p.ErrorBox.Child = $p.Error; $p.ErrorBox.Visibility = 'Collapsed'
    [void]$stack.Children.Add($p.ErrorBox)
    # the command bar
    $cmd = [Windows.Controls.WrapPanel]::new(); $cmd.Margin = [Windows.Thickness]::new(2, 0, 0, 12)
    $open = New-AkariAppsButton "Open file$([char]0x2026)" 'A file made on Schneegans'' site or by Akari' { Invoke-AkariUnattendOpen }
    $reset = New-AkariAppsButton 'Reset to defaults' 'Every section back to the defaults and this PC''s settings' {
        if (Confirm-AkariDialog "The form goes back to the defaults and this PC's language, keyboard, region and time zone." 'Reset' 'Cancel' 'Question' 'Reset every section?') {
            Set-AkariUnattendStartFields; Set-AkariUnattendError ''
        }
    }
    foreach ($x in $open, $reset) { $x.Margin = [Windows.Thickness]::new(0, 0, 8, 0); [void]$cmd.Children.Add($x) }
    $p.Commands = $cmd
    [void]$stack.Children.Add($cmd)
    New-AkariUaForm $stack $script:UnattendSpec.Sections
    $script:UnattendParts = $p
    Set-AkariUnattendStartFields
    Update-AkariUnattendDrives
    $script:UnattendView = $stack
    $stack
}

# the notice under the drive card: why the file wasn't made or saved ('' = none)
function Set-AkariUnattendError([string]$Text) {
    $script:UnattendParts.Error.Text = $Text
    $script:UnattendParts.ErrorBox.Visibility = if ($Text) { 'Visible' } else { 'Collapsed' }
}

# the form on its start (the defaults and this PC's), which each section's header compares with
function Set-AkariUnattendStartFields {
    $start = Get-AkariUnattendStart
    $script:UaSyncing = $true
    try { Set-AkariUaFormFields $start } finally { $script:UaSyncing = $false }
    $script:UaStartFields = Get-AkariUaFormFields
    Update-AkariUaSections
}

function Show-AkariUnattend {
    $view = Get-AkariUnattendView
    Set-AkariHeader @('Install USB') 'Christoph Schneegans'' Unattend Generator: make an autounattend.xml for a Windows install USB or a folder.'
    if ($view.Parent) { $view.Parent.Children.Remove($view) }
    [void]$StepBody.Children.Add($view)
}

# the drive bar's text: the drive picked and where the file goes, or "No Windows setup USB found"; Save to USB needs one
function Update-AkariUnattendDriveText {
    $p = $script:UnattendParts
    $it = $p.Drive.SelectedItem
    $p.DriveName.Text = if ($it) { [string]$it.Content } else { 'No Windows setup USB found' }
    $p.DriveNote.Text = if ($it) { 'The file goes to the root of the drive' } else { 'Plug one in, then refresh' }
    $p.Drive.Visibility = if ($p.Drive.Items.Count -gt 1) { 'Visible' } else { 'Collapsed' }
    $p.Usb.IsEnabled = [bool]$it
}
# the drive list: drives with Windows setup first (and picked)
function Update-AkariUnattendDrives {
    $cb = $script:UnattendParts.Drive
    $cb.Items.Clear()
    $drives = @(try { Get-AkariSetupDrives } catch { Add-Log "Warning: drives not read ($($_.Exception.Message))" }) | Where-Object { $_ }
    foreach ($dr in @($drives | Where-Object { $_.Setup }) + @($drives | Where-Object { -not $_.Setup })) {
        $it = [Windows.Controls.ComboBoxItem]::new()
        $name = if ($dr.Label) { "$($dr.Root) $($dr.Label)" } else { $dr.Root }
        $it.Content = if ($dr.Setup) { "$name (Windows setup)" } else { $name }
        $it.Tag = $dr
        [void]$cb.Items.Add($it)
    }
    if ($cb.Items.Count) { $cb.SelectedIndex = 0 }
    Update-AkariUnattendDriveText
}

# "Open file": a file made on Schneegans' site or by Akari (its first comment holds the choices)
function Invoke-AkariUnattendOpen {
    $path = Select-AkariUnattendFile
    if (-not $path) { return }
    $fields = ConvertFrom-AkariUnattend ([IO.File]::ReadAllText($path))
    if (-not $fields) { Show-AkariMessage "This file wasn't made by Akari or Schneegans' generator, so its choices can't be read back." 'Warning' 'Unattend Generator'; return }
    $start = Get-AkariUnattendStart
    foreach ($k in $fields.Keys) { $start[$k] = $fields[$k] }
    # a checkbox the file leaves out is off
    Set-AkariUaFormFields $start
    foreach ($b in $script:UaBindings | Where-Object { $_.Kind -eq 'Check' -and -not $fields.ContainsKey($_.Field) }) { $b.Control.IsChecked = $false }
    Set-AkariUnattendError ''
    Add-Log "Unattend Generator: opened $path"
}

# the file for the form, or $null with the problem shown
function Get-AkariUnattendBytes {
    Set-AkariUnattendError ''
    $fields = Get-AkariUaFormFields
    try { , (New-AkariUnattend $fields) } catch { Set-AkariUnattendError ($_.Exception.Message); $null }
}

# a file that partitions a disk by itself: say so before it is written
function Confirm-AkariUnattendWipe {
    $f = Get-AkariUaFormFields
    if ($f.PEMode -ne 'Generated' -or $f.PartitionMode -notin 'Unattended', 'Custom') { return $true }
    Confirm-AkariDialog "This file wipes a disk without asking (Windows PE stage, partitioning). Only use the USB on a PC whose disk you mean to erase.`n`nSave it anyway?" 'Save anyway' 'Cancel' 'Warning' 'Unattend Generator'
}

function Save-AkariUnattendTo($Bytes, [string]$Folder) {
    try {
        $path = Save-AkariUnattend $Bytes $Folder
        Add-Log "Unattend Generator: saved $path"
        Open-AkariFolder $Folder
    } catch {
        Set-AkariUnattendError ("Not saved: $($_.Exception.Message)")
        Add-Log "Error: Unattend Generator not saved ($($_.Exception.Message))"
    }
}

# "Save to USB": at the root of the picked drive; a drive without Windows setup, or a file already there, asks first
function Invoke-AkariUnattendUsb {
    $bytes = Get-AkariUnattendBytes
    if (-not $bytes) { return }
    $dr = $script:UnattendParts.Drive.SelectedItem
    if (-not $dr) { Set-AkariUnattendError ('No USB drive found: plug one in and press Refresh, or save to a folder.'); return }
    $root = $dr.Tag.Root
    if (-not (Confirm-AkariUnattendWipe)) { return }
    if (-not $dr.Tag.Setup -and -not (Confirm-AkariDialog "$root has no Windows setup on it (no sources\install.wim or .esd).`n`nSave the file there anyway?" 'Save anyway' 'Cancel' 'Warning' 'Unattend Generator')) { return }
    if ((Test-Path -LiteralPath (Join-Path $root 'autounattend.xml')) -and -not (Confirm-AkariDialog "$root already has an autounattend.xml.`n`nReplace it?" 'Replace' 'Cancel' 'Question' 'Unattend Generator')) { return }
    Save-AkariUnattendTo $bytes $root
}

# "Save to a folder": anywhere (Ventoy, Rufus, ahead of time)
function Invoke-AkariUnattendFolder {
    $bytes = Get-AkariUnattendBytes
    if (-not $bytes) { return }
    if (-not (Confirm-AkariUnattendWipe)) { return }
    $f = Select-AkariFolder
    if (-not $f) { return }
    if ((Test-Path -LiteralPath (Join-Path $f 'autounattend.xml')) -and -not (Confirm-AkariDialog "This folder already has an autounattend.xml.`n`nReplace it?" 'Replace' 'Cancel' 'Question' 'Unattend Generator')) { return }
    Save-AkariUnattendTo $bytes $f
}
