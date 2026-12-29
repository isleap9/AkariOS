namespace AkariOS.Core.Software;

/// <summary>Log line formats emitted by AkariOS's removal scripts and parsed back into outcomes.</summary>
public static class RemovalLog
{
    public const string Prefix = "[AkariOS] ";

    public static string Started => Prefix + "Started";
    public static string Completed => Prefix + "Completed";
    public static string Incomplete(string reason) => $"{Prefix}Incomplete: {reason}";
    public static string Deprovisioned(string name) => $"{Prefix}Deprovisioned: {name}";
    public static string DeprovisionFailed(string name, string error) => $"{Prefix}Failed to deprovision {name}: {error}";
    public static string Removed(string fullName) => $"{Prefix}Removed: {fullName}";
    public static string RemoveFailed(string fullName, string error) => $"{Prefix}Failed to remove {fullName}: {error}";
    public static string CapabilityRemoved(string name) => $"{Prefix}Removed capability: {name}";
    public static string CapabilityFailed(string name, string error) => $"{Prefix}Failed to remove capability {name}: {error}";
    public static string FeatureDisabled(string name) => $"{Prefix}Disabled feature: {name}";
    public static string FeatureFailed(string name, string error) => $"{Prefix}Failed to disable feature {name}: {error}";
    public static string SpecialAppRemoved(string name) => $"{Prefix}Removed special app: {name}";
    public static string SpecialAppFailed(string name, string error) => $"{Prefix}Failed to remove special app {name}: {error}";
    public static string PackageNotFound(string name) => $"{Prefix}Package not found: {name}";
    public static string CapabilityNotFound(string name) => $"{Prefix}Capability not found: {name}";
    public static string FeatureNotEnabled(string name) => $"{Prefix}Feature not enabled: {name}";
}

public enum RemovalResultKind
{
    Started,
    Completed,
    Incomplete,
    Deprovisioned,
    PackageRemoved,
    CapabilityRemoved,
    FeatureDisabled,
    SpecialAppRemoved,
    PackageNotFound,
    CapabilityNotFound,
    FeatureNotEnabled,
    Failed,
}

/// <summary>One parsed script outcome.</summary>
public sealed record RemovalLogEntry(RemovalResultKind Kind, string Target, string? Message = null)
{
    public bool IsSuccess => Kind is RemovalResultKind.Deprovisioned or RemovalResultKind.PackageRemoved
        or RemovalResultKind.CapabilityRemoved or RemovalResultKind.FeatureDisabled or RemovalResultKind.SpecialAppRemoved;

    public bool IsFailure => Kind is RemovalResultKind.Failed or RemovalResultKind.Incomplete;
}

/// <summary>Parses removal-script output and merges it with inventory read-back.</summary>
public static class RemovalOutcomeParser
{
    private const string DeprovisionedMarker = RemovalLog.Prefix + "Deprovisioned: ";
    private const string DeprovisionFailedMarker = RemovalLog.Prefix + "Failed to deprovision ";
    private const string RemovedMarker = RemovalLog.Prefix + "Removed: ";
    private const string RemoveFailedMarker = RemovalLog.Prefix + "Failed to remove ";
    private const string CapabilityRemovedMarker = RemovalLog.Prefix + "Removed capability: ";
    private const string CapabilityFailedMarker = RemovalLog.Prefix + "Failed to remove capability ";
    private const string FeatureDisabledMarker = RemovalLog.Prefix + "Disabled feature: ";
    private const string FeatureFailedMarker = RemovalLog.Prefix + "Failed to disable feature ";
    private const string SpecialAppRemovedMarker = RemovalLog.Prefix + "Removed special app: ";
    private const string SpecialAppFailedMarker = RemovalLog.Prefix + "Failed to remove special app ";
    private const string PackageNotFoundMarker = RemovalLog.Prefix + "Package not found: ";
    private const string CapabilityNotFoundMarker = RemovalLog.Prefix + "Capability not found: ";
    private const string FeatureNotEnabledMarker = RemovalLog.Prefix + "Feature not enabled: ";
    private const string IncompleteMarker = RemovalLog.Prefix + "Incomplete: ";

