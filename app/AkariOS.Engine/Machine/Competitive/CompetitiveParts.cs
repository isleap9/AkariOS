using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using AkariOS.Core.Apps;
using AkariOS.Core.Registry;
using AkariOS.Core.Data;

namespace AkariOS.Core.Machine.Competitive;

/// <summary>A running program: its id, process name and Windows session.</summary>
public sealed record ProcessEntry(int Id, string Name, int Session);

/// <summary>Programs for Competitive Mode: listed, suspended and resumed, the game tuned, started as the user. Every
/// call that changes something throws when Windows refuses it.</summary>
public interface IProcessControl
{
    /// <summary>This app's own process.</summary>
    ProcessEntry Own { get; }

    IReadOnlyList<ProcessEntry> List();

    void Suspend(int id);

    void Resume(int id);

    /// <summary>High or Above normal CPU priority.</summary>
    void SetPriority(int id, CompetitivePriority priority);

    /// <summary>High I/O priority (NtSetInformationProcess's ProcessIoPriority = 3).</summary>
    void SetHighIo(int id);

    /// <summary>Out of Windows' power throttling (EcoQoS): the game's threads stay on the fast cores at full speed.</summary>
    void NoThrottling(int id);

    /// <summary>The game started as the signed-in user, in its own folder, not waited for.</summary>
    void Start(string exe);
}

/// <summary>A service's startup type and state, changed for a session.</summary>
public interface IServiceControl
{
    /// <summary>(startup type as ServiceLists names it, running), or null when it isn't on this PC.</summary>
    (string StartType, bool Running)? Read(string name);

    void SetStart(string name, string startType);

    bool Stop(string name);

    bool Start(string name);
}

/// <summary>The power plans: the active one, those this PC has, one made active.</summary>
public interface IPowerPlans
{
    string? Active();

    IReadOnlyList<string> All();

    void Activate(string plan);
}

/// <summary>Steam: running, and a game started through it (its AppID).</summary>
public interface ISteam
{
    bool Running();

    /// <summary>False when Steam isn't installed.</summary>
    bool Launch(string appId);
}

/// <summary>The four, for a session.</summary>
public sealed record CompetitiveSystem(IProcessControl Processes, IServiceControl Services, IPowerPlans Plans, ISteam Steam)
{
    /// <summary>The real ones (guarded).</summary>
    public static CompetitiveSystem Live(RegistryEngine registry, IServiceManager services, IPowerCfg powerCfg)
    {
        var user = new UserProcess();
        var processes = new ProcessControl(user);
        return new(processes, new ServiceControl(registry, services), new PowerPlans(powerCfg), new Steam(registry, user, processes));
    }
}

/// <summary>The real one (guarded): Process for the list, ntdll's suspend and I/O priority, SetProcessInformation for
/// power throttling, the user's token for the start (this app runs as admin; the game must not).</summary>
public sealed partial class ProcessControl : IProcessControl
{
    private const uint SuspendResume = 0x0800;
    private const uint SetInformation = 0x0200;
    private const uint QueryLimited = 0x1000;
    private const int ProcessIoPriority = 33;
    private const int ProcessPowerThrottling = 4;
    private readonly IUserProcess _user;

    public ProcessControl(IUserProcess user)
    {
        SystemGuard.Check("Competitive Mode's processes");
        _user = user;
        using var me = Process.GetCurrentProcess();
        Own = new(me.Id, me.ProcessName, me.SessionId);
    }

    public ProcessEntry Own { get; }

