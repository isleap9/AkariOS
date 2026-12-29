using AkariOS.Core.Software;

namespace AkariOS.Catalog.Software;

internal static partial class ExternalAppsCatalog
{
    private const string BrowsersCategory = "Web Browsers";
    private const string DocumentsCategory = "Documents & Office";
    private const string CommunicationCategory = "Chat, Mail & Calendar";
    private const string CloudCategory = "Cloud Storage & Backup";

    private static IReadOnlyList<SoftwareItem> GetBrowsers() =>
    [
        SW.X("thorium", "Thorium", "A Chromium-based browser fork tuned for speed, aiming to feel snappier than stock Chrome on the same hardware.", BrowsersCategory,
            winget: "Alex313031.Thorium", website: "https://thorium.rocks/"),

        SW.X("mercury", "Mercury", "A privacy-hardened Firefox fork built with compiler optimizations for extra speed on modern processors.", BrowsersCategory,
            winget: "Alex313031.Mercury", choco: "mercury", website: "https://thorium.rocks/mercury",
            registrySubKey: "Mercury {version} ({arch} {locale})", registryDisplayName: "Mercury ({arch} {locale})"),

        SW.X("firefox", "Mozilla Firefox", "Mozilla's independent, open-source browser with strong tracking protection and deep customization options.", BrowsersCategory,
            winget: "Mozilla.Firefox", choco: "firefox", store: "9NZVDKPMR9RD", appx: ["Mozilla.Firefox"], website: "https://www.mozilla.org/firefox/",
            registrySubKey: "Mozilla Firefox {version} ({arch} {locale})"),

        SW.X("chrome", "Google Chrome", "Google's widely used browser with account sync, a huge extension library and frequent automatic security updates.", BrowsersCategory,
            wingetIds: ["Google.Chrome", "Google.Chrome.EXE"], choco: "googlechrome", website: "https://www.google.com/chrome/"),

        SW.X("ungoogled-chromium", "ungoogled-chromium", "A Chromium build with Google services and background tracking removed while keeping the familiar browsing engine.", BrowsersCategory,
            winget: "Eloston.Ungoogled-Chromium", choco: "ungoogled-chromium", website: "https://github.com/ungoogled-software/ungoogled-chromium-windows",
            registryDisplayName: "Chromium"),

        SW.X("brave", "Brave", "A Chromium-based browser with built-in ad blocking, tracker blocking and optional privacy-focused rewards.", BrowsersCategory,
            winget: "Brave.Brave", choco: "brave", store: "XP8C9QZMS2PC1T", website: "https://brave.com/"),

        SW.X("opera", "Opera", "Opera's desktop browser with a built-in VPN, ad blocker and side-panel tools for messaging and productivity.", BrowsersCategory,
            winget: "Opera.Opera", choco: "opera", store: "XP8CF6S8G2D5T6", website: "https://www.opera.com/",
            registrySubKey: "Opera {version}", registryDisplayName: "Opera Stable {version}"),

        SW.X("opera-gx", "Opera GX", "Opera GX is a gamer-focused edition with CPU, RAM and network limiters plus Twitch and Discord integration.", BrowsersCategory,
            winget: "Opera.OperaGX", choco: "opera-gx", store: "XPDBZ4MPRKNN30", website: "https://www.opera.com/gx",
            registrySubKey: "Opera GX {version}", registryDisplayName: "Opera GX Stable {version}"),

        SW.X("arc", "Arc Browser", "Arc reimagines browser tabs as a sidebar workspace with split views, profiles and customizable visual themes.", BrowsersCategory,
            winget: "TheBrowserCompany.Arc", store: "XPFMDW72VHTTX9", appx: ["TheBrowserCompany.Arc"], website: "https://arc.net/"),

        SW.X("tor", "Tor Browser", "The Tor Browser routes traffic through the Tor network to hide your IP address and resist tracking and censorship.", BrowsersCategory,
            winget: "TorProject.TorBrowser", choco: "tor-browser", detectionPaths: [@"%USERPROFILE%\Desktop\Tor Browser"], website: "https://www.torproject.org/"),

        SW.X("vivaldi", "Vivaldi", "A highly customizable Chromium browser with tab stacking, note taking, an email client and built-in ad blocking.", BrowsersCategory,
            winget: "Vivaldi.Vivaldi", choco: "vivaldi", store: "XP99GVQDX7JPR4", website: "https://vivaldi.com/"),

        SW.X("waterfox", "Waterfox", "A privacy-minded Firefox derivative that keeps classic customization options and blocks telemetry by default.", BrowsersCategory,
            winget: "Waterfox.Waterfox", choco: "waterfox", website: "https://www.waterfox.net/",
            registrySubKey: "Waterfox {version} ({arch} {locale})", registryDisplayName: "Waterfox ({arch} {locale})"),

        SW.X("zen", "Zen Browser", "Zen Browser is a Firefox-based browser with a calm vertical-tab workspace, split views and polished theming.", BrowsersCategory,
            winget: "Zen-Team.Zen-Browser", website: "https://zen-browser.app/"),

        SW.X("mullvad", "Mullvad Browser", "Mullvad Browser pairs Tor Browser's anti-fingerprinting protections with a regular VPN instead of the Tor network.", BrowsersCategory,
            winget: "MullvadVPN.MullvadBrowser", website: "https://mullvad.net/browser"),

        SW.X("pale-moon", "Pale Moon", "A Firefox-derived browser that preserves the classic XUL extension model and a traditional desktop interface.", BrowsersCategory,
            winget: "MoonchildProductions.PaleMoon", choco: "palemoon", store: "XPDKN9FQ75F2MZ", website: "https://www.palemoon.org/",
            registrySubKey: "Pale Moon {version} ({arch} {locale})", registryDisplayName: "Pale Moon {version} ({arch} {locale})"),

        SW.X("maxthon", "Maxthon", "A long-running Chromium-based browser from Maxthon with built-in note tools, split screen and cloud sync.", BrowsersCategory,
            winget: "Maxthon.Maxthon", choco: "maxthon", website: "https://www.maxthon.com/"),

        SW.X("floorp", "Ablaze Floorp", "Ablaze Floorp is a Firefox-based browser focused on productivity features, vertical tabs and workspace customization.", BrowsersCategory,
            winget: "Ablaze.Floorp", choco: "floorp", website: "https://floorp.app/"),

        SW.X("duckduckgo", "DuckDuckGo", "DuckDuckGo's desktop browser blocks trackers automatically and includes a one-tap button to erase browsing data.", BrowsersCategory,
            winget: "DuckDuckGo.DesktopBrowser", store: "9N74NHXCH1N6", appx: ["DuckDuckGo.DesktopBrowser", "63909DuckDuckGoInc.DuckDuckGoPrivateBrowser"],
            website: "https://duckduckgo.com/"),

        SW.X("librewolf", "LibreWolf", "A hardened Firefox fork with telemetry, Pocket and sponsored content stripped out and privacy defaults turned up.", BrowsersCategory,
            winget: "LibreWolf.LibreWolf", choco: "librewolf", store: "9NVN9SZ8KFD7", appx: ["31856maltejur.LibreWolf"], website: "https://librewolf.net/"),

        SW.X("helium", "Helium", "Helium is a lightweight, privacy-first Chromium browser with no telemetry and built-in ad and tracker blocking.", BrowsersCategory,
            winget: "ImputNet.Helium", choco: "helium", website: "https://heliumbrowser.com/"),
    ];

