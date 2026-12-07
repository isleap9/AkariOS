# From Sophia Script for Windows (https://github.com/farag2/Sophia-Script-for-Windows, (c) Team Sophia),
# FileTransferDialog: the copy / move dialog opens with the details (speed graph) shown.
@{
    Id          = 'explorer-detailed-transfer-dialog'
    Name        = 'Detailed copy and move dialog'
    Section     = 'Customize'
    Category    = 'Explorer'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The file copy and move dialog opens with "More details" (the speed graph) already shown, not collapsed.'
    Registry    = @(
        @{ Path = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\OperationStatusManager'; Name = 'EnthusiastMode'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
