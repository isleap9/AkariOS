using AkariOS.Core.Registry;
using AkariOS.Core.Tweaks;
using Microsoft.Win32;

namespace AkariOS.Core.Tests;

/// <summary>A Tweak's rows as one unit: one failing puts the others back (RegistryEngine.InvokeWhole).</summary>
public sealed class RegistryRollbackTests : IDisposable
{
    private const string K = @"HKLM:\SOFTWARE\Akari";
    private const int Build = 26100;
    private readonly TestKey _key = new();
    private readonly RegistryEngine _reg;

    public RegistryRollbackTests() => _reg = new RegistryEngine(_key.Paths);

    public void Dispose() => _key.Dispose();

    private static RegistryRow Value(string path, string name, object? value, string type = "DWord") => new(path, name, type, value, OsValue.Both(null), false);

    private static RegistryRow Key(string path, string? value) => new(path, null, null, value, OsValue.Both(null), true);

    // a DWord that isn't a number: the row fails before it is written
    private static readonly RegistryRow Bad = Value(K, "Bad", "not a number");

    private string Fails(params RegistryRow[] rows) =>
        Assert.ThrowsAny<Exception>(() => _reg.InvokeWhole(rows, TweakMode.Apply, Build)).Message;

    [Fact]
    public void Values_written_before_the_failure_are_put_back_as_they_were()
    {
        _reg.SetValue(K, "D", 7u, "DWord");
        _reg.SetValue(K, "E", @"%SystemRoot%\x", "ExpandString");
        _reg.SetValue(K, "B", new byte[] { 1, 2 }, "Binary");
        _reg.SetValue(K, "Gone", "text", "String");
        var message = Fails(Value(K, "D", 1u), Value(K, "E", "plain", "String"), Value(K, "B", 5u), Value(K, "Gone", null), Value(K, "New", 1u), Value(K, "D", 2u), Bad);
        Assert.EndsWith("The values already written were put back.", message);
        Assert.Equal((7u, RegistryValueKind.DWord), ((uint)_reg.GetValue(K, "D")!, _reg.GetKind(K, "D")));
        Assert.Equal((RegistryValueKind.ExpandString, (object)@"%SystemRoot%\x"), _reg.GetRaw(K, "E"));
        Assert.Equal(new byte[] { 1, 2 }, _reg.GetValue(K, "B"));
        Assert.Equal("text", _reg.GetValue(K, "Gone"));
        Assert.Null(_reg.GetValue(K, "New"));
    }

    [Fact]
    public void Keys_it_made_go_and_a_key_it_deleted_comes_back_whole()
    {
        _reg.SetValue($@"{K}\Old\Sub", "S", "kept", "String");
        _reg.SetValue($@"{K}\Old", "(default)", "unnamed", "String");
        Fails(Value($@"{K}\A\B\C", "V", 1u), Key($@"{K}\Made", "Key"), Key($@"{K}\Old", null), Bad);
        Assert.False(_reg.KeyExists($@"{K}\A"));
        Assert.False(_reg.KeyExists($@"{K}\Made"));
        Assert.Equal(("unnamed", "kept"), (_reg.GetValue($@"{K}\Old", "(default)"), _reg.GetValue($@"{K}\Old\Sub", "S")));
    }

    [Fact]
    public void A_key_that_was_there_stays_even_when_empty()
    {
        _reg.CreateKey($@"{K}\Empty");
        Fails(Value($@"{K}\Empty", "V", 1u), Key($@"{K}\Empty", "Key"), Bad);
        Assert.True(_reg.KeyExists($@"{K}\Empty"));
        Assert.Null(_reg.GetValue($@"{K}\Empty", "V"));
    }

    [Fact]
    public void A_first_row_failing_is_the_plain_error_and_success_writes_all()
    {
        Assert.DoesNotContain("put back", Fails(Bad, Value(K, "D", 1u)));
        Assert.Null(_reg.GetValue(K, "D"));
        _reg.InvokeWhole([Value(K, "D", 1u), Key($@"{K}\Made", "Key")], TweakMode.Apply, Build);
        Assert.Equal((1u, true), ((uint)_reg.GetValue(K, "D")!, _reg.KeyExists($@"{K}\Made")));
    }
}
