using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Paths;
using AkariOS.Core.Software;

namespace AkariOS.Foundation.Engine.Software;

/// <summary>
/// Resolves software icons: cache lookup first, then the AkariOS icon pack (manifest SHA-256 verification when the
/// repository publishes manifest.json, size cap, PNG signature check, atomic cache write). Returns null when no
/// icon is available so callers draw their fallback glyph. Tests inject the fetch delegates and a temp cache folder.
/// </summary>
public sealed class AppIconService : IAppIconService
{
    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private readonly string _cacheDirectory;
    private readonly IAkariLogService _log;
    private readonly string _baseUrl;
    private readonly Func<string, CancellationToken, Task<byte[]?>> _fetchIcon;
    private readonly Func<CancellationToken, Task<IReadOnlyDictionary<string, string>?>> _fetchManifest;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, string?> _resolved = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyDictionary<string, string>? _manifest;
    private bool _manifestLoaded;

    /// <summary>Live constructor (network + disk cache); blocked while tests run.</summary>
    public AppIconService(AkariNativePaths paths, IAkariLogService log)
        : this(Guard(), paths, log, null, null)
    {
    }

    private static string Guard()
    {
        LiveSystemGuard.ThrowIfUnderTest("download icon pack files");
        return IconPack.BaseUrl;
    }

    private AppIconService(string baseUrl, AkariNativePaths paths, IAkariLogService log, Func<string, CancellationToken, Task<byte[]?>>? fetchIcon, Func<CancellationToken, Task<IReadOnlyDictionary<string, string>?>>? fetchManifest)
        : this(paths.IconsDirectory, log, baseUrl, fetchIcon, fetchManifest)
    {
    }

    /// <summary>Testable constructor: pass fetch delegates to avoid any network access.</summary>
    public AppIconService(
        string cacheDirectory,
        IAkariLogService log,
        string? baseUrl = null,
        Func<string, CancellationToken, Task<byte[]?>>? fetchIcon = null,
        Func<CancellationToken, Task<IReadOnlyDictionary<string, string>?>>? fetchManifest = null)
    {
        _cacheDirectory = cacheDirectory;
        _log = log;
        _baseUrl = baseUrl ?? IconPack.BaseUrl;
        if (fetchIcon is null || fetchManifest is null)
        {
            LiveSystemGuard.ThrowIfUnderTest("download icon pack files");
            var client = CreateClient();
            _fetchIcon = fetchIcon ?? ((key, ct) => LiveFetchAsync(client, IconPack.IconUrl(key), ct));
            _fetchManifest = fetchManifest ?? (ct => LiveFetchManifestAsync(client, IconPack.ManifestUrl, ct));
        }
        else
        {
            _fetchIcon = fetchIcon;
            _fetchManifest = fetchManifest;
        }
    }

    public async Task<string?> ResolveIconPathAsync(SoftwareItem item, bool isInstalled, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(item);

        var key = SoftwareIconKeys.For(item);
        if (string.IsNullOrWhiteSpace(key))
        {
            return null;
        }

        var cacheKey = item.Id + "|" + key;
        if (_resolved.TryGetValue(cacheKey, out var known))
        {
            return known is not null && File.Exists(known) ? known : null;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_resolved.TryGetValue(cacheKey, out known))
            {
                return known is not null && File.Exists(known) ? known : null;
            }

            var path = await ResolveCoreAsync(item, key, cancellationToken).ConfigureAwait(false);
            _resolved[cacheKey] = path;
            return path;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<string?> ResolveCoreAsync(SoftwareItem item, string key, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_baseUrl))
        {
            return null;
        }

        Directory.CreateDirectory(_cacheDirectory);
        var fileName = $"{Sanitize(item.Id)}.{ShortHash(key)}.png";
        var path = Path.Combine(_cacheDirectory, fileName);
        if (File.Exists(path))
        {
            return path;
        }

