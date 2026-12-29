using AkariOS.Core.Apps;
using AkariOS.Core.Machine;
using AkariOS.Core.Registry;

namespace AkariOS.Core.Tests;

/// <summary>The Uninstaller's list and removals on a test key; nothing is run.</summary>
public sealed class InstalledAppsTests : IDisposable
{
    private const string Code = "{11111111-2222-3333-4444-555555555555}";
    private static readonly string Machine = InstalledApps.Roots[0].Path, Machine32 = InstalledApps.Roots[1].Path, User = InstalledApps.Roots[2].Path;
    private readonly TestKey _key = new();
    private readonly RegistryEngine _reg;

    public InstalledAppsTests() => _reg = new RegistryEngine(_key.Paths);

    public void Dispose() => _key.Dispose();

    private sealed class Runs : IExe, IUserProcess
    {
        public List<string> Calls { get; } = [];
        public Func<int> During { get; set; } = () => 0;
        public ExeResult Run(string path, string arguments, bool wait = true, bool capture = true) { Calls.Add($"admin {path} {arguments}".Trim()); return new(During(), ""); }
        public int Run(string file, string arguments) { Calls.Add($"user {file} {arguments}".Trim()); return During(); }
    }

    private void Add(string root, string key, params (string Name, object Value)[] values)
    {
        foreach (var (n, v) in values) _reg.SetValue($@"{root}\{key}", n, v, v is uint ? "DWord" : "String");
    }

    private void App(string root, string key, string name, string uninstall, params (string, object)[] more) =>
        Add(root, key, [("DisplayName", name), ("UninstallString", uninstall), .. more]);

    [Fact]
    public void Lists_what_can_be_uninstalled()
    {
        App(Machine, "One", "One", @"C:\One\u.exe", ("Publisher", "Pub"), ("DisplayVersion", "1.2"), ("EstimatedSize", 2048u), ("DisplayIcon", "\"C:\\One\\one.exe\",0"));
        App(Machine32, "Same", "One", @"C:\One\u.exe", ("Publisher", "Pub"), ("DisplayVersion", "1.2"));
        App(Machine32, "Two", "Two", @"C:\Two\u.exe");
        App(User, "Mine", "Mine", @"C:\Mine\u.exe", ("QuietUninstallString", "\"C:\\Mine\\u.exe\" /S"));
        Add(Machine, Code, ("DisplayName", "Msi"), ("WindowsInstaller", 1u), ("UninstallString", $"MsiExec.exe /I{Code}"));
        // not offered
        App(Machine, "Part", "Component", "x", ("SystemComponent", 1u));
        App(Machine, "Fixed", "Fixed", "x", ("NoRemove", 1u));
        App(Machine, "KB1", "Update", "x", ("ParentKeyName", "One"));
        App(Machine, "KB2", "Hotfix", "x", ("ReleaseType", "Hotfix"));
        Add(Machine, "None", ("DisplayName", "No command"));
        Add(Machine, "NoName", ("UninstallString", "x"));
        App(Machine, "{0A7FCC6D-64EC-4705-8CD8-361EF14DE846}_is1", "AkariOS", "x");

        var list = InstalledApps.Programs(_reg);
        Assert.Equal(["Mine", "Msi", "One", "Two"], list.Select(a => a.Name).Order());
        var one = list.Single(a => a.Name == "One");
        Assert.Equal(("Pub", "1.2", @"C:\One\one.exe", 2048L, false, false), (one.Publisher, one.Version, one.IconFile, one.SizeKb, one.PerUser, one.Quiet));
        Assert.Equal(($@"{User}\Mine", true, true), (list.Single(a => a.Name == "Mine").Key, list.Single(a => a.Name == "Mine").PerUser, list.Single(a => a.Name == "Mine").Quiet));
        Assert.Equal(Code, list.Single(a => a.Name == "Msi").ProductCode);
    }

