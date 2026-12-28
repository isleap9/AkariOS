# Stop Windows Search using the Edge WebView2 process to render results.
@{
    Id          = 'gaming-search-webview2'
    Name        = 'No WebView2 in Windows Search'
    Section     = 'Optimize'
    Category    = 'Gaming'
    Risk        = 'Safe'
    Requires    = 'Win11'
    Description = 'Stops Windows Search from using the Edge WebView2 process to render search results, reducing background resource use. It relies on a Windows Feature Management override that may change in future updates.'
    Registry    = @(
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\1694661260'; Name = 'EnabledState'; Type = 'DWord'; Value = 1; Default = $null }
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\1694661260'; Name = 'EnabledStateOptions'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\1694661260'; Name = 'Variant'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\1694661260'; Name = 'VariantPayload'; Type = 'DWord'; Value = 0; Default = $null }
        @{ Path = 'HKLM:\SYSTEM\CurrentControlSet\Control\FeatureManagement\Overrides\8\1694661260'; Name = 'VariantPayloadKind'; Type = 'DWord'; Value = 0; Default = $null }
    )
}