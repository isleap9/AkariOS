using System.Windows;
using System.Windows.Threading;
using AkariOS.App.Look;
using AkariOS.App.Shell;
using AkariOS.App.ViewModels;
using AkariOS.Catalog;
using AkariOS.Core;
using AkariOS.Core.Presets;
using AkariOS.Framework;
using AkariOS.Framework.Messaging;
using AkariOS.Framework.Navigation;
using AkariOS.Framework.Services;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace AkariOS.App;

/// <summary>
/// The window's side of AkariOS-Native.exe (Program.Main starts it): the framework's services, the engine, the look,
/// the shell. Errors go to akari.log (AkariLog), not the framework's file logger.
/// </summary>
public sealed class App : Application
{
    private ServiceProvider? _provider;
    private IAkariLog? _log;
    private Mutex? _single;
    private EventWaitHandle? _show;
    private static string _accent = Accent.Akari;

    /// <summary>Usable from bindings and non-DI code.</summary>
    public static IServiceProvider Services { get; private set; } = null!;

    public static new MainWindow? MainWindow { get; private set; }

    public static string AppName => "AkariOS";

    /// <summary>Started by RunOnce after a restart of a window Run (Install AkariOS): the window opens on the install
    /// screen and resumes the saved Run (a normal-mode phase; Safe Mode phases resume in the console).</summary>
    public bool ResumeWindow { get; init; }

    protected override void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // one window: a second launch brings the first to the front
        _show = new EventWaitHandle(false, EventResetMode.AutoReset, "AkariOS.Native.Show");
        _single = new Mutex(true, "AkariOS.Native", out var first);
        if (!first && !TakeOver(_single, _show))
        {
            Shutdown();
            return;
        }
        // a second launch brings this window to the front; if a window Run (Install AkariOS) was waiting to resume
        // (e.g. --resume-window lost the race to a manual start), it resumes here too
        ThreadPool.RegisterWaitForSingleObject(_show, (_, _) => Dispatcher.BeginInvoke(() =>
        {
            MainWindow?.BringToFront();
            Services?.GetService<InstallRunViewModel>()?.ResumeIfSaved();
        }), null, -1, false);

