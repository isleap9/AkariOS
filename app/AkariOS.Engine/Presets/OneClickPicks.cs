using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Presets;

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
}
