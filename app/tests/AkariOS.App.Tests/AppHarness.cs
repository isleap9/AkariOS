using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Core;
using AkariOS.Core.Machine;
using AkariOS.Core.Presets;
using AkariOS.Core.Registry;
using AkariOS.Core.Runs;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;
using AkariOS.Framework.Services;
using Microsoft.Win32;

namespace AkariOS.App.Tests;

/// <summary>A test's app: the engine on fixture Tweaks (or the real files) with every registry row redirected to a
/// test key, background work run at once (or held), dialogs answered by the test, System Restore, Explorer, the PC's
/// restart and the next boot faked. No WinUI object: view models only.</summary>
internal sealed record AppTest(Engine Engine, CatalogueViewModel Catalogue, ShellState Shell, RestoreRule Restore,
    AppHarness.FakeDialogs Dialogs, AppHarness.FakeBackground Work, AppHarness.FakeExplorer Explorer,
    AppHarness.FakeShutdown Shutdown, AppHarness.FakeRestore Points, AppHarness.FakeBoot Boot, RunStore Runs,
    ServicesListViewModel ServiceList, TasksListViewModel TaskList, FakeServiceManager Services, FakeTaskScheduler Tasks, FakeTrustedInstaller Trusted)
{
    public object? Fix(string name) => Engine.Registry.GetValue(@"HKCU:\Software\AkariFix", name);

    public TweakCardViewModel Card(string id) => Catalogue.Card(Engine.Find(id)!);

    /// <summary>A page as the window opens it.</summary>
    public CataloguePageViewModel Page(string key, string query = "")
    {
        var p = new CataloguePageViewModel(Catalogue, ServiceList, TaskList, new Navigator(Navigated), StartupList, GameList);
        p.OnNavigatedTo(new CatalogueQuery(key, query));
        return p;
    }

    /// <summary>Whether the PC is (now) in Safe Mode: tests switch it between a restart's phases.</summary>
    public Action<bool> SetSafeMode { get; init; } = _ => { };

    /// <summary>Install AkariOS's install screen (the window run): the test's engine for resumed Runs too.</summary>
    private InstallRunViewModel? _installRun;
    public InstallRunViewModel InstallRun =>
        _installRun ??= new InstallRunViewModel(Engine, Work, Dialogs, Shell, Timers, new Navigator(Navigated),
            new ResumeEngine(_ => Engine), Stats, Catalogue);

    public AppHarness.FakeDetails Details { get; init; } = null!;
    public AppHarness.FakeDeviceTools Tools { get; init; } = null!;
    public AppHarness.FakeUserProcess User { get; init; } = null!;
    public AppHarness.FakeExe Exe { get; init; } = null!;
    public ActivityLog Activity { get; init; } = null!;
    public StartupListViewModel StartupList { get; init; } = null!;
    /// <summary>Optimize › Gaming's games (X5): no launcher, a GOG key on the test key, games.json in the test folder;
    /// the registry is the test key's, so the switches' real paths are safe.</summary>
    public GamesListViewModel GameList => _games ??= new GamesListViewModel(Engine, Work, Picker, Catalogue,
        new Core.Machine.Games(Engine.Registry, new Core.Machine.GameSources("", "", @"HKLM:\GOG", Path.Combine(Path.GetDirectoryName(AssetDir)!, "games.json"))));
    private GamesListViewModel? _games;
    public FakePackages Packages { get; init; } = null!;
    public FakeDism Dism { get; init; } = null!;
    public FakeWinget Winget { get; init; } = null!;
    public AppHarness.FakeBackup Backup { get; init; } = null!;
    public string AssetDir { get; init; } = null!;

    private AppIcons? _icons;
    public AppIcons Icons => _icons ??= new AppIcons(new AssetFiles(AssetDir));

    private RemoveAppsViewModel? _remove;
    public RemoveAppsViewModel Remove => _remove ??= new RemoveAppsViewModel(Engine, Work, Dialogs, Shell, Restore, Catalogue, Stats, Activity, Icons);

    private DownloadsViewModel? _downloads;
    public DownloadsViewModel Downloads => _downloads ??= new DownloadsViewModel(Engine, Work, Dialogs, Shell, Activity, Icons, Remove);

    /// <summary>Install USB's drives (none until the test adds them) and this PC's language (an Italian PC).</summary>
    public AppHarness.FakeDrives Drives { get; } = new();
    public AppHarness.FakeRegion Region { get; } = new();

    private UnattendViewModel? _unattend;
    public UnattendViewModel Unattend => _unattend ??= new UnattendViewModel(Engine, Dialogs, Picker, Open, Shell, Drives, Region);

    /// <summary>The ISO Builder's engine parts (none until AppHarness.Iso / Downloads put the recording fakes in) and its
    /// timers (ticked by hand).</summary>
    public IsoTools IsoTools { get; set; } = new(null, null, null);
    public AppHarness.FakeTimers Timers { get; } = new();

    private IsoBuilderViewModel? _iso;
    public IsoBuilderViewModel Iso => _iso ??= new IsoBuilderViewModel(Engine, IsoTools, Work, Dialogs, Shell, Picker, Open, Timers, Catalogue, Unattend,
        new Navigator(Navigated), Icons) { LogoFolder = Path.Combine(Path.GetDirectoryName(AssetDir)!, "iso-logos") };

    /// <summary>The Graphics page's cards and NVIDIA driver (none until Graphics sets them).</summary>
    public AppHarness.FakeGpus Gpus { get; init; } = null!;
    public void Graphics(Core.Gpus.IGpuAdapters adapters, Core.Gpus.INvml nvml) => (Gpus.Adapters, Gpus.Nvml) = (adapters, nvml);
    /// <summary>How often the Graphics page started the fan curves' process (never really started).</summary>
    public int FanStarts { get; private set; }

    public GraphicsViewModel GraphicsPage(Core.Gpus.GpuTryMarker marker, Core.Gpus.GpuProfileStore? store = null) =>
        new(Engine, Work, Dialogs, Shell, Timers, marker, Activity, store ?? new Core.Gpus.GpuProfileStore(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(marker.Path)!, "gpu-profiles.json")),
            () => @"C:\Program Files\AkariOS\AkariOS-Native.exe", () => FanStarts++);

    /// <summary>The window's closing question.</summary>
    public ClosingGuard Closing => new(Shell, Downloads, Catalogue, Dialogs);

    /// <summary>The result toasts' titles and lines, newest first.</summary>
    public IReadOnlyList<string> Toasts => Shell.Toasts.Select(x => x.Text.Length > 0 ? $"{x.Title}: {x.Text}" : x.Title).ToList();
    public UpdateService Updates { get; init; } = null!;
    public AppHarness.FakeGitHub GitHub { get; init; } = null!;
    /// <summary>Programs started (the new exe), and the app closed (after an update).</summary>
    public List<string> Started { get; init; } = null!;
    public List<string> Closed { get; init; } = null!;
    public AppHarness.FakeOpen Open { get; } = new();
    public AppHarness.FakePicker Picker { get; } = new();
    public List<string> Navigated { get; } = [];
    public List<string> Accents { get; } = [];

    private sealed class Navigator(List<string> opened) : IShellNavigator
    {
        public void Open(string key) => opened.Add(key);
    }

    /// <summary>Presets handed to One-click's console (the window closed).</summary>
    public List<Preset> OneClicks { get; } = [];

    /// <summary>A choice question: the queued answers by option text (none = cancelled), the options asked. One-click's
    /// steps take them too: an option's text = that option and Next, "&lt;Back&gt;", "&lt;Cancel&gt;"; none queued = Next on
    /// what is selected.</summary>
    public Queue<string> Picks { get; } = new();
    public List<IReadOnlyList<string>> PickOptions { get; } = [];

    /// <summary>One-click's steps as asked: title, the options, the one selected, the buttons, the message.</summary>
    public List<(string Title, IReadOnlyList<string> Options, int Selected, bool Back, string Next, string Message)> Steps { get; } = [];

    private sealed class Choice(Queue<string> picks, List<IReadOnlyList<string>> asked,
        List<(string, IReadOnlyList<string>, int, bool, string, string)> steps) : IChoiceDialog
    {
        public Task<int?> PickAsync(string title, string message, IReadOnlyList<string> options, int selected, string button)
        {
            asked.Add(options);
            return Task.FromResult(picks.TryDequeue(out var p) && options.ToList().IndexOf(p) is var i && i >= 0 ? (int?)i : null);
        }

        public Task<(StepButton Button, int Index)?> StepAsync(string title, string message, IReadOnlyList<string> options, int selected, bool back, string next)
        {
            steps.Add((title, options, selected, back, next, message));
            if (!picks.TryDequeue(out var p)) return Task.FromResult<(StepButton, int)?>((StepButton.Next, selected));
            if (p == "<Cancel>") return Task.FromResult<(StepButton, int)?>(null);
            if (p == "<Back>") return Task.FromResult<(StepButton, int)?>((StepButton.Back, selected));
            var i = options.ToList().IndexOf(p);
            if (i < 0) throw new InvalidOperationException($"'{p}' is not an option of '{title}': {string.Join(" / ", options)}");
            return Task.FromResult<(StepButton, int)?>((StepButton.Next, i));
        }
    }

    private HomeStats? _stats;
    public HomeStats Stats => _stats ??= new HomeStats(Engine, Work, Catalogue);

    private InstallViewModel? _install;

    /// <summary>Install AkariOS: one per test, as the app's (its hand-off records the presets in OneClicks).</summary>
    public InstallViewModel Install => _install ??= new InstallViewModel(Engine, Work, Dialogs, Shell, Restore, Catalogue,
        new OneClickHandoff(OneClicks.Add), Icons);

    /// <summary>Home as the window opens it, at a fixed time (Recent activity's "when").</summary>
    public HomeViewModel Home(DateTime? now = null)
    {
        var h = new HomeViewModel(new Navigator(Navigated), Catalogue, new HomeStats(Engine, Work, Catalogue), Updates, Activity, Install,
            () => now ?? new DateTime(2026, 11, 20, 12, 0, 0));
        h.OnNavigatedTo(null);
        return h;
    }

    /// <summary>Settings; its theme and settings stores are the framework's on a file in the test's folder.</summary>
    public SettingsViewModel Settings(AkariOS.Framework.Services.IThemeService theme, AkariOS.Framework.Services.ISettingsService settings) =>
        new(theme, settings, Open, Picker, Dialogs, Work, Shell, Engine, Updates, new AccentChoice(Accent.Akari, Accents.Add), Catalogue, Activity);
}

