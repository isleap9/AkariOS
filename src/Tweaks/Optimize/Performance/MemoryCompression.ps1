@{
    Id          = 'disable-memory-compression'
    Name        = 'Disable Memory Compression'
    Section     = 'Optimize'
    Category    = 'Performance'
    Risk        = 'Caution'
    AkariOS     = $true
    Reboot      = $true
    Description = 'Stops Windows from compressing inactive memory pages in RAM. Frees CPU time, but programs use more RAM and a low-memory PC may slow down.'
    Detect      = { -not (Get-MMAgent).MemoryCompression }
    Apply       = { Disable-MMAgent -MemoryCompression }
    Revert      = { Enable-MMAgent -MemoryCompression }
}
