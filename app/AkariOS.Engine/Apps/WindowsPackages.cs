using Windows.Foundation;
using Windows.Management.Deployment;

namespace AkariOS.Core.Apps;

/// <summary>The real package manager (Windows.Management.Deployment.PackageManager; guarded). Every user's packages
/// need an elevated process, as Get-AppxPackage -AllUsers does.</summary>
public sealed class WindowsPackages : IPackageManager
{
    private readonly PackageManager _pm;

    public WindowsPackages()
    {
        SystemGuard.Check("Store packages");
        _pm = new PackageManager();
    }

    public IReadOnlyList<AppPackage> AllUsers()
    {
        var list = new List<AppPackage>();
        foreach (var p in _pm.FindPackages())
        {
            string? location;
            try { location = p.InstalledPath; } catch (Exception) { location = null; }
            var name = p.Id.Name;
            list.Add(new AppPackage(name, p.Id.FullName, p.Id.FamilyName, location, p.IsFramework, p.IsResourcePackage,
                AppPackages.NonRemovableStore.Contains(name, StringComparer.OrdinalIgnoreCase), p.SignatureKind == Windows.ApplicationModel.PackageSignatureKind.System));
        }
        return list;
    }

    public IReadOnlyList<StoreAppInfo> ForUser(string sid)
    {
        var list = new List<StoreAppInfo>();
        foreach (var p in _pm.FindPackagesForUser(sid))
            try
            {
                if (p.IsFramework || p.IsResourcePackage || p.SignatureKind == Windows.ApplicationModel.PackageSignatureKind.System) continue;
                var v = p.Id.Version;
                list.Add(new StoreAppInfo(p.Id.Name, p.Id.FullName, p.Id.FamilyName, Try(() => p.DisplayName), Try(() => p.PublisherDisplayName),
                    $"{v.Major}.{v.Minor}.{v.Build}.{v.Revision}", Try(() => p.Logo is { IsFile: true } l ? l.LocalPath : "")));
            }
            catch (Exception)
            {
                // one package Windows can't read never hides the others
            }
        return list;
    }

    private static string Try(Func<string> read)
    {
        try { return read() ?? ""; } catch (Exception) { return ""; }
    }

    public void Remove(string fullName) => Wait(_pm.RemovePackageAsync(fullName, RemovalOptions.RemoveForAllUsers));

    public void RegisterByFamily(string family) => Wait(_pm.RegisterPackageByFamilyNameAsync(family, null, DeploymentOptions.None, null, null));

    public void Register(string manifest) => Wait(_pm.RegisterPackageAsync(new Uri(manifest), null, DeploymentOptions.None));

    public void Add(string file) => Wait(_pm.AddPackageAsync(new Uri(file), null, DeploymentOptions.None));

    public IReadOnlyList<ProvisionedApp> ProvisionedApps() =>
        _pm.FindProvisionedPackages().Select(p => new ProvisionedApp(p.Id.Name, p.Id.FamilyName)).ToList();

    public void Deprovision(string family) => Wait(_pm.DeprovisionPackageForAllUsersAsync(family));

    /// <summary>Waits for the operation; Windows' error text when it fails.</summary>
    private static void Wait(IAsyncOperationWithProgress<DeploymentResult, DeploymentProgress> op)
    {
        DeploymentResult r;
        try { r = op.AsTask().GetAwaiter().GetResult(); }
        catch (Exception e) { throw new InvalidOperationException($"0x{e.HResult:X8}: {e.Message}".Trim(), e); }
        if (r.ExtendedErrorCode is { HResult: not 0 } x)
            throw new InvalidOperationException($"0x{x.HResult:X8}: {(string.IsNullOrWhiteSpace(r.ErrorText) ? x.Message : r.ErrorText)}".Trim());
    }
}
