using System.Globalization;
using AkariOS.Core.Data;
using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Optimize.Update;

/// <summary>src/Tweaks/Optimize/Update/0UpdateMode.ps1 (and Files/UpdateMode.ps1): Windows Update in one Choice.
/// Paused = update-pause-one-year's values, Off = update-block-windows-update's rows, SecurityOnly = the feature
/// update policy deferred 365 days, Default = none of them (update-defer-policy's values cleared too). Every pick first
/// clears the others; SecurityOnly and Off are group policies, refused on Home.</summary>
[TweakCode("update-mode")]
public sealed class UpdateMode : ITweakCode
{
    private const string Policy = @"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
    private const string Ux = @"HKLM:\SOFTWARE\Microsoft\WindowsUpdate\UX\Settings";
    private static readonly string[] PauseEnds = ["PauseUpdatesExpiryTime", "PauseFeatureUpdatesEndTime", "PauseQualityUpdatesEndTime"];
    private static readonly string[] PauseStarts = ["PauseUpdatesStartTime", "PauseFeatureUpdatesStartTime", "PauseQualityUpdatesStartTime"];
    private static readonly string[] DeferNames = ["DeferFeatureUpdates", "DeferFeatureUpdatesPeriodInDays", "DeferQualityUpdates", "DeferQualityUpdatesPeriodInDays", "ExcludeUpdateClassifications"];
    public static IReadOnlyList<string> Picks { get; } = ["Paused", "Default", "SecurityOnly", "Off"];

    private static RegistryRow Row(string path, string name, string type, object value) => new(path, name, type, value, OsValue.Both(null), false);

    /// <summary>Get-UpdateBlockRows: update-block-windows-update's rows.</summary>
    public static IReadOnlyList<RegistryRow> BlockRows { get; } =
    [
        Row(Policy, "DoNotConnectToWindowsUpdateInternetLocations", "DWord", 1),
        Row(Policy, "UpdateServiceUrlAlternate", "String", "http://127.0.0.1"),
        Row(Policy, "WUServer", "String", "http://127.0.0.1"),
        Row(Policy, "WUStatusServer", "String", "http://127.0.0.1"),
        Row(Policy, "SetDisableUXWUAccess", "DWord", 1),
        Row($@"{Policy}\AU", "NoAutoUpdate", "DWord", 1),
        Row($@"{Policy}\AU", "UseWUServer", "DWord", 1),
    ];

    /// <summary>Get-UpdateSecurityRows: feature updates deferred 365 days.</summary>
    public static IReadOnlyList<RegistryRow> SecurityRows { get; } =
    [
        Row(Policy, "DeferFeatureUpdates", "DWord", 1),
        Row(Policy, "DeferFeatureUpdatesPeriodInDays", "DWord", 365),
    ];

    // Test-UpdatePaused: a pause that hasn't ended; an end that can't be read is no pause
    private static bool Paused(TweakContext c) =>
        DataValues.Text(c.Registry.GetValue(Ux, "PauseUpdatesExpiryTime")) is { Length: > 0 } end
        && DateTime.TryParse(end, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeLocal, out var at)
        && at > c.Services.UtcNow();

    /// <summary>Get-UpdateMode: Paused, SecurityOnly, Off, Default, or null (a mix, or values set by hand).</summary>
    public object? ChoiceValue(Tweak tweak, TweakContext c)
    {
        var block = c.Registry.State(BlockRows, c.System.Build);
        var defer = DeferNames.Where(n => c.Registry.GetValue(Policy, n) is not null).ToList();
        var paused = Paused(c);
        if (block == TweakState.Optimized && defer.Count == 0 && !paused) return "Off";
        if (block != TweakState.Default) return null;
        if (defer.Count == 0) return paused ? "Paused" : "Default";
        var security = SecurityRows.Select(r => r.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return !paused && defer.All(security.Contains) && c.Registry.State(SecurityRows, c.System.Build) == TweakState.Optimized ? "SecurityOnly" : null;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value) => Set(c, DataValues.Text(value) ?? "Default");

    public void Revert(Tweak tweak, TweakContext c, object? value) => Set(c, "Default");

    // Set-UpdateMode
    private static void Set(TweakContext c, string mode)
    {
        if (!Picks.Contains(mode)) throw new InvalidOperationException($"unknown value {mode}");
        if (mode is "SecurityOnly" or "Off" && !Requirements.Met("Pro", c.System))
            throw new InvalidOperationException("needs Windows Pro or higher: Home ignores update policies");
        c.Registry.Invoke(BlockRows, TweakMode.Revert, c.System.Build);
        foreach (var n in DeferNames) c.Registry.RemoveValue(Policy, n);
        foreach (var n in PauseEnds.Concat(PauseStarts)) c.Registry.RemoveValue(Ux, n);
        switch (mode)
        {
            case "Paused":
                var now = c.Services.UtcNow();
                var start = now.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
                var end = now.AddDays(365).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
                foreach (var n in PauseEnds) c.Registry.SetValue(Ux, n, end, "String");
                foreach (var n in PauseStarts) c.Registry.SetValue(Ux, n, start, "String");
                break;
            case "SecurityOnly": c.Registry.Invoke(SecurityRows, TweakMode.Apply, c.System.Build); break;
            case "Off": c.Registry.Invoke(BlockRows, TweakMode.Apply, c.System.Build); break;
        }
    }
}