internal sealed class AppHarness : IDisposable
{
    private readonly string _root = $@"Software\AkariTest\{Guid.NewGuid():N}";

    public string Dir { get; } = Path.Combine(Path.GetTempPath(), $"akari-app-{Guid.NewGuid():N}");

    public void Dispose()
    {
        foreach (var side in _sides) side.Dispose();
        using var hkcu = RegistryKey.OpenBaseKey(RegistryHive.CurrentUser, RegistryView.Registry64);
        hkcu.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
        if (Directory.Exists(Dir)) Directory.Delete(Dir, recursive: true);
    }

    private sealed class Pc(Chassis chassis) : ISystemInfo
    {
        public int Build => 26100;
        public string Edition => "Professional";
        public Chassis Chassis => chassis;
        public IReadOnlyList<Gpu> Gpus => [];
        public IReadOnlyList<string> GpuDevices => [];
    }

    internal sealed class FakeExplorer : IExplorer
    {
        public int Restarts { get; private set; }
        public void Restart() => Restarts++;
    }

    internal sealed class FakeShutdown : IShutdown
    {
        public int Restarts { get; private set; }
        public void Restart() => Restarts++;
    }

    internal sealed class FakeBoot : IRunBoot
    {
        public List<string> Steps { get; } = [];
        public List<(string Boot, bool Window)> Nexts { get; } = [];
        public void Next(string boot, bool window = false) { Nexts.Add((boot, window)); Steps.Add($"next {boot}"); }
        public void SafeBoot(bool on) => Steps.Add($"safeboot {on}");
        public void Restart(int seconds) => Steps.Add($"restart {seconds}");
    }