    public static IReadOnlyList<RemovalLogEntry> Parse(string? output)
    {
        var entries = new List<RemovalLogEntry>();
        if (string.IsNullOrWhiteSpace(output))
        {
            return entries;
        }

        foreach (var rawLine in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            var marker = line.IndexOf(RemovalLog.Prefix, StringComparison.Ordinal);
            if (marker < 0)
            {
                continue;
            }

            line = line[marker..];

            if (line == RemovalLog.Started)
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.Started, ""));
            }
            else if (line == RemovalLog.Completed)
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.Completed, ""));
            }
            else if (line.StartsWith(IncompleteMarker, StringComparison.Ordinal))
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.Incomplete, "", line[IncompleteMarker.Length..]));
            }
            else if (line.StartsWith(DeprovisionFailedMarker, StringComparison.Ordinal))
            {
                AddFailure(entries, line[DeprovisionFailedMarker.Length..], "deprovision");
            }
            else if (line.StartsWith(DeprovisionedMarker, StringComparison.Ordinal))
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.Deprovisioned, line[DeprovisionedMarker.Length..].Trim()));
            }
            else if (line.StartsWith(RemoveFailedMarker, StringComparison.Ordinal))
            {
                AddFailure(entries, line[RemoveFailedMarker.Length..], "remove");
            }
            else if (line.StartsWith(RemovedMarker, StringComparison.Ordinal))
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.PackageRemoved, line[RemovedMarker.Length..].Trim()));
            }
            else if (line.StartsWith(CapabilityFailedMarker, StringComparison.Ordinal))
            {
                AddFailure(entries, line[CapabilityFailedMarker.Length..], "capability");
            }
            else if (line.StartsWith(CapabilityRemovedMarker, StringComparison.Ordinal))
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.CapabilityRemoved, line[CapabilityRemovedMarker.Length..].Trim()));
            }
            else if (line.StartsWith(FeatureFailedMarker, StringComparison.Ordinal))
            {
                AddFailure(entries, line[FeatureFailedMarker.Length..], "feature");
            }
            else if (line.StartsWith(FeatureDisabledMarker, StringComparison.Ordinal))
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.FeatureDisabled, line[FeatureDisabledMarker.Length..].Trim()));
            }
            else if (line.StartsWith(SpecialAppFailedMarker, StringComparison.Ordinal))
            {
                AddFailure(entries, line[SpecialAppFailedMarker.Length..], "special app");
            }
            else if (line.StartsWith(SpecialAppRemovedMarker, StringComparison.Ordinal))
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.SpecialAppRemoved, line[SpecialAppRemovedMarker.Length..].Trim()));
            }
            else if (line.StartsWith(PackageNotFoundMarker, StringComparison.Ordinal))
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.PackageNotFound, line[PackageNotFoundMarker.Length..].Trim()));
            }
            else if (line.StartsWith(CapabilityNotFoundMarker, StringComparison.Ordinal))
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.CapabilityNotFound, line[CapabilityNotFoundMarker.Length..].Trim()));
            }
            else if (line.StartsWith(FeatureNotEnabledMarker, StringComparison.Ordinal))
            {
                entries.Add(new RemovalLogEntry(RemovalResultKind.FeatureNotEnabled, line[FeatureNotEnabledMarker.Length..].Trim()));
            }
        }

        return entries;
    }

    /// <summary>The script failed or reported an incomplete run (pre-step failure, policy block or non-zero exit).</summary>
    public static bool RunIncomplete(string? output, int exitCode)
        => exitCode != 0 || Parse(output).Any(entry => entry.Kind == RemovalResultKind.Incomplete);

    /// <summary>Failure lines only, for the batch summary.</summary>
    public static IReadOnlyList<RemovalLogEntry> Failures(IReadOnlyList<RemovalLogEntry> entries)
        => entries.Where(entry => entry.IsFailure).ToList();

    /// <summary>First identity segment of a package full name (Name_Version_Arch_ResourceId_PublisherId).</summary>
    public static string IdentityFromFullName(string fullName)
    {
        var index = fullName.IndexOf('_');
        return index > 0 ? fullName[..index] : fullName;
    }

    private static void AddFailure(List<RemovalLogEntry> entries, string rest, string kind)
    {
        // "<target>: <error>" or "<target>" when no error text was captured.
        var separator = rest.IndexOf(':');
        var target = (separator >= 0 ? rest[..separator] : rest).Trim();
        var message = separator >= 0 ? rest[(separator + 1)..].Trim() : kind + " failed";
        entries.Add(new RemovalLogEntry(RemovalResultKind.Failed, target, message));
    }
}
