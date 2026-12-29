using System.Diagnostics;
using Windows.ApplicationModel;
using Windows.Foundation;
using Windows.Management.Deployment;
using AkariOS.Core.Software;

namespace AkariOS.Foundation.Engine.Software;

/// <summary>
/// Native Store package access through Windows.Management.Deployment.PackageManager (the API behind Get-AppxPackage /
/// Remove-AppxPackage / Remove-AppxProvisionedPackage). Guarded against use in tests; tests use a fake IPackageManager.
/// </summary>
public sealed class WindowsPackageManager : IPackageManager
{
    public WindowsPackageManager()
    {
        LiveSystemGuard.ThrowIfUnderTest("manage Store packages");
    }

    public Task<NativePackageInventory> ReadAsync(string? interactiveSid, CancellationToken cancellationToken = default)
        => Task.Run(() => Read(interactiveSid), cancellationToken);

    private static NativePackageInventory Read(string? interactiveSid)
    {
        var manager = new PackageManager();
        var installed = new List<NativePackageInfo>();
        try
        {
            var packages = string.IsNullOrWhiteSpace(interactiveSid) ? manager.FindPackages() : manager.FindPackagesForUser(interactiveSid);
            foreach (var package in packages)
            {
                try
                {
                    var id = package.Id;
                    var displayName = Try(() => package.DisplayName);
                    if (string.IsNullOrWhiteSpace(displayName) || displayName.StartsWith("ms-resource:", StringComparison.OrdinalIgnoreCase))
                    {
                        displayName = id.Name;
                    }

                    var version = id.Version;
                    installed.Add(new NativePackageInfo(
                        id.Name,
                        id.FullName,
                        id.FamilyName,
                        package.IsFramework,
                        package.IsResourcePackage,
                        package.SignatureKind == PackageSignatureKind.System,
                        displayName,
                        Try(() => package.PublisherDisplayName),
                        $"{version.Major}.{version.Minor}.{version.Build}.{version.Revision}"));
                }
                catch (Exception)
                {
                    // One unreadable package never hides the others.
                }
            }
        }
        catch (Exception)
        {
            // Fall through with whatever was read.
        }

        var provisioned = new List<ProvisionedPackageInfo>();
        try
        {
            foreach (var package in manager.FindProvisionedPackages())
            {
                try
                {
                    provisioned.Add(new ProvisionedPackageInfo(package.Id.Name, package.Id.FamilyName));
                }
                catch (Exception)
                {
                    // Skip unreadable entries.
                }
            }
        }
        catch (Exception)
        {
            // Deprovisioning is best effort; the inventory stays usable without it.
        }

        return new NativePackageInventory(installed, provisioned);
    }

    public async Task<string?> RemoveForAllUsersAsync(NativePackageInfo package, CancellationToken cancellationToken = default)
    {
        try
        {
            var manager = new PackageManager();
            var result = await manager.RemovePackageAsync(package.FullName, RemovalOptions.RemoveForAllUsers).AsTask(cancellationToken).ConfigureAwait(false);
            return DescribeError(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return $"0x{ex.HResult:X8}: {ex.Message}";
        }
    }

    public async Task<string?> DeprovisionAsync(ProvisionedPackageInfo provisioned, CancellationToken cancellationToken = default)
    {
        try
        {
            var manager = new PackageManager();
            var result = await manager.DeprovisionPackageForAllUsersAsync(provisioned.FamilyName).AsTask(cancellationToken).ConfigureAwait(false);
            return DescribeError(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return $"0x{ex.HResult:X8}: {ex.Message}";
        }
    }

    private static string? DescribeError(DeploymentResult result)
    {
        if (result.ExtendedErrorCode is { HResult: not 0 } error)
        {
            var text = string.IsNullOrWhiteSpace(result.ErrorText) ? error.Message : result.ErrorText;
            return $"0x{error.HResult:X8}: {text}".Trim();
        }

        return null;
    }

    private static string Try(Func<string> read)
    {
        try
        {
            return read() ?? "";
        }
        catch (Exception)
        {
            return "";
        }
    }
}

/// <summary>Live process stopper (guarded). Tests use a fake IProcessController.</summary>
public sealed class WindowsProcessController : IProcessController
{
    public WindowsProcessController()
    {
        LiveSystemGuard.ThrowIfUnderTest("stop processes");
    }

    public void StopProcesses(IEnumerable<string> names)
    {
        foreach (var name in names.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            foreach (var process in Process.GetProcessesByName(name))
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                    process.WaitForExit(3000);
                }
                catch (Exception)
                {
                    // Already gone or not ours to stop.
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
    }
}
