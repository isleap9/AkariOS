using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Presets;

/// <summary>One-click Lite's answers: one per prompt of the lite setup script (its asked parts), the browser to install
/// in place of Chrome, whether to also remove WebView2, and whether to change Win32PrioritySeparation to 0x26.</summary>
public sealed record LiteChoices
{
    public string? Browser { get; init; } = OneClickPicks.LiteBrowser;
    public bool Install7Zip { get; init; } = true;
    public bool RemoveApps { get; init; } = true;
    public bool RemoveXbox { get; init; } = true;
    public bool RemoveOneDrive { get; init; } = true;
    public bool Location { get; init; } = true;
    public bool AppPermissions { get; init; } = true;
    public bool BackgroundApps { get; init; } = true;
    public bool ClipboardHistory { get; init; } = true;
    public bool DefenderSamples { get; init; } = true;
    public bool DarkTheme { get; init; } = true;
    public bool Transparency { get; init; } = true;
    public bool ShowFiles { get; init; } = true;
    public bool ExplorerThisPc { get; init; } = true;
    public bool ClassicContextMenu { get; init; } = true;
    public bool CleanTaskbar { get; init; } = true;
    public bool MouseKeys { get; init; } = true;
    public bool SharedAccess { get; init; } = true;
    public bool PowerUltimate { get; init; } = true;
    public bool UsbSuspend { get; init; } = true;
    public bool Hibernate { get; init; } = true;
    public bool ChangePriority { get; init; } = true;
    public bool BitLocker { get; init; } = true;
    public bool MemoryCompression { get; init; } = true;
    public bool CleanTemp { get; init; } = true;
    public bool ReservedStorage { get; init; } = true;
    public bool DiskCleanup { get; init; } = true;
    public bool RemoveWebView2 { get; init; }
}

/// <summary>One-click's answers (New-AkariOneClickPicks' shape). The defaults are the preset as it is, but for the timer
/// resolution service: One-click installs it only when asked.</summary>
public sealed record OneClickChoices
{
    /// <summary>An install Tweak's id, or null for no browser.</summary>
    public string? Browser { get; init; } = OneClickPicks.DefaultBrowser;
    public Chassis Chassis { get; init; } = Chassis.Desktop;
    /// <summary>AkariOS / Vbs / Windows.</summary>
    public string Security { get; init; } = "AkariOS";
    public bool Drivers { get; init; } = true;
    public bool KeepXbox { get; init; }
    /// <summary>AkariOS / Black / Windows.</summary>
    public string Wallpaper { get; init; } = "AkariOS";
    /// <summary>Paused / SecurityOnly / Windows.</summary>
    public string Update { get; init; } = "Paused";
    public bool KeepEdge { get; init; }
    public bool KeepOneDrive { get; init; }
    public bool Notifications { get; init; } = true;
    public bool Ipv4Only { get; init; } = true;
    /// <summary>AkariOS / Dark / Windows.</summary>
    public string Theme { get; init; } = "AkariOS";
    /// <summary>AkariOS / Windows.</summary>
    public string Taskbar { get; init; } = "AkariOS";
    public bool Animations { get; init; } = true;
    /// <summary>All / Everyday / None.</summary>
    public string StoreApps { get; init; } = "All";
    public bool TimerResolution { get; init; }
}

/// <summary>One of One-click's questions (Get-AkariOneClickQuestions): Key = the OneClickChoices property it sets.</summary>
public sealed record OneClickQuestion(string Key, string Title, string Text, IReadOnlyList<OneClickOption> Options, int Selected);

/// <summary>An answer: Value goes into OneClickChoices; Note = "Recommended" on the recommended one.</summary>
public sealed record OneClickOption(string Label, object? Value, string Note = "")
{
    /// <summary>Get-AkariOneClickOptionText: the label, "(Recommended)" after the recommended one.</summary>
    public string Text => Note.Length > 0 ? $"{Label} ({Note})" : Label;
}

