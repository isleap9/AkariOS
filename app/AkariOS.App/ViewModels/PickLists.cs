using System.Globalization;
using AkariOS.App.Shell;
using AkariOS.Core;
using AkariOS.Core.Apps;
using AkariOS.Core.Machine;
using AkariOS.Framework.Services;


namespace AkariOS.App.ViewModels;

/// <summary>Downloads › Installed apps: every program and Store app of this PC, uninstalled after asking.</summary>
public sealed class InstalledAppsViewModel(Engine engine, IBackground background, IDialogService dialogs, CatalogueViewModel catalogue, ActivityLog activity, ShellState shell)
    : PickListViewModel(background, catalogue)
{
    public override string Heading => "";
    public override string SearchHint => "Search installed apps";
    protected override string Noun => "app";
    protected override string Verb => "Uninstall";
    public override IReadOnlyList<ChoiceItem> FilterChoices { get; } = [new("All", "All"), new("Programs", "Programs"), new("Store apps", "Store")];

    protected override bool InFilter(PickRow row, string filter) => filter == "All" || ((InstalledApp)row.Model).IsStore == (filter == "Store");

    protected override IReadOnlyList<PickRow> ReadRows()
    {
        IReadOnlyList<InstalledApp> store = [];
        if (engine.Services.Apps is { } apps)
        {
            try { store = InstalledApps.StoreApps(apps.ForUser(engine.Services.UserSid ?? "")); }
            catch (Exception e) { engine.Log.Write($"Warning: the Store apps could not be read ({e.Message})"); }
        }
        return [.. InstalledApps.Programs(engine.Registry).Concat(store).OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).Select(a => new PickRow
        {
            Key = a.Key, Title = a.Name, Badge = a.IsStore ? "Store" : "", Glyph = "", IconFile = a.IconFile, Model = a,
            Detail = string.Join("  ·  ", new[] { a.Publisher, a.Version, InstalledApps.SizeText(a.SizeKb) }.Where(t => t.Length > 0)),
        })];
    }

    protected override async Task ActAsync(IReadOnlyList<PickRow> rows)
    {
        var apps = rows.Select(r => (InstalledApp)r.Model).ToList();
        var text = $"This can't be undone; an app may take its settings with it.\n{Names(rows)}";
        if (apps.Any(a => a.IsStore)) text += "\nStore apps are removed for every user of this PC.";
        if (apps.Any(a => !a.IsStore && !a.Quiet && a.ProductCode.Length == 0)) text += "\nSome open their own uninstaller: finish it there. The next one starts after it.";
        if (!await dialogs.ConfirmAsync($"Uninstall {Plural(rows.Count)}?", text, "Uninstall")) return;
        foreach (var row in rows)
        {
            var app = (InstalledApp)row.Model;
            Queue(row, "uninstall", restore: true,
                () =>
                {
                    var r = InstalledApps.Remove(app, engine.Registry, engine.Services.Apps, engine.Services.Exe, engine.Services.UserProcess, engine.Services.Sleep);
                    engine.Log.Write(r.Kind switch
                    {
                        UninstallKind.Done => $"Uninstalled: {app.Name}",
                        UninstallKind.Pending => $"Not finished: {app.Name} ({r.Message})",
                        _ => $"Failed: {app.Name}: {r.Message}",
                    });
                    return r;
                },
                r =>
                {
                    if (r.Kind == UninstallKind.Done)
                    {
                        activity.Add($"Uninstalled \"{app.Name}\"", "Downloads", 1, "Installed apps");
                        shell.Toast($"{app.Name} is uninstalled", r.Restart ? "Restart Windows to finish." : "");
                        return true;
                    }
                    row.Rest(r.Kind == UninstallKind.Pending ? $"Not finished: {r.Message}" : $"Failed: {r.Message}", r.Kind == UninstallKind.Failed);
                    return false;
                });
        }
    }
}

