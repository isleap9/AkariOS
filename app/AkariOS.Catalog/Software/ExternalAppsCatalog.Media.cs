using AkariOS.Core.Software;

namespace AkariOS.Catalog.Software;

internal static partial class ExternalAppsCatalog
{
    private const string MediaCategory = "Music, Video & Streaming";
    private const string ImagingCategory = "Photos & Design";
    private const string GamingCategory = "Games & Launchers";

    private static IReadOnlyList<SoftwareItem> GetMultimedia() =>
    [
        SW.X("vlc", "VLC media player", "The cross-platform media player that plays virtually any audio or video format without extra codecs.", MediaCategory,
            winget: "VideoLAN.VLC", choco: "vlc", store: "9NBLGGH4VVNH", appx: ["VideoLAN.VLC"], website: "https://www.videolan.org/vlc/"),

        SW.X("itunes", "iTunes", "Apple's media player and device manager for music, movies, podcasts and syncing iPhones and iPads on Windows.", MediaCategory,
            winget: "Apple.iTunes", choco: "itunes", store: "9PB2MZ1ZMB1S", appx: ["AppleInc.iTunes"], website: "https://www.apple.com/itunes/"),

        SW.X("aimp", "AIMP", "A compact audio player with a modern skinnable interface, a powerful sound engine and wide format support.", MediaCategory,
            winget: "AIMP.AIMP", choco: "aimp", store: "9PCLLLH15SMT", appx: ["25018ArtemIzmaylov.AIMP"], website: "https://www.aimp.ru/"),

        SW.X("foobar2000", "foobar2000", "A highly customizable, lightweight audio player known for advanced tagging, converter and audio output components.", MediaCategory,
            winget: "PeterPawlowski.foobar2000", choco: "foobar2000", store: "9PDJ8X9SPF2K", appx: ["Resolute.foobar2000"], website: "https://www.foobar2000.org/",
            registryDisplayName: "foobar2000 {version} ({arch})"),

        SW.X("musicbee", "MusicBee", "A full-featured music manager and player with library organization, playlists, podcasts and device syncing.", MediaCategory,
            choco: "musicbee", store: "9P4CLT2RJ1RS", appx: ["50072StevenMayall.MusicBee"], website: "https://getmusicbee.com/"),

        SW.X("audacity", "Audacity", "A free multi-track audio editor and recorder for trimming, mixing, noise removal and format conversion.", MediaCategory,
            winget: "Audacity.Audacity", choco: "audacity", store: "XP8K0J757HHRDW", website: "https://www.audacityteam.org/",
            registryDisplayName: "Audacity {version}"),

        SW.X("gom-player", "GOM Player", "A media player with broad codec support, 360-degree VR playback and online subtitle search.", MediaCategory,
            winget: "GOMLab.GOMPlayer", choco: "gom-player", store: "XP8LKPZT4X0Z0P", website: "https://www.gomlab.com/"),

        SW.X("spotify", "Spotify", "The Spotify desktop app for streaming music, podcasts and audiobooks with playlists and offline downloads.", MediaCategory,
            winget: "Spotify.Spotify", choco: "spotify", store: "9NCBCSZSJRSB", appx: ["SpotifyAB.SpotifyMusic"], website: "https://www.spotify.com/"),

        SW.X("plex-media-server", "Plex Media Server", "The Plex server that organizes and streams your movies, shows, music and photos to Plex players on any device.", MediaCategory,
            winget: "Plex.PlexMediaServer", choco: "plexmediaserver", website: "https://www.plex.tv/"),

        SW.X("plex", "Plex", "The Plex desktop player for streaming media from your Plex server or free ad-supported channels.", MediaCategory,
            winget: "Plex.Plex", choco: "plex", website: "https://www.plex.tv/"),

        SW.X("plezy", "Plezy", "A native Plex client for Windows with a modern interface and fast navigation through your libraries.", MediaCategory,
            winget: "edde746.Plezy", website: "https://github.com/edde746/plezy"),

        SW.X("mediamonkey", "MediaMonkey", "A music library manager and player for large collections, with tagging, auto-organize and device synchronization.", MediaCategory,
            winget: "VentisMedia.MediaMonkey.5", choco: "mediamonkey", website: "https://www.mediamonkey.com/",
            registryDisplayName: "MediaMonkey {version}"),

        SW.X("handbrake", "HandBrake", "An open-source video transcoder for converting videos to modern codecs with presets for devices and quality targets.", MediaCategory,
            winget: "HandBrake.HandBrake", choco: "handbrake", website: "https://handbrake.fr/"),

        SW.X("obs-studio", "OBS Studio", "The leading open-source live streaming and screen recording studio with scenes, sources, filters and plugins.", MediaCategory,
            winget: "OBSProject.OBSStudio", choco: "obs-studio", website: "https://obsproject.com/"),

        SW.X("mpc-be", "MPC-BE", "A fast, lightweight media player with hardware decoding, broad codec support and a minimal interface.", MediaCategory,
            winget: "MPC-BE.MPC-BE", choco: "mpc-be", store: "9PD88QB3BGKN", appx: ["HaukeGtze.77535DB761F2"], website: "https://sourceforge.net/projects/mpcbe/",
            registryDisplayName: "MPC-BE {arch} {version}"),

        SW.X("mpc-hc", "MPC-HC", "A maintained fork of Media Player Classic Home Cinema, a compact player with a classic interface and extensive decoder options.", MediaCategory,
            winget: "clsid2.mpc-hc", choco: "mpc-hc-clsid2", website: "https://github.com/clsid2/mpc-hc"),

        SW.X("k-lite-codec-pack", "K-Lite Codec Pack (Mega)", "A complete bundle of audio and video codecs and filters with the option to include Media Player Classic.", MediaCategory,
            winget: "CodecGuide.K-LiteCodecPack.Mega", choco: "k-litecodecpackmega", website: "https://www.codecguide.com/",
            registryDisplayName: "K-Lite Mega Codec Pack {version}"),

        SW.X("capcut", "CapCut", "A video editor for short-form content with templates, auto captions, effects and direct social media export.", MediaCategory,
            winget: "ByteDance.CapCut", store: "XP9KN75RRB9NHS", website: "https://www.capcut.com/"),

        SW.X("potplayer", "PotPlayer", "A feature-rich media player with smooth playback, 3D and 360 video support, live subtitles and streaming playback.", MediaCategory,
            winget: "Daum.PotPlayer", choco: "potplayer", store: "XP8BSBGQW2DKS0", website: "https://potplayer.daum.net/"),

        SW.X("kdenlive", "Kdenlive", "A free non-linear video editor from KDE with multi-track editing, a proxy workflow and a wide range of effects.", MediaCategory,
            winget: "KDE.Kdenlive", choco: "kdenlive", website: "https://kdenlive.org/"),

        SW.X("mediainfo-gui", "MediaInfo", "Reads detailed technical metadata from video and audio files: codecs, bitrates, resolution, channels and more.", MediaCategory,
            winget: "MediaArea.MediaInfo.GUI", choco: "mediainfo", store: "9NK81654HHV5", appx: ["MediaArea.net.MediaInfo"], website: "https://mediaarea.net/MediaInfo"),

        SW.X("freac", "fre:ac audio converter", "A free audio converter and CD ripper supporting many formats, batch jobs and replay gain.", MediaCategory,
            choco: "freac", store: "9P1XD8ZQJ7JD", appx: ["17479thefreacproject.freac-freeaudioconverter"], website: "https://www.freac.org/"),

        SW.X("smplayer", "SMPlayer", "A full-featured front-end for MPlayer and mpv with built-in codecs, YouTube playback and subtitle search.", MediaCategory,
            winget: "SMPlayer.SMPlayer", choco: "smplayer", store: "9N80Q5M0QXW6", appx: ["55144RicardoVillalba.SMPlayerMediaPlayer"], website: "https://smplayer.sourceforge.net/"),

        SW.X("shotcut", "Shotcut", "A free open-source video editor with wide format support, 4K editing and a clean timeline interface.", MediaCategory,
            winget: "Meltytech.Shotcut", choco: "shotcut", store: "9PLNFFL3P6LR", website: "https://shotcut.org/", registryDisplayName: "Shotcut"),

        SW.X("losslesscut", "LosslessCut", "A simple tool for trimming and cutting video and audio files without re-encoding, based on FFmpeg.", MediaCategory,
            winget: "ch.LosslessCut", choco: "lossless-cut", store: "9P30LSR4705L", appx: ["57275mifi.no.LosslessCut"], website: "https://github.com/mifi/lossless-cut",
            registryDisplayName: "LosslessCut"),

        SW.X("fxsound", "FxSound", "A sound enhancer with equalizer presets, bass boost and surround effects that works with any audio output.", MediaCategory,
            winget: "FxSound.FxSound", choco: "fxsound", store: "XP8JK4TBQ03LZ4", website: "https://www.fxsound.com/", registryDisplayName: "FxSound"),

        SW.X("volume2", "Volume2", "An advanced volume control replacement with hotkeys, an on-screen display, per-device volume and scheduling.", MediaCategory,
            winget: "irzyxa.Volume2Portable", choco: "volume2", website: "https://irzyxa.blogspot.com/", registryDisplayName: "Volume2 {version}"),

        SW.X("eartrumpet", "EarTrumpet", "A volume mixer for the Windows system tray that gives each app its own slider and lets you switch audio devices quickly.", MediaCategory,
            winget: "File-New-Project.EarTrumpet", choco: "eartrumpet", store: "9NBLGGH516XP", website: "https://eartrumpet.app/"),
    ];

