using System.Text;
using System.Text.Json;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;
using AkariOS.Core.Software;

namespace AkariOS.Foundation.Engine.Software;

/// <summary>Parses the JSON emitted by AkariOS's capability / optional-feature probe (and older inventory shapes).</summary>
public static class AppxInventoryParser
{
    public static AppxInventorySnapshot Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return AppxInventorySnapshot.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var provisioned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var capabilities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var features = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var storePackages = new List<StorePackage>();

            if (root.TryGetProperty("installed", out var installedElement) && installedElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var app in installedElement.EnumerateArray())
                {
                    var name = ReadString(app, "name");
                    if (string.IsNullOrWhiteSpace(name) || !installed.Add(name))
                    {
                        continue;
                    }

                    var family = ReadString(app, "family") ?? name;
                    var version = ReadString(app, "version") ?? "";
                    storePackages.Add(new StorePackage(name, family, name, version)
                    {
                        Publisher = ReadString(app, "publisher"),
                        IsFramework = ReadBool(app, "framework"),
                        IsResource = ReadBool(app, "resource"),
                    });
                }
            }

            if (root.TryGetProperty("provisioned", out var provisionedElement) && provisionedElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in provisionedElement.EnumerateArray())
                {
                    if (element.ValueKind == JsonValueKind.String && element.GetString() is { Length: > 0 } value)
                    {
                        provisioned.Add(value);
                    }
                }
            }

            if (root.TryGetProperty("capabilities", out var capabilitiesElement) && capabilitiesElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in capabilitiesElement.EnumerateArray())
                {
                    if (element.ValueKind == JsonValueKind.String && element.GetString() is { Length: > 0 } value)
                    {
                        capabilities.Add(value);
                    }
                }
            }

            if (root.TryGetProperty("features", out var featuresElement) && featuresElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var feature in featuresElement.EnumerateArray())
                {
                    var name = ReadString(feature, "n");
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        features[name] = ReadString(feature, "s") ?? "";
                    }
                }
            }

            return new AppxInventorySnapshot(installed, provisioned, capabilities, features, storePackages);
        }
        catch (JsonException)
        {
            return AppxInventorySnapshot.Empty;
        }
    }

    private static string? ReadString(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static bool ReadBool(JsonElement element, string name)
        => element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;
}

/// <summary>
/// Inventory for the Windows-tab entries (D-028): installed/provisioned packages and Store packages come from the
/// native <see cref="IPackageManager"/> (WinRT PackageManager), while installed capabilities and optional feature
/// states come from a short DISM cmdlet probe. Guarded against use in tests.
/// </summary>
public sealed class WindowsAppxInventory : IAppxInventory
{
    private readonly IStreamingProcessRunner _runner;
    private readonly IInteractiveUserIdentity? _identity;
    private readonly IPackageManager _packages;
    private readonly IAkariLogService _log;
    private readonly string _powershellPath;

    public WindowsAppxInventory(IStreamingProcessRunner runner, IInteractiveUserIdentity? identity, IPackageManager packages, IAkariLogService log, string? systemRoot = null)
    {
        LiveSystemGuard.ThrowIfUnderTest("read the AppX, capability and optional feature inventory");
        _runner = runner;
        _identity = identity;
        _packages = packages;
        _log = log;
        _powershellPath = Path.Combine(systemRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows), "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
    }

    /// <summary>The DISM cmdlet probe for installed capabilities and optional feature states.</summary>
    public static string BuildProbeScript()
        => """
           $ErrorActionPreference = 'SilentlyContinue'
           $capabilities = @(Get-WindowsCapability -Online | Where-Object { $_.State -eq 'Installed' } | ForEach-Object { [string]$_.Name })
           $features = @(Get-WindowsOptionalFeature -Online | ForEach-Object { @{ n = [string]$_.FeatureName; s = [string]$_.State } })
           @{ capabilities = $capabilities; features = $features } | ConvertTo-Json -Depth 5 -Compress
           """;

    public static string EncodeCommand(string script)
        => Convert.ToBase64String(Encoding.Unicode.GetBytes(script));

    public async Task<AppxInventorySnapshot> ReadAsync(CancellationToken cancellationToken = default)
    {
        var sid = _identity is { IsOtsElevation: true } ? _identity.Sid : null;
        var native = NativePackageInventory.Empty;
        try
        {
            native = await _packages.ReadAsync(sid, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Error("Native package inventory failed.", ex);
        }

        var installed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var storePackages = new List<StorePackage>();
        foreach (var package in native.Installed)
        {
            installed.Add(package.Name);
            if (!package.IsFramework && !package.IsResource && !package.IsSystem)
            {
                storePackages.Add(new StorePackage(package.Name, package.FamilyName, package.DisplayName ?? package.Name, package.Version ?? "")
                {
                    Publisher = package.Publisher,
                });
            }
        }

        var provisioned = new HashSet<string>(native.Provisioned.Select(package => package.Name), StringComparer.OrdinalIgnoreCase);
        var capabilities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var features = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        try
        {
            var arguments = $"-NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand {EncodeCommand(BuildProbeScript())}";
            var result = await _runner.RunAsync(_powershellPath, arguments, null, null, cancellationToken).ConfigureAwait(false);
            if (result.ExitCode != 0)
            {
                _log.Warning($"Feature probe exited with code {result.ExitCode}: {result.StandardError.Trim()}");
            }

            var probe = AppxInventoryParser.Parse(Unwrap(result.StandardOutput.Trim()));
            capabilities = new HashSet<string>(probe.InstalledCapabilities, StringComparer.OrdinalIgnoreCase);
            features = new Dictionary<string, string>(probe.OptionalFeatureStates, StringComparer.OrdinalIgnoreCase);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _log.Error("Capability / feature probe failed.", ex);
        }

        return new AppxInventorySnapshot(installed, provisioned, capabilities, features, storePackages);
    }

    private static string Unwrap(string output)
    {
        if (output.StartsWith("[", StringComparison.Ordinal) && output.EndsWith("]", StringComparison.Ordinal))
        {
            try
            {
                using var array = JsonDocument.Parse(output);
                if (array.RootElement.ValueKind == JsonValueKind.Array && array.RootElement.GetArrayLength() > 0)
                {
                    return array.RootElement[0].GetRawText();
                }
            }
            catch (JsonException)
            {
                // Leave the output untouched; the snapshot parser handles junk.
            }
        }

        return output;
    }
}