/// <summary>Optimize › Tools › Drivers: the driver packages in the driver store, exported or deleted.</summary>
public sealed class DriversListViewModel(Engine engine, IBackground background, IDialogService dialogs, CatalogueViewModel catalogue, ActivityLog activity,
    ShellState shell, IFilePicker picker) : PickListViewModel(background, catalogue)
{
    public override string Heading => "Installed drivers";
    public override string SearchHint => "Search drivers";
    protected override string Noun => "driver";
    protected override string Verb => "Delete";
    protected override string SecondVerb => "Export";
    public override IReadOnlyList<ChoiceItem> FilterChoices { get; } = [new("All", "All"), new("In use", "Used"), new("Not in use", "Unused")];

    protected override bool InFilter(PickRow row, string filter) => filter == "All" || ((DriverEntry)row.Model).Devices.Count > 0 == (filter == "Used");

    private static IPnpUtil Tool(Engine e) => TweakServices.Need(e.Services.PnpUtil, "pnputil");

    protected override IReadOnlyList<PickRow> ReadRows()
    {
        IReadOnlyList<DeviceInfo> devices = [];
        if (engine.Services.Devices is { } d)
        {
            try { devices = d.All(); }
            catch (Exception e) { engine.Log.Write($"Warning: the devices could not be read ({e.Message})"); }
        }
        return [.. DeviceLists.Drivers(TweakServices.Need(engine.Services.Dism, "driver store").Drivers(), devices).Select(e => new PickRow
        {
            Key = e.Package.Driver, Title = e.Name, Badge = e.Package.ClassName, Glyph = "", Model = e,
            Detail = string.Join("  ·  ", new[]
            {
                e.Package.ProviderName, e.Package.Version, e.Package.Date > DateTime.MinValue ? e.Package.Date.ToString("d", CultureInfo.CurrentCulture) : "",
                e.Devices.Count switch { 0 => "not in use now", 1 => "", var n => $"{n} devices" },
            }.Where(t => t.Length > 0)),
            Extra = $"{e.Package.Driver}  {Path.GetFileName(e.Package.OriginalFileName)}",
        })];
    }

    protected override async Task ActAsync(IReadOnlyList<PickRow> rows)
    {
        var drivers = rows.Select(r => (DriverEntry)r.Model).ToList();
        var text = $"Each is taken off the devices that use it and deleted from the driver store. Only installing the driver again brings it back.\n{Names(rows)}";
        if (drivers.Any(d => d.IsCritical && d.Devices.Count > 0))
            text += "\nSome drive the graphics card, the network, storage or USB of this PC: a device left without its driver can stop working, and Windows may not start. Export them first.";
        if (!await dialogs.ConfirmAsync($"Delete {Plural(rows.Count)}?", text, "Delete")) return;
        foreach (var row in rows)
        {
            var driver = (DriverEntry)row.Model;
            // in use: taken off its devices first; never /force, so Windows can still refuse
            Run(row, "delete", restore: true, () => driver.Devices.Count > 0 ? Tool(engine).UninstallDriver(driver.Package.Driver) : Tool(engine).RemoveDriver(driver.Package.Driver), r =>
            {
                activity.Add($"Deleted driver \"{row.Title}\"", "Optimize", 1, "Drivers");
                if (r.ExitCode == 3010) shell.Toast("Driver deleted", "Restart Windows to finish.", InfoBarSeverity.Informational);
                return true;
            });
        }
    }

    protected override async Task SecondAsync(IReadOnlyList<PickRow> rows)
    {
        if (await picker.FolderAsync() is not { } folder) return;
        foreach (var row in rows)
        {
            var driver = (DriverEntry)row.Model;
            var target = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(driver.Package.OriginalFileName)} ({driver.Package.Driver})");
            Run(row, "export", restore: false, () =>
            {
                Directory.CreateDirectory(target);
                return Tool(engine).ExportDriver(driver.Package.Driver, target);
            }, _ =>
            {
                row.Rest($"Exported to {target}");
                return false;
            });
        }
    }

    // pnputil's answer: worked, or its reason on the row and in the log
    private void Run(PickRow row, string verb, bool restore, Func<ExeResult> work, Func<ExeResult, bool> done) => Queue(row, verb, restore, work, r =>
    {
        if (DeviceLists.Worked(r.ExitCode)) return done(r);
        var why = DeviceLists.Reason(r);
        engine.Log.Write($"Failed: {row.Title}: {verb}: {why}");
        row.Rest($"Failed: {why}", error: true);
        return false;
    });
}

/// <summary>Optimize › Tools › Cleanup: devices Windows remembers that aren't connected, removed.</summary>
public sealed class DevicesListViewModel(Engine engine, IBackground background, IDialogService dialogs, CatalogueViewModel catalogue, ActivityLog activity)
    : PickListViewModel(background, catalogue)
{
    public override string Heading => "Disconnected devices";
    public override string SearchHint => "Search devices";
    protected override string Noun => "device";
    protected override string Verb => "Remove";
    public override bool CanSelectAll => true;

    protected override IReadOnlyList<PickRow> ReadRows() =>
        [.. DeviceLists.Ghosts(TweakServices.Need(engine.Services.Devices, "devices").All()).Select(d => new PickRow
        {
            Key = d.InstanceId, Title = d.Name, Badge = d.ClassName, Glyph = "", Extra = d.InstanceId, Model = d,
        })];

    protected override async Task ActAsync(IReadOnlyList<PickRow> rows)
    {
        if (!await dialogs.ConfirmAsync($"Remove {Plural(rows.Count)}?",
                $"Windows forgets them and sets one up again when it is connected. What was set for it, such as a drive letter, a COM port or a sound device's options, is lost.\n{Names(rows)}", "Remove")) return;
        foreach (var row in rows)
            Queue(row, "remove", restore: true, () => TweakServices.Need(engine.Services.PnpUtil, "pnputil").RemoveDevice(row.Key), r =>
            {
                if (DeviceLists.Worked(r.ExitCode))
                {
                    activity.Add($"Removed device \"{row.Title}\"", "Optimize", 1, "Cleanup");
                    return true;
                }
                var why = DeviceLists.Reason(r);
                engine.Log.Write($"Failed: {row.Title}: remove: {why}");
                row.Rest($"Failed: {why}", error: true);
                return false;
            });
    }
}