    /// <summary>The native restore-point flow (first-run offer): records created names, answers a set failure.</summary>
    internal sealed class FakeBackup : AkariOS.Core.Settings.ISystemBackupService
    {
        public List<string> Created { get; } = [];
        public AkariOS.Core.Settings.RestorePointOutcome? Answer { get; set; }
        public int TurnedOff { get; private set; }

        public Task<AkariOS.Core.Settings.RestorePointOutcome> CreateRestorePointAsync(string? name = null, CancellationToken cancellationToken = default)
        {
            if (Answer is { } answer) return Task.FromResult(answer);
            Created.Add(name ?? "");
            return Task.FromResult(new AkariOS.Core.Settings.RestorePointOutcome(true, "Restore point created and verified.", DateTime.Now, true));
        }

        public Task TurnOffSystemRestoreAsync()
        {
            TurnedOff++;
            return Task.CompletedTask;
        }
    }

    internal sealed class FakeRestore : ISystemRestore
    {
        public List<RestorePoint> Points { get; } = [];

        /// <summary>Windows skips every new point (as within 24 hours of the last one).</summary>
        public bool Refuse { get; set; }

        public IReadOnlyList<RestorePoint> List() => Points;

        public void Create(string description)
        {
            if (!Refuse) Points.Add(new(description, DateTime.Now, (uint)Points.Count + 1));
        }
        public void EnableProtection() { }
    }

