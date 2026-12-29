using System.Net;
using System.Net.Sockets;
using AkariOS.Core.Registry;

namespace AkariOS.Core.Settings;

/// <summary>
/// A system location a setting reads and writes. Targets are declared once per setting and carry no values;
/// <see cref="SettingState.Set"/> maps target keys to expectations and payloads.
/// </summary>
public abstract record Target(string Key)
{
    /// <summary>Builds on which this target is live; empty means every build.</summary>
    public IReadOnlyList<BuildRange> AppliesTo { get; init; } = [];

    /// <summary>Which field of a keyed option this target receives; <see cref="OptionValue.Key"/> for everything else.</summary>
    public OptionValue From { get; init; } = OptionValue.Key;

    public bool IsActiveOn(WinBuild build) => AppliesTo.Count == 0 || AppliesTo.Any(range => range.Contains(build));
}

/// <summary>
/// Registry target. Several <see cref="Paths"/> form a mirror: every path is written, and the first present value
/// (machine hive first) decides detection. A null <see cref="ValueName"/> means key existence.
/// </summary>
public record RegTarget : Target
{
    public RegTarget(string key, string path, string? valueName, RegistryValueType type = RegistryValueType.DWord)
        : this(key, [path], valueName, type)
    {
    }

    public RegTarget(string key, IReadOnlyList<string> paths, string? valueName, RegistryValueType type = RegistryValueType.DWord)
        : base(key)
    {
        Paths = paths;
        ValueName = valueName;
        Type = type;
    }

    public IReadOnlyList<string> Paths { get; init; }

    /// <summary>Value name; empty string is the key's default value, null is a key-existence target.</summary>
    public string? ValueName { get; init; }

    public RegistryValueType Type { get; init; } = RegistryValueType.DWord;

    public bool IsGroupPolicy { get; init; }

    /// <summary>A present value decides detection over the other targets, like a policy does.</summary>
    public bool Overrides { get; init; }

    /// <summary>Written on apply but never read on detection (a sync or mirror key).</summary>
    public bool ApplyOnly { get; init; }

    /// <summary>Read on detection but never written (seeds a card or supplies a keyed selection).</summary>
    public bool ReadOnly { get; init; }

    /// <summary>Read-only target whose value an effect clears; counts as written in descriptions.</summary>
    public bool ClearedOnApply { get; init; }

    /// <summary>Apply-only: ACL-lock the key after writing this value; null means never lock.</summary>
    public int? LockWhenValue { get; init; }

    /// <summary>REG_BINARY surgical edit: index of the byte to change.</summary>
    public int? ByteIndex { get; init; }

    /// <summary>Bit-within-byte mask for <see cref="ByteIndex"/>; edits only those bits.</summary>
    public byte? BitMask { get; init; }

    /// <summary>Single-byte edit, preserving the remaining bytes.</summary>
    public bool ByteOnly { get; init; }

    /// <summary>Packed-string sub-key (<c>name=value;</c> entries inside a string value).</summary>
    public string? CompositeStringKey { get; init; }

    /// <summary>Decimal-string flags: bit test and edit on this mask.</summary>
    public int? StringFlagMask { get; init; }

    /// <summary>Flags assumed when the decimal-string value is absent (OS default).</summary>
    public int StringFlagAbsentBase { get; init; }

    /// <summary>One entry of a semicolon-separated list: present or not.</summary>
    public string? ListItem { get; init; }

    /// <summary>Fixed lead-in of the list value, e.g. <c>hide:</c>.</summary>
    public string ListPrefix { get; init; } = string.Empty;

    /// <summary>Reads and writes every subkey under each path (per network interface).</summary>
    public bool PerNetworkInterface { get; init; }

    /// <summary>Reads and writes every subkey under each path (per monitor).</summary>
    public bool PerMonitor { get; init; }

    public static bool IsPolicyPath(string path) => RegistryKeyPath.IsPolicyPath(path);
}

