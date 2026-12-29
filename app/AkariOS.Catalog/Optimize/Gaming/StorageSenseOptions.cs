using System.Globalization;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Gaming;

/// <summary>Shared registry helpers for the Storage Sense options.</summary>
internal static class StorageSenseRows
{
    public const string Policy = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\StorageSense\Parameters\StoragePolicy";

    public static long? Int(TweakContext c, string name)
    {
        var v = c.Registry.GetValue(Policy, name);
        return v is null ? null : Convert.ToInt64(v, CultureInfo.InvariantCulture);
    }

    public static string Text(object? value, string fallback = "") => DataValuesText(value) ?? fallback;

    private static string? DataValuesText(object? value) => value is null ? null : Convert.ToString(value, CultureInfo.InvariantCulture);
}

/// <summary>gaming-storage-sense-temporary-files: Storage Sense's temporary-files cleanup (04).</summary>
[TweakCode("gaming-storage-sense-temporary-files")]
public sealed class StorageSenseTemporaryFiles : ITweakCode
{
    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var v = StorageSenseRows.Int(c, "04");
        return v is null or 1 ? "On" : v == 0 ? "Off" : null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value) =>
        c.Registry.SetValue(StorageSenseRows.Policy, "04", StorageSenseRows.Text(value) == "Off" ? 0 : 1, "DWord");

    public void Revert(Tweak tweak, TweakContext c, object? value) => c.Registry.RemoveValue(StorageSenseRows.Policy, "04");
}

/// <summary>gaming-storage-sense-frequency: how often Storage Sense runs (2048: 1 daily, 7 weekly, 30 monthly, 0 when low).</summary>
[TweakCode("gaming-storage-sense-frequency")]
public sealed class StorageSenseFrequency : ITweakCode
{
    public object? ChoiceValue(Tweak tweak, TweakContext c) => StorageSenseRows.Int(c, "2048") switch
    {
        null or 0 => "WhenLow",
        1 => "Daily",
        7 => "Weekly",
        30 => "Monthly",
        _ => null,
    };

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var v = StorageSenseRows.Text(value) switch { "Daily" => 1, "Weekly" => 7, "Monthly" => 30, _ => 0 };
        c.Registry.SetValue(StorageSenseRows.Policy, "2048", v, "DWord");
    }

    public void Revert(Tweak tweak, TweakContext c, object? value) => c.Registry.RemoveValue(StorageSenseRows.Policy, "2048");
}

/// <summary>gaming-storage-sense-recycle-bin: empty the Recycle Bin after a number of days (Enable 08, Days 256).</summary>
[TweakCode("gaming-storage-sense-recycle-bin")]
public sealed class StorageSenseRecycleBin : ITweakCode
{
    private static readonly IReadOnlyDictionary<long, string> Days = new Dictionary<long, string>
    {
        [1] = "1 day", [14] = "14 days", [30] = "30 days", [60] = "60 days",
    };

    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var enable = StorageSenseRows.Int(c, "08");
        var days = StorageSenseRows.Int(c, "256");
        if (enable == 0) return days is null or 0 ? "Never" : null;
        if (enable is not (null or 1)) return null;
        if (days is null) return "30 days";
        return Days.TryGetValue(days.Value, out var label) ? label : null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var label = StorageSenseRows.Text(value);
        if (label == "Never")
        {
            c.Registry.SetValue(StorageSenseRows.Policy, "08", 0, "DWord");
            c.Registry.SetValue(StorageSenseRows.Policy, "256", 0, "DWord");
            return;
        }
        var days = Days.FirstOrDefault(x => x.Value == label).Key;
        if (days == 0) days = 30;
        c.Registry.SetValue(StorageSenseRows.Policy, "08", 1, "DWord");
        c.Registry.SetValue(StorageSenseRows.Policy, "256", days, "DWord");
    }

    public void Revert(Tweak tweak, TweakContext c, object? value)
    {
        c.Registry.RemoveValue(StorageSenseRows.Policy, "08");
        c.Registry.RemoveValue(StorageSenseRows.Policy, "256");
    }
}

/// <summary>gaming-storage-sense-downloads: delete old files from Downloads (Enable 32, Days 512).</summary>
[TweakCode("gaming-storage-sense-downloads")]
public sealed class StorageSenseDownloads : ITweakCode
{
    private static readonly IReadOnlyDictionary<long, string> Days = new Dictionary<long, string>
    {
        [1] = "1 day", [14] = "14 days", [30] = "30 days", [60] = "60 days",
    };

    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var enable = StorageSenseRows.Int(c, "32");
        var days = StorageSenseRows.Int(c, "512");
        if (enable is null or 0) return days is null or 0 ? "Never" : null;
        if (enable != 1) return null;
        if (days is null) return "Never";
        return Days.TryGetValue(days.Value, out var label) ? label : null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var label = StorageSenseRows.Text(value);
        if (label == "Never")
        {
            c.Registry.SetValue(StorageSenseRows.Policy, "32", 0, "DWord");
            c.Registry.SetValue(StorageSenseRows.Policy, "512", 0, "DWord");
            return;
        }
        var days = Days.FirstOrDefault(x => x.Value == label).Key;
        if (days == 0) days = 30;
        c.Registry.SetValue(StorageSenseRows.Policy, "32", 1, "DWord");
        c.Registry.SetValue(StorageSenseRows.Policy, "512", days, "DWord");
    }

    public void Revert(Tweak tweak, TweakContext c, object? value)
    {
        c.Registry.RemoveValue(StorageSenseRows.Policy, "32");
        c.Registry.RemoveValue(StorageSenseRows.Policy, "512");
    }
}
