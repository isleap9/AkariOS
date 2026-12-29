using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text.RegularExpressions;
using AkariOS.Core.Abstractions;

namespace AkariOS.Foundation.Engine.Settings;

public enum ServiceRunState
{
    Stopped,
    StopPending,
    Running,
    Other,
}

/// <summary>Raw Windows service control: SCM start-type change, status, stop/start and service enumeration.</summary>
public interface IServiceControlBackend
{
    bool ChangeStartType(string serviceName, int startType);

    ServiceRunState GetState(string serviceName);

    void Stop(string serviceName);

    void Start(string serviceName);

    /// <summary>Non-driver Win32 service names, as the Services console lists them.</summary>
    IReadOnlyList<string> ServiceNames();

    /// <summary>Stops and restarts the service if it is running; does nothing otherwise.</summary>
    void RestartIfRunning(string serviceName);
}

/// <summary>Applies the live consequence of a service Start value change.</summary>
public interface IServiceStartControl
{
    void Apply(string serviceName, int start);
}

/// <summary>
/// Mirrors a registry Start value (2 Automatic, 3 Manual, 4 Disabled) into the Service Control Manager, which
/// keeps the start type in memory until reboot: Disabled also stops a running service, Automatic starts it.
/// Best effort: the registry value is already written and wins at the next boot.
/// </summary>
public sealed class ServiceStartControl : IServiceStartControl
{
    public const int AutomaticStart = 2;
    public const int ManualStart = 3;
    public const int DisabledStart = 4;

    private static readonly Regex ServiceKeyPattern = new(
        @"^HKEY_LOCAL_MACHINE\\SYSTEM\\CurrentControlSet\\Services\\([^\\]+)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly IServiceControlBackend _backend;
    private readonly IAkariLogService _log;

    public ServiceStartControl(IServiceControlBackend backend, IAkariLogService log)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    /// <summary>Extracts the service name from a service's registry key path; null for any other path.</summary>
    public static string? ServiceNameOf(string path)
        => ServiceKeyPattern.Match(path) is { Success: true } match ? match.Groups[1].Value : null;

    public void Apply(string serviceName, int start)
    {
        try
        {
            if (!_backend.ChangeStartType(serviceName, start))
            {
                _log.Warning($"The service manager did not take the new start type for {serviceName}; it applies after a restart.");
                return;
            }

            var state = _backend.GetState(serviceName);
            if (start == DisabledStart && state is not (ServiceRunState.Stopped or ServiceRunState.StopPending))
            {
                _backend.Stop(serviceName);
            }
            else if (start == AutomaticStart && state == ServiceRunState.Stopped)
            {
                _backend.Start(serviceName);
            }
        }
        catch (Exception ex)
        {
            _log.Warning($"Could not apply the live start type for service {serviceName}: {ex.Message}");
        }
    }
}

/// <summary>Live Service Control Manager backend. Guarded against use under test.</summary>
public sealed class WindowsServiceControlBackend : IServiceControlBackend
{
    private const uint ScManagerConnect = 0x0001;
    private const uint ServiceChangeConfig = 0x0002;
    private const uint ServiceNoChange = 0xFFFFFFFF;

    public WindowsServiceControlBackend()
    {
        LiveSystemGuard.ThrowIfUnderTest("control Windows services");
    }

    public bool ChangeStartType(string serviceName, int startType)
    {
        var manager = OpenSCManagerW(null, null, ScManagerConnect);
        if (manager == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            var service = OpenServiceW(manager, serviceName, ServiceChangeConfig);
            if (service == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                return ChangeServiceConfigW(
                    service,
                    ServiceNoChange,
                    (uint)startType,
                    ServiceNoChange,
                    null,
                    null,
                    IntPtr.Zero,
                    null,
                    null,
                    null,
                    null);
            }
            finally
            {
                CloseServiceHandle(service);
            }
        }
        finally
        {
            CloseServiceHandle(manager);
        }
    }

    public ServiceRunState GetState(string serviceName)
    {
        using var service = new ServiceController(serviceName);
        return service.Status switch
        {
            ServiceControllerStatus.Stopped => ServiceRunState.Stopped,
            ServiceControllerStatus.StopPending => ServiceRunState.StopPending,
            ServiceControllerStatus.Running => ServiceRunState.Running,
            _ => ServiceRunState.Other,
        };
    }

    public void Stop(string serviceName)
    {
        using var service = new ServiceController(serviceName);
        service.Stop(stopDependentServices: false);
    }

    public void Start(string serviceName)
    {
        using var service = new ServiceController(serviceName);
        service.Start();
    }

    public IReadOnlyList<string> ServiceNames()
    {
        var services = ServiceController.GetServices();
        try
        {
            return services.Select(service => service.ServiceName).ToList();
        }
        finally
        {
            foreach (var service in services)
            {
                service.Dispose();
            }
        }
    }

    public void RestartIfRunning(string serviceName)
    {
        using var service = new ServiceController(serviceName);
        if (service.Status != ServiceControllerStatus.Running)
        {
            return;
        }

        service.Stop();
        service.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(30));
        service.Start();
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenSCManagerW(string? machineName, string? databaseName, uint desiredAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenServiceW(IntPtr serviceManager, string serviceName, uint desiredAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ChangeServiceConfigW(
        IntPtr service,
        uint serviceType,
        uint startType,
        uint errorControl,
        string? binaryPathName,
        string? loadOrderGroup,
        IntPtr tagId,
        string? dependencies,
        string? serviceStartName,
        string? password,
        string? displayName);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(IntPtr serviceHandle);
}