    /// <summary>Background work: run at once, or kept while Hold is on until the test runs it (a change still running).
    /// Post runs at once.</summary>
    internal sealed class FakeBackground : IBackground
    {
        public Queue<Action> Held { get; } = new();
        public bool Hold { get; set; }

        public void Run(Func<object?> work, Action<object?> done)
        {
            if (Hold) Held.Enqueue(() => done(work()));
            else done(work());
        }

        /// <summary>Runs the held work (and any it starts), with Hold off.</summary>
        public void Release()
        {
            Hold = false;
            while (Held.TryDequeue(out var run)) run();
        }

        public void Post(Action action) => action();
    }

    /// <summary>The dialogs: each message asked is recorded; the answer is the button text the test queued (none =
    /// Esc / cancel).</summary>
    internal sealed class FakeDialogs : IDialogService
    {
        public List<string> Asked { get; } = [];
        public Queue<string> Answers { get; } = new();

        private string? Answer(string message)
        {
            Asked.Add(message);
            return Answers.TryDequeue(out var a) ? a : null;
        }

        public Task<ContentDialogResult> ShowAsync(string title, string content, string primaryText = "OK", string? secondaryText = null, string? cancelText = null)
        {
            var a = Answer(content);
            return Task.FromResult(a == primaryText ? ContentDialogResult.Primary : a is not null && a == secondaryText ? ContentDialogResult.Secondary : ContentDialogResult.None);
        }

        public Task<bool> ConfirmAsync(string title, string message, string confirmText = "Confirm", string? cancelText = "Cancel") =>
            Task.FromResult(Answer(message) == confirmText);

        public Task ShowInfoAsync(string title, string message) { Asked.Add(message); return Task.CompletedTask; }
        public Task ShowErrorAsync(string title, string message) { Asked.Add(message); return Task.CompletedTask; }
        public Task<ContentDialogResult> ShowDialogAsync(object content, string title, string primaryText = "OK", string? secondaryText = null, string? cancelText = null) => throw new NotSupportedException("no dialog in tests");

        public Task<ContentDialogResult> ShowDialogAsync<T>(object viewModel, string title, string primaryText, string? secondaryText = null, string? cancelText = null)
            where T : System.Windows.FrameworkElement, new() => throw new NotSupportedException("no dialog in tests");
    }

    /// <summary>files: fixture ones, else the repo's src/ (the real Tweaks and lists).</summary>
    // the repo's src/ folder plus the catalog's embedded files (the native-only presets)
    private sealed class TestFiles : ISourceFiles
    {
        private readonly FolderSourceFiles _disk = new(Core.Tests.Repo.Root);
        private readonly AkariOS.Catalog.CatalogFiles _catalog = AkariOS.Catalog.CatalogFiles.Live;

        public IReadOnlyList<string> List(string prefix) =>
            _disk.List(prefix).Concat(_catalog.List(prefix)).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToList();

