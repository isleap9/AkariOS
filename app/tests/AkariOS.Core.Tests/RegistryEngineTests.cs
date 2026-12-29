using AkariOS.Core.Data;
using AkariOS.Core.Registry;
using AkariOS.Core.Catalog;
using AkariOS.Core.Tweaks;
using Microsoft.Win32;

namespace AkariOS.Core.Tests;

public sealed class RegistryEngineTests : IDisposable
{
    private const int Win11 = 26100, Win10 = 19045;
    private readonly TestKey _key = new();
    private readonly FakeTrusted _trusted = new();
    private readonly RegistryEngine _reg;

    public RegistryEngineTests() => _reg = new RegistryEngine(_key.Paths, _trusted);

    public void Dispose() => _key.Dispose();


    private sealed class FakeTrusted : ITrustedInstaller
    {
        public int Runs { get; private set; }
        public void Run(Action work) { Runs++; work(); }
    }

    [Theory]
    [InlineData(@"HKLM:\SOFTWARE\X", "HKLM", @"SOFTWARE\X")]
    [InlineData(@"HKCU:\Software\X\", "HKCU", @"Software\X")]
    [InlineData(@"HKEY_LOCAL_MACHINE\SYSTEM", "HKLM", "SYSTEM")]
    [InlineData(@"Registry::HKEY_USERS\.DEFAULT\Control Panel\Mouse", "HKU", @".DEFAULT\Control Panel\Mouse")]
    [InlineData(@"HKLM:\SOFTWARE\Classes\*\shell", "HKLM", @"SOFTWARE\Classes\*\shell")]
    [InlineData("HKLM:", "HKLM", "")]
    public void Splits_the_path_forms_rows_use(string path, string hive, string sub) =>
        Assert.Equal((hive, sub), RegPath.Split(path));

    [Theory]
    [InlineData(@"C:\Windows")]
    [InlineData(@"HKEY_LOCAL_MACHINE:\SOFTWARE")]
    [InlineData(@"Env:\Path")]
    public void Refuses_other_paths(string path) => Assert.Throws<ArgumentException>(() => RegPath.Split(path));

    [Fact]
    public void Nothing_real_can_be_made_in_a_test()
    {
        Assert.Throws<InvalidOperationException>(() => new LiveRegistryPaths(new RealUserSid("S-1-5-21-1")));
        Assert.Throws<InvalidOperationException>(() => new TrustedInstaller());
    }

    [Fact]
    public void Writes_and_reads_each_type()
    {
        const string k = @"HKLM:\SOFTWARE\Akari";
        _reg.SetValue(k, "D", 0xFFC06700u, "DWord");
        _reg.SetValue(k, "Neg", -4167936, "DWord");
        _reg.SetValue(k, "Q", 72000000000UL, "QWord");
        _reg.SetValue(k, "S", "text", "String");
        _reg.SetValue(k, "E", @"%SystemRoot%\x", "ExpandString");
        _reg.SetValue(k, "M", new object?[] { "a", "b" }, "MultiString");
        _reg.SetValue(k, "B", new byte[] { 0x90, 0x12 }, "Binary");
        _reg.SetValue(k, "H", "ab,01", "Binary");
        _reg.SetValue(k, "(default)", "unnamed", "String");

        Assert.Equal(0xFFC06700u, _reg.GetValue(k, "D"));
        Assert.Equal(0xFFC06700u, _reg.GetValue(k, "Neg"));
        Assert.Equal(72000000000UL, _reg.GetValue(k, "Q"));
        Assert.Equal("text", _reg.GetValue(k, "S"));
        Assert.Equal(Environment.ExpandEnvironmentVariables(@"%SystemRoot%\x"), _reg.GetValue(k, "E"));
        Assert.Equal(RegistryValueKind.ExpandString, _reg.GetKind(k, "E"));
        Assert.Equal(new[] { "a", "b" }, _reg.GetValue(k, "M"));
        Assert.Equal(new byte[] { 0x90, 0x12 }, _reg.GetValue(k, "B"));
        Assert.Equal(new byte[] { 0xab, 0x01 }, _reg.GetValue(k, "H"));
        Assert.Equal("unnamed", _reg.GetValue(k, "(default)"));

        _reg.RemoveValue(k, "S");
        _reg.RemoveValue(k, "(default)");
        _reg.RemoveValue(k, "Missing");
        _reg.RemoveValue(@"HKLM:\SOFTWARE\NoSuchKey", "S");
        Assert.Null(_reg.GetValue(k, "S"));
        Assert.Null(_reg.GetValue(k, "(default)"));
        Assert.Null(_reg.GetValue(@"HKLM:\SOFTWARE\NoSuchKey", "S"));
        Assert.Null(_reg.GetKind(k, "S"));
    }

    [Fact]
    public void A_bad_value_says_which()
    {
        var e = Assert.Throws<ArgumentException>(() => _reg.SetValue(@"HKLM:\SOFTWARE\Akari", "D", "lots", "DWord"));
        Assert.Contains(@"HKLM:\SOFTWARE\Akari\D", e.Message);
        Assert.Throws<ArgumentException>(() => _reg.SetValue(@"HKLM:\SOFTWARE\Akari", "D", 1, "Number"));
    }

    [Fact]
    public void Paths_are_literal()
    {
        _reg.SetValue(@"HKLM:\SOFTWARE\Classes\*\shell\x", "V", 1, "DWord");
        _reg.SetValue(@"HKLM:\SOFTWARE\Classes\txtfile\shell\x", "V", 2, "DWord");
        Assert.Equal(1u, _reg.GetValue(@"HKLM:\SOFTWARE\Classes\*\shell\x", "V"));
        _reg.DeleteKey(@"HKLM:\SOFTWARE\Classes\*");
        Assert.False(_reg.KeyExists(@"HKLM:\SOFTWARE\Classes\*"));
        Assert.Equal(2u, _reg.GetValue(@"HKLM:\SOFTWARE\Classes\txtfile\shell\x", "V"));
    }

    [Fact]
    public void Never_deletes_a_whole_hive()
    {
        Assert.Throws<InvalidOperationException>(() => _reg.DeleteKey("HKLM:"));
        Assert.Throws<InvalidOperationException>(() => _reg.DeleteKey(@"HKCU:\"));
        Assert.Throws<InvalidOperationException>(() => _reg.DeleteKey("Registry::HKEY_USERS"));
    }

    private static readonly RegistryRow[] Rows =
    [
        new(@"HKCU:\Software\Akari\Game", "Dvr", "DWord", 0u, OsValue.Both(1u), false),
        new(@"HKCU:\Software\Akari\Game", "Gone", "String", "x", OsValue.Both(null), false),
        new(@"HKLM:\SOFTWARE\Akari\Color", "Accent", "DWord", 0xff191919u, OsValue.Both(0xffd47800u), false),
        new(@"HKLM:\SOFTWARE\Akari\Os", "Mode", "DWord", 2u, new OsValue(1u, 0u), false),
        new(@"HKLM:\SOFTWARE\Akari\Exp", "P", "ExpandString", @"%SystemRoot%\a", OsValue.Both(@"%SystemRoot%\b"), false),
        new(@"HKLM:\SOFTWARE\Akari\Bin", "Mask", "Binary", new byte[] { 0x90, 0x12 }, OsValue.Both(new byte[] { 0x9e, 0x1e }), false),
        new(@"HKLM:\SOFTWARE\Akari\New", null, null, "Key", OsValue.Both(null), true),
        new(@"HKLM:\SOFTWARE\Akari\Old", null, null, null, OsValue.Both("Key"), true),
    ];

    [Fact]
    public void Apply_then_revert_rows()
    {
        _reg.CreateKey(@"HKLM:\SOFTWARE\Akari\Old\Inside");
        Assert.Equal(TweakState.Custom, _reg.State(Rows, Win11));

        _reg.Invoke(Rows, TweakMode.Apply, Win11);
        Assert.Equal(TweakState.Optimized, _reg.State(Rows, Win11));
        Assert.Equal(0xff191919u, _reg.GetValue(@"HKLM:\SOFTWARE\Akari\Color", "Accent"));
        Assert.True(_reg.KeyExists(@"HKLM:\SOFTWARE\Akari\New"));
        Assert.False(_reg.KeyExists(@"HKLM:\SOFTWARE\Akari\Old"));

        _reg.Invoke(Rows, TweakMode.Revert, Win11);
        Assert.Equal(TweakState.Default, _reg.State(Rows, Win11));
        Assert.Null(_reg.GetValue(@"HKCU:\Software\Akari\Game", "Gone"));
        Assert.Equal(0u, _reg.GetValue(@"HKLM:\SOFTWARE\Akari\Os", "Mode"));
        Assert.False(_reg.KeyExists(@"HKLM:\SOFTWARE\Akari\New"));
        Assert.True(_reg.KeyExists(@"HKLM:\SOFTWARE\Akari\Old"));

        // the same values are Custom on Windows 10, whose Default is 1
        Assert.Equal(TweakState.Custom, _reg.State(Rows, Win10));
        _reg.Invoke(Rows, TweakMode.Revert, Win10);
        Assert.Equal(1u, _reg.GetValue(@"HKLM:\SOFTWARE\Akari\Os", "Mode"));
        Assert.Equal(TweakState.Default, _reg.State(Rows, Win10));

        _reg.SetValue(@"HKCU:\Software\Akari\Game", "Dvr", 5, "DWord");
        Assert.Equal(TweakState.Custom, _reg.State(Rows, Win10));
    }

    [Fact]
    public void Trusted_rows_write_hklm_as_trustedinstaller_only()
    {
        _reg.Invoke(Rows, TweakMode.Apply, Win11, asTrusted: true);
        Assert.Equal(1, _trusted.Runs);
        Assert.Equal(TweakState.Optimized, _reg.State(Rows, Win11));
        _reg.Invoke(Rows.Take(2), TweakMode.Apply, Win11, asTrusted: true);
        Assert.Equal(1, _trusted.Runs);
        Assert.Throws<InvalidOperationException>(() => new RegistryEngine(_key.Paths).Invoke(Rows, TweakMode.Apply, Win11, asTrusted: true));
    }

    [Fact]
    public void State_leaves_out_rows_windows_will_not_let_it_read()
    {
        var reg = new RegistryEngine(new DenyingPaths(_key.Paths, @"HKLM:\SOFTWARE\Akari\Secret"));
        var read = new RegistryRow(@"HKLM:\SOFTWARE\Akari\Public", "P", "DWord", 1u, OsValue.Both(0u), false);
        var secret = new RegistryRow(@"HKLM:\SOFTWARE\Akari\Secret", "S", "DWord", 1u, OsValue.Both(0u), false);
        reg.Invoke([read], TweakMode.Apply, Win11);
        Assert.Equal(TweakState.Optimized, reg.State([read, secret], Win11));
        Assert.Equal(TweakState.Unknown, reg.State([secret], Win11));
    }

    private sealed class DenyingPaths(IRegistryPaths inner, string denied) : IRegistryPaths
    {
        public RegKeyPath Resolve(string path) => path == denied ? throw new UnauthorizedAccessException("denied") : inner.Resolve(path);
    }

    [Theory]
    [InlineData(null, null, true)]
    [InlineData(1u, null, false)]
    [InlineData(null, 0, false)]
    [InlineData(4294967295u, -1, true)]
    [InlineData(38u, 0x26, true)]
    [InlineData("1", 1, true)]
    [InlineData("Abc", "abc", true)]
    [InlineData(18446744073709551615UL, -1L, true)]
    public void Matches_as_Test_AkariRegMatch(object? current, object? expected, bool match) =>
        Assert.Equal(match, RegistryEngine.Matches(current, expected));

    [Fact]
    public void Bytes_and_lists_match_item_by_item()
    {
        Assert.True(RegistryEngine.Matches(new byte[] { 1, 2 }, new byte[] { 1, 2 }));
        Assert.True(RegistryEngine.Matches(new byte[] { 1, 2 }, new object?[] { 1, 2 }));
        Assert.False(RegistryEngine.Matches(new byte[] { 1, 2 }, new byte[] { 1, 3 }));
        Assert.True(RegistryEngine.Matches(new[] { "a", "b" }, new object?[] { "a", "b" }));
    }
}