/// <summary>A registry value Windows Settings reads through SystemParametersInfo until the next sign-in.</summary>
public sealed record MessageDurationTarget() : RegTarget(
    "MessageDuration",
    [@"HKEY_CURRENT_USER\Control Panel\Accessibility"],
    "MessageDuration",
    RegistryValueType.DWord);

public enum PowerModeSupport
{
    /// <summary>One value applies to both plugged-in and battery contexts.</summary>
    Both,

    /// <summary>Plugged-in and battery values can differ.</summary>
    Separate,
}

/// <summary>One power configuration setting (powercfg subgroup + setting GUID).</summary>
public sealed record PowerCfgTarget(
    string Key,
    string SubgroupGuid,
    string SettingGuid,
    PowerModeSupport Mode) : Target(Key)
{
    public string? Units { get; init; }

    /// <summary>Registry switch that unhides this power setting before it can be queried or written.</summary>
    public RegTarget? EnablementKey { get; init; }

    public bool CheckForHardwareControl { get; init; }
}

/// <summary>A scheduled task whose enabled flag is the setting's state.</summary>
public sealed record TaskTarget(string Key, string TaskPath) : Target(Key);

/// <summary>
/// The desktop slideshow album folder. Windows keeps it as a shell item list in SlideshowDirectoryPath1 and
/// retains it after the slideshow stops, so it counts only while BackgroundType is slideshow.
/// </summary>
public sealed record DesktopSlideshowTarget(string Key) : Target(Key);

/// <summary>One box of Windows Settings' DNS dialog: a server slot's address, DoH mode, template or fallback.</summary>
public sealed record DnsTarget(string Key, DnsSlot Slot, DnsPart Part = DnsPart.Address) : Target(Key);

public enum DnsSlot
{
    Preferred,
    Alternate,
    Preferred6,
    Alternate6,
}

public enum DnsPart
{
    Address,
    Encryption,
    Template,
    Fallback,
}

public enum DohMode
{
    Off,
    Automatic,
    Manual,
}

/// <summary>A DNS server and its DNS-over-HTTPS choice, as Windows Settings writes them.</summary>
public sealed record DnsServer(string Address, DohMode Doh = DohMode.Off, string? Template = null, bool Fallback = false)
{
    private const long AutomaticFlag = 0x1;
    private const long AutomaticFlags = AutomaticFlag | 0x10;
    private const long ManualFlag = 0x2;
    private const long FallbackFlag = 0x4;

    public bool IsIPv6 => DnsAddress.IsIPv6(Address);

    /// <summary>The DohFlags bits stored under Dnscache for this server.</summary>
    public long DohFlags => Doh switch
    {
        DohMode.Off => 0,
        DohMode.Automatic => AutomaticFlags | (Fallback ? FallbackFlag : 0),
        _ => ManualFlag | (Fallback ? FallbackFlag : 0),
    };

    public static DnsServer FromFlags(string address, long flags, string? template)
    {
        var doh = (flags & ManualFlag) != 0
            ? DohMode.Manual
            : (flags & AutomaticFlag) != 0
                ? DohMode.Automatic
                : DohMode.Off;
        return doh == DohMode.Off
            ? new DnsServer(address)
            : new DnsServer(address, doh, template, (flags & FallbackFlag) != 0);
    }
}

public static class DnsAddress
{
    /// <summary>True for a four-part IPv4 address; shorthand such as "1" or "1.2" is rejected.</summary>
    public static bool IsIPv4(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Split('.').Length == 4
               && IPAddress.TryParse(trimmed, out var address)
               && address.AddressFamily == AddressFamily.InterNetwork;
    }

    /// <summary>True for an IPv6 address without a zone suffix.</summary>
    public static bool IsIPv6(string text)
        => text.Contains(':')
           && !text.Contains('%')
           && IPAddress.TryParse(text.Trim(), out var address)
           && address.AddressFamily == AddressFamily.InterNetworkV6;

    /// <summary>True for an absolute https URL (Windows accepts no other template scheme).</summary>
    public static bool IsTemplate(string text)
        => Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps;
}