        public bool Exists(string path) => _disk.Exists(path) || _catalog.Exists(path);

        public byte[] ReadBytes(string path) => _disk.Exists(path) ? _disk.ReadBytes(path) : _catalog.ReadBytes(path);
    }

    public AppTest Make(ISourceFiles? files = null, bool safeMode = false, Chassis chassis = Chassis.Desktop)
    {
        files ??= new TestFiles();
        var (services, tasks) = (new FakeServiceManager(), new FakeTaskScheduler());
        var (packages, dism, winget) = (new FakePackages(), new FakeDism(), new FakeWinget());
        var trusted = new FakeTrustedInstaller(tasks);
        var (tools, user, exeRun) = (new FakeDeviceTools(), new FakeUserProcess(), new FakeExe());
        var gpus = new FakeGpus();
        Directory.CreateDirectory(Dir);
        var log = new MemoryLog();
        var apps = new Core.Apps.AppPackages(packages, dism, log);
        var (explorer, shutdown, points, boot) = (new FakeExplorer(), new FakeShutdown(), new FakeRestore(), new FakeBoot());
        var backup = new FakeBackup();
        var safe = new bool[1];
        safe[0] = safeMode;
        var runs = new RunStore(Path.Combine(Dir, "run.json"), () => boot.Steps.Add("clear"));
        var registry = new RegistryEngine(new RedirectedRegistryPaths(_root));
        var engine = new Engine
        {
            CatalogLoader = files is Core.Tests.FixtureFiles fixtures ? () => fixtures.Load() : null,
            RunStore = runs,
            RunBoot = boot,
            Services = new TweakServices
            {
                Dism = dism, PnpUtil = tools, Devices = tools, UserProcess = user, Exe = exeRun, Sleep = _ => { }, GpuAdapters = gpus, Nvml = gpus,
                Services = services, Tasks = tasks, Trusted = trusted, Windows = @"C:\Windows", Apps = apps,
                Winget = new Core.Apps.Winget(winget, packages, new NoDownloads(), apps, null, log, Dir, @"C:\Windows", _ => { }),
            },
            Files = files,
            Registry = registry,
            System = new Pc(chassis),
            Log = log,
            Remembered = new JsonRememberedState(Path.Combine(Dir, "state.json")),
            Expected = new ExpectedStore(Path.Combine(Dir, "expected.json")),
            Originals = new OriginalsStore(Path.Combine(Dir, "originals.json"), registry),
            History = new RunHistory(Path.Combine(Dir, "history"), registry, log),
            Explorer = explorer,
            Presets = new PresetStore(files, Path.Combine(Dir, "presets"), Path.Combine(Dir, "lastused.json"), log),
            Codes = new Dictionary<string, ITweakCode>(),
            IsAdmin = () => true,
            SystemRestore = points,
            SystemBackup = backup,
            Shutdown = shutdown,
            InSafeMode = () => safe[0],
        };
        Assert.Equal("", string.Join(" / ", engine.Loaded.Problems.Select(p => $"{p.File}: {p.Message}")));
        var (dialogs, work, shell) = (new FakeDialogs(), new FakeBackground(), new ShellState());
        var restore = new RestoreRule(engine);
        var activity = new ActivityLog(Path.Combine(Dir, "activity.json"), log);
        var details = new FakeDetails();
        var catalogue = new CatalogueViewModel(engine, work, dialogs, shell, restore, activity, details);
        var (github, run) = (new FakeGitHub(), new FakeExe());
        var exe = Path.Combine(Dir, "AkariOS-Native.exe");
        File.WriteAllBytes(exe, [1]);
        var closed = new List<string>();
        var updates = new UpdateService(github, new Core.Update.Updater(new FakeHttp(), run, log, _ => "1.4.0"), exe, developerBuild: false, () => false, "1.3.0",
            work, dialogs, shell, catalogue, log, () => closed.Add("closed"));
        return new AppTest(engine, catalogue, shell, restore, dialogs, work, explorer, shutdown, points, boot, runs,
            new ServicesListViewModel(engine, work, dialogs, catalogue), new TasksListViewModel(engine, work, dialogs, catalogue), services, tasks, trusted)
        {
            Tools = tools, User = user, Exe = exeRun, Gpus = gpus,
            StartupList = new StartupListViewModel(engine, work, dialogs, catalogue, activity),
            Details = details, Activity = activity, Updates = updates, GitHub = github, Started = run.Started, Closed = closed,
            Backup = backup, Packages = packages, Dism = dism, Winget = winget, AssetDir = Path.Combine(Dir, "assets"),
            SetSafeMode = value => safe[0] = value,
        };
    }