    private static IReadOnlyList<SoftwareItem> GetDocuments() =>
    [
        SW.X("libreoffice", "LibreOffice", "A full open-source office suite with Writer, Calc, Impress and more that opens Microsoft Office file formats.", DocumentsCategory,
            winget: "TheDocumentFoundation.LibreOffice", choco: "libreoffice-fresh", store: "9PB80DCFP83W", appx: ["TheDocumentFoundation.LibreOfficeMSIX"],
            website: "https://www.libreoffice.org/", registryDisplayName: "LibreOffice {version}"),

        SW.X("onlyoffice", "ONLYOFFICE Desktop Editors", "An office suite focused on close compatibility with Microsoft Office formats, with online editors and real-time collaboration.", DocumentsCategory,
            winget: "ONLYOFFICE.DesktopEditors", choco: "onlyoffice", store: "XPDLH3XBZXQV23", website: "https://www.onlyoffice.com/",
            registryDisplayName: "ONLYOFFICE {version} ({arch})"),

        SW.X("pdfgear", "PDFgear", "A free PDF reader and editor with annotation, form filling, page organization and an AI chat assistant.", DocumentsCategory,
            winget: "PDFgear.PDFgear", choco: "pdfgear", store: "XPDLNJ2FWVCXR1", website: "https://www.pdfgear.com/",
            registrySubKey: "{7DACF63A-4EE4-4837-9AF9-C65D4509FFB4}_is1", registryDisplayName: "PDFgear {version}"),

        SW.X("foxit-reader", "Foxit PDF Reader", "A fast PDF reader with annotation tools, form support and optional connected PDF features.", DocumentsCategory,
            choco: "foxitreader", store: "XPFCG5NRKXQPKT", website: "https://www.foxit.com/pdf-reader/"),

        SW.X("sumatra-pdf", "SumatraPDF", "An extremely fast, small PDF and ebook reader that starts instantly and remembers where you stopped reading.", DocumentsCategory,
            winget: "SumatraPDF.SumatraPDF", choco: "sumatrapdf", website: "https://www.sumatrapdfreader.org/"),

        SW.X("openoffice", "OpenOffice", "The Apache OpenOffice productivity suite: word processor, spreadsheet, presentations and drawing tools in one package.", DocumentsCategory,
            winget: "Apache.OpenOffice", choco: "openoffice", store: "XP89J5462CMGJD", website: "https://www.openoffice.org/",
            registryDisplayName: "OpenOffice {version}"),

        SW.X("adobe-reader", "Adobe Acrobat Reader", "Adobe's official PDF reader for viewing, commenting on and printing PDF documents with full feature compatibility.", DocumentsCategory,
            choco: "adobereader", store: "XPDP273C0XHQH2", website: "https://get.adobe.com/reader/", registryDisplayName: "Adobe Acrobat ({arch})"),

        SW.X("evernote", "Evernote", "A note-taking app that captures notes, web clippings, tasks and files and syncs them across your devices.", DocumentsCategory,
            winget: "Evernote.Evernote", choco: "evernote", store: "9WZDNCRFJ3MB", appx: ["Evernote.Evernote"], website: "https://evernote.com/",
            registryDisplayName: "Evernote {version}"),

        SW.X("cherrytree", "CherryTree", "A hierarchical note-taking application with rich text, code boxes, images and password protection stored in a single file.", DocumentsCategory,
            winget: "Giuspen.Cherrytree", choco: "cherrytree", website: "https://www.giuspen.net/cherrytree/", registryDisplayName: "CherryTree version {version}"),

        SW.X("okular", "Okular", "KDE's universal document viewer for PDF, ebooks, comics, images and many other document formats.", DocumentsCategory,
            wingetIds: ["KDE.Okular", "KDE.Okular.AppX"], choco: "okular", store: "9N41MSQ1WNM8", appx: ["KDEe.V.Okular"], website: "https://okular.kde.org/"),

        SW.X("pdf24-creator", "PDF24 Creator", "A free PDF toolbox for creating, merging, splitting, compressing and converting PDF files with many extra utilities.", DocumentsCategory,
            winget: "geeksoftwareGmbH.PDF24Creator", choco: "pdf24", store: "XPFD51H3VQZFM0", website: "https://tools.pdf24.org/"),

        SW.X("microsoft-365", "Microsoft 365", "The Microsoft 365 Apps subscription suite with Word, Excel, PowerPoint and Outlook installed as desktop programs.", DocumentsCategory,
            winget: "Microsoft.Office", choco: "office365business", store: "9WZDNCRD29V9", website: "https://www.microsoft.com/microsoft-365",
            registrySubKey: "O365ProPlusRetail - {locale}", registryDisplayName: "Microsoft 365 Apps for enterprise - {locale}"),
    ];

