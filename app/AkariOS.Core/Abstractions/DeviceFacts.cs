using System.Globalization;

namespace AkariOS.Core.Abstractions;

/// <summary>Read-only facts about this PC shown on Home. No secrets or user identifiers beyond the device name.</summary>
public sealed record DeviceFacts(
    string DeviceName,
    string OsName,
    string WindowsEdition,
    int WindowsBuild,
    string? DisplayVersion,
    int? UpdateBuildRevision,
    string CpuName,
    ulong TotalMemoryBytes,
    IReadOnlyList<string> GpuNames,
    string? Error = null)
{
    public static DeviceFacts Unavailable(string? error = null) => new(
        Environment.MachineName,
        string.Empty,
        string.Empty,
        0,
        null,
        null,
        string.Empty,
        0,
        [],
        error);

    public string OsLine => DeviceFactsFormatter.FormatOsLine(this);
    public string CpuLine => DeviceFactsFormatter.FormatCpu(this);
    public string MemoryLine => DeviceFactsFormatter.FormatMemory(TotalMemoryBytes);
    public string GpuLine => DeviceFactsFormatter.FormatGpu(GpuNames);
}

public interface IDeviceFactsService
{
    Task<DeviceFacts> GetAsync(CancellationToken cancellationToken = default);
}

/// <summary>Formatting helpers shared by Home and unit tests.</summary>
public static class DeviceFactsFormatter
{
    public static string FormatMemory(ulong bytes)
    {
        if (bytes == 0)
        {
            return "Unknown";
        }

        const double gib = 1024d * 1024d * 1024d;
        var value = bytes / gib;
        if (value >= 1024)
        {
            return (value / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " TB";
        }

        return value.ToString(value >= 10 ? "0.0" : "0.00", CultureInfo.InvariantCulture) + " GB";
    }

    public static string FormatOsLine(DeviceFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        var name = string.IsNullOrWhiteSpace(facts.OsName)
            ? string.IsNullOrWhiteSpace(facts.WindowsEdition) ? "Windows" : $"Windows {facts.WindowsEdition}"
            : facts.OsName.Trim();
        var parts = new List<string> { name };
        if (!string.IsNullOrWhiteSpace(facts.DisplayVersion))
        {
            parts.Add(facts.DisplayVersion.Trim());
        }

        if (facts.WindowsBuild > 0)
        {
            var build = facts.UpdateBuildRevision is > 0
                ? $"{facts.WindowsBuild.ToString(CultureInfo.InvariantCulture)}.{facts.UpdateBuildRevision.Value.ToString(CultureInfo.InvariantCulture)}"
                : facts.WindowsBuild.ToString(CultureInfo.InvariantCulture);
            parts.Add($"build {build}");
        }

        return string.Join(" · ", parts);
    }

    public static string FormatCpu(DeviceFacts facts)
    {
        ArgumentNullException.ThrowIfNull(facts);
        return string.IsNullOrWhiteSpace(facts.CpuName) ? "Unknown" : facts.CpuName.Trim();
    }

    public static string FormatGpu(IReadOnlyList<string> names)
    {
        if (names is null || names.Count == 0)
        {
            return "Unknown";
        }

        return string.Join(" · ", names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n.Trim()));
    }

    /// <summary>Normalizes the registry ProductName: Windows 11 still reports "Windows 10 ..." on some builds.</summary>
    public static string NormalizeOsName(string? productName, string? edition, int build)
    {
        var name = (productName ?? string.Empty).Trim();
        if (build >= 22000 && name.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
        {
            name = "Windows 11" + name["Windows 10".Length..];
        }

        if (!string.IsNullOrWhiteSpace(name))
        {
            return name;
        }

        return string.IsNullOrWhiteSpace(edition) ? "Windows" : $"Windows {edition}";
    }
}