    /// <summary>The PC's devices and pnputil: what it was asked, what it answers.</summary>
    internal sealed class FakeDeviceTools : IDevices, IPnpUtil
    {
        public List<DeviceInfo> Devices { get; } = [];
        public List<string> Calls { get; } = [];
        public ExeResult Answer { get; set; } = new(0, "");
        public IReadOnlyList<DeviceInfo> All() => Devices.ToList();
        public int DeleteDriver(string inf) => throw new NotSupportedException();
        private ExeResult Say(string call) { Calls.Add(call); return Answer; }
        public ExeResult RemoveDriver(string inf) => Say($"remove {inf}");
        public ExeResult UninstallDriver(string inf) => Say($"uninstall {inf}");
        public ExeResult ExportDriver(string inf, string folder) => Say($"export {inf} {Path.GetFileName(folder)}");
        public ExeResult RemoveDevice(string instanceId) => Say($"device {instanceId}");
        public ExeResult RestartDevice(string instanceId) => Say($"restart {instanceId}");
    }

    /// <summary>The display adapters and the NVIDIA driver: the test's.</summary>
    internal sealed class FakeGpus : Core.Gpus.IGpuAdapters, Core.Gpus.INvml
    {
        public Core.Gpus.IGpuAdapters? Adapters { get; set; }
        public Core.Gpus.INvml? Nvml { get; set; }
        public IReadOnlyList<Core.Gpus.GpuAdapter> All() => Adapters?.All() ?? [];
        public IReadOnlyList<Core.Gpus.INvmlCard> Cards() => Nvml?.Cards() ?? [];
        public void Reset() => Nvml?.Reset();
    }

    /// <summary>Programs started as the user: recorded; During = what they do.</summary>
    internal sealed class FakeUserProcess : Core.Apps.IUserProcess
    {
        public List<string> Started { get; } = [];
        public Func<string, int> During { get; set; } = _ => 0;
        public int Run(string file, string arguments) { Started.Add($"{file} {arguments}".Trim()); return During(file); }
    }

    /// <summary>The "What it changes" dialog: what it showed, and whether Undo is pressed.</summary>
    internal sealed class FakeDetails : AkariOS.App.Shell.ITweakDetailsDialog
    {
        public List<TweakDetails> Shown { get; } = [];
        public bool Undo { get; set; }
        public Task<bool> ShowAsync(TweakDetails details) { Shown.Add(details); return Task.FromResult(Undo); }
    }

    /// <summary>GitHub's latest release: v1.4.0 with AkariOS-Native.exe (NewExe's digest), or Status's error.</summary>
    internal sealed class FakeGitHub : Core.Update.IGitHub
    {
        public static readonly byte[] NewExe = [7, 8, 9];
        public int Status { get; set; } = 200;
        public int Calls { get; private set; }

