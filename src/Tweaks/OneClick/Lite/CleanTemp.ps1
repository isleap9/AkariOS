# One-click Lite's own step (the native LiteTweaks.cs, from the AkariOS lite setup script). Section OneClick: never listed
# in Guided or Optimize; it may set values another Tweak owns (Core\Loader.ps1).
# Action: nothing to put back.
@{
    Id          = 'lite-clean-temp'
    Name        = 'Lite: temporary files'
    Section     = 'OneClick'
    Category    = 'Lite'
    Kind        = 'Action'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'The lite setup script''s temporary file cleanup.'
    Apply       = {
        # the real user's Temp; what a program has open stays. .net = the libraries a running .NET app unpacked there
        $items = @(Get-ChildItem -LiteralPath "$(Get-AkariUserFolder 'Local AppData')\Temp" -Force -ErrorAction SilentlyContinue | Where-Object { $_.Name -ne '.net' })
        $n = if ($items.Count) { Remove-AkariPaths @($items | ForEach-Object { [WildcardPattern]::Escape($_.FullName) }) } else { 0 }
        "Deleted $n temporary files and folders"
    }
}
