using AkariOS.App.ViewModels;
using AkariOS.Core.Apps;
using AkariOS.Core.Machine;

namespace AkariOS.App.Tests;

/// <summary>Installed apps, Drivers and Disconnected devices, on the test key and fakes: nothing real is removed.</summary>
public sealed class PickListTests : IDisposable
{
    private static readonly string Machine = InstalledApps.Roots[0].Path, User = InstalledApps.Roots[2].Path;
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private AppTest Make() => _h.Make(AppHarness.Fixtures());

    private static InstalledAppsViewModel Apps(AppTest t) => new(t.Engine, t.Work, t.Dialogs, t.Catalogue, t.Activity, t.Shell);
    private static DevicesListViewModel Devices(AppTest t) => new(t.Engine, t.Work, t.Dialogs, t.Catalogue, t.Activity);
    private static DriversListViewModel Drivers(AppTest t) => new(t.Engine, t.Work, t.Dialogs, t.Catalogue, t.Activity, t.Shell, t.Picker);

    private static void App(AppTest t, string root, string name, string extra = "")
    {
        t.Engine.Registry.SetValue($@"{root}\{name}", "DisplayName", name, "String");
        t.Engine.Registry.SetValue($@"{root}\{name}", "UninstallString", $@"C:\{name}\u.exe", "String");
        if (extra.Length > 0) t.Engine.Registry.SetValue($@"{root}\{name}", "QuietUninstallString", extra, "String");
    }

    private static PickRow Row(PickListViewModel vm, string title) => vm.Rows.Single(r => r.Title == title);

    [Fact]
    public void Installed_apps_lists_programs_and_store_apps_with_filters_and_a_search()
    {
        var t = Make();
        App(t, Machine, "Zed");
        App(t, User, "Alpha");
        t.Packages.Store.Add(new StoreAppInfo("Pub.Game", "Pub.Game_1", "Pub.Game_x", "Game", "Pub", "1.0.0.0", ""));
        var vm = Apps(t);
        vm.Show();
        Assert.Equal(["Alpha", "Game", "Zed"], vm.Shown.Select(r => r.Title));
        Assert.Equal(("3 apps", "Uninstall", false), (vm.CountText, vm.ActText, vm.ActCommand.CanExecute(null)));
        vm.Filter = "Store";
        Assert.Equal(["Game"], vm.Shown.Select(r => r.Title));
        Assert.Equal("1 of 3 apps", vm.CountText);
        vm.Filter = "Programs";
        vm.Query = "ze";
        Assert.Equal(["Zed"], vm.Shown.Select(r => r.Title));
        vm.Query = "nothing";
        Assert.Equal("No app matches.", vm.Message);
    }

    [Fact]
    public void Uninstalling_asks_first_then_removes_each_one_after_a_restore_point()
    {
        var t = Make();
        App(t, Machine, "Zed");
        App(t, User, "Alpha", "\"C:\\Alpha\\u.exe\" /S");
        t.Packages.Add("Pub.Game", "Pub.Other");
        t.Packages.Store.Add(new StoreAppInfo("Pub.Game", "Pub.Game_1", "Pub.Game_x", "Game", "Pub", "1.0.0.0", ""));
        var vm = Apps(t);
        vm.Show();
        foreach (var r in vm.Rows) r.IsChecked = true;
        Assert.Equal("Uninstall (3)", vm.ActText);
        // declined: nothing
        t.Dialogs.Answers.Enqueue("Cancel");
        vm.ActCommand.Execute(null);
        Assert.Empty(t.Exe.Lines);
        Assert.Empty(t.User.Started);

        t.Exe.During = _ => { t.Engine.Registry.DeleteKey($@"{Machine}\Zed"); return 0; };
        t.User.During = _ => { t.Engine.Registry.DeleteKey($@"{User}\Alpha"); return 0; };
        t.Dialogs.Answers.Enqueue("Uninstall");
        vm.ActCommand.Execute(null);
        Assert.Contains("Store apps are removed for every user", t.Dialogs.Asked[^1]);
        Assert.Equal([@"C:\Zed\u.exe"], t.Exe.Lines);
        Assert.Equal([@"C:\Alpha\u.exe /S"], t.User.Started);
        Assert.Contains("remove Pub.Game_1.0.0.0_x64__8wekyb3d8bbwe", t.Packages.Calls);
        Assert.Empty(vm.Rows);
        Assert.Single(t.Points.Points);
        Assert.Equal(("No apps found.", 0, "Uninstall"), (vm.Message, vm.SelectedCount, vm.ActText));
    }

    [Fact]
    public void One_that_fails_or_is_not_finished_stays_and_says_so()
    {
        var t = Make();
        App(t, Machine, "Zed");
        App(t, User, "Alpha");
        var vm = Apps(t);
        vm.Show();
        foreach (var r in vm.Rows) r.IsChecked = true;
        t.Exe.During = _ => 7;
        t.Dialogs.Answers.Enqueue("Uninstall");
        vm.ActCommand.Execute(null);
        Assert.Equal(("Failed: its uninstaller ended with code 7", true, true), (Row(vm, "Zed").Line, Row(vm, "Zed").IsError, Row(vm, "Zed").IsIdle));
        Assert.StartsWith("Not finished: ", Row(vm, "Alpha").Line);
        Assert.False(Row(vm, "Alpha").IsError);
        Assert.Equal(2, vm.Rows.Count);
    }

