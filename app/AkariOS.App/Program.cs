using System.Runtime.InteropServices;
using AkariOS.Core;
using AkariOS.Core.Machine;
using AkariOS.Core.Update;
using AkariOS.Catalog;

namespace AkariOS.App;

/// <summary>
/// AkariOS-Native.exe's entry point: --resume and the CLI run in a console before any XAML is loaded; else the WinUI 3
/// window (App); after it closes for One-click, the AkariOS preset's Run in a console of its own.
/// </summary>
public static partial class Program
{
    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AttachConsole(int processId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AllocConsole();

    [LibraryImport("kernel32.dll")]
    private static partial IntPtr GetConsoleWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindow(IntPtr window, int show);

    [LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int MessageBox(IntPtr owner, string text, string caption, uint type);

    /// <summary>
    /// A failure before or while the window starts (Write-AkariCrash): akari.log, then Windows' own message box (no
    /// XAML: it may be what failed). Never throws.
    /// </summary>
    public static void Crash(string what, Exception e)
    {
        try { new AkariLog(AkariPaths.LogFile).WriteFile($"Error: {what}: {e}"); }
        catch (Exception)
        {
            // the message box still says what happened
        }
        // MB_OK | MB_ICONERROR
        MessageBox(IntPtr.Zero, $"{what}: {e.Message}\n\nThe details are in {AkariPaths.LogFile}.", "AkariOS", 0x10);
    }

    /// <summary>
    /// A Run in phases in a console window of its own, maximized (Akari.ps1's -Resume and One-click consoles): the log's
    /// live lines printed, an error in akari.log and on screen, waiting for Enter so it can be read.
    /// </summary>
    private static int InConsole(Func<RunConsole, AkariLog, int> body)
    {
        AllocConsole();
        ShowWindow(GetConsoleWindow(), 3);
        // UTF-8, so the console's rules and marks draw (Consolas and Cascadia have them)
        Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        var output = new StreamWriter(Console.OpenStandardOutput(), new System.Text.UTF8Encoding(false)) { AutoFlush = true };
        var input = new StreamReader(Console.OpenStandardInput());
        var log = new AkariLog(AkariPaths.LogFile);
        var console = new RunConsole(output, input, new RealConsole());
        log.Line += console.Line;
        try { return body(console, log); }
        catch (Exception e)
        {
            log.WriteFile($"Error: {e}");
            output.WriteLine($"AkariOS stopped: {e.Message}");
            output.WriteLine("The details are in akari.log. Press Enter to close this window.");
            input.ReadLine();
            return 1;
        }
    }

    private static int GpuAtSignIn()
    {
        var log = new AkariLog(AkariPaths.LogFile);
        try
        {
            var store = new Core.Gpus.GpuProfileStore(AkariPaths.GpuProfiles);
            var signIn = new Core.Gpus.GpuSignIn(store, new Core.Gpus.GpuTryMarker(AkariPaths.GpuSignInMarker), log);
            var adapters = new Core.Gpus.CfgMgrGpuAdapters();
            var set = signIn.Apply(() => [.. adapters.All().Select(Core.Gpus.GpuCard.From).OfType<Core.Gpus.GpuCard>()], () => new Core.Gpus.NvmlDll().Cards());
            // the fan curves go on in this process; the marker goes once the settings settled
            if (store.Curves.Count > 0) return GpuFans(set.Count == 0 ? null : signIn.Settled);
            if (set.Count == 0) return 0;
            Thread.Sleep(Core.Gpus.GpuSignIn.Settle);
            signIn.Settled();
            return 0;
        }
        catch (Exception e)
        {
            log.WriteFile($"Error: graphics card settings at sign-in: {e}");
            return 1;
        }
    }

    // the fan curves until none is left, the PC shuts down or the user signs out; settled runs once a minute in
    private static int GpuFans(Action? settled)
    {
        var log = new AkariLog(AkariPaths.LogFile);
        using var one = new Mutex(true, Core.Gpus.GpuFanHost.MutexName, out var first);
        if (!first)
        {
            settled?.Invoke();
            return 0;
        }
        using var stop = new CancellationTokenSource();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => stop.Cancel();
        if (settled is not null) _ = Task.Delay(Core.Gpus.GpuSignIn.Settle).ContinueWith(_ => settled(), System.Threading.Tasks.TaskScheduler.Default);
        try
        {
            var adapters = new Core.Gpus.CfgMgrGpuAdapters();
            var nvml = new Core.Gpus.NvmlDll();
            new Core.Gpus.GpuFanHost(new Core.Gpus.GpuProfileStore(AkariPaths.GpuProfiles),
                () => Core.Gpus.GpuPairs.Match([.. adapters.All().Select(Core.Gpus.GpuCard.From).OfType<Core.Gpus.GpuCard>()], nvml.Cards()), log).Run(stop.Token);
            return 0;
        }
        catch (Exception e)
        {
            log.WriteFile($"Error: fan curve: {e}");
            return 1;
        }
    }

    private static int Competitive(string[] args)
    {
        var log = new AkariLog(AkariPaths.LogFile);
        try
        {
            var engine = Engine.Live(CatalogAssembly.Codes, log, CatalogFiles.Live);
            var mode = new Core.Machine.Competitive.CompetitiveMode(Core.Machine.Competitive.CompetitiveStore.Live(),
                Core.Machine.Competitive.CompetitiveSystem.Live(engine.Registry, engine.Services.Services!, engine.Services.PowerCfg!), log);
            var games = new Games(engine.Registry, Games.Live(engine.Registry, engine.Services, Path.Combine(AkariPaths.UserFolder, "games.json")));
            return Cli.Competitive(args, mode, games.All, log);
        }
        catch (Exception e)
        {
            log.WriteFile($"Error: Competitive Mode: {e}");
            return 1;
        }
    }

    [STAThread]
    public static int Main(string[] args)
    {
        // RunOnce after a restart: the saved Run goes on for the user it started for (a Safe Mode phase of a window Run
        // and every Run of the console start here too)
        if (Cli.IsResume(args))
            return InConsole((console, log) => console.Resume(new Core.Runs.RunStore(Core.Runs.RunStore.Default, () => { }).Get,
                sid => Engine.Live(CatalogAssembly.Codes, log, CatalogFiles.Live, sid)));

        // a window Run (Install AkariOS) going on in normal mode: the window opens on the install screen
        var resumeWindow = Cli.IsResumeWindow(args);

        // an AkariOS ISO's first sign-in: the rest of the AkariOS preset, in One-click's console
        if (Cli.IsFirstSignIn(args))
            return InConsole((console, log) => console.FirstSignIn(Engine.Live(CatalogAssembly.Codes, log, CatalogFiles.Live)));

        // the user signed in: each card's sign-in profile, no window (a scheduled task, GraphicsViewModel registers it)
        if (Cli.IsGpuSignIn(args)) return GpuAtSignIn();
        if (Cli.IsGpuFans(args)) return GpuFans(null);

        // a game's Competitive Mode shortcut: the session, no window (akari.log has its lines)
        if (Cli.IsCompetitive(args)) return Competitive(args);

        if (!resumeWindow && Cli.IsCli(args))
        {
            // a WinExe has no console: write to the one it was started from
            AttachConsole(-1);
            var output = new StreamWriter(Console.OpenStandardOutput()) { AutoFlush = true };
            var error = new StreamWriter(Console.OpenStandardError()) { AutoFlush = true };
            // the Outcome lines are the CLI's output: the per-Tweak log lines are not repeated (as in Akari.ps1)
            var log = new AkariLog(AkariPaths.LogFile);
            log.Line += _ => { };
            return Cli.Run(args, output, error, () => Engine.Live(CatalogAssembly.Codes, log, CatalogFiles.Live));
        }

        // after an update: the old exe (still closing) and a stray download go
        if (Environment.ProcessPath is { } exePath) Task.Run(() => Updater.Cleanup(exePath));
        // the exe copy a finished Run in phases resumed from
        Task.Run(() => Core.Runs.SelfCopy.Live().Clean(File.Exists(Core.Runs.RunStore.Default)));

        try
        {
            new App { ResumeWindow = resumeWindow }.Run();
        }
        catch (Exception e)
        {
            Crash("AkariOS could not start", e);
            return 1;
        }
        return 0;
    }
}
