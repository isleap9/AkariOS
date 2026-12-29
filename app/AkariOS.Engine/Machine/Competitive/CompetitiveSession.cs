using System.Text.Json;
using System.Text.Json.Serialization;

namespace AkariOS.Core.Machine.Competitive;

/// <summary>The game's CPU priority for a session: never Realtime (it starves input and audio).</summary>
public enum CompetitivePriority { AboveNormal, High }

/// <summary>What a session does (Akari-Tool's CompetitiveOptions; competitive-options.json, the shortcuts read it too).</summary>
public sealed record CompetitiveOptions
{
    public CompetitivePriority Priority { get; init; } = CompetitivePriority.High;

    /// <summary>Game Focus: browsers, chat and media suspended while the game runs.</summary>
    public bool GameFocus { get; init; } = true;

    /// <summary>Windows Search and SysMain paused.</summary>
    public bool PauseServices { get; init; } = true;

    /// <summary>A performance power plan this PC already has made active.</summary>
    public bool PowerPlan { get; init; } = true;
}

/// <summary>The game a session starts: its exe, a name for the lines, Steam's AppID when it is a Steam game.</summary>
public sealed record CompetitiveGame(string Exe, string Name, string AppId = "")
{
    /// <summary>Its process name, as Windows lists it (the exe's file name without .exe).</summary>
    public string ProcessName => Path.GetFileNameWithoutExtension(Exe);
}

/// <summary>A program Game Focus suspended (its id and name: put back only while that id still has that name).</summary>
public sealed record SuspendedProcess(int Id, string Name);

/// <summary>A service paused: its startup type before (ServiceLists' names) and whether it was running.</summary>
public sealed record PausedService(string Name, string StartType, bool WasRunning);

/// <summary>
/// A session's record (competitive.json): written before each change, so what it changed can be put back after a
/// crash. Owner = the AkariOS-Native process running it: a record whose owner is gone is a leftover.
/// </summary>
public sealed class CompetitiveState
{
    public string Game { get; set; } = "";
    public string Name { get; set; } = "";
    public string AppId { get; set; } = "";
    public DateTime StartedUtc { get; set; }
    public int OwnerId { get; set; }
    public string OwnerName { get; set; } = "";

    /// <summary>The plan active before the session's, when it changed it.</summary>
    public string? PreviousPlan { get; set; }

    public List<SuspendedProcess> Suspended { get; set; } = [];
    public List<PausedService> Services { get; set; } = [];
}

/// <summary>competitive.json and competitive-options.json (%LOCALAPPDATA%\AkariOS.Native).</summary>
public sealed class CompetitiveStore(string sessionFile, string optionsFile)
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static CompetitiveStore Live() => new(Path.Combine(AkariPaths.UserFolder, "competitive.json"), Path.Combine(AkariPaths.UserFolder, "competitive-options.json"));

    public string SessionFile => sessionFile;

    /// <summary>The record, or null when there is none or it can't be read.</summary>
    public CompetitiveState? Get()
    {
        try { return File.Exists(sessionFile) ? JsonSerializer.Deserialize<CompetitiveState>(File.ReadAllText(sessionFile), Json) : null; }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return null; }
    }

    /// <summary>Written through a temp file, so a crash leaves the old record or the new one.</summary>
    public void Save(CompetitiveState state) => Write(sessionFile, JsonSerializer.Serialize(state, Json));

    public void Clear()
    {
        if (File.Exists(sessionFile)) File.Delete(sessionFile);
    }

    public CompetitiveOptions Options()
    {
        try { return File.Exists(optionsFile) ? JsonSerializer.Deserialize<CompetitiveOptions>(File.ReadAllText(optionsFile), Json) ?? new() : new(); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }

    public void SaveOptions(CompetitiveOptions options) => Write(optionsFile, JsonSerializer.Serialize(options, Json));

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, text);
        File.Move(temp, path, overwrite: true);
    }
}

