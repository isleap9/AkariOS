using System.Collections.Concurrent;
using AkariOS.Core.Abstractions;

namespace AkariOS.Core.Settings;

/// <summary>
/// Batch detection: creates one detection context, lets it prefetch shared machine state, then detects every
/// setting. A failure in one setting's detection is isolated and reported as Undetermined, never Custom, so
/// applying over unreadable data is not offered.
/// </summary>
public sealed class CatalogDetectionService : ICatalogDetectionService
{
    private const string WallpapersKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers";

    private readonly IDetectionContextFactory _contextFactory;
    private readonly IAkariLogService _log;
    private readonly IOptionProviderRegistry? _options;
    private readonly ISlideshowSetter? _slideshow;
    private readonly ConcurrentDictionary<string, byte> _reportedUnmatched = new(StringComparer.OrdinalIgnoreCase);

    public CatalogDetectionService(
        IDetectionContextFactory contextFactory,
        IAkariLogService log,
        IOptionProviderRegistry? options = null,
        ISlideshowSetter? slideshow = null)
    {
        _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        _options = options;
        _slideshow = slideshow;
    }

    public async Task<Dictionary<string, CatalogDetectionResult>> DetectAsync(
        IReadOnlyCollection<Setting> settings,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var results = new Dictionary<string, CatalogDetectionResult>(StringComparer.OrdinalIgnoreCase);

        var context = _contextFactory.Create();
        await context.PrefetchAsync(settings, cancellationToken).ConfigureAwait(false);

        foreach (var setting in settings)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (setting.Options is { } list && _options?.For(list.Source) is IOptionCatalogProvider provider)
                {
                    var options = provider.Options(setting, context);
                    var current = provider.CurrentKey(setting, context);
                    if (current is null)
                    {
                        _log.Info($"'{setting.Id}' has no current selection among {options.Count} option(s).");
                    }

                    results[setting.Id] = new CatalogDetectionResult
                    {
                        StateLabel = current,
                        Detected = current is not null,
                        Options = options,
                    };
                    continue;
                }

                var readings = BuildReadings(setting, context);
                var (acValue, dcValue) = ReadPowerAcDc(setting, context);
                if (setting.Numeric is not null)
                {
                    var value = CatalogDiscovery.DetectValue(setting, context);
                    results[setting.Id] = new CatalogDetectionResult
                    {
                        Value = value,
                        Detected = value.HasValue,
                        AcValue = acValue,
                        DcValue = dcValue,
                        Readings = readings,
                    };
                    continue;
                }

                var detection = CatalogDiscovery.Detect(setting, context);
                if (detection.Outcome == SettingDetectionOutcome.Malformed)
                {
                    _log.Warning($"'{setting.Id}' has a malformed value: {detection.Detail}");
                }

                // Report an unmatched custom value once per setting and session (and only when the detector
                // actually read something): action-style entries with no readings otherwise flood the log on
                // every state refresh.
                if (detection.Outcome == SettingDetectionOutcome.Custom
                    && readings is { Count: > 0 }
                    && _reportedUnmatched.TryAdd(setting.Id, 0))
                {
                    _log.Info($"'{setting.Id}' matched no state: {DescribeReadings(readings)}");
                }

                results[setting.Id] = new CatalogDetectionResult
                {
                    StateLabel = detection.Label,
                    Detected = detection.Label is not null,
                    Outcome = detection.Outcome,
                    OutcomeDetail = detection.Detail,
                    CatchAll = detection.CatchAll,
                    AcValue = acValue,
                    DcValue = dcValue,
                    Readings = readings,
                };
            }
            catch (Exception ex)
            {
                _log.Warning($"Detection failed for '{setting.Id}': {ex.Message}");
                results[setting.Id] = new CatalogDetectionResult
                {
                    Detected = false,
                    Outcome = SettingDetectionOutcome.Undetermined,
                    OutcomeDetail = ex.Message,
                };
            }
        }

        return results;
    }

    private IReadOnlyDictionary<string, object?>? BuildReadings(Setting setting, IDetectionContext context)
    {
        var regTargets = setting.Targets.OfType<RegTarget>().ToList();
        var slideshowTargets = setting.Targets.OfType<DesktopSlideshowTarget>().ToList();
        var dnsTargets = setting.Targets.OfType<DnsTarget>().ToList();
        if (regTargets.Count == 0 && slideshowTargets.Count == 0 && dnsTargets.Count == 0)
        {
            return null;
        }

        var readings = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var group in regTargets.GroupBy(target => target.ValueName ?? "KeyExists"))
        {
            object? finalValue = null;
            var found = false;

            // Mirrors fold their paths here: machine hive first, first non-null reading wins.
            var reads = group
                .SelectMany(target => target.Paths.Select(path => (Target: target, Path: path)))
                .OrderByDescending(entry => entry.Path.StartsWith(RegistryKeyPath.LocalMachine, StringComparison.OrdinalIgnoreCase));

            foreach (var (target, path) in reads)
            {
                object? value;
                if (target.ValueName is null)
                {
                    value = context.KeyExists(path);
                }
                else if (target.PerNetworkInterface || target.PerMonitor)
                {
                    var reading = RegTargetReader.Read(target, context);
                    value = reading.Present ? reading.Value : null;
                }
                else
                {
                    value = Reduce(target, RegTargetReader.ReadValue(target, path, context));
                }

                if (value is not null || !found)
                {
                    finalValue = value;
                    found = true;
                    if (value is not null)
                    {
                        break;
                    }
                }
            }

            readings[group.Key] = finalValue;
        }

        foreach (var target in slideshowTargets)
        {
            readings[target.Key] = CurrentAlbum(context);
        }

        foreach (var target in dnsTargets)
        {
            readings[target.Key] = CatalogDiscovery.ReadDns(target, context).Value;
        }

        return readings;
    }

    private string? CurrentAlbum(IDetectionContext context)
    {
        if (_slideshow is null)
        {
            return null;
        }

        // The recorded folder id outlives the slideshow, so it only counts while the background is a slideshow.
        return context.GetValue(WallpapersKey, "BackgroundType") is int kind && kind == 2
            ? _slideshow.CurrentFolder()
            : null;
    }

    private static string DescribeReadings(IReadOnlyDictionary<string, object?>? readings)
        => readings is null || readings.Count == 0
            ? "no readings"
            : string.Join(", ", readings.Select(pair => $"{pair.Key}={pair.Value ?? "<absent>"}"));

    private static object? Reduce(RegTarget target, object? raw)
    {
        if (raw is byte[] blob)
        {
            if (target.BitMask is { } mask && target.ByteIndex is { } bitIndex)
            {
                return blob.Length > bitIndex ? (blob[bitIndex] & mask) == mask : null;
            }

            if (target.ByteOnly && target.ByteIndex is { } byteIndex)
            {
                return blob.Length > byteIndex ? blob[byteIndex] : null;
            }
        }

        return raw;
    }

    private static (int? Ac, int? Dc) ReadPowerAcDc(Setting setting, IDetectionContext context)
    {
        foreach (var target in setting.Targets)
        {
            if (target is not PowerCfgTarget power || !target.IsActiveOn(context.CurrentBuild))
            {
                continue;
            }

            return (
                context.PowerCfgValue(power.SubgroupGuid, power.SettingGuid, PowerContext.AC),
                context.PowerCfgValue(power.SubgroupGuid, power.SettingGuid, PowerContext.DC));
        }

        return (null, null);
    }
}
