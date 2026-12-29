namespace AkariOS.Core.Settings;

/// <summary>A power scheme known to the catalog. The GUIDs are Windows identifiers, not AkariOS assets.</summary>
public sealed record PowerPlanDefinition(string Name, string Description, string Guid, bool IsWindowsDefault);

/// <summary>The built-in power schemes AkariOS can activate, importing a missing one when needed.</summary>
public static class PowerPlanCatalog
{
    public const string PowerSaverGuid = "a1841308-3541-4fab-bc81-f71556f20b4a";
    public const string BalancedGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";
    public const string HighPerformanceGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
    public const string UltimatePerformanceGuid = "e9a42b02-d5df-448d-aa00-03f14749eb61";

    public static IReadOnlyList<PowerPlanDefinition> BuiltIn { get; } =
    [
        new("Power saver", "Reduces performance to save energy.", PowerSaverGuid, true),
        new("Balanced", "Balances performance with energy use automatically.", BalancedGuid, true),
        new("High performance", "Favors performance over energy use.", HighPerformanceGuid, true),
        new("Ultimate Performance", "Removes power-saving measures for maximum performance.", UltimatePerformanceGuid, false),
    ];

    /// <summary>The three schemes Windows itself owns and can restore from its defaults.</summary>
    public static IReadOnlySet<string> WindowsDefaultGuids { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        PowerSaverGuid,
        BalancedGuid,
        HighPerformanceGuid,
    };

    public static PowerPlanDefinition? Find(string? guid)
        => guid is null ? null : BuiltIn.FirstOrDefault(plan => string.Equals(plan.Guid, guid, StringComparison.OrdinalIgnoreCase));

    public static bool IsWindowsDefault(string? guid) => guid is not null && WindowsDefaultGuids.Contains(guid);
}
