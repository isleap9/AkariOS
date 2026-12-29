namespace AkariOS.App.Shell;

public enum PowerPlanPresetKind { AkariOS, Windows, Installed }

/// <summary>A power plan tile on Optimize > Power: a Windows scheme (imported when missing), the AkariOS copy of Ultimate Performance, or a custom plan installed on this PC.</summary>
public sealed record PowerPlanPreset(string Name, string Line, string Icon, string? Guid, PowerPlanPresetKind Kind)
{
    public static readonly string AkariName = Core.Machine.PowerPlanService.AkariName;
}

public static class PowerPlanPresets
{
    public const string Page = "Optimize/Power";
    public const string AkariName = Core.Machine.PowerPlanService.AkariName;

    public static IReadOnlyList<PowerPlanPreset> All { get; } =
    [
        new(PowerPlanPreset.AkariName, "A copy of Windows Ultimate Performance with AkariOS tuning applied to the copy. Windows' own plan is left alone.", "zap", null, PowerPlanPresetKind.AkariOS),
        new("Ultimate Performance", "Windows' hidden maximum-performance plan, imported if it is not installed.", "zap", Core.Machine.PowerPlanService.UltimateGuid, PowerPlanPresetKind.Windows),
        new("High performance", "Windows' high-performance plan.", "gauge", "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c", PowerPlanPresetKind.Windows),
        new("Balanced", "Windows' balanced power plan.", "gauge", Core.Machine.PowerPlanService.BalancedGuid, PowerPlanPresetKind.Windows),
        new("Power saver", "Windows' power-saving plan.", "power", "a1841308-3541-4fab-bc81-f71556f20b4a", PowerPlanPresetKind.Windows),
    ];
}
