# The services-*-off Toggles (Files\ServiceSwitch.ps1; the native app's ServiceSwitch.cs reads it too): the services each
# one turns off, and those started again by its Revert. Their Windows start types are in services.psd1.
@{
    'services-wifi-off'      = @{ Services = @('WlanSvc'); Start = @('WlanSvc') }
    'services-bluetooth-off' = @{ Services = @('bthserv', 'BTAGService', 'BthAvctpSvc', 'BluetoothUserService'); Start = @('bthserv') }
    'services-vpn-off'       = @{ Services = @('RasMan', 'RasAuto', 'SstpSvc', 'IKEEXT'); Start = @() }
    'services-printing-off'  = @{ Services = @('Spooler', 'PrintNotify', 'PrintWorkflowUserSvc'); Start = @('Spooler') }
}
