using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>Enumerates real network adapters and asks the DNS Client service to re-read its configuration.</summary>
public interface INetworkAdapterProbe
{
    IReadOnlyList<string> Ids();

    /// <summary>Id of the first operational non-loopback adapter, or null when none is up.</summary>
    string? ActiveAdapterId() => Ids().FirstOrDefault();

    bool NudgeDnsClient();
}

/// <summary>Live adapter probe and SCM nudge. Guarded against use under test.</summary>
public sealed class WindowsNetworkAdapterProbe : INetworkAdapterProbe
{
    private const uint ScManagerConnect = 0x0001;
    private const uint ServicePauseContinue = 0x0040;
    private const uint ServiceControlParamChange = 0x00000006;

    public WindowsNetworkAdapterProbe()
    {
        LiveSystemGuard.ThrowIfUnderTest("enumerate network adapters");
    }

    public IReadOnlyList<string> Ids() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(nic => nic.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
        .Select(nic => nic.Id)
        .ToList();

    public string? ActiveAdapterId() => NetworkInterface.GetAllNetworkInterfaces()
        .FirstOrDefault(nic => nic.OperationalStatus == OperationalStatus.Up
                               && nic.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))?.Id;

    public bool NudgeDnsClient()
    {
        var manager = OpenSCManagerW(null, null, ScManagerConnect);
        if (manager == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            var service = OpenServiceW(manager, "Dnscache", ServicePauseContinue);
            if (service == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                return ControlService(service, ServiceControlParamChange, out _);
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

    [StructLayout(LayoutKind.Sequential)]
    private struct ServiceStatus
    {
        public uint ServiceType;
        public uint CurrentState;
        public uint ControlsAccepted;
        public uint Win32ExitCode;
        public uint ServiceSpecificExitCode;
        public uint CheckPoint;
        public uint WaitHint;
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenSCManagerW(string? machineName, string? databaseName, uint desiredAccess);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr OpenServiceW(IntPtr serviceManager, string serviceName, uint desiredAccess);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ControlService(IntPtr service, uint control, out ServiceStatus status);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseServiceHandle(IntPtr serviceHandle);
}

/// <summary>
/// Writes what Windows Settings' DNS dialog writes for each adapter, then has the DNS Client service re-read
/// it: the registry alone is only picked up on the next reconnect. Pure logic over <see cref="IRegistryAccess"/>.
/// </summary>
public sealed class DnsService : IDnsService
{
    public const string Interfaces = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
    public const string Interfaces6 = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Tcpip6\Parameters\Interfaces";
    public const string InterfaceDoh = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Dnscache\InterfaceSpecificParameters";
    public const string WellKnownServers = @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Services\Dnscache\Parameters\DohWellKnownServers";

    private readonly IRegistryAccess _registry;
    private readonly INetworkAdapterProbe _adapters;
    private readonly IAkariLogService _log;

    public DnsService(IRegistryAccess registry, INetworkAdapterProbe adapters, IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _adapters = adapters ?? throw new ArgumentNullException(nameof(adapters));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public bool SetDns(IReadOnlyList<DnsServer> servers)
    {
        ArgumentNullException.ThrowIfNull(servers);
        var ok = true;

        foreach (var adapter in _adapters.Ids().Where(id => _registry.KeyExists($@"{Interfaces}\{id}")))
        {
            // Windows Settings only offers automatic DNS on an adapter that also gets its address automatically:
            // a manual IP with no servers resolves nothing, so that adapter keeps the servers it has.
            if (servers.Count == 0 && _registry.GetValue($@"{Interfaces}\{adapter}", "EnableDHCP") is 0)
            {
                _log.Warning($"Kept the DNS servers of adapter {adapter}: it has a manual IP address, which needs them.");
                continue;
            }

            ok &= _registry.SetValue($@"{Interfaces}\{adapter}", "NameServer", Join(servers, ipv6: false), RegistryValueType.String);
            if (_registry.KeyExists($@"{Interfaces6}\{adapter}"))
            {
                ok &= _registry.SetValue($@"{Interfaces6}\{adapter}", "NameServer", Join(servers, ipv6: true), RegistryValueType.String);
            }

            ok &= WriteDoh(adapter, servers);
        }

        // The registry is what detection reads and it holds the servers either way, so a failed nudge is not a failed write.
        if (!_adapters.NudgeDnsClient())
        {
            _log.Warning("The DNS Client service did not take the new settings; they apply on the next reconnect.");
        }

        return ok;
    }

    public IReadOnlyList<DnsServer> Read(string adapterId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(adapterId);
        return [.. ReadFamily(adapterId, ipv6: false), .. ReadFamily(adapterId, ipv6: true)];
    }

    public static string DohKey(string adapter, bool ipv6)
        => $@"{InterfaceDoh}\{adapter}\DohInterfaceSettings\{(ipv6 ? "Doh6" : "Doh")}";

    private static string Join(IReadOnlyList<DnsServer> servers, bool ipv6)
        => string.Join(',', servers.Where(server => server.IsIPv6 == ipv6).Select(server => server.Address));

    private IEnumerable<DnsServer> ReadFamily(string adapter, bool ipv6)
    {
        var nameServer = _registry.GetValue($@"{(ipv6 ? Interfaces6 : Interfaces)}\{adapter}", "NameServer") as string;
        var addresses = (nameServer ?? string.Empty)
            .Split([',', ' '], StringSplitOptions.RemoveEmptyEntries)
            .Where(address => ipv6 ? DnsAddress.IsIPv6(address) : DnsAddress.IsIPv4(address));

        foreach (var address in addresses)
        {
            var key = $@"{DohKey(adapter, ipv6)}\{address}";
            long flags = _registry.GetValue(key, "DohFlags") is { } raw
                ? Convert.ToInt64(raw, CultureInfo.InvariantCulture)
                : 0;
            yield return DnsServer.FromFlags(address, flags, _registry.GetValue(key, "DohTemplate") as string);
        }
    }

    // Windows Settings copies the built-in template into an automatic entry too; a server Windows has no
    // template for stays unencrypted, exactly as in Settings.
    private bool WriteDoh(string adapter, IReadOnlyList<DnsServer> servers)
    {
        _registry.DeleteKey(DohKey(adapter, ipv6: false));
        _registry.DeleteKey(DohKey(adapter, ipv6: true));

        var ok = true;
        foreach (var server in servers.Where(server => server.Doh != DohMode.Off))
        {
            var key = $@"{DohKey(adapter, server.IsIPv6)}\{server.Address}";
            var template = server.Doh == DohMode.Manual
                ? server.Template
                : _registry.GetValue($@"{WellKnownServers}\{server.Address}", "Template") as string;

            ok &= _registry.EnsureKey(key) && _registry.SetValue(key, "DohFlags", server.DohFlags, RegistryValueType.QWord);
            if (template is not null)
            {
                ok &= _registry.SetValue(key, "DohTemplate", template, RegistryValueType.String);
            }
        }

        return ok;
    }
}
