# Start types of advanced-services-off (FR33THY Ultimate 8 Advanced\17 Services), generated from its two .reg blocks:
# Off = "Services: Off", Default = "Services: Default" (Windows 11's: 2 automatic, 3 manual, 4 disabled). Left out: the
# 53 services both blocks set the same way, and CDPUserSvc, hidserv and WSearch (system-no-windows-backup's,
# system-keyboard-shortcuts-off's and system-start-search-shell-off's). A service this Windows doesn't have is skipped.
# AkariOS: the only services its pick sets (One-click's CDPUserSvc, the spooler on Manual); the rest is left as it is, but
# what Off, Light or Manual set goes back to its Default. CDPUserSvc is system-no-windows-backup's too (One-click's).
# Light and Manual (ZOICWARE, https://github.com/zoicware/ZOICWARE, MIT): the services each one changes; every other
# row is at its Default then. A row without Off: Off leaves it at its Default.
@{
    Services = @(
        @{ Name = 'ADPSvc'; Off = 4; Default = 3 }
        @{ Name = 'AarSvc'; Off = 4; Default = 3 }
        @{ Name = 'AJRouter'; Off = 4; Default = 3 }
        @{ Name = 'ALG'; Off = 4; Default = 3 }
        @{ Name = 'AppIDSvc'; Off = 4; Default = 3 }
        @{ Name = 'AppMgmt'; Off = 4; Default = 3 }
        @{ Name = 'AppReadiness'; Off = 4; Default = 3 }
        @{ Name = 'ApxSvc'; Off = 4; Default = 3 }
        @{ Name = 'AssignedAccessManagerSvc'; Off = 4; Default = 3 }
        @{ Name = 'autotimesvc'; Off = 4; Default = 3 }
        @{ Name = 'AxInstSV'; Off = 4; Default = 3 }
        @{ Name = 'BcastDVRUserService'; Off = 4; Default = 3 }
        @{ Name = 'BDESVC'; Off = 4; Default = 3 }
        @{ Name = 'BFE'; Off = 4; Default = 2 }
        @{ Name = 'BITS'; Off = 4; Default = 2 }
        @{ Name = 'BluetoothUserService'; Off = 4; Default = 3 }
        @{ Name = 'Browser'; Off = 4; Default = 3 }
        @{ Name = 'BTAGService'; Off = 4; Default = 3 }
        @{ Name = 'BthAvctpSvc'; Off = 4; Default = 3 }
        @{ Name = 'bthserv'; Off = 4; Default = 3 }
        @{ Name = 'CaptureService'; Off = 4; Default = 3 }
        @{ Name = 'cbdhsvc'; Off = 4; Default = 2 }
        @{ Name = 'CDPSvc'; Off = 4; Default = 2 }
        @{ Name = 'CertPropSvc'; Off = 4; Default = 3 }
        @{ Name = 'ClipSVC'; Off = 4; Default = 3 }
        @{ Name = 'CloudBackupRestoreSvc'; Off = 4; Default = 3 }
        @{ Name = 'cloudidsvc'; Off = 4; Default = 3 }
        @{ Name = 'COMSysApp'; Off = 4; Default = 3 }
        @{ Name = 'ConsentUxUserSvc'; Off = 4; Default = 3 }
        @{ Name = 'CredentialEnrollmentManagerUserSvc'; Off = 4; Default = 3 }
        @{ Name = 'CscService'; Off = 4; Default = 3 }
        @{ Name = 'dcsvc'; Off = 4; Default = 3 }
        @{ Name = 'defragsvc'; Off = 4; Default = 3 }
        @{ Name = 'DeviceAssociationBrokerSvc'; Off = 4; Default = 3 }
        @{ Name = 'DeviceAssociationService'; Off = 4; Default = 3 }
        @{ Name = 'DevicePickerUserSvc'; Off = 4; Default = 3 }
        @{ Name = 'DevicesFlowUserSvc'; Off = 4; Default = 3 }
        @{ Name = 'DevQueryBroker'; Off = 4; Default = 3 }
        @{ Name = 'diagnosticshub.standardcollector.service'; Off = 4; Default = 3 }
        @{ Name = 'diagsvc'; Off = 4; Default = 3 }
        @{ Name = 'DiagTrack'; Off = 4; Default = 2 }
        @{ Name = 'DisplayEnhancementService'; Off = 4; Default = 3 }
        @{ Name = 'dmwappushservice'; Off = 4; Default = 3 }
        @{ Name = 'DoSvc'; Off = 4; Default = 2 }
        @{ Name = 'dot3svc'; Off = 4; Default = 3 }
        @{ Name = 'DPS'; Off = 4; Default = 2 }
        @{ Name = 'DsmSvc'; Off = 4; Default = 3 }
        @{ Name = 'DsSvc'; Off = 4; Default = 3 }
        @{ Name = 'DusmSvc'; Off = 4; Default = 2 }
        @{ Name = 'EapHost'; Off = 4; Default = 3 }
        @{ Name = 'EFS'; Off = 4; Default = 3 }
        @{ Name = 'embeddedmode'; Off = 4; Default = 3 }
        @{ Name = 'EntAppSvc'; Off = 4; Default = 3 }
        @{ Name = 'EventLog'; Off = 4; Default = 2 }
        @{ Name = 'EventSystem'; Off = 4; Default = 2 }
        @{ Name = 'Fax'; Off = 4; Default = 3 }
        @{ Name = 'fdPHost'; Off = 4; Default = 3 }
        @{ Name = 'FDResPub'; Off = 4; Default = 3 }
        @{ Name = 'fhsvc'; Off = 4; Default = 3 }
        @{ Name = 'FontCache'; Off = 4; Default = 2 }
        @{ Name = 'FontCache3.0.0.0'; Off = 4; Default = 3 }
        @{ Name = 'FrameServerMonitor'; Off = 4; Default = 3 }
        @{ Name = 'FrameServer'; Off = 4; Default = 3 }
        @{ Name = 'GameInputSvc'; Off = 4; Default = 3 }
        @{ Name = 'GraphicsPerfSvc'; Off = 4; Default = 3 }
        @{ Name = 'hpatchmon'; Off = 4; Default = 3 }
        @{ Name = 'HvHost'; Off = 4; Default = 3 }
        @{ Name = 'icssvc'; Off = 4; Default = 3 }
        @{ Name = 'IKEEXT'; Off = 4; Default = 3 }
        @{ Name = 'InstallService'; Off = 4; Default = 3 }
        @{ Name = 'InventorySvc'; Off = 4; Default = 3 }
        @{ Name = 'iphlpsvc'; Off = 4; Default = 2 }
        @{ Name = 'IpxlatCfgSvc'; Off = 4; Default = 3 }
        @{ Name = 'KtmRm'; Off = 4; Default = 3 }
        @{ Name = 'LanmanServer'; Off = 4; Default = 2 }
        @{ Name = 'LanmanWorkstation'; Off = 4; Default = 2 }
        @{ Name = 'lfsvc'; Off = 4; Default = 3 }
        @{ Name = 'LicenseManager'; Off = 4; Default = 3 }
        @{ Name = 'lltdsvc'; Off = 4; Default = 3 }
        @{ Name = 'lmhosts'; Off = 4; Default = 3 }
        @{ Name = 'LocalKdc'; Off = 4; Default = 3 }
        @{ Name = 'LxpSvc'; Off = 4; Default = 3 }
        @{ Name = 'MapsBroker'; Off = 4; Default = 2 }
        @{ Name = 'McmSvc'; Off = 4; Default = 3 }
        @{ Name = 'McpManagementService'; Off = 4; Default = 3 }
        @{ Name = 'MessagingService'; Off = 4; Default = 3 }
        @{ Name = 'midisrv'; Off = 4; Default = 3 }
        @{ Name = 'MixedRealityOpenXRSvc'; Off = 4; Default = 3 }
        @{ Name = 'mpssvc'; Off = 4; Default = 2 }
        @{ Name = 'MSDTC'; Off = 4; Default = 3 }
        @{ Name = 'MSiSCSI'; Off = 4; Default = 3 }
        @{ Name = 'NaturalAuthentication'; Off = 4; Default = 3 }
        @{ Name = 'NcaSvc'; Off = 4; Default = 3 }
        @{ Name = 'NcbService'; Off = 4; Default = 3 }
        @{ Name = 'NcdAutoSetup'; Off = 4; Default = 3 }
        @{ Name = 'Netlogon'; Off = 4; Default = 3 }
        @{ Name = 'NlaSvc'; Off = 4; Default = 2 }
        @{ Name = 'NPSMSvc'; Off = 4; Default = 3 }
        @{ Name = 'OneSyncSvc'; Off = 4; Default = 2 }
        @{ Name = 'p2pimsvc'; Off = 4; Default = 3 }
        @{ Name = 'p2psvc'; Off = 4; Default = 3 }
        @{ Name = 'P9RdrService'; Off = 4; Default = 3 }
        @{ Name = 'PcaSvc'; Off = 4; Default = 2 }
        @{ Name = 'PeerDistSvc'; Off = 4; Default = 3 }
        @{ Name = 'PenService'; Off = 4; Default = 3 }
        @{ Name = 'perceptionsimulation'; Off = 4; Default = 3 }
        @{ Name = 'PerfHost'; Off = 4; Default = 3 }
        @{ Name = 'PhoneSvc'; Off = 4; Default = 3 }
        @{ Name = 'PimIndexMaintenanceSvc'; Off = 4; Default = 3 }
        @{ Name = 'pla'; Off = 4; Default = 3 }
        @{ Name = 'PlugPlay'; Off = 4; Default = 3 }
        @{ Name = 'PNRPAutoReg'; Off = 4; Default = 3 }
        @{ Name = 'PNRPsvc'; Off = 4; Default = 3 }
        @{ Name = 'PolicyAgent'; Off = 4; Default = 3 }
        @{ Name = 'PrintDeviceConfigurationService'; Off = 4; Default = 3 }
        @{ Name = 'PrintNotify'; Off = 4; Default = 3 }
        @{ Name = 'PrintScanBrokerService'; Off = 4; Default = 3 }
        @{ Name = 'PrintWorkflowUserSvc'; Off = 4; Default = 3 }
        @{ Name = 'PushToInstall'; Off = 4; Default = 3 }
        @{ Name = 'QWAVE'; Off = 4; Default = 3 }
        @{ Name = 'RasAuto'; Off = 4; Default = 3 }
        @{ Name = 'RasMan'; Off = 4; Default = 3 }
        @{ Name = 'refsdedupsvc'; Off = 4; Default = 3 }
        @{ Name = 'RetailDemo'; Off = 4; Default = 3 }
        @{ Name = 'RmSvc'; Off = 4; Default = 3 }
        @{ Name = 'RpcLocator'; Off = 4; Default = 3 }
        @{ Name = 'SamSs'; Off = 4; Default = 2 }
        @{ Name = 'SCardSvr'; Off = 4; Default = 3 }
        @{ Name = 'ScDeviceEnum'; Off = 4; Default = 3 }
        @{ Name = 'SCPolicySvc'; Off = 4; Default = 3 }
        @{ Name = 'SDRSVC'; Off = 4; Default = 3 }
        @{ Name = 'SEMgrSvc'; Off = 4; Default = 3 }
        @{ Name = 'SensorDataService'; Off = 4; Default = 3 }
        @{ Name = 'SensorService'; Off = 4; Default = 3 }
        @{ Name = 'SensrSvc'; Off = 4; Default = 3 }
        @{ Name = 'SessionEnv'; Off = 4; Default = 3 }
        @{ Name = 'SgrmBroker'; Off = 4; Default = 2 }
        @{ Name = 'SharedAccess'; Off = 4; Default = 3 }
        @{ Name = 'SharedRealitySvc'; Off = 4; Default = 3 }
        @{ Name = 'ShellHWDetection'; Off = 4; Default = 2 }
        @{ Name = 'smphost'; Off = 4; Default = 3 }
        @{ Name = 'SmsRouter'; Off = 4; Default = 3 }
        @{ Name = 'SNMPTrap'; Off = 4; Default = 3 }
        @{ Name = 'spectrum'; Off = 4; Default = 3 }
        @{ Name = 'Spooler'; Off = 4; Default = 2 }
        @{ Name = 'SSDPSRV'; Off = 4; Default = 3 }
        @{ Name = 'SstpSvc'; Off = 4; Default = 3 }
        @{ Name = 'StateRepository'; Off = 3; Default = 2 }
        @{ Name = 'StiSvc'; Off = 4; Default = 3 }
        @{ Name = 'StorSvc'; Off = 4; Default = 2 }
        @{ Name = 'svsvc'; Off = 4; Default = 3 }
        @{ Name = 'swprv'; Off = 4; Default = 3 }
        @{ Name = 'SysMain'; Off = 4; Default = 2 }
        @{ Name = 'TabletInputService'; Off = 4; Default = 3 }
        @{ Name = 'TapiSrv'; Off = 4; Default = 3 }
        @{ Name = 'Themes'; Off = 4; Default = 2 }
        @{ Name = 'TieringEngineService'; Off = 4; Default = 3 }
        @{ Name = 'TokenBroker'; Off = 4; Default = 3 }
        @{ Name = 'TrkWks'; Off = 4; Default = 2 }
        @{ Name = 'TroubleshootingSvc'; Off = 4; Default = 3 }
        @{ Name = 'UdkUserSvc'; Off = 4; Default = 3 }
        @{ Name = 'UmRdpService'; Off = 4; Default = 3 }
        @{ Name = 'UnistoreSvc'; Off = 4; Default = 3 }
        @{ Name = 'upnphost'; Off = 4; Default = 3 }
        @{ Name = 'UserDataSvc'; Off = 4; Default = 3 }
        @{ Name = 'UsoSvc'; Off = 4; Default = 2 }
        @{ Name = 'VacSvc'; Off = 4; Default = 3 }
        @{ Name = 'VaultSvc'; Off = 4; Default = 3 }
        @{ Name = 'vds'; Off = 4; Default = 3 }
        @{ Name = 'vmicguestinterface'; Off = 4; Default = 3 }
        @{ Name = 'vmicheartbeat'; Off = 4; Default = 3 }
        @{ Name = 'vmickvpexchange'; Off = 4; Default = 3 }
        @{ Name = 'vmicrdv'; Off = 4; Default = 3 }
        @{ Name = 'vmicshutdown'; Off = 4; Default = 3 }
        @{ Name = 'vmictimesync'; Off = 4; Default = 3 }
        @{ Name = 'vmicvmsession'; Off = 4; Default = 3 }
        @{ Name = 'vmicvss'; Off = 4; Default = 3 }
        @{ Name = 'VSS'; Off = 4; Default = 3 }
        @{ Name = 'W32Time'; Off = 4; Default = 3 }
        @{ Name = 'WaaSMedicSvc'; Off = 4; Default = 3 }
        @{ Name = 'WalletService'; Off = 4; Default = 3 }
        @{ Name = 'WarpJITSvc'; Off = 4; Default = 3 }
        @{ Name = 'wbengine'; Off = 4; Default = 3 }
        @{ Name = 'WbioSrvc'; Off = 4; Default = 3 }
        @{ Name = 'wcncsvc'; Off = 4; Default = 3 }
        @{ Name = 'WdiServiceHost'; Off = 4; Default = 3 }
        @{ Name = 'WdiSystemHost'; Off = 4; Default = 3 }
        @{ Name = 'WebClient'; Off = 4; Default = 3 }
        @{ Name = 'Wecsvc'; Off = 4; Default = 3 }
        @{ Name = 'WEPHOSTSVC'; Off = 4; Default = 3 }
        @{ Name = 'wercplsupport'; Off = 4; Default = 3 }
        @{ Name = 'WerSvc'; Off = 4; Default = 3 }
        @{ Name = 'WFDSConMgrSvc'; Off = 4; Default = 3 }
        @{ Name = 'whesvc'; Off = 4; Default = 2 }
        @{ Name = 'WiaRpc'; Off = 4; Default = 3 }
        @{ Name = 'WinHttpAutoProxySvc'; Off = 4; Default = 3 }
        @{ Name = 'WinRM'; Off = 4; Default = 3 }
        @{ Name = 'wisvc'; Off = 4; Default = 3 }
        @{ Name = 'WlanSvc'; Off = 4; Default = 3 }
        @{ Name = 'wlidsvc'; Off = 4; Default = 3 }
        @{ Name = 'wmiApSrv'; Off = 4; Default = 3 }
        @{ Name = 'WMPNetworkSvc'; Off = 4; Default = 3 }
        @{ Name = 'workfolderssvc'; Off = 4; Default = 3 }
        @{ Name = 'WpcMonSvc'; Off = 4; Default = 3 }
        @{ Name = 'WPDBusEnum'; Off = 4; Default = 3 }
        @{ Name = 'WpnService'; Off = 4; Default = 2 }
        @{ Name = 'WpnUserService'; Off = 4; Default = 2 }
        @{ Name = 'WSAIFabricSvc'; Off = 4; Default = 2 }
        @{ Name = 'wuauserv'; Off = 4; Default = 3 }
        @{ Name = 'wuqisvc'; Off = 4; Default = 3 }
        @{ Name = 'WwanSvc'; Off = 4; Default = 3 }
        @{ Name = 'XblAuthManager'; Off = 4; Default = 3 }
        @{ Name = 'XblGameSave'; Off = 4; Default = 3 }
        @{ Name = 'XboxGipSvc'; Off = 4; Default = 3 }
        @{ Name = 'XboxNetApiSvc'; Off = 4; Default = 3 }
        @{ Name = 'ZTHELPER'; Off = 4; Default = 3 }
        # Automatic in both of FR33THY's blocks, so Off leaves them; ZOICWARE's Manual sets them to manual
        @{ Name = 'CryptSvc'; Default = 2 }
        @{ Name = 'DeviceInstall'; Default = 2 }
        @{ Name = 'Dhcp'; Default = 2 }
        @{ Name = 'DispBrokerDesktopSvc'; Default = 2 }
        @{ Name = 'nsi'; Default = 2 }
        @{ Name = 'Power'; Default = 2 }
        @{ Name = 'ProfSvc'; Default = 2 }
        @{ Name = 'SENS'; Default = 2 }
        @{ Name = 'UserManager'; Default = 2 }
        @{ Name = 'Wcmsvc'; Default = 2 }
        @{ Name = 'Winmgmt'; Default = 2 }
    )
    AkariOS = @(
        @{ Name = 'Spooler'; Start = 3; Default = 2 }
        @{ Name = 'CDPUserSvc'; Start = 4; Default = 2 }
    )
    # ZOICWARE "Disable Services": disabled (4). Left out: shpamsvc and RemoteRegistry, already disabled in Windows.
    Light = @(
        'AssignedAccessManagerSvc', 'BTAGService', 'BthAvctpSvc', 'bthserv', 'BluetoothUserService', 'defragsvc', 'diagsvc',
        'DoSvc', 'DPS', 'Fax', 'lfsvc', 'MapsBroker', 'Netlogon', 'PhoneSvc', 'PrintNotify', 'PrintWorkflowUserSvc', 'RmSvc',
        'SCardSvr', 'ScDeviceEnum', 'SCPolicySvc', 'Spooler', 'TabletInputService', 'WalletService', 'WbioSrvc',
        'WdiServiceHost', 'WdiSystemHost', 'whesvc', 'wisvc', 'WpcMonSvc', 'WSAIFabricSvc', 'wuqisvc'
    )
    # ZOICWARE "Set all Services to Manual": manual (3). Its rule, as a fixed list: the services Windows 11 starts
    # automatically, minus its keep-list (audio, event log, SysMain, themes, Wi-Fi, firewall, DNS, RPC mapper, task
    # scheduler, StateRepository, text input, licensing...), the ones other Tweaks own (WSearch, hidserv, CDPUserSvc)
    # and DcomLaunch, RpcSs and gpsvc, which an admin can't change (ZOICWARE's Set-Service and registry write fail there).
    Manual = @(
        'BITS', 'cbdhsvc', 'CDPSvc', 'CryptSvc', 'DeviceInstall', 'Dhcp', 'DiagTrack', 'DispBrokerDesktopSvc', 'DoSvc', 'DPS',
        'DusmSvc', 'EventSystem', 'FontCache', 'iphlpsvc', 'LanmanServer', 'LanmanWorkstation', 'MapsBroker', 'NlaSvc', 'nsi',
        'OneSyncSvc', 'PcaSvc', 'Power', 'ProfSvc', 'SamSs', 'SENS', 'SgrmBroker', 'ShellHWDetection', 'Spooler', 'StorSvc',
        'TrkWks', 'UserManager', 'UsoSvc', 'Wcmsvc', 'whesvc', 'Winmgmt', 'WpnService', 'WpnUserService', 'WSAIFabricSvc'
    )
}
