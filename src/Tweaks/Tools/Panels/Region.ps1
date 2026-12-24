# Ported from Chris Titus Tech's winutil (MIT), config/feature.json "WPFPanelRegion".
# Action: it opens a window and changes nothing.
@{
    Id          = 'tools-panel-region'
    Name        = 'Region'
    Section     = 'Tools'
    Category    = 'Panels'
    Kind        = 'Action'
    Button      = 'Open'
    Risk        = 'Safe'
    Description = 'Opens the classic Region dialog, with regional formats, Home location, administrative language settings and the non-Unicode program locale.'
    Apply       = { Start-Process 'intl.cpl' }
}