    private static IReadOnlyList<SoftwareItem> GetCommunication() =>
    [
        SW.X("telegram", "Telegram Desktop", "A cloud-based messaging app with large groups, channels, file sharing and optional end-to-end encrypted secret chats.", CommunicationCategory,
            winget: "Telegram.TelegramDesktop", choco: "telegram", store: "9NZTWSQNTD0S", appx: ["TelegramMessengerLLP.TelegramDesktop"], website: "https://telegram.org/"),

        SW.X("whatsapp", "WhatsApp", "Meta's messaging and calling app for Windows with end-to-end encrypted chats synced to your phone.", CommunicationCategory,
            store: "9NKSQGP7F2NH", appx: ["5319275A.WhatsAppDesktop"], website: "https://www.whatsapp.com/"),

        SW.X("zoom", "Zoom Workplace", "Zoom Workplace for video meetings, webinars, team chat and screen sharing.", CommunicationCategory,
            winget: "Zoom.Zoom", choco: "zoom", store: "XP99J3KP4XZ4VV", website: "https://zoom.us/", registryDisplayName: "Zoom Workplace ({arch})"),

        SW.X("discord", "Discord", "A voice, video and text chat service popular with gaming communities, with servers, channels and screen sharing.", CommunicationCategory,
            winget: "Discord.Discord", choco: "discord", store: "XPDC2RH70K22MN", website: "https://discord.com/"),

        SW.X("pidgin", "Pidgin", "A lightweight multi-protocol instant messenger that connects to several chat networks in one window.", CommunicationCategory,
            winget: "Pidgin.Pidgin", choco: "pidgin", website: "https://pidgin.im/"),

        SW.X("thunderbird", "Mozilla Thunderbird", "Mozilla's free email, calendar and contacts client with strong privacy features and add-ons.", CommunicationCategory,
            winget: "Mozilla.Thunderbird", choco: "thunderbird", store: "9MX7TGVGQFCL", appx: ["MozillaThunderbird.MozillaThunderbirdRelease"], website: "https://www.thunderbird.net/",
            registrySubKey: "Mozilla Thunderbird {version} ({arch} {locale})", registryDisplayName: "Mozilla Thunderbird ({arch} {locale})"),

        SW.X("emclient", "eM Client", "An email client for Windows with calendar, tasks, chat and a clean three-pane layout; the free edition covers personal use.", CommunicationCategory,
            winget: "eMClient.eMClient", choco: "em-client", store: "9NM8S4PVF0N2", appx: ["eMClient.20054CA46072C"], website: "https://www.emclient.com/"),

        SW.X("proton-mail", "Proton Mail", "The desktop app for Proton Mail with end-to-end encrypted email, calendar and contacts in a dedicated window.", CommunicationCategory,
            winget: "Proton.ProtonMail", choco: "protonmail", website: "https://proton.me/mail"),

        SW.X("trillian", "Trillian", "A multi-network instant messenger that connects to several chat services with voice and video support.", CommunicationCategory,
            winget: "CeruleanStudios.Trillian", choco: "trillian", registryDisplayName: "Trillian Machine-Wide Installer", website: "https://www.trillian.im/"),

        SW.X("element", "Element", "A secure Matrix-based chat client for encrypted rooms, communities, voice and video calls.", CommunicationCategory,
            winget: "Element.Element", choco: "element-desktop", website: "https://element.io/"),
    ];