/// <summary>
/// One-click's own picks on the AkariOS preset (src/Core/Presets.ps1, pure): the browser in place of the preset's Helium,
/// Windows Security, DDU, the Xbox apps, the wallpaper, Windows Update, Edge, OneDrive, notifications, IPv6, the theme,
/// the taskbar, animations, which Store apps go, the timer resolution service, and no Ultimate Performance plan on a
/// laptop. Skip = the ids left out or replaced; their reg.reg values (RegSkip) go in the Run, and oneclick-registry
/// leaves them out of its import.
/// </summary>
public static class OneClickPicks
{
    public const string DefaultBrowser = "install-helium";
    public const string Edge = "install-microsoft-edge";
    public const string RemoveEdge = "remove-edge";
    public const string PowerPlan = "power-ultimate-plan";
    public const string BrowserType = "Browsers";
    public static readonly string[] Security = ["security-defender-settings", "security-uac-off"];
    public const string Vbs = "security-vbs-off";
    public static readonly string[] Drivers = ["oneclick-ddu-prepare", "oneclick-ddu-clean"];
    public static readonly string[] Xbox = ["Microsoft.GamingApp", "Microsoft.XboxIdentityProvider", "Microsoft.Xbox.TCUI", "Microsoft.XboxGamingOverlay",
        "Microsoft.XboxGameOverlay", "Microsoft.XboxSpeechToTextOverlay"];
    public const string Wallpaper = "theme-akarios-wallpaper";
    public const string BlackWallpaper = "theme-black-wallpaper";
    public static readonly string[] Update = ["update-mode", "update-no-driver-updates"];
    public const string UpdateMode = "update-mode";
    public const string OneDrive = "remove-onedrive";
    public const string Notifications = "notifications-off";
    public const string Ipv4 = "network-ipv4-only";
    public const string DarkMode = "theme-dark-mode";
    public static readonly string[] BlackTheme = ["theme-black-accent", "theme-black-lock-screen", "theme-no-transparency", "theme-no-signin-blur"];
    public static readonly string[] Taskbar = ["taskbar-align-left", "taskbar-hide-search", "taskbar-hide-task-view", "taskbar-unpin-all",
        "taskbar-show-all-tray-icons", "taskbar-far-corner-desktop", "taskbar-never-small-icons"];
    public const string Animations = "performance-visual-effects";
    public const string StoreApps = "appx/*";
    public static readonly string[] Everyday = ["Microsoft.WindowsCalculator", "Microsoft.WindowsCamera", "Microsoft.ZuneMusic",
        "Microsoft.WindowsSoundRecorder", "Microsoft.WindowsAlarms", "Microsoft.MicrosoftStickyNotes"];
    public const string Timer = "performance-timer-resolution";

    // ---- One-click Lite (the lite setup script's own preset)
    public const string LitePreset = "AkariOS Lite";
    public const string LiteBrowser = "install-google-chrome";
    public const string LiteEdge = "remove-edge";
    public const string LiteWebView2 = "remove-webview2";
    public const string LitePriority = "win32-priority-separation";

