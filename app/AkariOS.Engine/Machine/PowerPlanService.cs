using System.Text.RegularExpressions;

namespace AkariOS.Core.Machine;

/// <summary>An installed Windows power scheme: its GUID and friendly name.</summary>
public sealed record PowerPlanInfo(string Guid, string Name);

/// <summary>
/// Reads, activates and creates power schemes through powercfg only (rule 12: tests give a fake IPowerCfg).
/// The AkariOS plan is an untouched copy of Windows' Ultimate Performance scheme (e9a42b02-...), named
/// "AkariOS Power Plan"; other schemes are never deleted or changed.
/// </summary>
public sealed partial class PowerPlanService(IPowerCfg cfg)
{
    public const string AkariName = "AkariOS Power Plan";
    public const string UltimateGuid = "e9a42b02-d5df-448d-aa00-03f14749eb61";
    public const string BalancedGuid = "381b4222-f694-41f0-9685-ff5bb260df2e";

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex GuidPattern();

    private static string? GuidOf(string line) => GuidPattern().Match(line) is { Success: true } m ? m.Value.ToLowerInvariant() : null;

    private static string NameOf(string line)
    {
        var m = GuidPattern().Match(line);
        if (!m.Success) return "";
        var rest = line[(m.Index + m.Length)..].Trim();
        if (rest.StartsWith('(') && rest.Contains(')'))
        {
            var end = rest.LastIndexOf(')');
            return rest[1..end].Trim();
        }
        return rest.TrimEnd('*').Trim();
    }

    public IReadOnlyList<PowerPlanInfo> Installed() =>
        cfg.Run("/list").Select(line => GuidOf(line) is { } g ? new PowerPlanInfo(g, NameOf(line)) : null).OfType<PowerPlanInfo>().ToList();

    public string? ActiveGuid() => ActivePlan()?.Guid;

    public PowerPlanInfo? ActivePlan()
    {
        foreach (var line in cfg.Run("/getactivescheme"))
            if (GuidOf(line) is { } g) return new PowerPlanInfo(g, NameOf(line));
        return null;
    }

    public string? AkariPlanGuid() => Installed().FirstOrDefault(p => p.Name.Equals(AkariName, StringComparison.OrdinalIgnoreCase))?.Guid;

    public void Activate(string guid) => cfg.Run("/setactive", guid);

    /// <summary>Creates the AkariOS Power Plan from the Windows Ultimate Performance template, or reuses the existing one, then activates it. Nothing in it is edited beyond the name.</summary>
    public string CreateOrUpdateAkariPlan()
    {
        if (AkariPlanGuid() is { } existing)
        {
            Activate(existing);
            return existing;
        }
        var before = Installed().Select(p => p.Guid).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var lines = cfg.Run("/duplicatescheme", UltimateGuid);
        var created = lines.Select(GuidOf).FirstOrDefault(g => g is not null && g != UltimateGuid && !before.Contains(g))
            ?? Installed().Select(p => p.Guid).FirstOrDefault(g => !before.Contains(g))
            ?? throw new InvalidOperationException("Windows did not create a plan from Ultimate Performance.");
        cfg.Run("/changename", created, AkariName, "A copy of Windows Ultimate Performance.");
        Activate(created);
        return created;
    }

    /// <summary>Activates a Windows built-in plan, importing/duplicating it when missing.</summary>
    public string EnsureWindowsPlan(string guid, string name)
    {
        var id = guid.ToLowerInvariant();
        var plans = Installed();
        if (plans.FirstOrDefault(p => p.Guid.Equals(id, StringComparison.OrdinalIgnoreCase)) is { } installed)
        {
            Activate(installed.Guid);
            return installed.Guid;
        }
        if (id == UltimateGuid)
        {
            // A copied Ultimate Performance plan keeps its Windows name but has a generated GUID: reuse it.
            if (plans.FirstOrDefault(p => p.Name.Equals("Ultimate Performance", StringComparison.OrdinalIgnoreCase)) is { } copy)
            {
                Activate(copy.Guid);
                return copy.Guid;
            }
            var before = plans.Select(p => p.Guid).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var lines = cfg.Run("/duplicatescheme", UltimateGuid);
            var created = lines.Select(GuidOf).FirstOrDefault(g => g is not null && g != UltimateGuid && !before.Contains(g))
                ?? Installed().Select(p => p.Guid).FirstOrDefault(g => !before.Contains(g))
                ?? throw new InvalidOperationException("Windows did not create the Ultimate Performance plan.");
            if (!string.Equals(name, "Ultimate Performance", StringComparison.OrdinalIgnoreCase))
                cfg.Run("/changename", created, name, "");
            Activate(created);
            return created;
        }
        // Missing built-in schemes are restored by Windows; custom plans stay in place where Windows keeps them.
        cfg.Run("/restoredefaultschemes");
        Activate(id);
        return id;
    }

    /// <summary>Deletes only the AkariOS plan, then activates Balanced when present.</summary>
    public void RemoveAkariPlan()
    {
        if (AkariPlanGuid() is { } akari) cfg.Run("/delete", akari);
        var plans = Installed();
        if (plans.Any(p => p.Guid.Equals(BalancedGuid, StringComparison.OrdinalIgnoreCase))) Activate(BalancedGuid);
        else if (plans.FirstOrDefault() is { } first) Activate(first.Guid);
    }
}
