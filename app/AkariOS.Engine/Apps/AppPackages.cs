using System.Xml.Linq;
using AkariOS.Core.Data;

namespace AkariOS.Core.Apps;

/// <summary>An installed Store package, for one user (Get-AppxPackage -AllUsers lists one per user). System = signed
/// by Windows (SignatureKind System).</summary>
public sealed record AppPackage(string Name, string FullName, string FamilyName, string? InstallLocation,
    bool IsFramework, bool IsResource, bool NonRemovable, bool IsSystem);

/// <summary>Windows' package manager (Windows.Management.Deployment.PackageManager): every user's packages, removal
/// for all users, registrations and adds. Throws when Windows refuses.</summary>
public interface IPackageManager
{
    IReadOnlyList<AppPackage> AllUsers();

    /// <summary>Removes the package for every user (Remove-AppxPackage -AllUsers).</summary>
    void Remove(string fullName);

    /// <summary>Registers a package already on the PC for this user (Add-AppxPackage -RegisterByFamilyName).</summary>
    void RegisterByFamily(string family);

    /// <summary>Registers a package from its AppxManifest.xml (Add-AppxPackage -DisableDevelopmentMode -Register).</summary>
    void Register(string manifest);

    /// <summary>Adds a package file (.appx, .msix, .msixbundle).</summary>
    void Add(string file);

    /// <summary>The provisioned apps (Get-AppxProvisionedPackage: every new user gets them).</summary>
    IReadOnlyList<ProvisionedApp> ProvisionedApps();

    /// <summary>Removes a provisioned app (Remove-AppxProvisionedPackage), by its family name.</summary>
    void Deprovision(string family);

    /// <summary>One user's Store apps (by SID, "" = this one), no frameworks, resources or parts of Windows (the Installed
    /// apps list; native only).</summary>
    IReadOnlyList<StoreAppInfo> ForUser(string sid) => [];
}

/// <summary>A provisioned app: its package name (Get-AppxProvisionedPackage's DisplayName) and family.</summary>
public sealed record ProvisionedApp(string DisplayName, string Family);

/// <summary>A capability or feature and its state as the DISM cmdlets name it (Installed / NotPresent…, Enabled /
/// Disabled…).</summary>
public sealed record DismItem(string Name, string State);

/// <summary>A driver package as Get-WindowsDriver names it: Driver = its oemNN.inf, OriginalFileName (the .inf's path in
/// the driver store), ProviderName, ClassName, Version ("31.0.15.5222"), Date.</summary>
public sealed record DriverPackage(string Driver, string OriginalFileName, string ProviderName, string ClassName, string Version, DateTime Date);

/// <summary>DISM on the running Windows (dismapi.dll): Optional features (capabilities) and Windows features. Throws
/// when DISM refuses.</summary>
public interface IDism
{
    IReadOnlyList<DismItem> Capabilities();
    IReadOnlyList<DismItem> Features();

    /// <summary>One capability's state; null when Windows has no such capability.</summary>
    string? CapabilityState(string name);

    string? FeatureState(string name);
    void RemoveCapability(string name);

    /// <summary>Turns it off without restarting (the Run says a restart is due).</summary>
    void DisableFeature(string name);

    /// <summary>The third-party driver packages in the driver store (Get-AkariDriverPackages = Get-WindowsDriver
    /// -Online). Read only.</summary>
    IReadOnlyList<DriverPackage> Drivers() => throw new NotSupportedException("this engine can't read the driver store");

    /// <summary>Enable-AkariFeature: turns it on with the features it needs, no restart; <paramref name="source"/> (a
    /// Windows setup's sources\sxs) = its files from there only, else from Windows Update.</summary>
    void EnableFeature(string name, string? source) => throw new NotSupportedException("this engine can't turn Windows features on");

    /// <summary>Add-AkariCapability: its files come from Windows Update.</summary>
    void AddCapability(string name) => throw new NotSupportedException("this engine can't add capabilities");

    /// <summary>Get-AkariReservedStorage: "Enabled" / "Disabled", null on a Windows without reserved storage.</summary>
    string? ReservedStorage() => throw new NotSupportedException("this engine can't read reserved storage");

    /// <summary>Invoke-AkariDism: dism.exe /English with the arguments (what the DISM API doesn't offer); its exit code.</summary>
    int Exe(params string[] arguments) => throw new NotSupportedException("this engine can't run dism.exe");
}

