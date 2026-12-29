# Bridge test fixture: one Toggle on a test registry key (AKARI_BRIDGE_TEST_KEY).
@{
    Id          = 'test-toggle'
    Name        = 'Test toggle'
    Description = 'Bridge test Toggle on a temporary HKCU key.'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Kind        = 'Toggle'
    Registry    = @(
        @{ Path = $env:AKARI_BRIDGE_TEST_KEY; Name = 'Value'; Type = 'DWord'; Value = 1; Default = 0 }
    )
}