        DispatcherUnhandledException += OnUnhandledException;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
        try
        {
            LoadResources();
            _provider = BuildServices();
            Services = _provider;
            _log = Services.GetRequiredService<IAkariLog>();
            var log = _log;
            AppDomain.CurrentDomain.UnhandledException += (_, e) => log.WriteFile($"Error: {e.ExceptionObject}");
            TaskScheduler.UnobservedTaskException += (_, e) => { log.WriteFile($"Error: {e.Exception}"); e.SetObserved(); };

            // the Tweaks read on a worker thread while the window is made
            _ = Services.GetRequiredService<Engine>().LoadInBackground().ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully) foreach (var p in t.Result.Problems) log.WriteFile($"{p.Level}: {p.File}: {p.Message}");
                else log.WriteFile($"Error: reading the Tweaks: {t.Exception?.GetBaseException()}");
            }, TaskScheduler.Default);

            var theme = Services.GetRequiredService<IThemeService>();
            var settings = Services.GetRequiredService<ISettingsService>();
            Services.GetRequiredService<IMessenger>().Register<ThemeChangedMessage>(this, (_, _) =>
                Dispatcher.BeginInvoke(new Action(() => RefreshLook())));
            Task.Run(theme.InitializeAsync).GetAwaiter().GetResult();
            _accent = Task.Run(() => settings.GetAsync(Accent.Key, Accent.Akari)).GetAwaiter().GetResult() ?? Accent.Akari;
            Services.GetRequiredService<AccentChoice>().Apply(_accent);
            RefreshLook();

            MainWindow = Services.GetRequiredService<MainWindow>();
            base.MainWindow = MainWindow;
            MainWindow.Closed += (_, _) => Stop();
            MainWindow.Show();
            UiTiming.Launched(log, Dispatcher);
        }
        catch (Exception e)
        {
            Program.Crash("AkariOS could not start", e);
            Shutdown(1);
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(AfterStart));
    }

    /// <summary>Windows' own colours or light/dark changed while the theme follows the system.</summary>
    private static void OnUserPreferenceChanged(object? sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (e.Category is not (Microsoft.Win32.UserPreferenceCategory.General or Microsoft.Win32.UserPreferenceCategory.Color)) return;
        Current?.Dispatcher.BeginInvoke(new Action(() =>
        {
            if (Services?.GetService<IThemeService>()?.CurrentTheme == AppTheme.System) RefreshLook();
        }));
    }

    private static void LoadResources()
    {
        ArgumentNullException.ThrowIfNull(Current);
        AppLook.Load((App)Current);
    }

    private static bool TakeOver(Mutex single, EventWaitHandle show)
    {
        show.Set();
        try { return single.WaitOne(TimeSpan.FromSeconds(5)); }
        catch (AbandonedMutexException) { return true; }
    }

    private void AfterStart()
    {
        try
        {
            // a window Run (Install AkariOS) saved across a restart goes on in the install screen right away
            var run = Services.GetRequiredService<InstallRunViewModel>();
            if (run.HasSavedRun || ResumeWindow) run.ResumeIfSaved(ResumeWindow);
            Services.GetRequiredService<UpdateService>().Check(manual: false);
            _ = Services.GetRequiredService<MetricsAfter>().StartAsync();
            if (Services.GetRequiredService<IsoTools>().Build is { } iso)
                _ = Task.Run(() =>
                {
                    try { iso.ClearLeftover(); }
                    catch (Exception e) { _log?.WriteFile($"Error: ISO Builder: leftover not cleared: {e.Message}"); }
                });
        }
        catch (Exception e)
        {
            _log?.WriteFile($"Error: starting: {e}");
        }
    }

    /// <summary>The theme, accent or settings changed: the brushes again.</summary>
    public static void RefreshLook(string? accent = null)
    {
        if (accent is not null) _accent = accent;
        if (Current is not App app || Services is null) return;
        var theme = Services.GetRequiredService<IThemeService>();
        ThemeLook.Apply(app.Resources, theme.CurrentTheme, _accent);
        MainWindow?.RefreshTheme();
    }

    /// <summary>Applies a new accent choice (Settings).</summary>
    public static void ApplyAccent(string accent)
    {
        _accent = accent;
        RefreshLook();
    }

    private static ServiceProvider BuildServices()
    {
        var services = new ServiceCollection();
        services.AddLogging(b => b.AddDebug());
        Register(services, Dispatcher.CurrentDispatcher);
        return services.BuildServiceProvider();
    }

    /// <summary>The app's services (tests resolve the view models through it, the window and engine replaced).</summary>
    public static void Register(IServiceCollection services, Dispatcher? dispatcher)
    {
        var ui = dispatcher ?? Dispatcher.CurrentDispatcher;
        services.AddMvvmFramework();
        services.AddSingleton<ISettingsStorage>(new FileSettingsStorage("AkariOS.Native"));
        services.AddSingleton<IAkariLog>(new AkariLog(AkariPaths.LogFile));
        services.AddSingleton(sp => Engine.Live(CatalogAssembly.Codes, sp.GetRequiredService<IAkariLog>(), CatalogFiles.Live));

        services.AddSingleton<IShellOpen, ShellOpen>();
        services.AddSingleton<ISystemStats, LiveSystemStats>();
        services.AddSingleton(sp => new ActivityLog(ActivityLog.Default, sp.GetRequiredService<IAkariLog>()));
        services.AddSingleton<HomeStats>();
        services.AddSingleton<IFilePicker>(_ => new WindowFilePicker());
        services.AddSingleton(sp => UpdateService.Live(sp.GetRequiredService<IBackground>(), sp.GetRequiredService<IDialogService>(),
            sp.GetRequiredService<ShellState>(), sp.GetRequiredService<CatalogueViewModel>(), sp.GetRequiredService<IAkariLog>(),
            () => MainWindow?.Close()));
        services.AddSingleton(_ => new AccentChoice(Accent.Akari, App.ApplyAccent));
        services.AddSingleton<IBackground>(new DispatcherBackground(ui));
        services.AddSingleton<ShellState>();
        services.AddSingleton<IDialogService>(_ => new AkariDialogs(() => MainWindow));
        services.AddSingleton<ClosingGuard>();
        services.AddSingleton<SearchTip>();
        services.AddSingleton<FirstRunRestore>();
        services.AddSingleton<RestoreRule>();
        services.AddSingleton<CatalogueViewModel>();
        services.AddSingleton(sp =>
        {
            var log = sp.GetRequiredService<IAkariLog>();
            return new ResumeEngine(sid => Engine.Live(CatalogAssembly.Codes, log, CatalogFiles.Live, string.IsNullOrEmpty(sid) ? null : sid));
        });
        services.AddSingleton<InstallRunViewModel>();
        services.AddSingleton<ServicesListViewModel>();
        services.AddSingleton<TasksListViewModel>();
        services.AddSingleton<StartupListViewModel>();
        services.AddSingleton<CompetitiveViewModel>();
        services.AddSingleton<GamesListViewModel>();
        services.AddSingleton<InstalledAppsViewModel>();
        services.AddSingleton<DriversListViewModel>();
        services.AddSingleton<DevicesListViewModel>();
        services.AddSingleton<DiskSpaceViewModel>();
        services.AddSingleton<MetricsAfter>();
        services.AddTransient<CataloguePageViewModel>();
        services.AddSingleton(_ => new AppIcons(AssetFiles.Default));
        services.AddSingleton<InstallViewModel>();
        services.AddSingleton<RemoveAppsViewModel>();
        services.AddSingleton<DownloadsViewModel>();
        services.AddSingleton<Core.Unattend.ISetupDrives>(_ => new Core.Unattend.LiveSetupDrives());
        services.AddSingleton<Core.Unattend.IPcRegion>(sp => Core.Unattend.RegistryPcRegion.Live(sp.GetRequiredService<Engine>().Registry));
        services.AddSingleton<UnattendViewModel>();
        services.AddSingleton(sp => IsoTools.Live(sp.GetRequiredService<Engine>()));
        services.AddSingleton<ITimers>(new DispatcherTimers(ui));
        services.AddSingleton<IsoBuilderViewModel>();
        services.AddSingleton<ITweakDetailsDialog>(sp => new ContentDetailsDialog(sp.GetRequiredService<IDialogService>()));
        services.AddSingleton<ITextDialog>(sp => new TextDialog(sp.GetRequiredService<IDialogService>()));
        services.AddSingleton<IChoiceDialog>(sp => new ChoiceDialog(sp.GetRequiredService<IDialogService>()));
        // One-click's hand-off: the window stays open and shows the install screen (no console)
        services.AddSingleton(sp => new OneClickHandoff(p => sp.GetRequiredService<InstallRunViewModel>().Start(p)));

        services.AddSingleton<MainWindow>();
        services.AddSingleton<IShellNavigator>(new WindowNavigator(() => MainWindow));
        services.AddTransient<HomeViewModel>();
        services.AddTransient<QuickTogglesViewModel>();
        services.AddSingleton(_ => new Core.Gpus.GpuTryMarker(Path.Combine(AkariPaths.UserFolder, "gpu-try.txt")));
        services.AddSingleton(_ => new Core.Gpus.GpuProfileStore(AkariPaths.GpuProfiles));
        services.AddSingleton<GraphicsViewModel>();
        services.AddTransient<SettingsViewModel>();
        services.AddTransient<PlaceholderViewModel>();

        services.AddSingleton<INavigationService>(sp =>
            new FrameNavigationService(type => (PageView)ActivatorUtilities.CreateInstance(sp, type)));
    }

    private void OnUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _log?.WriteFile($"Error: UI: {e.Exception}; last steps: {MainWindow?.Describe() ?? "no window"}");
        e.Handled = true;
        var message = e.Exception.Message;
        Dispatcher.BeginInvoke(new Action(async () =>
        {
            try
            {
                if (Services is not null)
                    await Services.GetRequiredService<IDialogService>().ShowErrorAsync("Something went wrong",
                        $"{message}{Environment.NewLine}{Environment.NewLine}The details are in akari.log.");
            }
            catch
            {
                // never back into this handler from its own dialog
            }
        }));
    }

    private void Stop()
    {
        try { _provider?.GetService<CompetitiveViewModel>()?.Shutdown(); }
        catch { }
        try { _provider?.Dispose(); }
        catch { }
        _provider = null;
        Shutdown();
    }
}