    [Theory]
    [InlineData(@"""C:\My App\u.exe"" /S /x=1", @"C:\My App\u.exe", "/S /x=1")]
    [InlineData(@"C:\My App\u.exe --uninstall", @"C:\My App\u.exe", "--uninstall")]
    [InlineData(@"rundll32.exe dfshim.dll,X a, b", "rundll32.exe", "dfshim.dll,X a, b")]
    [InlineData("tool -x", "tool", "-x")]
    [InlineData("tool", "tool", "")]
    public void Splits_a_command(string command, string file, string arguments) => Assert.Equal((file, arguments), InstalledApps.Split(command));

    [Theory]
    [InlineData($"MsiExec.exe /I{Code}", Code)]
    [InlineData($"\"C:\\Windows\\System32\\msiexec.exe\" /x {Code} /Installed", Code)]
    [InlineData($"C:\\App\\u.exe {Code}", "")]
    [InlineData("msiexec /x a.msi", "")]
    public void Finds_an_msis_code(string command, string code) => Assert.Equal(code, InstalledApps.MsiCode(command));

    [Theory]
    [InlineData("\"C:\\A\\a.exe\",-101", @"C:\A\a.exe")]
    [InlineData(@"C:\A, B\a.ico", @"C:\A, B\a.ico")]
    [InlineData("", null)]
    public void Finds_the_icon(string icon, string? file) => Assert.Equal(file, InstalledApps.IconPath(icon));

    private InstalledApp Get(string name) => InstalledApps.Programs(_reg).Single(a => a.Name == name);

    private UninstallResult Remove(InstalledApp a, Runs runs, List<TimeSpan>? slept = null) =>
        InstalledApps.Remove(a, _reg, null, runs, runs, t => slept?.Add(t), tries: 3);

    [Fact]
    public void A_program_is_gone_when_its_key_is()
    {
        App(Machine, "One", "One", @"C:\One\u.exe /a");
        var runs = new Runs();
        // gone only after its uninstaller has handed over to a copy of itself
        var slept = 0;
        var r = InstalledApps.Remove(Get("One"), _reg, null, runs, runs, _ => { if (++slept == 2) _reg.DeleteKey($@"{Machine}\One"); }, tries: 5);
        Assert.Equal((UninstallKind.Done, 2), (r.Kind, slept));
        Assert.Equal([@"admin C:\One\u.exe /a"], runs.Calls);
    }

    [Fact]
    public void A_per_user_one_runs_as_the_user_and_an_msi_silently()
    {
        App(User, "Mine", "Mine", @"C:\Mine\u.exe", ("QuietUninstallString", "\"C:\\Mine\\u.exe\" /S"));
        Add(Machine, Code, ("DisplayName", "Msi"), ("WindowsInstaller", 1u), ("UninstallString", $"MsiExec.exe /I{Code}"));
        var runs = new Runs();
        runs.During = () => { _reg.DeleteKey($@"{User}\Mine"); return 0; };
        Assert.Equal(UninstallKind.Done, Remove(Get("Mine"), runs).Kind);
        runs.During = () => { _reg.DeleteKey($@"{Machine}\{Code}"); return 3010; };
        Assert.Equal(new UninstallResult(UninstallKind.Done, "", true), Remove(Get("Msi"), runs));
        Assert.Equal([@"user C:\Mine\u.exe /S", $"admin msiexec.exe /x {Code} /qn /norestart"], runs.Calls);
    }

    [Theory]
    [InlineData(0, UninstallKind.Pending, "still listed", 3)]
    [InlineData(3010, UninstallKind.Pending, "restart Windows", 3)]
    [InlineData(1602, UninstallKind.Failed, "cancelled", 0)]
    [InlineData(1618, UninstallKind.Failed, "another installation", 0)]
    [InlineData(7, UninstallKind.Failed, "code 7", 0)]
    public void Still_listed_is_said(int code, UninstallKind kind, string text, int waits)
    {
        App(Machine, "One", "One", "u.exe");
        var slept = new List<TimeSpan>();
        var r = Remove(Get("One"), new Runs { During = () => code }, slept);
        Assert.Equal((kind, waits), (r.Kind, slept.Count));
        Assert.Contains(text, r.Message);
    }

    [Fact]
    public void One_that_does_not_start_fails_with_why()
    {
        App(Machine, "One", "One", "u.exe");
        var r = Remove(Get("One"), new Runs { During = () => throw new System.ComponentModel.Win32Exception("no such file") });
        Assert.Equal(new UninstallResult(UninstallKind.Failed, "no such file"), r);
    }

    [Fact]
    public void Store_apps_leave_out_what_windows_needs()
    {
        StoreAppInfo S(string name, string display) => new(name, $"{name}_1", $"{name}_x", display, "Pub", "1.0.0.0", "");
        var list = InstalledApps.StoreApps([S("Microsoft.SecHealthUI", "Security"), S("windows.immersivecontrolpanel", "Settings"), S("Pub.Game", "Game"), S("Pub.Tool", "ms-resource:x")]);
        Assert.Equal(["Game", "Tool"], list.Select(a => a.Name));
        Assert.All(list, a => Assert.True(a.IsStore));
    }

    // ---- devices and drivers

    private static DriverPackage Driver(string inf, string original, string cls) => new(inf, $@"C:\Windows\x\{original}", "Prov", cls, "1.0", new DateTime(2026, 1, 2));

    [Fact]
    public void Disconnected_devices_are_hardware_only()
    {
        DeviceInfo D(string id, string name, string cls, bool present) => new(id, name, cls, present, "");
        var list = DeviceLists.Ghosts([D(@"USB\1", "Mouse", "Mouse", false), D(@"USB\2", "Here", "Mouse", true), D(@"SWD\1", "Soft", "System", false),
            D(@"ROOT\1", "Root", "System", false), D(@"STORAGE\VolumeSnapshot\1", "Copy", "VolumeSnapshot", false), D(@"HID\1", "Alpha", "HIDClass", false)]);
        Assert.Equal(["Alpha", "Mouse"], list.Select(d => d.Name));
    }

    [Fact]
    public void Drivers_are_named_after_the_connected_devices_that_use_them()
    {
        DeviceInfo[] devices = [new("1", "GPU", "Display", true, "OEM1.inf"), new("2", "GPU", "Display", true, "oem1.inf"), new("3", "Old GPU", "Display", false, "oem2.inf")];
        var list = DeviceLists.Drivers([Driver("oem2.inf", "nv_old.inf", "Display"), Driver("oem1.inf", "nv.inf", "Display"), Driver("oem3.inf", "a.inf", "Bluetooth")], devices);
        Assert.Equal(["a.inf:0:False", "GPU:1:True", "nv_old.inf:0:True"], list.Select(d => $"{d.Name}:{d.Devices.Count}:{d.IsCritical}"));
    }

    [Fact]
    public void Pnputils_reason_is_its_last_line()
    {
        Assert.Equal("Failed to delete: in use.", DeviceLists.Reason(new(2, "PnP Utility\r\n\r\nFailed to delete: in use.\r\n")));
        Assert.Equal("pnputil ended with code 5", DeviceLists.Reason(new(5, "")));
        Assert.Equal((true, true, false), (DeviceLists.Worked(0), DeviceLists.Worked(3010), DeviceLists.Worked(259)));
    }

    [Fact]
    public void Nothing_real_can_be_made_in_a_test()
    {
        Assert.Throws<InvalidOperationException>(() => new UserProcess());
        Assert.Throws<InvalidOperationException>(() => new CfgMgrDevices());
    }
}