        byte[]? bytes;
        try
        {
            bytes = await _fetchIcon(key, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warning($"Icon download for {item.Id} failed: {ex.Message}");
            return null;
        }

        if (bytes is null || bytes.Length == 0 || bytes.Length > IconPack.MaxIconBytes)
        {
            return null;
        }

        var manifest = await GetManifestAsync(cancellationToken).ConfigureAwait(false);
        if (manifest is null)
        {
            if (!_manifestLoaded)
            {
                _manifestLoaded = true;
                _log.Info("Icon pack manifest.json is not published yet; icons are cached without SHA-256 verification.");
            }
        }
        else if (TryGetExpectedHash(manifest, key, out var expected))
        {
            var actual = Convert.ToHexString(SHA256.HashData(bytes));
            if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
            {
                _log.Warning($"Icon pack SHA-256 mismatch for {key}; the icon was not cached.");
                return null;
            }
        }

        if (!bytes.AsSpan().StartsWith(PngSignature))
        {
            _log.Warning($"Icon pack file for {key} is not a PNG image; ignored.");
            return null;
        }

        var temp = path + ".tmp";
        await File.WriteAllBytesAsync(temp, bytes, cancellationToken).ConfigureAwait(false);
        File.Move(temp, path, overwrite: true);
        PruneOldFiles(item.Id, fileName);
        return path;
    }

    private async Task<IReadOnlyDictionary<string, string>?> GetManifestAsync(CancellationToken cancellationToken)
    {
        if (_manifest is not null)
        {
            return _manifest;
        }

        try
        {
            _manifest = await _fetchManifest(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Warning($"Icon manifest download failed: {ex.Message}");
            _manifest = null;
        }

        return _manifest;
    }

    private void PruneOldFiles(string itemId, string keepFileName)
    {
        try
        {
            var prefix = Sanitize(itemId) + ".";
            foreach (var file in Directory.EnumerateFiles(_cacheDirectory, prefix + "*.png"))
            {
                if (!string.Equals(Path.GetFileName(file), keepFileName, StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Cache pruning is best effort.
        }
    }

    private static bool TryGetExpectedHash(IReadOnlyDictionary<string, string> manifest, string key, out string expected)
    {
        var normalized = key.StartsWith(IconPack.IconsPrefix, StringComparison.OrdinalIgnoreCase) ? key[IconPack.IconsPrefix.Length..] : key;
        if (manifest.TryGetValue(normalized, out var value) || manifest.TryGetValue(key, out value))
        {
            expected = value;
            return true;
        }

        expected = "";
        return false;
    }

    public static IReadOnlyDictionary<string, string>? ParseManifest(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty("icons", out var icons) || icons.ValueKind != JsonValueKind.Object)
            {
                return null;
            }

            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var property in icons.EnumerateObject())
            {
                if (property.Value.TryGetProperty("sha256", out var sha) && sha.ValueKind == JsonValueKind.String && sha.GetString() is { Length: > 0 } hash)
                {
                    map[property.Name] = hash;
                }
            }

            return map;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = IconPack.FetchTimeout };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AkariOS", "1.0"));
        return client;
    }

    private static async Task<byte[]?> LiveFetchAsync(HttpClient client, string url, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(IconPack.FetchTimeout);
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, linked.Token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        if (response.Content.Headers.ContentLength is > IconPack.MaxIconBytes)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(linked.Token).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, linked.Token).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > IconPack.MaxIconBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        var bytes = buffer.ToArray();
        return bytes.Length == 0 ? null : bytes;
    }

    private static async Task<IReadOnlyDictionary<string, string>?> LiveFetchManifestAsync(HttpClient client, string url, CancellationToken cancellationToken)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        linked.CancelAfter(IconPack.FetchTimeout);
        using var response = await client.GetAsync(url, linked.Token).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var json = await response.Content.ReadAsStringAsync(linked.Token).ConfigureAwait(false);
        return ParseManifest(json);
    }

    private static string Sanitize(string value)
        => new(value.Select(ch => char.IsLetterOrDigit(ch) || ch is '-' or '_' or '.' ? ch : '_').ToArray());

    private static string ShortHash(string value)
        => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)))[..8].ToLowerInvariant();
}

