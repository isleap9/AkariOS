# From ZOICWARE (https://github.com/zoicware/ZOICWARE, MIT) src\RegTweaks.txt "Disable publish to web".
@{
    Id          = 'privacy-no-publishing-wizard'
    Name        = 'No "publish to the web" in Explorer'
    Section     = 'Optimize'
    Category    = 'Privacy'
    Risk        = 'Safe'
    Guided      = $false
    Description = 'Turns off the old web publishing wizards (Online Pictures, Publish to the Web and similar) that uploaded files and photos from File Explorer.'
    Registry    = @(
        @{ Path = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer'; Name = 'NoPublishingWizard'; Type = 'DWord'; Value = 1; Default = $null }
    )
}