        public Core.Update.GitHubAnswer Get(string path)
        {
            Calls++;
            if (Status != 200) return new(Status, null, null);
            var body = System.Text.Json.JsonSerializer.Serialize(new
            {
                tag_name = "v1.4.0", body = "## New\n- **Faster** start", html_url = "https://x/release",
                assets = new[] { new { name = "AkariOS-Native.exe", browser_download_url = "https://x/exe", digest = "sha256:" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(NewExe)) } },
            });
            return new(200, System.Text.Json.JsonDocument.Parse(body).RootElement.Clone(), null);
        }
    }

    private sealed class FakeHttp : Core.Update.IHttp
    {
        public void Download(string url, string file) => File.WriteAllBytes(file, FakeGitHub.NewExe);
    }

    /// <summary>Programs started (the new exe after an update): recorded, never run.</summary>
    internal sealed class FakeExe : IExe
    {
        public List<string> Started { get; } = [];
        public List<string> Lines { get; } = [];
        public Func<string, int> During { get; set; } = _ => 0;
        public ExeResult Run(string path, string arguments, bool wait = true, bool capture = true) { Started.Add(path); Lines.Add($"{path} {arguments}".Trim()); return new(During(path), ""); }
    }

    /// <summary>The file dialogs: the path they "pick" (null = cancelled), the names suggested.</summary>
    internal sealed class FakePicker : IFilePicker
    {
        public string? SavePath { get; set; }
        public string? OpenPath { get; set; }
        public string? XmlPath { get; set; }
        public string? FolderPath { get; set; }
        public string? IsoPath { get; set; }
        public List<string> Suggested { get; } = [];
        public Task<string?> SaveJsonAsync(string suggestedName) { Suggested.Add(suggestedName); return Task.FromResult(SavePath); }
        public Task<string?> OpenJsonAsync() => Task.FromResult(OpenPath);
        public Task<string?> OpenXmlAsync() => Task.FromResult(XmlPath);
        public Task<string?> FolderAsync() => Task.FromResult(FolderPath);
        public Task<string?> OpenIsoAsync() => Task.FromResult(IsoPath);
        public string? ZipPath { get; set; }
        public Task<string?> SaveZipAsync(string suggestedName) { Suggested.Add(suggestedName); return Task.FromResult(ZipPath); }
        public string? ExePath { get; set; }
        public Task<string?> OpenExeAsync() => Task.FromResult(ExePath);
    }

    /// <summary>The timers started (the Massgrave watch): Tick calls every one still running.</summary>
    internal sealed class FakeTimers : ITimers
    {
        private readonly List<Timer> _all = [];

        public sealed class Timer(TimeSpan interval, Action tick) : IDisposable
        {
            public TimeSpan Interval { get; } = interval;
            public Action OnTick { get; } = tick;
            public bool Stopped { get; private set; }
            public void Dispose() => Stopped = true;
        }

        public IReadOnlyList<Timer> All => _all;

        public IDisposable Every(TimeSpan interval, Action tick)
        {
            var t = new Timer(interval, tick);
            _all.Add(t);
            return t;
        }

        public void Tick()
        {
            foreach (var t in _all.Where(t => !t.Stopped).ToList()) t.OnTick();
        }
    }

    private readonly List<IDisposable> _sides = [];

    /// <summary>The ISO Builder's engine on the Core tests' recording fakes (IsoShared.cs): a case's ISO drive,
    /// output folder and test key, kept until the harness is disposed. The ISO file is the side's Win11.iso.</summary>
    public (Core.Tests.IsoBuildOracleTests.Side Side, Core.Tests.IsoFakes Fakes) Iso(AppTest t, Dictionary<string, object>? c = null, string? akariExe = null)
    {
        c ??= Core.Tests.IsoBuildOracleTests.Case();
        var side = new Core.Tests.IsoBuildOracleTests.Side(c);
        _sides.Add(side);
        File.WriteAllText(Path.Combine(side.Root, "Win11.iso"), "iso");
        var f = new Core.Tests.IsoFakes(side, c);
        t.IsoTools = t.IsoTools with { Build = new Core.Iso.IsoBuild(f.Parts with { Log = t.Engine.Log }), AkariExe = akariExe };
        return (side, f);
    }

    /// <summary>The ISO Builder's downloads on the Core tests' recording fakes: a case's answers, its own folders.</summary>
    public (Core.Tests.IsoDownloadOracleTests.Side Side, Core.Tests.DownloadFakes Fakes) Downloads(AppTest t, Dictionary<string, object> c)
    {
        var side = new Core.Tests.IsoDownloadOracleTests.Side(c);
        _sides.Add(side);
        var f = new Core.Tests.DownloadFakes(side.Root, c);
        t.IsoTools = t.IsoTools with { Download = new Core.Iso.IsoDownload(f.Parts with { Log = t.Engine.Log }) };
        return (side, f);
    }

    /// <summary>The drives a setup file can go on (the test's temp folders as roots); Fail = the read fails.</summary>
    internal sealed class FakeDrives : Core.Unattend.ISetupDrives
    {
        public List<Core.Unattend.SetupDrive> Drives { get; } = [];
        public bool Fail { get; set; }
        public IReadOnlyList<Core.Unattend.SetupDrive> All() => Fail ? throw new IOException("no drives") : [.. Drives];
    }

    /// <summary>This PC's language settings (an Italian PC unless the test says otherwise).</summary>
    internal sealed class FakeRegion : Core.Unattend.IPcRegion
    {
        public Core.Unattend.PcRegion Pc { get; set; } = new("it-IT", "it-IT", "00000410", "118", "W. Europe Standard Time");
        public Core.Unattend.PcRegion Read() => Pc;
    }

    /// <summary>What the app opened outside itself: links, folders, programs (recorded only).</summary>
    internal sealed class FakeOpen : IShellOpen
    {
        public List<string> Opened { get; } = [];
        public void Url(string url) => Opened.Add(url);
        public void Folder(string path) => Opened.Add(path);
        public void Program(string path) => Opened.Add(path);
    }

    /// <summary>Fixture Tweaks in one Category (Optimize > Test): HKCU rows under Software\AkariFix.</summary>
    public static Core.Tests.FixtureFiles Fixtures()
    {
        const string key = @"HKCU:\Software\AkariFix";
        return new Core.Tests.FixtureFiles()
            .Add("src/UI/About.psd1", File.ReadAllText(Path.Combine(Core.Tests.Repo.Src, "UI", "About.psd1")))
            .AddTweaks(
                Core.Tests.FixtureTweaks.Create("fix-plain", name: "Plain", category: "Test", description: "A fixture.", explorer: true, akariOS: true,
                    registry: [Core.Tests.FixtureTweaks.ValueRow(key, "Plain", "DWord", 1, null)], source: "src/Tweaks/Optimize/Test/Plain.ps1"),
                Core.Tests.FixtureTweaks.Create("fix-asking", name: "Asking", category: "Test", description: "A fixture.", confirm: "Really change it?",
                    registry: [Core.Tests.FixtureTweaks.ValueRow(key, "Asking", "DWord", 1, null)], source: "src/Tweaks/Optimize/Test/Asking.ps1"),
                Core.Tests.FixtureTweaks.Create("fix-safe", name: "Safe", category: "Test", description: "A fixture.", safeMode: true,
                    registry: [Core.Tests.FixtureTweaks.ValueRow(key, "Safe", "DWord", 1, null)], source: "src/Tweaks/Optimize/Test/Safe.ps1"),
                Core.Tests.FixtureTweaks.Create("fix-reboots", name: "Reboots", category: "Test", description: "A fixture.", reboot: true,
                    registry: [Core.Tests.FixtureTweaks.ValueRow(key, "Reboots", "DWord", 1, null)], source: "src/Tweaks/Optimize/Test/Reboots.ps1"),
                Core.Tests.FixtureTweaks.Create("fix-dark", name: "Dark", section: "Customize", category: "Look", risk: Risk.Caution, description: "A fixture.",
                    registry: [Core.Tests.FixtureTweaks.ValueRow(key, "Dark", "DWord", 1, null)], source: "src/Tweaks/Customize/Look/Dark.ps1"),
                Core.Tests.FixtureTweaks.Create("fix-pick", name: "Pick", kind: TweakKind.Choice, category: "Test", description: "A fixture.",
                    registry: [Core.Tests.FixtureTweaks.ValueRow(key, "Pick", "DWord", null)],
                    choices: [Core.Tests.FixtureTweaks.Choice(1, "One"), Core.Tests.FixtureTweaks.Choice(2, "Two"), Core.Tests.FixtureTweaks.Choice(3, "Three", Risk.Advanced)],
                    recommended: 1, @default: 2, source: "src/Tweaks/Optimize/Test/Pick.ps1"),
                Core.Tests.FixtureTweaks.Create("fix-run", name: "Run it", kind: TweakKind.Action, category: "Other", description: "An action.",
                    button: "Open", blocks: ["Apply"], source: "src/Tweaks/Optimize/Other/Run.ps1"));
    }
}