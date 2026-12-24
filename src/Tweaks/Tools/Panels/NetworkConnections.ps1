# Ported from Chris Titus Tech's winutil (MIT), config/feature.json "WPFPanelNetwork".
# Action: it opens a window and changes nothing.
@{
    Id          = 'tools-panel-network'
    Name        = 'Network Connections'
    Section     = 'Tools'
    Category    = 'Panels'
    Kind        = 'Action'
    Button      = 'Open'
    Risk        = 'Safe'
    Description = 'Opens Network Connections, listing every network adapter with its properties, IP address and DNS settings.'
    Apply       = { Start-Process 'ncpa.cpl' }
}
