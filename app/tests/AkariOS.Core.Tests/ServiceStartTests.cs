using System.Security.AccessControl;
using System.Security.Principal;
using AkariOS.Core.Machine;
using AkariOS.Core.Registry;
using Microsoft.Win32;

namespace AkariOS.Core.Tests;

/// <summary>ServiceStart against Set-AkariServiceStart (Oracle/Invoke-ServiceStart.ps1): each on its own test key with
/// the same services, the same values written (a per-user instance's template too), the same failures; a refused admin
/// write goes through TrustedInstaller.</summary>
public sealed class ServiceStartTests : IDisposable
{
    private readonly TestKey _cs = new();
    private readonly TestKey _ps = new();

    public void Dispose() { _cs.Dispose(); _ps.Dispose(); }

    private sealed class Trusted(Action? before = null) : ITrustedInstaller
    {
        public int Runs { get; private set; }
        public bool Write { get; init; }
        public void Run(Action work) { Runs++; before?.Invoke(); if (Write) work(); }
    }

    private const string Services = @"SYSTEM\CurrentControlSet\Services";

    private void Service(string name, uint start, uint delayed = 0)
    {
        foreach (var k in new[] { _cs, _ps })
        {
            var reg = new RegistryEngine(k.Paths);
            reg.SetValue($@"{ServiceStart.Root}\{name}", "Start", start, "DWord");
            reg.SetValue($@"{ServiceStart.Root}\{name}", "DelayedAutostart", delayed, "DWord");
        }
    }


    private string Cs(string name, string startType, ITrustedInstaller? trusted = null)
    {
        try { ServiceStart.Set(new RegistryEngine(_cs.Paths, trusted), name, startType); return ""; }
        catch (InvalidOperationException e) { return e.Message; }
    }

    private static List<string> Values(TestKey k, params string[] names)
    {
        var reg = new RegistryEngine(k.Paths);
        return names.SelectMany(n => new[] { "Start", "DelayedAutostart" }.Select(v => $"{n}.{v}={reg.GetValue($@"{ServiceStart.Root}\{n}", v)}")).ToList();
    }

    // the admin write refused (a deny rule on the C# key, -Refuse on the PowerShell side)
    private void Refuse(string name, bool on)
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey($@"{_cs.Root}\HKLM\{Services}\{name}", RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ChangePermissions | RegistryRights.ReadKey)!;
        var acl = k.GetAccessControl();
        var rule = new RegistryAccessRule(WindowsIdentity.GetCurrent().User!, RegistryRights.SetValue, AccessControlType.Deny);
        if (on) acl.AddAccessRule(rule); else acl.RemoveAccessRule(rule);
        k.SetAccessControl(acl);
    }

}