    [Fact]
    public void Refresh_keeps_the_picks_and_drops_what_is_gone()
    {
        var t = Make();
        App(t, Machine, "Zed");
        App(t, Machine, "Alpha");
        var vm = Apps(t);
        vm.Show();
        Row(vm, "Zed").IsChecked = true;
        Row(vm, "Alpha").IsChecked = true;
        t.Engine.Registry.DeleteKey($@"{Machine}\Alpha");
        vm.Refresh();
        Assert.Equal(["Zed"], vm.Rows.Select(r => r.Title));
        Assert.Equal(1, vm.SelectedCount);
        vm.ClearCommand.Execute(null);
        Assert.Equal(0, vm.SelectedCount);
    }

    [Fact]
    public void Disconnected_devices_are_removed_or_say_why_not()
    {
        var t = Make();
        t.Tools.Devices.AddRange([new DeviceInfo(@"USB\A", "Mouse", "Mouse", false, ""), new DeviceInfo(@"USB\B", "Pad", "HIDClass", false, ""), new DeviceInfo(@"USB\C", "Here", "Mouse", true, "")]);
        var vm = Devices(t);
        vm.Show();
        Assert.Equal(["Pad", "Mouse"], vm.Shown.Select(r => r.Title));
        vm.SelectAllCommand.Execute(null);
        Assert.Equal("Remove (2)", vm.ActText);
        t.Tools.Answer = new ExeResult(5, "x\nAccess is denied.");
        t.Dialogs.Answers.Enqueue("Remove");
        vm.ActCommand.Execute(null);
        Assert.Equal([@"device USB\B", @"device USB\A"], t.Tools.Calls);
        Assert.All(vm.Rows, r => Assert.Equal("Failed: Access is denied.", r.Line));
        t.Tools.Answer = new ExeResult(0, "");
        Row(vm, "Mouse").IsChecked = true;
        t.Dialogs.Answers.Enqueue("Remove");
        vm.ActCommand.Execute(null);
        Assert.Equal(["Pad"], vm.Rows.Select(r => r.Title));
    }

    [Fact]
    public void Drivers_are_exported_and_deleted_warning_about_critical_ones()
    {
        var t = Make();
        t.Dism.Store.AddRange([new DriverPackage("oem1.inf", @"C:\x\nv.inf", "NVIDIA", "Display", "1.2", new DateTime(2026, 1, 2)),
            new DriverPackage("oem2.inf", @"C:\x\pad.inf", "Pads", "HIDClass", "3", new DateTime(2025, 1, 2))]);
        t.Tools.Devices.Add(new DeviceInfo("PCI", "GeForce", "Display", true, "oem1.inf"));
        var vm = Drivers(t);
        vm.Show();
        Assert.Equal(["GeForce", "pad.inf"], vm.Shown.Select(r => r.Title));
        vm.Filter = "Unused";
        Assert.Equal(["pad.inf"], vm.Shown.Select(r => r.Title));
        vm.Filter = "All";

        // export: no folder picked, then one
        Row(vm, "GeForce").IsChecked = true;
        vm.SecondCommand.Execute(null);
        Assert.Empty(t.Tools.Calls);
        t.Picker.FolderPath = Path.Combine(Path.GetDirectoryName(t.AssetDir)!, "drivers");
        vm.SecondCommand.Execute(null);
        Assert.Equal(["export oem1.inf nv (oem1.inf)"], t.Tools.Calls);
        Assert.StartsWith("Exported to ", Row(vm, "GeForce").Line);
        Assert.Empty(t.Points.Points);

        Row(vm, "GeForce").IsChecked = true;
        Row(vm, "pad.inf").IsChecked = true;
        t.Dialogs.Answers.Enqueue("Delete");
        vm.ActCommand.Execute(null);
        Assert.Contains("Windows may not start", t.Dialogs.Asked[^1]);
        Assert.Equal(["uninstall oem1.inf", "remove oem2.inf"], t.Tools.Calls.Skip(1));
        Assert.Empty(vm.Rows);
        Assert.Single(t.Points.Points);
    }

    [Fact]
    public void A_list_that_cannot_be_read_says_why()
    {
        var t = Make();
        t.Dism.StoreError = new InvalidOperationException("no DISM");
        var vm = Drivers(t);
        vm.Show();
        Assert.Equal(("Couldn't read the drivers: no DISM", 0), (vm.Message, vm.Rows.Count));
    }

    [Fact]
    public void The_lists_are_on_their_pages()
    {
        var t = _h.Make();
        var page = new CataloguePageViewModel(t.Catalogue, t.ServiceList, t.TaskList, new NoNav(), drivers: Drivers(t), devices: Devices(t));
        page.OnNavigatedTo(new CatalogueQuery("Catalogue:Tools/Drivers"));
        // the list sits under the page's last section
        Assert.IsType<DriversListViewModel>(page.Groups.Last().Pick);
        page.OnNavigatedTo(new CatalogueQuery("Catalogue:Tools/Cleanup"));
        Assert.IsType<DevicesListViewModel>(page.Groups.Last().Pick);
        page.OnNavigatedTo(new CatalogueQuery("Catalogue:Optimize/Gaming"));
        Assert.DoesNotContain(page.Groups, g => g.HasPick);

        var d = t.Downloads;
        d.OnNavigatedTo(DownloadsViewModel.InstalledSection);
        Assert.Equal((true, false, false), (d.IsInstalledApps, d.IsWindows, d.IsExternal));
    }

    private sealed class NoNav : Shell.IShellNavigator
    {
        public void Open(string key) { }
    }
}