    /// <summary>$AkariOneClickRegExtra: reg.reg values a left-out Tweak sets through code, not Registry rows.</summary>
    public static readonly IReadOnlyDictionary<string, string[]> RegExtra = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
    {
        ["performance-visual-effects"] = [@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects|VisualFXSetting"],
        ["taskbar-never-small-icons"] = [@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced|IconSizePreference"],
        ["taskbar-show-all-tray-icons"] = [@"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer|EnableAutoTray"],
    };

    /// <summary>The browsers One-click can install: the preset's own first, then by name.</summary>
    public static IReadOnlyList<Tweak> Browsers(IEnumerable<Tweak> tweaks) =>
        tweaks.Where(t => t.AppType == BrowserType && t.Kind == TweakKind.Action)
            .OrderBy(t => t.Id != DefaultBrowser)
            .ThenBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>Get-AkariOneClickPreset: the preset with these picks. A phase left with nothing goes, the later ones
    /// renumbered. Skip = the ids left out or replaced.</summary>
    public static Preset Apply(Preset preset, OneClickChoices p)
    {
        var drop = new HashSet<string>(StringComparer.Ordinal);
        var swap = new Dictionary<string, PresetEntry>(StringComparer.Ordinal);
        if (p.Browser == Edge || p.KeepEdge) drop.Add(RemoveEdge);
        if (p.Chassis == Chassis.Laptop) drop.Add(PowerPlan);
        if (p.Security != "AkariOS")
        {
            foreach (var id in Security) drop.Add(id);

        }
        if (!p.Drivers) foreach (var id in Drivers) drop.Add(id);
        if (p.Wallpaper == "Black") swap[Wallpaper] = new PresetEntry(BlackWallpaper, null, false, 0);
        else if (p.Wallpaper == "Windows") drop.Add(Wallpaper);
        if (p.Update == "Windows") foreach (var id in Update) drop.Add(id);
        else if (p.Update == "SecurityOnly") swap[UpdateMode] = new PresetEntry(UpdateMode, "SecurityOnly", true, 0);
        if (p.KeepOneDrive) drop.Add(OneDrive);
        if (!p.Notifications) drop.Add(Notifications);
        if (!p.Ipv4Only) drop.Add(Ipv4);
        if (p.Theme is "Dark" or "Windows") foreach (var id in BlackTheme) drop.Add(id);
        if (p.Theme == "Windows") drop.Add(DarkMode);
        if (p.Taskbar == "Windows") foreach (var id in Taskbar) drop.Add(id);
        if (!p.Animations) drop.Add(Animations);
        if (p.StoreApps == "None") drop.Add(StoreApps);
        if (!p.TimerResolution) drop.Add(Timer);

        var entries = new List<PresetEntry>();
        var skip = new List<string>();
        var placed = false;
        foreach (var e in preset.Entries)
        {
            if (e.Id == DefaultBrowser)
            {
                if (p.Browser is not null && !placed) entries.Add(e with { Id = p.Browser });
                placed = true;
                continue;
            }
            if (p.Browser is not null && e.Id == p.Browser) { if (!placed) entries.Add(e); placed = true; continue; }
            if (swap.TryGetValue(e.Id, out var s)) { skip.Add(e.Id); entries.Add(s with { Phase = e.Phase }); continue; }
            if (drop.Contains(e.Id) || (!p.Animations && e.Id.StartsWith("visual-", StringComparison.Ordinal))) { skip.Add(e.Id); continue; }
            entries.Add(e);
        }
        if (p.Browser is not null && !placed) entries.Insert(0, new PresetEntry(p.Browser, null, false, 0));
        if (p.Security == "Vbs")
        {
            var vbsPhase = preset.Phases.Count > 0
                ? Enumerable.Range(0, preset.Phases.Count)
                    .Where(i => !string.Equals(preset.Phases[i].Boot, "SafeMode", StringComparison.OrdinalIgnoreCase))
                    .DefaultIfEmpty(0).Last()
                : 0;
            entries.Add(new PresetEntry(Vbs, null, false, vbsPhase));
        }

        var phases = preset.Phases;
        if (preset.Phases.Count > 0)
        {
            var map = new Dictionary<int, int>();
            var kept = new List<PresetPhase>();
            for (var k = 0; k < preset.Phases.Count; k++)
                if (entries.Any(e => e.Phase == k)) { map[k] = kept.Count; kept.Add(preset.Phases[k]); }
            entries = entries.Select(e => e with { Phase = map[e.Phase] }).ToList();
            phases = kept;
        }
        var keep = new List<string>();
        if (p.KeepXbox) keep.AddRange(Xbox);
        if (p.StoreApps == "Everyday") keep.AddRange(Everyday);
        var except = keep.Count > 0 ? [.. preset.Except, .. keep.Select(n => $"appx/{n}")] : preset.Except;
        return preset with { Entries = entries, Phases = phases, Except = except, Skip = skip };
    }

    /// <summary>Get-AkariOneClickRegSkip: the reg.reg values of the skipped Tweaks, '&lt;path&gt;|&lt;name&gt;' (a key row:
    /// '&lt;path&gt;|'), from their Registry rows and RegExtra.</summary>
    public static IReadOnlyList<string> RegSkip(IEnumerable<string> skip, IEnumerable<Tweak> tweaks)
    {
        var byId = new Dictionary<string, Tweak>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in tweaks) byId.TryAdd(t.Id, t);
        var list = new List<string>();
        foreach (var id in skip)
        {
            if (RegExtra.TryGetValue(id, out var x)) list.AddRange(x);
            if (!byId.TryGetValue(id, out var t)) continue;
            foreach (var r in t.Registry ?? []) list.Add($"{r.Path}|{(r.IsKeyRow ? "" : r.Name)}");
        }
        return list.Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>Get-AkariOneClickNotes: what the picks change, as lines for akari.log.</summary>
    public static IEnumerable<string> Notes(OneClickChoices p)
    {
        yield return p.Browser is null ? "One-click: no browser installed." : $"One-click: browser {p.Browser}.";
        if (p.Browser == Edge) yield return "One-click: Microsoft Edge kept (remove-edge left out).";
        if (p.Security == "Vbs") yield return "One-click: Windows Security: only virtualization-based security off (security-vbs-off).";
        if (p.Security == "Windows") yield return "One-click: Windows Security left as it is.";
        if (!p.Drivers) yield return "One-click: graphics drivers kept (no DDU).";
        if (p.KeepXbox) yield return "One-click: the Xbox apps are kept.";
        if (p.Wallpaper == "Black") yield return "One-click: black wallpaper.";
        if (p.Wallpaper == "Windows") yield return "One-click: the wallpaper is left as it is.";
        if (p.Update == "SecurityOnly") yield return "One-click: Windows Update gets security updates only.";
        if (p.Update == "Windows") yield return "One-click: Windows Update is left as it is.";
        if (p.KeepEdge) yield return "One-click: Microsoft Edge kept.";
        if (p.KeepOneDrive) yield return "One-click: OneDrive kept.";
        if (!p.Notifications) yield return "One-click: notifications kept.";
        if (!p.Ipv4Only) yield return "One-click: IPv6 kept.";
        if (p.Theme == "Dark") yield return "One-click: dark mode only (no black accent, lock screen or transparency change).";
        if (p.Theme == "Windows") yield return "One-click: the theme is left as it is.";
        if (p.Taskbar == "Windows") yield return "One-click: the taskbar layout is left as it is.";
        if (!p.Animations) yield return "One-click: animations and visual effects kept.";
        if (p.StoreApps == "Everyday") yield return "One-click: everyday Store apps kept (Calculator, Camera, Snipping Tool, Media Player...).";
        if (p.StoreApps == "None") yield return "One-click: no Store apps removed.";
        if (p.TimerResolution) yield return "One-click: the timer resolution service is installed.";
        if (p.Chassis == Chassis.Laptop) yield return "One-click: this PC is a laptop, the Ultimate Performance power plan is left out.";
    }

    private const string Rec = "Recommended";

    private static OneClickQuestion YesNo(string key, string title, string text, string first, object firstValue, string second, object secondValue) =>
        new(key, title, text, [new(first, firstValue, Rec), new(second, secondValue)], 0);

    /// <summary>Get-AkariOneClickQuestions: in the order asked. The browser only when the installs list one; Security
    /// updates only left out on Home; a laptop starts on Keep my drivers.</summary>
    public static IReadOnlyList<OneClickQuestion> Questions(IReadOnlyList<Tweak> browsers, Chassis chassis, bool isHome)
    {
        var laptop = chassis == Chassis.Laptop;
        var q = new List<OneClickQuestion>();
        if (browsers.Count > 0)
            q.Add(new("Browser", "Browser", "Pick a browser to install.",
                [.. browsers.Select(b => new OneClickOption(b.Name, b.Id, b.Id == DefaultBrowser ? Rec : "")), new("No browser", null)], 0));
        q.Add(YesNo("KeepEdge", "Microsoft Edge", "AkariOS removes Microsoft Edge (WebView2, which apps need, stays). It stays anyway when Edge is the browser you picked.",
            "Remove Microsoft Edge", false, "Keep Microsoft Edge", true));
        q.Add(YesNo("KeepOneDrive", "OneDrive", "Keep OneDrive if you sync files or back up your folders with it.", "Remove OneDrive", false, "Keep OneDrive", true));
        q.Add(new("StoreApps", "Store apps", "The Microsoft Store, Photos, Paint, Notepad and the Snipping Tool always stay.",
            [new("Remove every app AkariOS removes", "All", Rec), new("Keep the everyday apps (Calculator, Camera, Media Player, Clock, Sound Recorder, Sticky Notes)", "Everyday"),
             new("Don't remove Store apps", "None")], 0));
        q.Add(YesNo("KeepXbox", "Xbox and Game Pass", "The Xbox app, Xbox sign-in and the Game Bar are needed for Game Pass and some Microsoft Store games.",
            "Remove the Xbox apps", false, "Keep the Xbox apps", true));
        q.Add(new("Security", "Windows Security", "Some anti-cheats need virtualization-based security or memory integrity on: leave Windows Security as it is for them.",
            [new("AkariOS optimization", "AkariOS", Rec), new("Only turn off virtualization-based security", "Vbs"), new("Leave Windows Security as it is", "Windows")], 0));
        q.Add(new("Drivers", "Graphics drivers", "Display Driver Uninstaller removes the graphics and audio drivers in Safe Mode; you install a fresh graphics driver afterwards. A laptop's own drivers can be hard to get back.",
            [new("Clean them with DDU", true, laptop ? "" : Rec), new("Keep my drivers", false, laptop ? Rec : "")], laptop ? 1 : 0));
        List<OneClickOption> update = [new("Pause updates for a year, no driver updates", "Paused", Rec)];
        if (!isHome) update.Add(new("Security updates only", "SecurityOnly"));
        update.Add(new("Leave Windows Update as it is", "Windows"));
        q.Add(new("Update", "Windows Update", "Paused, Windows doesn't update or restart while you play; you update by hand when you choose to.", update, 0));
        q.Add(YesNo("Notifications", "Notifications", "Keep them if you rely on alerts from apps such as Discord, mail or your calendar.",
            "Turn notifications off", true, "Keep notifications", false));
        q.Add(YesNo("Ipv4Only", "IPv6", "AkariOS turns IPv6 off. Keep it if your internet provider or network needs it.", "IPv4 only", true, "Keep IPv6 on", false));
        q.Add(new("Theme", "Theme", "",
            [new("AkariOS black theme (dark mode, black accent and lock screen, no transparency)", "AkariOS", Rec), new("Dark mode only", "Dark"), new("Leave the theme as it is", "Windows")], 0));
        q.Add(new("Wallpaper", "Wallpaper", "", [new("AkariOS wallpaper", "AkariOS", Rec), new("Black wallpaper", "Black"), new("Leave it as it is", "Windows")], 0));
        q.Add(YesNo("Taskbar", "Taskbar", "Either way Widgets, Chat, Copilot and the other extras are hidden.",
            "AkariOS taskbar (left aligned, no search or Task view, apps unpinned, every tray icon shown)", "AkariOS", "Leave the taskbar layout as it is", "Windows"));
        q.Add(YesNo("Animations", "Animations", "Windows' animations, fades and shadows. Off feels snappier; on looks like Windows usually does.",
            "Turn animations off", true, "Keep the animations", false));
        q.Add(YesNo("TimerResolution", "Timer resolution service", "A small service that keeps the Windows timer at about 0.5 ms for smoother frame pacing. It uses a little more power.",
            "Don't install it", false, "Install the timer resolution service", true));
        return q;
    }

    /// <summary>ConvertTo-AkariOneClickPicks: the choices from each question's picked option (by Key; missing = its Selected).</summary>
    public static OneClickChoices ToChoices(IReadOnlyList<OneClickQuestion> questions, IReadOnlyDictionary<string, int> picked, Chassis chassis)
    {
        var c = new OneClickChoices { Chassis = chassis, Browser = null };
        foreach (var q in questions)
        {
            var v = q.Options[picked.TryGetValue(q.Key, out var i) ? i : q.Selected].Value;
            c = q.Key switch
            {
                "Browser" => c with { Browser = (string?)v },
                "KeepEdge" => c with { KeepEdge = (bool)v! },
                "KeepOneDrive" => c with { KeepOneDrive = (bool)v! },
                "StoreApps" => c with { StoreApps = (string)v! },
                "KeepXbox" => c with { KeepXbox = (bool)v! },
                "Security" => c with { Security = (string)v! },
                "Drivers" => c with { Drivers = (bool)v! },
                "Update" => c with { Update = (string)v! },
                "Notifications" => c with { Notifications = (bool)v! },
                "Ipv4Only" => c with { Ipv4Only = (bool)v! },
                "Theme" => c with { Theme = (string)v! },
                "Wallpaper" => c with { Wallpaper = (string)v! },
                "Taskbar" => c with { Taskbar = (string)v! },
                "Animations" => c with { Animations = (bool)v! },
                "TimerResolution" => c with { TimerResolution = (bool)v! },
                _ => throw new ArgumentException($"unknown question {q.Key}"),
            };
        }
        return c;
    }

    /// <summary>Get-AkariOneClickSummary: one "- Title: answer" line per question.</summary>
    public static string Summary(IReadOnlyList<OneClickQuestion> questions, IReadOnlyDictionary<string, int> picked) =>
        string.Join("\n", new[] { "Check your choices. Back changes them; nothing changes on this PC until you start." }
            .Concat(questions.Select(q => $"- {q.Title}: {q.Options[picked.TryGetValue(q.Key, out var i) ? i : q.Selected].Label}")));

    /// <summary>Get-AkariOneClickConfirmText: the warning before One-click starts, from the picks.</summary>
    public static string ConfirmText(OneClickChoices p)
    {
        var lines = new List<string> { "AkariOS changes a lot of Windows.",
            "- Run it on a fresh install or a PC you can reinstall. Undo (Settings > Recovery) puts settings back; removed apps and drivers stay removed." };
        if (p.Security == "AkariOS") lines.Add("- Security is reduced on purpose (Defender settings, UAC, memory integrity).");
        else if (p.Security == "Vbs") lines.Add("- Virtualization-based security is turned off.");
        var safe = p.Security == "AkariOS" || p.Drivers;
        lines.Add($"- Your PC restarts several times{(safe ? ", once into Safe Mode" : "")}. Save your work and don't interrupt it.");
        if (p.Drivers) lines.Add("- Graphics and audio drivers are removed. Install a fresh graphics driver afterwards.");
        lines.Add("- It is tuned for desktops: power saving is turned off.");
        lines.Add("- It needs an internet connection.");
        var text = string.Join("\n", lines);
        if (p.Chassis == Chassis.Laptop) text += "\n\nThis PC is a laptop: the Ultimate Performance power plan is left out, so your power plan and battery life stay as they are.";
        return text;
    }

    // ---- One-click Lite: the lite setup script (akari-setup2.ps1) as a preset

    private static readonly string[] LiteXboxApps = [.. Xbox, "Microsoft.GamingServices"];

    private static OneClickQuestion YesNo(string key, string title, string text, string yes, string no) =>
        new(key, title, text, [new(yes, true, Rec), new(no, false)], 0);

    /// <summary>One-click Lite's questions: every prompt of the lite setup script (its asked parts), with the browser
    /// question in Chrome's place, the WebView2 question when Edge is removed and the Win32PrioritySeparation question.
    /// The power plan prompt is left out on a laptop.</summary>
    public static IReadOnlyList<OneClickQuestion> LiteQuestions(IReadOnlyList<Tweak> browsers, string? currentPriority = null, bool laptop = false)
    {
        var list = browsers.OrderBy(b => b.Id != LiteBrowser).ToList();
        var browser = new List<OneClickOption>();
        foreach (var b in list) browser.Add(new OneClickOption(b.Name, b.Id, b.Id == LiteBrowser ? Rec : ""));
        browser.Add(new OneClickOption("No browser", null));
        var q = new List<OneClickQuestion>
        {
            new("Browser", "Browser", "Pick a browser to install.", browser, 0),
            YesNo("Install7Zip", "7-Zip", "Install 7-Zip?", "Install 7-Zip", "Don't install it"),
            YesNo("RemoveApps", "Store apps", "Remove the lite setup's Store app list?", "Remove the listed apps", "Don't remove Store apps"),
            YesNo("RemoveXbox", "Xbox and Game Bar", "Remove Xbox, Game Bar and Game Pass support? Game Pass and Xbox sign-in will stop working.",
                "Remove the Xbox apps", "Keep the Xbox apps"),
            YesNo("RemoveOneDrive", "OneDrive", "Remove OneDrive?", "Remove OneDrive", "Keep OneDrive"),
            YesNo("Location", "Location", "Turn off location?", "Turn off location", "Keep location on"),
            YesNo("AppPermissions", "App permissions", "Block Store apps from accounts, contacts, calendar, email, calls and messages?",
                "Block those permissions", "Leave them"),
            YesNo("BackgroundApps", "Background apps", "Stop Store apps running in the background?", "Block background apps", "Keep background apps"),
            YesNo("ClipboardHistory", "Clipboard history", "Turn off clipboard history (Win+V)?", "Turn it off", "Keep it on"),
            YesNo("DefenderSamples", "Defender samples", "Stop Microsoft Defender sending samples (weaker malware detection)?",
                "Stop sending samples", "Keep sending samples"),
            YesNo("DarkTheme", "Theme", "Turn on dark theme?", "Turn on dark mode", "Leave the theme"),
            YesNo("Transparency", "Transparency", "Turn off transparency?", "Turn transparency off", "Keep transparency"),
            YesNo("ShowFiles", "File Explorer", "Show file extensions and hidden files?", "Show them", "Leave them"),
            YesNo("ExplorerThisPc", "Explorer home", "Open File Explorer to This PC, without Home, Gallery and folder auto-discovery?",
                "Open This PC", "Leave Explorer as it is"),
            YesNo("ClassicContextMenu", "Context menu", "Use the classic right-click menu?", "Classic right-click menu", "Keep the Windows 11 menu"),
            YesNo("CleanTaskbar", "Taskbar", "Clean the taskbar (no search or Task View, left aligned, End task on right-click)?",
                "Clean the taskbar", "Leave the taskbar layout"),
            YesNo("MouseKeys", "Mouse and keyboard", "Turn off mouse acceleration, the Sticky Keys shortcut and Num Lock at startup?",
                "Turn them off", "Leave them"),
            YesNo("SharedAccess", "Mobile hotspot", "Disable SharedAccess (this breaks Mobile hotspot)?", "Disable it", "Keep Mobile hotspot"),
        };
        if (!laptop)
            q.Add(YesNo("PowerUltimate", "Power plan", "Switch to the AkariOS Power Plan (Ultimate Performance tuning)?",
                "Use the AkariOS Power Plan", "Keep my power plan"));
        q.Add(YesNo("UsbSuspend", "USB selective suspend", "Turn off USB selective suspend?", "Turn it off", "Keep it"));
        q.Add(YesNo("Hibernate", "Hibernation", "Turn off hibernation and Fast Startup?", "Turn them off", "Keep them"));
        q.Add(new("Priority", "Win32PrioritySeparation",
            $"Windows' CPU scheduling value is {currentPriority ?? "not set"}. Change it to 0x26 (short, variable CPU quanta with a 3:1 foreground boost) or leave it as it is?",
            [new("Change to 0x26", true, Rec), new("Leave it as it is", false)], 0));
        q.Add(YesNo("BitLocker", "BitLocker", "Decrypt all BitLocker drives? Your files lose this protection.", "Decrypt the drives", "Keep BitLocker"));
        q.Add(YesNo("MemoryCompression", "Memory compression", "Turn off memory compression (no FPS gain expected)?", "Turn it off", "Keep it"));
        q.Add(YesNo("CleanTemp", "Temporary files", "Delete temporary files?", "Delete them", "Keep them"));
        q.Add(YesNo("ReservedStorage", "Reserved storage", "Disable reserved storage?", "Disable it", "Keep it"));
        q.Add(YesNo("DiskCleanup", "Disk Cleanup", "Run Disk Cleanup?", "Run Disk Cleanup", "Don't run it"));
        q.Add(new("WebView2", "WebView2", "Microsoft Edge WebView2 is used by some apps (Teams, Widgets, some launchers). Remove it too when Microsoft Edge is removed?",
            [new("Keep WebView2", false, Rec), new("Remove WebView2 too", true)], 0));
        return q;
    }

    /// <summary>The Lite answers from the picked question indexes (by Key; missing = its Selected). On a laptop the power
    /// plan question is absent and its pick stays off.</summary>
    public static LiteChoices ToLiteChoices(IReadOnlyList<OneClickQuestion> questions, IReadOnlyDictionary<string, int> picked, bool laptop = false)
    {
        var c = new LiteChoices { Browser = null, PowerUltimate = !laptop };
        foreach (var q in questions)
        {
            var v = q.Options[picked.TryGetValue(q.Key, out var i) ? i : q.Selected].Value;
            c = q.Key switch
            {
                "Browser" => c with { Browser = (string?)v },
                "Install7Zip" => c with { Install7Zip = (bool)v! },
                "RemoveApps" => c with { RemoveApps = (bool)v! },
                "RemoveXbox" => c with { RemoveXbox = (bool)v! },
                "RemoveOneDrive" => c with { RemoveOneDrive = (bool)v! },
                "Location" => c with { Location = (bool)v! },
                "AppPermissions" => c with { AppPermissions = (bool)v! },
                "BackgroundApps" => c with { BackgroundApps = (bool)v! },
                "ClipboardHistory" => c with { ClipboardHistory = (bool)v! },
                "DefenderSamples" => c with { DefenderSamples = (bool)v! },
                "DarkTheme" => c with { DarkTheme = (bool)v! },
                "Transparency" => c with { Transparency = (bool)v! },
                "ShowFiles" => c with { ShowFiles = (bool)v! },
                "ExplorerThisPc" => c with { ExplorerThisPc = (bool)v! },
                "ClassicContextMenu" => c with { ClassicContextMenu = (bool)v! },
                "CleanTaskbar" => c with { CleanTaskbar = (bool)v! },
                "MouseKeys" => c with { MouseKeys = (bool)v! },
                "SharedAccess" => c with { SharedAccess = (bool)v! },
                "PowerUltimate" => c with { PowerUltimate = (bool)v! },
                "UsbSuspend" => c with { UsbSuspend = (bool)v! },
                "Hibernate" => c with { Hibernate = (bool)v! },
                "Priority" => c with { ChangePriority = (bool)v! },
                "BitLocker" => c with { BitLocker = (bool)v! },
                "MemoryCompression" => c with { MemoryCompression = (bool)v! },
                "CleanTemp" => c with { CleanTemp = (bool)v! },
                "ReservedStorage" => c with { ReservedStorage = (bool)v! },
                "DiskCleanup" => c with { DiskCleanup = (bool)v! },
                "WebView2" => c with { RemoveWebView2 = (bool)v! },
                _ => throw new ArgumentException($"unknown Lite question {q.Key}"),
            };
        }
        return c;
    }

    /// <summary>The lite preset with Lite's picks: the picked browser in Chrome's place (none = no browser install);
    /// every asked part left out when its answer is no; Microsoft Edge removed only when another browser is installed
    /// (WebView2 too when asked; picking Edge keeps both); Win32PrioritySeparation left out when its value is left as
    /// it is; no power plan on a laptop or when declined. Skip = the ids left out or replaced.</summary>
    public static Preset ApplyLite(Preset preset, LiteChoices p)
    {
        var removeEdge = p.Browser is not null && p.Browser != Edge;
        var xbox = LiteXboxApps.Select(n => $"appx/{n}").ToHashSet(StringComparer.OrdinalIgnoreCase);
        var drop = new HashSet<string>(StringComparer.Ordinal);
        void Off(bool on, params string[] ids) { if (!on) foreach (var id in ids) drop.Add(id); }
        Off(p.Install7Zip, "install-7-zip");
        Off(p.RemoveXbox, [.. xbox, "lite-xbox", "lite-xbox-services", "lite-xbox-tasks"]);
        Off(p.RemoveOneDrive, "remove-onedrive", "lite-onedrive-policy");
        Off(p.Location, "lite-location");
        Off(p.AppPermissions, "lite-app-permissions");
        Off(p.BackgroundApps, "lite-background-apps");
        Off(p.ClipboardHistory, "lite-clipboard-history");
        Off(p.DefenderSamples, "lite-defender-samples");
        Off(p.DarkTheme, "lite-dark-theme");
        Off(p.Transparency, "lite-transparency");
        Off(p.ShowFiles, "lite-show-files");
        Off(p.ExplorerThisPc, "lite-explorer-this-pc");
        Off(p.ClassicContextMenu, "lite-classic-context-menu");
        Off(p.CleanTaskbar, "lite-clean-taskbar");
        Off(p.MouseKeys, "lite-mouse-keys");
        Off(p.SharedAccess, "lite-sharedaccess");
        Off(p.PowerUltimate, "power-ultimate-plan");
        Off(p.UsbSuspend, "lite-usb-suspend");
        Off(p.Hibernate, "power-hibernate-off");
        Off(p.ChangePriority, LitePriority);
        Off(p.BitLocker, "lite-bitlocker-prevent", "performance-bitlocker-off");
        Off(p.MemoryCompression, "disable-memory-compression");
        Off(p.CleanTemp, "lite-clean-temp");
        Off(p.ReservedStorage, "lite-reserved-storage");
        Off(p.DiskCleanup, "lite-disk-cleanup");

        var entries = new List<PresetEntry>();
        var skip = new List<string>();
        var webviewAdded = false;
        foreach (var e in preset.Entries)
        {
            if (e.Id == LiteBrowser)
            {
                if (p.Browser is not null) entries.Add(e with { Id = p.Browser });
                else skip.Add(e.Id);
                continue;
            }
            if (e.Id == LiteEdge)
            {
                if (!removeEdge) { skip.Add(e.Id); continue; }
                entries.Add(e);
                if (p.RemoveWebView2) { entries.Add(new PresetEntry(LiteWebView2, null, false, e.Phase)); webviewAdded = true; }
                continue;
            }
            var isXboxApp = xbox.Contains(e.Id);
            if (e.Id.StartsWith("appx/", StringComparison.Ordinal) && ((!isXboxApp && !p.RemoveApps) || (isXboxApp && !p.RemoveXbox)))
            {
                skip.Add(e.Id);
                continue;
            }
            if (drop.Contains(e.Id)) { skip.Add(e.Id); continue; }
            entries.Add(e);
        }
        if (removeEdge && !entries.Any(e => e.Id == LiteEdge))
        {
            var phase = entries.Count > 0 ? entries[0].Phase : 0;
            entries.Add(new PresetEntry(LiteEdge, null, false, phase));
            if (p.RemoveWebView2 && !webviewAdded) entries.Add(new PresetEntry(LiteWebView2, null, false, phase));
        }
        return preset with { Entries = entries, Skip = skip };
    }

    /// <summary>The warning before One-click Lite starts, from its picks.</summary>
    public static string LiteConfirmText(LiteChoices p)
    {
        var lines = new List<string>
        {
            "AkariOS Lite changes a lighter set of Windows settings.",
            "- Run it on a fresh install or a PC you can reinstall. Undo (Settings > Recovery) puts settings back; removed apps stay removed.",
            "- Your PC needs a restart when it finishes. Save your work and don't interrupt it.",
            "- It needs an internet connection.",
        };
        if (p.Browser is null) lines.Add("- No browser is installed; Microsoft Edge and WebView2 stay.");
        else if (p.Browser == Edge) lines.Add("- Microsoft Edge is the browser; it stays.");
        else if (p.RemoveWebView2) lines.Add("- Microsoft Edge and WebView2 are removed.");
        else lines.Add("- Microsoft Edge is removed; WebView2 stays.");
        lines.Add(p.ChangePriority ? "- Win32PrioritySeparation is set to 0x26." : "- Win32PrioritySeparation is left as it is.");
        lines.Add(p.PowerUltimate ? "- The AkariOS Power Plan is used." : "- The power plan is left as it is.");
        return string.Join("\n", lines);
    }

    /// <summary>One-click Lite's notes for akari.log.</summary>
    public static IEnumerable<string> LiteNotes(LiteChoices p)
    {
        yield return p.Browser is null ? "One-click Lite: no browser installed." : $"One-click Lite: browser {p.Browser}.";
        if (p.Browser is null) yield return "One-click Lite: Microsoft Edge and WebView2 kept.";
        else if (p.Browser == Edge) yield return "One-click Lite: Microsoft Edge kept.";
        else yield return p.RemoveWebView2 ? "One-click Lite: Microsoft Edge and WebView2 removed." : "One-click Lite: Microsoft Edge removed, WebView2 kept.";
        yield return p.ChangePriority ? "One-click Lite: Win32PrioritySeparation set to 0x26." : "One-click Lite: Win32PrioritySeparation left as it is.";
        yield return p.PowerUltimate ? "One-click Lite: the AkariOS Power Plan is used." : "One-click Lite: the power plan is left as it is.";
    }
}