    public IReadOnlyList<ProcessEntry> List()
    {
        var all = Process.GetProcesses();
        var list = new List<ProcessEntry>(all.Length);
        foreach (var p in all)
            using (p)
                try { list.Add(new(p.Id, p.ProcessName, p.SessionId)); }
                catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }
        return list;
    }

    public void Suspend(int id) => Nt(id, SuspendResume, h => NtSuspendProcess(h));

    public void Resume(int id) => Nt(id, SuspendResume, h => NtResumeProcess(h));

    public void SetPriority(int id, CompetitivePriority priority)
    {
        // HIGH_PRIORITY_CLASS, ABOVE_NORMAL_PRIORITY_CLASS
        var cls = priority == CompetitivePriority.High ? 0x80u : 0x8000u;
        With(id, SetInformation | QueryLimited, h => { if (!SetPriorityClass(h, cls)) throw new Win32Exception(); });
    }

    public void SetHighIo(int id) => Nt(id, SetInformation, h =>
    {
        var level = 3;
        return NtSetInformationProcess(h, ProcessIoPriority, ref level, sizeof(int));
    });

    public void NoThrottling(int id) => With(id, SetInformation, h =>
    {
        // PROCESS_POWER_THROTTLING_CURRENT_VERSION, EXECUTION_SPEED in the mask, off in the state
        var state = new PowerThrottling { Version = 1, ControlMask = 1, StateMask = 0 };
        if (!SetProcessInformation(h, ProcessPowerThrottling, ref state, Marshal.SizeOf<PowerThrottling>())) throw new Win32Exception();
    });

    public void Start(string exe) => _user.Launch(exe, "", Path.GetDirectoryName(exe));

    private static void Nt(int id, uint access, Func<nint, int> call) => With(id, access, h =>
    {
        var status = call(h);
        if (status != 0) throw new Win32Exception(RtlNtStatusToDosError(status));
    });

    private static void With(int id, uint access, Action<nint> call)
    {
        var h = OpenProcess(access, false, (uint)id);
        if (h == 0) throw new Win32Exception();
        try { call(h); }
        finally { CloseHandle(h); }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerThrottling
    {
        public uint Version, ControlMask, StateMask;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetPriorityClass(nint process, uint priorityClass);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetProcessInformation(nint process, int infoClass, ref PowerThrottling info, int size);

    [LibraryImport("ntdll.dll")]
    private static partial int NtSuspendProcess(nint process);

    [LibraryImport("ntdll.dll")]
    private static partial int NtResumeProcess(nint process);

    [LibraryImport("ntdll.dll")]
    private static partial int NtSetInformationProcess(nint process, int infoClass, ref int info, int size);

    [LibraryImport("ntdll.dll")]
    private static partial int RtlNtStatusToDosError(int status);
}

/// <summary>The real one: the service manager for the state, ServiceStart for the startup type (TrustedInstaller when
/// refused).</summary>
public sealed class ServiceControl(RegistryEngine registry, IServiceManager services) : IServiceControl
{
    public (string StartType, bool Running)? Read(string name) =>
        services.One(name) is { } s ? (s.Start, string.Equals(s.Status, "Running", StringComparison.OrdinalIgnoreCase)) : null;

    public void SetStart(string name, string startType) => ServiceStart.Set(registry, name, startType);

    public bool Stop(string name) => services.Stop(name);

    public bool Start(string name) => services.Start(name);
}

/// <summary>The real one: powercfg (the GUID on each line, whatever the language).</summary>
public sealed partial class PowerPlans(IPowerCfg powerCfg) : IPowerPlans
{
    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex Guid();

    /// <summary>The GUIDs in powercfg's lines, in order (pure).</summary>
    public static IReadOnlyList<string> Guids(IEnumerable<string> lines) =>
        lines.Select(l => Guid().Match(l)).Where(m => m.Success).Select(m => m.Value.ToLowerInvariant()).ToList();

    public string? Active() => Guids(powerCfg.Run("/getactivescheme")).FirstOrDefault();

    public IReadOnlyList<string> All() => Guids(powerCfg.Run("/list"));

    public void Activate(string plan) => powerCfg.Run("/setactive", plan);
}

/// <summary>The real one: steam.exe from the real user's Steam key, started as the user with steam://rungameid.</summary>
public sealed class Steam(RegistryEngine registry, IUserProcess user, IProcessControl processes) : ISteam
{
    public bool Running() => processes.List().Any(p => string.Equals(p.Name, "steam", StringComparison.OrdinalIgnoreCase));

    public bool Launch(string appId)
    {
        var exe = (DataValues.Text(registry.GetValue(@"HKCU:\Software\Valve\Steam", "SteamExe")) ?? "").Replace('/', '\\');
        if (exe.Length == 0 || !File.Exists(exe)) return false;
        user.Launch(exe, $"steam://rungameid/{appId}", Path.GetDirectoryName(exe));
        return true;
    }
}
