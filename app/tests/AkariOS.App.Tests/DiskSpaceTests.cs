using AkariOS.App.ViewModels;

namespace AkariOS.App.Tests;

/// <summary>Optimize › Tools › Cleanup's storage view on a folder the test makes.</summary>
public sealed class DiskSpaceTests : IDisposable
{
    private readonly AppHarness _h = new();

    public void Dispose() => _h.Dispose();

    private string Drive()
    {
        var root = Path.Combine(_h.Dir, "drive");
        Directory.CreateDirectory(Path.Combine(root, "Games"));
        File.WriteAllBytes(Path.Combine(root, "Games", "big.pak"), new byte[3000]);
        File.WriteAllBytes(Path.Combine(root, "top.bin"), new byte[1000]);
        return root;
    }

    [Fact]
    public void A_scan_lists_the_biggest_folders_and_files_and_opens_them_in_Explorer()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var root = Drive();
        var vm = new DiskSpaceViewModel(t.Engine, t.Work, t.Open, () => [root]);
        vm.Show();
        Assert.Equal(root, vm.Drive);
        vm.ScanCommand.Execute(null);
        Assert.False(vm.IsScanning);
        Assert.Equal(["Games 75 %"], vm.Folders.Select(f => $"{f.Name} {f.Share}"));
        Assert.Equal(["big.pak", "top.bin"], vm.Files.Select(f => f.Name));
        Assert.Contains("2 files", vm.Status);
        vm.Folders[0].OpenCommand.Execute(null);
        vm.Files[1].OpenCommand.Execute(null);
        Assert.Equal([Path.Combine(root, "Games"), root], t.Open.Opened);
    }

    [Fact]
    public void While_it_scans_it_can_be_stopped_not_started_again()
    {
        var t = _h.Make(AppHarness.Fixtures());
        var root = Drive();
        var vm = new DiskSpaceViewModel(t.Engine, t.Work, t.Open, () => [root]);
        vm.Show();
        t.Work.Hold = true;
        vm.ScanCommand.Execute(null);
        Assert.True(vm.IsScanning);
        Assert.False(vm.ScanCommand.CanExecute(null));
        vm.StopCommand.Execute(null);
        t.Work.Release();
        Assert.False(vm.IsScanning);
        Assert.StartsWith("Stopped", vm.Status);
    }

    [Fact]
    public void It_is_on_the_Cleanup_page()
    {
        var t = _h.Make();
        var vm = new DiskSpaceViewModel(t.Engine, t.Work, t.Open, () => []);
        var page = new CataloguePageViewModel(t.Catalogue, t.ServiceList, t.TaskList, new NoNav(), disk: vm);
        page.OnNavigatedTo(new CatalogueQuery("Catalogue:Tools/Cleanup"));
        Assert.Same(vm, page.Groups.Single().Disk);
        page.OnNavigatedTo(new CatalogueQuery("Catalogue:Tools/Drivers"));
        Assert.Null(page.Groups.Single().Disk);
    }

    private sealed class NoNav : Shell.IShellNavigator
    {
        public void Open(string key) { }
    }
}