/// <summary>The lists and rules of a session (pure).</summary>
public static class CompetitiveLists
{
    /// <summary>
    /// Game Focus suspends only these (Akari-Tool's list less the launchers: a game's launcher or store must keep
    /// running): browsers, chat, media, sync.
    /// </summary>
    public static readonly string[] Suspendable =
    [
        "chrome", "msedge", "firefox", "opera", "brave",
        "Discord", "Spotify", "OneDrive",
        "Teams", "ms-teams", "slack",
        "Adobe Desktop Service", "CCXProcess",
    ];

    /// <summary>
    /// Never suspended, whatever the other rules say (checked last): Windows' own (suspending csrss, lsass or dwm
    /// freezes the session, audiodg the game's sound), launchers and stores, anti-cheat.
    /// </summary>
    public static readonly HashSet<string> Never = new(StringComparer.OrdinalIgnoreCase)
    {
        "csrss", "wininit", "winlogon", "services", "lsass", "smss", "System", "Idle", "dwm", "explorer", "audiodg",
        "svchost", "ctfmon", "RuntimeBroker", "SearchHost", "ShellExperienceHost", "StartMenuExperienceHost", "sihost", "fontdrvhost",
        "steam", "steamwebhelper", "steamservice", "EpicGamesLauncher", "EpicWebHelper", "Battle.net", "EADesktop", "EABackgroundService",
        "GalaxyClient", "GalaxyClientService", "upc", "UbisoftConnect", "RiotClientServices", "XboxPcApp", "GamingServices", "WinStore.App",
        "EasyAntiCheat", "EasyAntiCheat_EOS", "BEService", "BEService_x64", "vgc", "vgtray", "FACEIT", "FACEITService", "faceit-ac",
        "ESEADriver2", "PnkBstrA", "PnkBstrB", "xigncode", "nProtect", "GameMon",
    };

    /// <summary>Paused for a session (Akari-Tool's short list: the others gain no frames and break removable media,
    /// notifications or security).</summary>
    public static readonly string[] Services = ["WSearch", "SysMain"];

    /// <summary>AkariOS's Ultimate Performance plan (power-ultimate-plan), Windows' Ultimate Performance, High performance.</summary>
    public const string AkariPlan = "99999999-9999-9999-9999-999999999999";
    public const string UltimatePlan = "e9a42b02-d5df-448d-aa00-03f14749eb61";
    public const string HighPlan = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    public static readonly string[] PerformancePlans = [AkariPlan, UltimatePlan, HighPlan];

    /// <summary>How long the game has to start: two minutes, four when Steam has to start first.</summary>
    public static TimeSpan StartTime(bool steamStarting) => TimeSpan.FromSeconds(steamStarting ? 240 : 120);

    /// <summary>How often the game is looked for while it starts, and while it runs.</summary>
    public static readonly TimeSpan StartPoll = TimeSpan.FromSeconds(1);
    public static readonly TimeSpan WatchPoll = TimeSpan.FromSeconds(3);

    /// <summary>Gone this long = the game was closed (a game that restarts itself is not).</summary>
    public static readonly TimeSpan Gone = TimeSpan.FromSeconds(30);

    /// <summary>The plan to make active: the first performance plan this PC has; null when one is active already or
    /// it has none (a session never makes one).</summary>
    public static string? PickPlan(IEnumerable<string> plans, string? active)
    {
        if (active is not null && PerformancePlans.Contains(active, StringComparer.OrdinalIgnoreCase)) return null;
        var have = plans.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return PerformancePlans.FirstOrDefault(have.Contains);
    }

    /// <summary>Game Focus's rule: on the list, in the user's session, not the game, not this app, never one of
    /// <see cref="Never"/>.</summary>
    public static bool Suspends(ProcessEntry p, string game, int own, int session) =>
        Suspendable.Contains(p.Name, StringComparer.OrdinalIgnoreCase)
        && p.Session == session && p.Id != own
        && !string.Equals(p.Name, game, StringComparison.OrdinalIgnoreCase)
        && !Never.Contains(p.Name);
}
