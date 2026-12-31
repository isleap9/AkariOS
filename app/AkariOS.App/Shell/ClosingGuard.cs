using AkariOS.App.ViewModels;
using AkariOS.Framework.Services;

namespace AkariOS.App.Shell;

/// <summary>
/// Closing the window while something still runs (Shell.ps1's closing question): one question naming everything that
/// runs or waits (every page's busy work, Downloads' and Optimize's queues), then, with nothing running, the Safe Mode
/// changes still waiting (Restart and apply / Discard).
/// </summary>
public sealed class ClosingGuard(ShellState shell, DownloadsViewModel downloads, CatalogueViewModel catalogue, IDialogService dialogs, GraphicsViewModel? graphics = null,
    CompetitiveViewModel? competitive = null, InstallRunViewModel? installRun = null)
{
    /// <summary>Whether closing has to ask first.</summary>
    public bool MustAsk => Running().Count > 0 || catalogue.MustAsk;

    /// <summary>What runs or waits now, one line each.</summary>
    public IReadOnlyList<string> Running()
    {
        var lines = shell.Work.Select(w => w.Label).ToList();
        if (downloads.Waiting is var d and > 0) lines.Add($"{d} app{(d == 1 ? "" : "s")} waiting to install");
        if (catalogue.Queued is var c and > 0) lines.Add($"{c} change{(c == 1 ? "" : "s")} from Optimize waiting");
        if (competitive?.ActiveGame is { } game) lines.Add($"Competitive Mode for {game} (closing puts back what it changed)");
        return lines;
    }

    public static string Question(IReadOnlyList<string> running) =>
        "These are still running:\n" + string.Join("\n", running.Select(r => $"- {r}")) +
        "\n\nClose AkariOS anyway? What is running may be left half done, and what waits won't run.";

    /// <summary>The window is closing: false keeps it open.</summary>
    public async Task<bool> CanCloseAsync()
    {
        // Install AkariOS runs in this window now: closing would stop it (and skip the restart it set up)
        if (installRun?.IsRunning == true)
        {
            await dialogs.ShowInfoAsync("AkariOS is installing", "Wait until the install finishes or restarts the PC.");
            return false;
        }
        var running = Running();
        if (running.Count > 0)
        {
            if (!await dialogs.ConfirmAsync("Close AkariOS?", Question(running), "Close anyway", "Wait")) return false;
            // graphics card settings still only tried: the earlier ones back first
            graphics?.BackNow();
            return true;
        }
        return await catalogue.CanCloseAsync();
    }
}
