using AkariOS.Core.Settings;

namespace AkariOS.Catalog.Catalog;

/// <summary>Section and category metadata for the built-in catalog.</summary>
public static class CatalogMetadata
{
    public static CatalogManifest Manifest { get; } = new(
    [
        new CatalogSection("optimize", "Optimize",
            "Performance, gaming, privacy and security, power, updates, notifications and sound.", 1,
            [
                new CatalogCategory("privacy", "Privacy & Security",
                    "Ads, suggestions, activity history, diagnostics, app permissions, security settings and AI features.", 1, "\uE72E"),
                new CatalogCategory("power", "Power",
                    "Power plans, display and disk timeouts, sleep, hibernation, fast startup, battery and processor states.", 2, "\uE945"),
                new CatalogCategory("gaming-performance", "Gaming & Performance",
                    "Game Mode, graphics, graphics driver options, mouse and menu response, storage, services and scheduled tasks.", 3, "\uE7FC"),
                new CatalogCategory("update", "Updates",
                    "Windows Update policy, delivery optimization, Store updates, drivers and restart behavior.", 4, "\uE896"),
                new CatalogCategory("notifications", "Notifications",
                    "Banners, lock screen alerts, sounds, tips, system notices and security notifications.", 5, "\uEA8F"),
                new CatalogCategory("sound", "Sound",
                    "Startup sound, audio ducking, voice activation and accessibility sounds.", 6, "\uE767"),
            ]),
        new CatalogSection("customize", "Customize",
            "Personalize Windows: theme, taskbar, Start menu, Explorer, context menus, input, apps, system, and time, region and language.", 2,
            [
                new CatalogCategory("windows-theme", "Windows Theme",
                    "Theme mode, accent color, transparency and the desktop background.", 1, "\uE790"),
                new CatalogCategory("taskbar", "Taskbar",
                    "Alignment, buttons, search, widgets, clock and the system tray.", 2, "\uE7C4"),
                new CatalogCategory("start-menu", "Start Menu",
                    "Layout, recommendations, recent items and account notifications.", 3, "\uE80F"),
                new CatalogCategory("explorer", "Explorer",
                    "File Explorer display, folder behavior, desktop icons, multitasking and dialogs.", 4, "\uE8B7"),
                new CatalogCategory("context-menu", "Context Menu",
                    "Right-click menu entries, repair tools and the classic context menu.", 5, "\uE712"),
                new CatalogCategory("time-region-language", "Time, Region & Language",
                    "Clock format, regional formats, time zone, language and keyboard.", 6, "\uE774"),
                new CatalogCategory("accessibility", "Accessibility",
                    "Keyboard response, Narrator and accessibility behavior.", 7, "\uE776"),
                new CatalogCategory("input", "Input",
                    "Mouse pointers, keyboard repeat, language bar and touch keyboard.", 8, "\uE962"),
                new CatalogCategory("apps", "Apps",
                    "Browser, Outlook and other app policies and settings.", 9, "\uE71D"),
                new CatalogCategory("system", "System",
                    "Consoles, shell behavior, backup, sign-in and system tools.", 10, "\uE7F8"),
            ]),
    ]);
}