/// <summary>
/// The engine side of the Remove tab (src/Core/Appx.ps1): Store apps (AppxRemove), Optional features
/// (CapabilityRemove), Windows features (FeatureDisable). No Tweak logic: the Groups' Entries and the legacy removals
/// call it.
/// </summary>
public sealed class AppPackages(IPackageManager packages, IDism dism, IAkariLog log)
{
    /// <summary>$AkariAppxNever: never listed, never removed (Explorer, the taskbar, Start or Settings break).</summary>
    public static IReadOnlyList<string> Never { get; } = ["*CBS*", "Microsoft.Windows.ShellExperienceHost", "Microsoft.Windows.StartMenuExperienceHost", "windows.immersivecontrolpanel"];

    /// <summary>Get-AppxPackage's NonRemovable has no WinRT property: the native app reads it as System-signed, plus
    /// the two Store-signed packages Windows also refuses to remove (checked on Windows 11 26100).</summary>
    public static IReadOnlyList<string> NonRemovableStore { get; } = ["Microsoft.DesktopAppInstaller", "Microsoft.SecHealthUI"];

    public static bool IsNever(string name) => Never.Any(p => DataValues.Like(name, p));

    public IReadOnlyList<AppPackage> All() => packages.AllUsers();

    public IReadOnlyList<StoreAppInfo> ForUser(string sid) => packages.ForUser(sid);

    /// <summary>Get-AkariAppxInstalled: the removable packages' names, sorted, once each.</summary>
    public IReadOnlyList<string> Installed(IReadOnlyList<AppPackage>? list = null) =>
        (list ?? packages.AllUsers())
            .Where(p => !p.IsFramework && !p.IsResource && !p.NonRemovable && !p.IsSystem && !IsNever(p.Name))
            .Select(p => p.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.InvariantCultureIgnoreCase).ToList();

    public bool IsInstalled(string name)
    {
        if (_batch.Value is { } b)
        {
            if (b.Apps.ContainsKey(name)) return true;
            // not there at the read; one removed in this Run is looked up again (another Tweak may ask whether it is back)
            if (b.Apps.Count > 0 || b.Removed.Count > 0)
                if (!b.Removed.Contains(name)) return false;
        }
        return Copies(name).Any();
    }