    private static IReadOnlyList<SoftwareItem> GetCloudStorage() =>
    [
        SW.X("google-drive", "Google Drive", "Syncs selected folders between your PC and Google Drive and mirrors Google Docs, Sheets and Slides locally.", CloudCategory,
            winget: "Google.GoogleDrive", choco: "googledrive", website: "https://www.google.com/drive/"),

        SW.X("dropbox", "Dropbox", "Keeps files in a Dropbox folder synchronized across all your devices, with sharing links and file version history.", CloudCategory,
            winget: "Dropbox.Dropbox", choco: "dropbox", store: "9NK4T08DHQ80", appx: ["DropboxInc.Dropbox"], website: "https://www.dropbox.com/"),

        SW.X("sugarsync", "SugarSync", "SugarSync backs up and syncs folders from your PC and gives access to them from other devices.", CloudCategory,
            winget: "IPVanish.SugarSync", choco: "sugarsync", website: "https://www.sugarsync.com/"),

        SW.X("nextcloud", "Nextcloud", "The Nextcloud desktop client for syncing files and folders with a self-hosted or provider-hosted Nextcloud server.", CloudCategory,
            winget: "Nextcloud.NextcloudDesktop", choco: "nextcloud-client", website: "https://nextcloud.com/"),

        SW.X("proton-drive", "Proton Drive", "The Proton Drive desktop app for syncing and backing up folders to Proton's end-to-end encrypted cloud storage.", CloudCategory,
            winget: "Proton.ProtonDrive", choco: "protondrive", website: "https://proton.me/drive"),

        SW.X("hekasoft-backup", "Hekasoft Backup & Restore", "Backs up and restores profiles for popular browsers and email programs before reinstalling or moving to a new PC.", CloudCategory,
            winget: "Hekasoft.Backup-Restore", store: "9NLJQ1B18MZT", website: "https://www.hekasoft.com/"),
    ];
}
