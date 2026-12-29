using System.IO;
using AkariOS.Core;
using AkariOS.App.ViewModels;
using AkariOS.Core.Machine;
using AkariOS.Core.Machine.Competitive;

namespace AkariOS.App.Tests;

/// <summary>Competitive Mode's app side (N9): the shortcut, the game a row stands for, the leftover's lines, the CLI's
/// refusals. The sessions themselves are Core's CompetitiveTests.</summary>
public sealed class CompetitiveTests
{
    [Fact]
    public void The_shortcut_runs_the_exe_in_competitive_mode_under_the_games_name()
    {
        Assert.Equal("Counter-Strike 2 (Competitive Mode).lnk", CompetitiveViewModel.ShortcutName("Counter-Strike 2"));
        Assert.Equal("ABC (Competitive Mode).lnk", CompetitiveViewModel.ShortcutName("A:B/C?"));
        Assert.Equal("Game (Competitive Mode).lnk", CompetitiveViewModel.ShortcutName("<>"));
        Assert.Equal(@"--competitive ""C:\Games\Zeta\zeta.exe""", CompetitiveViewModel.ShortcutArguments(@"C:\Games\Zeta\zeta.exe"));
        Assert.True(Cli.IsCompetitive(["--Competitive", "x"]));
        Assert.False(Cli.IsCompetitive(["--list"]));
    }

    [Fact]
    public void Only_a_steam_game_carries_its_app_id()
    {
        Assert.Equal(new CompetitiveGame(@"C:\s\cs2.exe", "CS2", "730"),
            CompetitiveViewModel.GameOf(new GameInfo(@"c:\s\cs2.exe", "CS2", @"C:\s\cs2.exe", "Steam", false, false, false, "730")));
        Assert.Equal("", CompetitiveViewModel.GameOf(new GameInfo("k", "Beta", @"E:\b.exe", "Epic", false, false, false, "9")).AppId);
        Assert.Equal("zeta", new CompetitiveGame(@"C:\Games\zeta.exe", "Zeta").ProcessName);
    }

    [Fact]
    public void A_leftover_says_what_is_still_changed()
    {
        var s = new CompetitiveState
        {
            Name = "Zeta", PreviousPlan = "x",
            Suspended = [new(1, "chrome"), new(2, "Chrome"), new(3, "Discord")],
            Services = [new("WSearch", "AutomaticDelayed", true)],
        };
        Assert.Equal(["- Suspended: chrome, Discord", "- Paused: WSearch", "- The power plan"], CompetitiveViewModel.LeftoverLines(s));
        Assert.Empty(CompetitiveViewModel.LeftoverLines(new CompetitiveState()));
    }

    [Fact]
    public void The_cli_needs_a_game_that_is_there()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"akari-competitive-cli-{Guid.NewGuid():N}");
        var store = new CompetitiveStore(Path.Combine(dir, "c.json"), Path.Combine(dir, "o.json"));
        // never reached: no OS call is made before the game is found
        var mode = new CompetitiveMode(store, new CompetitiveSystem(null!, null!, null!, null!), new MemoryLog());
        var log = new MemoryLog();
        Assert.Equal(2, Cli.Competitive(["--competitive"], mode, () => [], log));
        Assert.Equal(2, Cli.Competitive(["--competitive", @"C:\nowhere\none.exe"], mode, () => [], log));
        Assert.Contains(log.FileLines, l => l.Contains("none.exe isn't there", StringComparison.Ordinal));
        Assert.False(Directory.Exists(dir));
    }
}
