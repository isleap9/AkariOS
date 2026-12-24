# Store apps the restore Group can download again. Name = the AppX package name (as in Tweaks\Apps\Remove\Appx.psd1),
# StoreId = its Microsoft Store product id (each checked with winget show --source msstore, Oct 2026).
# No Store id found for Solitaire, Xbox Identity Provider, Xbox TCUI, HEVC Video Extensions and Maps.
@{
    Rows = @(
        @{ Name = 'Microsoft.Windows.Photos'; Display = 'Photos'; StoreId = '9WZDNCRFJBH4'; Description = 'Photos app: picture viewer, basic editor and albums.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.WindowsCalculator'; Display = 'Calculator'; StoreId = '9WZDNCRFHVN5'; Description = 'Calculator app for standard, scientific, programmer and converter modes.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.WindowsCamera'; Display = 'Camera'; StoreId = '9WZDNCRFJBBG'; Description = 'Windows Camera app for photos and video from a webcam.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.WindowsAlarms'; Display = 'Clock'; StoreId = '9WZDNCRFJ3PR'; Description = 'Alarms, timers and focus sessions'; Risk = 'Safe' }
        @{ Name = 'Microsoft.ScreenSketch'; Display = 'Snipping Tool'; StoreId = '9MZ95KL8MR0L'; Description = 'Snipping Tool for screenshots and screen recording (Win+Shift+S).'; Risk = 'Safe' }
        @{ Name = 'Microsoft.Paint'; Display = 'Paint'; StoreId = '9PCFS5B6T72H'; Description = 'Microsoft Paint for simple drawing and image editing.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.WindowsNotepad'; Display = 'Notepad'; StoreId = '9MSMLRH6LZF3'; Description = 'Windows Notepad text editor with tabs and optional cloud sync.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.WindowsSoundRecorder'; Display = 'Sound Recorder'; StoreId = '9WZDNCRFHWKN'; Description = 'Windows Sound Recorder app for simple audio recordings.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.ZuneMusic'; Display = 'Media Player'; StoreId = '9WZDNCRFJ3PT'; Description = 'Media Player for your local music and video collection.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.ZuneVideo'; Display = 'Movies & TV'; StoreId = '9WZDNCRFJ3P2'; Description = 'Movies & TV app for playing videos and purchased films.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.WindowsTerminal'; Display = 'Windows Terminal'; StoreId = '9N0DX20HK701'; Description = 'Terminal for PowerShell and cmd'; Risk = 'Safe' }
        @{ Name = 'Microsoft.GamingApp'; Display = 'Xbox'; StoreId = '9MV0B5HZVK9Z'; Description = 'Xbox app for PC Game Pass libraries, friends and game launches.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.XboxGamingOverlay'; Display = 'Xbox Game Bar'; StoreId = '9NZKPSTSNW4P'; Description = 'Xbox Game Bar overlay for captures, performance widgets and overlays (Win+G).'; Risk = 'Safe' }
        @{ Name = 'Microsoft.GamingServices'; Display = 'Gaming Services'; StoreId = '9MWPM2CQNLHN'; Description = 'Gaming Services component required by Xbox and Game Pass games.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.XboxDevices'; Display = 'Xbox Accessories'; StoreId = '9NBLGGH30XJ3'; Description = 'Xbox controller settings and updates'; Risk = 'Safe' }
        @{ Name = 'Clipchamp.Clipchamp'; Display = 'Clipchamp'; StoreId = '9P1J8S7CCWWT'; Description = 'Clipchamp video editor by Microsoft.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.Todos'; Display = 'Microsoft To Do'; StoreId = '9NBLGGH5R558'; Description = 'Microsoft To Do task lists and reminders across devices.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.MicrosoftStickyNotes'; Display = 'Sticky Notes'; StoreId = '9NBLGGH4QGHW'; Description = 'Sticky Notes app with sync to your Microsoft account.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.BingWeather'; Display = 'Weather'; StoreId = '9WZDNCRFJ3Q2'; Description = 'MSN Weather app for forecasts, maps and weather alerts.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.BingNews'; Display = 'News'; StoreId = '9WZDNCRFHVFW'; Description = 'Microsoft News app for news feeds and topics.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.OutlookForWindows'; Display = 'Outlook'; StoreId = '9NRX63209R7B'; Description = 'The new Outlook (mail and calendar)'; Risk = 'Safe' }
        @{ Name = 'microsoft.windowscommunicationsapps'; Display = 'Mail and Calendar'; StoreId = '9WZDNCRFHVQM'; Description = 'The old Mail and Calendar apps'; Risk = 'Safe' }
        @{ Name = 'MSTeams'; Display = 'Microsoft Teams'; StoreId = 'XP8BT8DW290MPQ'; Description = 'Microsoft Teams chat, meetings and calls app.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.YourPhone'; Display = 'Phone Link'; StoreId = '9NMPJ99VJBWV'; Description = 'Your phone''s texts, calls and photos on the PC'; Risk = 'Safe' }
        @{ Name = 'Microsoft.GetHelp'; Display = 'Get Help'; StoreId = '9PKDZBMV1H3T'; Description = 'Microsoft Get Help support app with troubleshooters and support articles.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.WindowsFeedbackHub'; Display = 'Feedback Hub'; StoreId = '9NBLGGH4R32N'; Description = 'Feedback Hub for sending feedback and suggestions to Microsoft.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.PowerAutomateDesktop'; Display = 'Power Automate'; StoreId = '9NFTCH6J7FHV'; Description = 'Microsoft Power Automate Desktop for desktop automation flows.'; Risk = 'Safe' }
        @{ Name = 'MicrosoftCorporationII.QuickAssist'; Display = 'Quick Assist'; StoreId = '9P7BP5VNWKX5'; Description = 'Quick Assist remote help app for assisting another PC.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.Copilot'; Display = 'Copilot'; StoreId = '9NHT9RB2F4HD'; Description = 'Microsoft Copilot app and Windows AI assistant.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.MicrosoftOfficeHub'; Display = 'Microsoft 365 Copilot'; StoreId = '9WZDNCRD29V9'; Description = 'The Microsoft 365 (Office) app'; Risk = 'Safe' }
        @{ Name = 'MicrosoftCorporationII.MicrosoftFamily'; Display = 'Family Safety'; StoreId = '9PDJDJS743XF'; Description = 'Microsoft Family Safety parental controls and screen time.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.Windows.DevHome'; Display = 'Windows Advanced Settings'; StoreId = '9N8MHTPHNGVV'; Description = 'Developer settings (was Dev Home)'; Risk = 'Safe' }
        @{ Name = 'Microsoft.AV1VideoExtension'; Display = 'AV1 Video Extension'; StoreId = '9MVZQVXJBQ9V'; Description = 'AV1 Video Extension for playing AV1 video.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.VP9VideoExtensions'; Display = 'VP9 Video Extensions'; StoreId = '9N4D0MSMP0PT'; Description = 'VP9 Video Extensions for playing VP9 video.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.HEIFImageExtension'; Display = 'HEIF Image Extension'; StoreId = '9PMMSR1CGPWG'; Description = 'HEIF Image Extensions for opening HEIF/HEIC photos.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.WebpImageExtension'; Display = 'WebP Image Extension'; StoreId = '9PG2DK419DRG'; Description = 'WebP Image Extensions for opening WebP images.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.RawImageExtension'; Display = 'Raw Image Extension'; StoreId = '9NCTDW2W1BH8'; Description = 'Raw Image Extension for opening camera RAW photo files.'; Risk = 'Safe' }
        @{ Name = 'Microsoft.WebMediaExtensions'; Display = 'Web Media Extensions'; StoreId = '9N5TDP8VCMHS'; Description = 'Plays Ogg, Vorbis and Theora media'; Risk = 'Safe' }
        @{ Name = 'Microsoft.MPEG2VideoExtension'; Display = 'MPEG-2 Video Extension'; StoreId = '9N95Q1ZZPMH4'; Description = 'MPEG-2 Video Extension for playing MPEG-2 video.'; Risk = 'Safe' }
    )
}
