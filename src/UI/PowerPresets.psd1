# Optimize > Power plan's presets (Akari-Tool's look: build your plan, or start from a preset), shared: UI\CataloguePage.ps1
# and the native app (Shell/PowerPresets) read it. A preset gives each power setting Choice of the page a value:
# 'Recommended' (AkariOS's), 'Default' (the plan's own default), or one of the Choice's values. A Choice it doesn't
# name takes its Default. Every value must be one of its Choice's (tests\Catalogue.Tests.ps1, PowerPresetsTests).
# ASCII only.
@{
    Page    = 'Optimize/Power plan'
    Presets = @(
        @{
            Name   = 'AkariOS'
            Line   = 'Full speed, nothing sleeps on its own: what AkariOS recommends for a gaming PC.'
            Icon   = 'zap'
            All    = 'Recommended'
            Values = @{}
        }
        @{
            Name   = 'Balanced'
            Line   = 'The plan''s own defaults, as Windows sets them.'
            Icon   = 'gauge'
            All    = 'Default'
            Values = @{}
        }
        @{
            Name   = 'Battery saver'
            Line   = 'Slower and cooler: the screen and PC sleep sooner, the processor saves power.'
            Icon   = 'power'
            All    = 'Default'
            Values = @{
                'power-display-timeout'       = '300'
                'power-sleep-timeout'         = '900'
                'power-hibernate-timeout'     = '10800'
                'power-disk-timeout'          = '600'
                'power-processor-min'         = '5'
                'power-processor-max'         = '80'
                'power-processor-epp'         = '50'
                'power-usb-selective-suspend' = '1'
                'power-pcie-link-state'       = '2'
                'power-low-battery-level'     = '10'
            }
        }
    )
}