    private IEnumerable<AppPackage> Copies(string name) => packages.AllUsers().Where(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));

    /// <summary>Remove-AkariAppx: for every user, then its provisioned copy (so a new user doesn't get it back; a
    /// copy DISM won't remove is only logged).</summary>
    public void Remove(string name)
    {
        if (IsNever(name)) throw new InvalidOperationException($"{name} is needed by Windows and is never removed");
        var batch = _batch.Value;
        var read = true;
        if (batch is not null && batch.Apps.Remove(name, out var copies))
        {
            batch.Removed.Add(name);
            try
            {
                foreach (var p in copies) packages.Remove(p.FullName);
                read = false;
            }
            catch (Exception)
            {
                // the Run's list may be older than the PC (gone with another app, updated): read it again
            }
        }
        if (read)
            foreach (var p in Copies(name)) packages.Remove(p.FullName);
        // in a Run of several: all the provisioned copies in one go
        if (batch?.Provisioned is { } later) later.Add(name);
        else RemoveProvisioned([name]);
    }

    private void RemoveProvisioned(IReadOnlyCollection<string> names)
    {
        try
        {
            foreach (var p in packages.ProvisionedApps().Where(p => names.Contains(p.DisplayName, StringComparer.OrdinalIgnoreCase)))
                try { packages.Deprovision(p.Family); }
                catch (Exception e) { log.Write($"{p.DisplayName}: its provisioned copy stays ({e.Message})"); }
        }
        catch (Exception e) { log.Write($"{string.Join(", ", names)}: their provisioned copies stay ({e.Message})"); }
    }

    // ---- a Run's reads (src/Core/Appx.ps1's $AkariAppBatch): while the Runner removes several Entries, what is on the PC
    // is read once. The batch is the Run's own thread's: a page reading the apps meanwhile sees the PC.

    private sealed class Batch
    {
        public Dictionary<string, List<AppPackage>> Apps { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Removed { get; } = new(StringComparer.OrdinalIgnoreCase);
        // removed packages whose provisioned copies go together; null = no batch of Store apps
        public List<string>? Provisioned { get; set; }
        public HashSet<string> Capabilities { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> CapabilityNames { get; set; } = [];
        public HashSet<string> CapabilitiesOff { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Features { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string> FeatureNames { get; set; } = [];
        // null = the features that are on haven't been read yet
        public HashSet<string>? FeaturesOff { get; set; }
    }

    private readonly ThreadLocal<Batch?> _batch = new();

    /// <summary>Start-AkariAppBatch: the Store apps, Optional features and Windows features a Run removes (a kind with
    /// fewer than two has nothing to batch: empty).</summary>
    public void StartBatch(IReadOnlyList<string> apps, IReadOnlyList<string> capabilities, IReadOnlyList<string> features)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var b = new Batch { CapabilityNames = [.. capabilities], FeatureNames = [.. features] };
        if (apps.Count > 0)
        {
            b.Provisioned = [];
            try
            {
                foreach (var p in packages.AllUsers())
                {
                    if (!b.Apps.TryGetValue(p.Name, out var list)) b.Apps[p.Name] = list = [];
                    list.Add(p);
                }
            }
            catch (Exception) { b.Apps.Clear(); }
        }
        if (capabilities.Count > 0)
            try { b.Capabilities.UnionWith(InstalledCapabilities()); }
            catch (Exception) { b.Capabilities.Clear(); }
        _batch.Value = b;
        BatchTime("Read what is on the PC", clock);
    }

    /// <summary>Complete-AkariAppxBatch: the provisioned copies of the packages removed so far, in one read.</summary>
    public void CompleteAppBatch()
    {
        if (_batch.Value?.Provisioned is not { Count: > 0 } names) return;
        var all = names.ToList();
        names.Clear();
        RemoveProvisioned(all);
    }

    public void StopBatch()
    {
        try { CompleteAppBatch(); }
        finally { _batch.Value = null; }
    }

    // a batch's own step, to akari.log only (it is nobody's Outcome)
    private void BatchTime(string what, System.Diagnostics.Stopwatch clock) =>
        log.WriteFile(string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{what}: {clock.Elapsed.TotalSeconds:0.0} s"));

    // every Optional feature of the batch in one DISM call; those gone afterwards are done, the others go one by one with
    // their own error. Once per Run.
    private void RemoveBatchCapabilities(Batch b)
    {
        var names = b.CapabilityNames.Where(b.Capabilities.Contains).ToList();
        b.CapabilityNames = [];
        if (names.Count < 2) return;
        log.Write($"Removing {names.Count} optional features");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var code = dism.Exe(["/Online", "/Remove-Capability", .. names.Select(n => $"/CapabilityName:{n}"), "/NoRestart", "/Quiet"]);
            var on = InstalledCapabilities();
            // an empty list is a read that failed: some capabilities always stay
            if (on.Count > 0) b.CapabilitiesOff.UnionWith(names.Except(on, StringComparer.OrdinalIgnoreCase));
            BatchTime($"Optional features in one DISM call: {b.CapabilitiesOff.Count} of {names.Count} removed (exit code {code})", clock);
        }
        catch (Exception e) { log.Write($"Optional features in one call: {e.Message}"); }
    }

    // read when the batch's first feature comes up (the capabilities removed before it may have taken some along)
    private void ReadBatchFeatures(Batch b)
    {
        if (b.FeatureNames.Count == 0 || b.FeaturesOff is not null) return;
        b.FeaturesOff = new(StringComparer.OrdinalIgnoreCase);
        try { b.Features.UnionWith(EnabledFeatures()); }
        catch (Exception) { b.Features.Clear(); }
    }

    private void DisableBatchFeatures(Batch b)
    {
        var names = b.FeatureNames.Where(b.Features.Contains).ToList();
        b.FeatureNames = [];
        if (names.Count < 2) return;
        log.Write($"Turning off {names.Count} Windows features");
        var clock = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            var code = dism.Exe(["/Online", "/Disable-Feature", .. names.Select(n => $"/FeatureName:{n}"), "/NoRestart", "/Quiet"]);
            var on = EnabledFeatures();
            if (on.Count > 0) b.FeaturesOff!.UnionWith(names.Except(on, StringComparer.OrdinalIgnoreCase));
            BatchTime($"Windows features in one DISM call: {b.FeaturesOff!.Count} of {names.Count} off (exit code {code})", clock);
        }
        catch (Exception e) { log.Write($"Windows features in one call: {e.Message}"); }
    }

    public IReadOnlyList<string> InstalledCapabilities() => Names(dism.Capabilities(), "Installed");
    public IReadOnlyList<string> EnabledFeatures() => Names(dism.Features(), "Enabled");
    public bool CapabilityInstalled(string name) => _batch.Value?.Capabilities.Contains(name) == true || string.Equals(dism.CapabilityState(name), "Installed", StringComparison.OrdinalIgnoreCase);
    public bool FeatureEnabled(string name)
    {
        if (_batch.Value is { } b)
        {
            ReadBatchFeatures(b);
            if (b.Features.Contains(name)) return true;
        }
        return string.Equals(dism.FeatureState(name), "Enabled", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Add-AppxPackage: a package file installed for the user (the NVIDIA Control Panel).</summary>
    public void Add(string file) => packages.Add(file);

    /// <summary>Remove-AkariCapability: in a Run of several, the first one takes them all in one DISM call; one that
    /// fails because it went with another counts as done.</summary>
    public void RemoveCapability(string name)
    {
        var b = _batch.Value;
        var read = b?.Capabilities.Contains(name) == true;
        if (read)
        {
            if (b!.CapabilityNames.Count > 0) RemoveBatchCapabilities(b);
            b.Capabilities.Remove(name);
            if (b.CapabilitiesOff.Contains(name)) return;
        }
        try { dism.RemoveCapability(name); }
        catch (Exception) when (read && !CapabilityInstalled(name)) { }
    }

    /// <summary>Disable-AkariFeature, as <see cref="RemoveCapability"/>.</summary>
    public void DisableFeature(string name)
    {
        var b = _batch.Value;
        var read = b?.Features.Contains(name) == true;
        if (read)
        {
            if (b!.FeatureNames.Count > 0) DisableBatchFeatures(b);
            b.Features.Remove(name);
            if (b.FeaturesOff!.Contains(name)) return;
        }
        try { dism.DisableFeature(name); }
        // Windows no longer knows the feature (0x800F080C), or it is off already: gone with another one
        catch (Exception e) when (read && (e is DismException { Code: DismException.UnknownFeature } || !FeatureEnabled(name))) { }
    }


    /// <summary>Get-AkariFeatureState / Get-AkariCapabilityState: the state as DISM names it, null when this Windows
    /// has none.</summary>
    public string? FeatureState(string name) => dism.FeatureState(name);
    public string? CapabilityState(string name) => dism.CapabilityState(name);
    public void EnableFeature(string name, string? source) => dism.EnableFeature(name, source);
    public void AddCapability(string name) => dism.AddCapability(name);

    /// <summary>Find-AkariWindowsSource: the first &lt;root&gt;\sources\sxs (a mounted Windows ISO or a setup USB stick),
    /// null when none has one.</summary>
    public static string? WindowsSource(IEnumerable<string> roots) =>
        roots.Select(r => Path.Combine(r, "sources", "sxs")).FirstOrDefault(Directory.Exists);

    private static List<string> Names(IEnumerable<DismItem> items, string state) =>
        items.Where(i => string.Equals(i.State, state, StringComparison.OrdinalIgnoreCase))
            .Select(i => i.Name).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.InvariantCultureIgnoreCase).ToList();

    private static readonly string[] LogoSizes = ["targetsize-48_altform-unplated", "targetsize-32_altform-unplated", "targetsize-48", "targetsize-32", "scale-200", "scale-100"];

    /// <summary>Get-AkariAppxLogos: package name → its app list logo file (the first app's Square44x44Logo, else the
    /// package Logo; an unplated 48 / 32 px file first). Packages with no readable logo are left out; never throws.</summary>
    public static Dictionary<string, string> Logos(IEnumerable<AppPackage> list)
    {
        var logos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in list)
        {
            try
            {
                if (string.IsNullOrEmpty(p.InstallLocation) || logos.ContainsKey(p.Name)) continue;
                var m = XDocument.Load(Path.Combine(p.InstallLocation, "AppxManifest.xml")).Root!;
                IEnumerable<XElement> Kids(IEnumerable<XElement> e, string n) => e.Elements().Where(x => x.Name.LocalName == n);
                var bases = Kids(Kids(Kids([m], "Applications"), "Application"), "VisualElements")
                    .Select(v => (string?)v.Attribute("Square44x44Logo") ?? v.Elements().FirstOrDefault(x => x.Name.LocalName == "Square44x44Logo")?.Value)
                    .Concat(Kids(Kids([m], "Properties"), "Logo").Select(l => l.Value))
                    .Where(b => !string.IsNullOrEmpty(b));
                foreach (var b in bases)
                {
                    var file = Path.Combine(p.InstallLocation, b!);
                    var dir = Path.GetDirectoryName(file)!;
                    if (!Directory.Exists(dir)) continue;
                    var stem = Path.GetFileNameWithoutExtension(file);
                    var found = LogoSizes.Select(q => Path.Combine(dir, $"{stem}.{q}.png")).FirstOrDefault(File.Exists);
                    if (found is null && File.Exists(file)) found = file;
                    found ??= Directory.GetFiles(dir, $"{stem}.*.png").FirstOrDefault();
                    if (found is not null) { logos[p.Name] = found; break; }
                }
            }
            catch (Exception) { }
        }
        return logos;
    }
}
