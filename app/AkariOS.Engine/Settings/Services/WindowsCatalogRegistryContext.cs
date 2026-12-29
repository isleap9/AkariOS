using System.Globalization;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>Live machine context for catalog scoping: Windows build/UBR and battery presence.</summary>
public sealed class WindowsCatalogRegistryContext : ICatalogRegistryContextProvider
{
    private const string CurrentVersionKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";

    private readonly IRegistryAccess _registry;
    private readonly IHardwareProbe _hardware;
    private readonly IAkariLogService _log;
    private readonly Lazy<WinBuild> _build;

    public WindowsCatalogRegistryContext(IRegistryAccess registry, IHardwareProbe hardware, IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _hardware = hardware ?? throw new ArgumentNullException(nameof(hardware));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        LiveSystemGuard.ThrowIfUnderTest("read the catalog machine context");
        _build = new Lazy<WinBuild>(ReadBuild, LazyThreadSafetyMode.ExecutionAndPublication);
    }

    public WinBuild CurrentBuild => _build.Value;

    public bool HasBattery => _hardware.HasBattery() ?? false;

    /// <summary>Hybrid sleep probing is not implemented yet; no current setting is gated on it.</summary>
    public bool SupportsHybridSleep => false;

    private WinBuild ReadBuild()
    {
        var build = ReadInt("CurrentBuildNumber");
        var revision = ReadInt("UBR");
        if (build == 0)
        {
            _log.Warning("Could not read the Windows build number from the registry.");
        }

        return new WinBuild(build, revision);
    }

    private int ReadInt(string valueName)
    {
        var raw = _registry.GetValue(CurrentVersionKey, valueName);
        return raw is not null && int.TryParse(raw.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value)
            ? value
            : 0;
    }
}