    private static IReadOnlyList<SoftwareItem> GetImaging() =>
    [
        SW.X("irfanview", "IrfanView", "A fast, compact image viewer and batch converter with plugins for many formats and basic editing tools.", ImagingCategory,
            winget: "IrfanSkiljan.IrfanView", choco: "irfanview", store: "9PJZ3BTL5PV6", appx: ["30067IrfanSkiljanIrfanVie.IrfanView64"], website: "https://www.irfanview.com/"),

        SW.X("krita", "Krita", "A professional open-source digital painting studio with brush engines, animation tools and PSD support.", ImagingCategory,
            winget: "KDE.Krita", choco: "krita", store: "9N6X57ZGRW96", appx: ["49800KritaProject.Krita"], website: "https://krita.org/",
            registryDisplayName: "Krita ({arch}) {version}"),

        SW.X("blender", "Blender", "The open-source 3D creation suite for modeling, animation, rendering, sculpting and video editing.", ImagingCategory,
            winget: "BlenderFoundation.Blender", choco: "blender", store: "9PP3C07GTVRH", appx: ["BlenderFoundation.Blender"], website: "https://www.blender.org/"),

        SW.X("paint-net", "Paint.NET", "A classic raster image editor with layers, effects and a simple interface popular for quick edits.", ImagingCategory,
            winget: "dotPDN.PaintDotNet", choco: "paint.net", store: "9NBHCS1LX4R0", appx: ["dotPDNLLC.paint.net"], website: "https://www.getpaint.net/"),

        SW.X("gimp", "GIMP", "A powerful free image editor with layers, masks, filters and scripting for photo retouching and graphics work.", ImagingCategory,
            winget: "GIMP.GIMP.3", choco: "gimp", website: "https://www.gimp.org/", registryDisplayName: "GIMP {version}"),

        SW.X("xnviewmp", "XnView MP", "An image viewer, browser and converter that handles hundreds of formats with batch processing and catalog tools.", ImagingCategory,
            winget: "XnSoft.XnViewMP", choco: "xnviewmp", website: "https://www.xnview.com/", registryDisplayName: "XnView MP ({arch})"),

        SW.X("xnview-classic", "XnView", "The classic lightweight XnView image viewer and format converter with a familiar Windows interface.", ImagingCategory,
            winget: "XnSoft.XnView.Classic", choco: "xnview", website: "https://www.xnview.com/", registryDisplayName: "XnView"),

        SW.X("inkscape", "Inkscape", "A vector graphics editor for illustrations, icons, logos, diagrams and SVG files.", ImagingCategory,
            winget: "Inkscape.Inkscape", choco: "inkscape", store: "9PD9BHGLFC7H", appx: ["25415Inkscape.Inkscape"], website: "https://inkscape.org/"),

        SW.X("greenshot", "Greenshot", "A lightweight screenshot tool with a built-in editor, region capture, OCR and direct upload options.", ImagingCategory,
            winget: "Greenshot.Greenshot", choco: "greenshot", website: "https://getgreenshot.org/", registryDisplayName: "Greenshot {version}"),

        SW.X("sharex", "ShareX", "A feature-packed screen capture and productivity tool with scrolling capture, OCR, video recording and automated workflows.", ImagingCategory,
            winget: "ShareX.ShareX", choco: "sharex", store: "9NBLGGH4Z1SP", appx: ["19568ShareX.ShareX"], website: "https://getsharex.com/"),

        SW.X("flameshot", "Flameshot", "A simple open-source screenshot utility with annotation tools and an easy drag-to-select workflow.", ImagingCategory,
            winget: "Flameshot.Flameshot", choco: "flameshot", website: "https://flameshot.org/"),

        SW.X("faststone", "FastStone Image Viewer", "A fast image viewer and converter with a full-screen browser, comparison tools and basic retouching.", ImagingCategory,
            winget: "FastStone.Viewer", choco: "fsviewer", website: "https://www.faststone.org/"),

        SW.X("imageglass", "ImageGlass", "A modern, lightweight image viewer with a clean interface and support for many formats including GIF and SVG.", ImagingCategory,
            winget: "DuongDieuPhap.ImageGlass", choco: "imageglass", store: "9N33VZK3C7TH", website: "https://imageglass.org/", registryDisplayName: "ImageGlass"),
    ];

