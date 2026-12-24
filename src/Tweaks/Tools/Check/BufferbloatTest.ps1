# Ported from AkariOS-Ultimate (FR33THY Ultimate) 7 Hardware "Network Bufferbloat Test".
# Action: it opens a web test; it changes nothing.
@{
    Id          = 'tools-bufferbloat-test'
    Name        = 'Network bufferbloat test'
    Section     = 'Tools'
    Category    = 'Check'
    Kind        = 'Action'
    Button      = 'Open'
    Risk        = 'Safe'
    Description = 'Opens Waveform''s Bufferbloat test in the browser to measure how much ping rises while your connection is busy and whether Smart Queue helps.'
    Apply       = { Start-Process 'https://www.waveform.com/tools/bufferbloat' }
}