    private static IReadOnlyList<SoftwareItem> GetGaming() =>
    [
        SW.X("steam", "Steam", "The largest PC game store and library manager, with cloud saves, friends, achievements and the Steam Workshop.", GamingCategory,
            winget: "Valve.Steam", choco: "steam", website: "https://store.steampowered.com/",
            detectionPaths: [@"%ProgramFiles(x86)%\Steam\Steam.exe", @"%ProgramFiles%\Steam\Steam.exe"]),

        SW.X("epic-games", "Epic Games Launcher", "The Epic Games Launcher for buying and playing Epic titles, including the free weekly games.", GamingCategory,
            winget: "EpicGames.EpicGamesLauncher", choco: "epicgameslauncher", store: "XP99VR1BPSBQJ2", website: "https://www.epicgames.com/"),

        SW.X("good-old-games", "GOG GALAXY", "The GOG GALAXY client for DRM-free games from GOG and connecting libraries from other launchers.", GamingCategory,
            winget: "GOG.Galaxy", choco: "goggalaxy", store: "XPFFXW40W60KCF", website: "https://www.gog.com/galaxy"),

        SW.X("battle-net", "Battle.net", "Blizzard's launcher for its games, friends list and automatic patching.", GamingCategory,
            winget: "Blizzard.BattleNet", choco: "battle.net", store: "xpdm5vsmtkqlbj", website: "https://www.blizzard.com/",
            registrySubKey: "Battle.net", registryDisplayName: "Battle.net"),

        SW.X("ea-app", "EA app", "Electronic Arts' desktop client for buying, installing and launching EA games and managing friends.", GamingCategory,
            winget: "ElectronicArts.EADesktop", choco: "ea-app", website: "https://www.ea.com/ea-app", registryDisplayName: "EA app"),

        SW.X("rockstar-games-launcher", "Rockstar Games Launcher", "The Rockstar Games launcher for its titles, cloud saves and automatic updates.", GamingCategory,
            winget: "RockstarGames.Launcher", choco: "rockstar-launcher", website: "https://www.rockstargames.com/",
            registrySubKey: "Rockstar Games Launcher", registryDisplayName: "Rockstar Games Launcher"),

        SW.X("ubisoft-connect", "Ubisoft Connect", "Ubisoft's launcher for its games, cross-play friends and rewards; it also runs games bought on other stores.", GamingCategory,
            winget: "Ubisoft.Connect", choco: "ubisoft-connect", store: "xpdp2qw12dfsfk", website: "https://www.ubisoft.com/",
            registrySubKey: "Uplay", registryDisplayName: "Ubisoft Connect"),

        SW.X("playnite", "Playnite", "An open-source game library manager that unifies games from Steam, Epic, GOG and emulators in one interface.", GamingCategory,
            winget: "Playnite.Playnite", choco: "playnite", website: "https://playnite.link/"),

        SW.X("msi-afterburner", "MSI Afterburner", "A graphics card utility for overclocking, fan curves, monitoring and on-screen performance overlays.", GamingCategory,
            winget: "Guru3D.Afterburner", website: "https://www.msi.com/Landing/afterburner",
            registrySubKey: "Afterburner", registryDisplayName: "MSI Afterburner {version}"),
    ];
}
