using AkariOS.Core.Abstractions;
using AkariOS.Core.Registry;
using CoreHive = AkariOS.Core.Registry.CoreRegistryHive;
using CoreValueType = AkariOS.Core.Registry.RegistryValueType;
using RegistryKey = Microsoft.Win32.RegistryKey;
using RegistryValueOptions = Microsoft.Win32.RegistryValueOptions;
using RegistryView = Microsoft.Win32.RegistryView;
using WinHive = Microsoft.Win32.RegistryHive;
using WinValueKind = Microsoft.Win32.RegistryValueKind;

namespace AkariOS.Foundation.Engine.Registry;

/// <summary>
/// Live 64-bit registry adapter. HKCU resolves to the interactive user's HKEY_USERS hive.
/// Guarded by <see cref="LiveSystemGuard"/>; never used by tests.
/// </summary>
public sealed class LiveRegistryStore : IRegistryStore
{
    private readonly string _interactiveUserSid;

    public LiveRegistryStore(IUserSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        LiveSystemGuard.ThrowIfUnderTest("create live registry store");
        if (string.IsNullOrWhiteSpace(session.Sid))
        {
            throw new ArgumentException("The interactive user SID is required.", nameof(session));
        }

        _interactiveUserSid = session.Sid;
    }

    public bool KeyExists(CoreRegistryHive hive, string path)
    {
        using var key = OpenKey(hive, path, writable: false);
        return key is not null;
    }

    public RegistryValue? GetValue(CoreRegistryHive hive, string path, string? name)
    {
        using var key = OpenKey(hive, path, writable: false);
        if (key is null)
        {
            return null;
        }

        var valueName = name ?? string.Empty;
        var raw = key.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
        if (raw is null)
        {
            return null;
        }

        var kind = key.GetValueKind(valueName);
        return kind switch
        {
            WinValueKind.String => new RegistryValue(CoreValueType.String, raw as string ?? string.Empty),
            WinValueKind.ExpandString => new RegistryValue(CoreValueType.ExpandString, raw as string ?? string.Empty),
            WinValueKind.MultiString => new RegistryValue(CoreValueType.MultiString, raw as string[] ?? []),
            WinValueKind.DWord => new RegistryValue(CoreValueType.DWord, raw is int i ? unchecked((uint)i) : Convert.ToUInt32(raw)),
            WinValueKind.QWord => new RegistryValue(CoreValueType.QWord, raw is long l ? unchecked((ulong)l) : Convert.ToUInt64(raw)),
            WinValueKind.Binary or WinValueKind.None => new RegistryValue(CoreValueType.Binary, raw as byte[] ?? []),
            _ => throw new NotSupportedException($"Registry value '{valueName}' uses unsupported kind {kind}."),
        };
    }

    public IReadOnlyList<string> GetValueNames(CoreRegistryHive hive, string path)
    {
        using var key = OpenKey(hive, path, writable: false);
        return key?.GetValueNames() ?? [];
    }

    public void SetValue(CoreRegistryHive hive, string path, string? name, RegistryValueType type, object value)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (type == CoreValueType.Key)
        {
            throw new ArgumentException("Key is not a value type; use CreateKey.", nameof(type));
        }

        using var baseKey = OpenBase(hive, writable: true);
        using var key = baseKey.CreateSubKey(SubPath(hive, path))
            ?? throw new InvalidOperationException($"Could not open or create the key '{path}'.");

        var valueName = name ?? string.Empty;
        switch (type)
        {
            case CoreValueType.DWord:
                key.SetValue(valueName, unchecked((int)Convert.ToUInt32(value)), WinValueKind.DWord);
                break;
            case CoreValueType.QWord:
                key.SetValue(valueName, unchecked((long)Convert.ToUInt64(value)), WinValueKind.QWord);
                break;
            case CoreValueType.String:
                key.SetValue(valueName, value as string ?? throw new InvalidOperationException("Expected a string."), WinValueKind.String);
                break;
            case CoreValueType.ExpandString:
                key.SetValue(valueName, value as string ?? throw new InvalidOperationException("Expected a string."), WinValueKind.ExpandString);
                break;
            case CoreValueType.MultiString:
                key.SetValue(valueName, value as string[] ?? throw new InvalidOperationException("Expected a string array."), WinValueKind.MultiString);
                break;
            case CoreValueType.Binary:
                key.SetValue(valueName, value as byte[] ?? throw new InvalidOperationException("Expected a byte array."), WinValueKind.Binary);
                break;
            default:
                throw new NotSupportedException($"Unsupported value type {type}.");
        }
    }

    public void DeleteValue(CoreRegistryHive hive, string path, string? name)
    {
        using var key = OpenKey(hive, path, writable: true);
        key?.DeleteValue(name ?? string.Empty, throwOnMissingValue: false);
    }

    public void CreateKey(CoreRegistryHive hive, string path)
    {
        if (string.IsNullOrWhiteSpace(RegistryPath.Normalize(path)))
        {
            throw new ArgumentException("A key path is required.", nameof(path));
        }

        using var baseKey = OpenBase(hive, writable: true);
        using var created = baseKey.CreateSubKey(SubPath(hive, path));
    }

    public void DeleteKey(CoreRegistryHive hive, string path)
    {
        if (string.IsNullOrWhiteSpace(RegistryPath.Normalize(path)))
        {
            throw new ArgumentException("Refusing to delete a hive root.", nameof(path));
        }

        using var baseKey = OpenBase(hive, writable: true);
        baseKey.DeleteSubKeyTree(SubPath(hive, path), throwOnMissingSubKey: false);
    }

    private RegistryKey? OpenKey(CoreRegistryHive hive, string path, bool writable)
    {
        using var baseKey = OpenBase(hive, writable);
        return baseKey.OpenSubKey(SubPath(hive, path), writable);
    }

    private RegistryKey OpenBase(CoreRegistryHive hive, bool writable)
    {
        LiveSystemGuard.ThrowIfUnderTest("access the live registry");
        var view = RegistryView.Registry64;
        return hive switch
        {
            CoreHive.HKCU => RegistryKey.OpenBaseKey(WinHive.Users, view),
            CoreHive.HKU => RegistryKey.OpenBaseKey(WinHive.Users, view),
            CoreHive.HKLM => RegistryKey.OpenBaseKey(WinHive.LocalMachine, view),
            CoreHive.HKCR => RegistryKey.OpenBaseKey(WinHive.ClassesRoot, view),
            _ => throw new ArgumentOutOfRangeException(nameof(hive), hive, "Unknown registry hive."),
        };
    }

    private string SubPath(CoreRegistryHive hive, string path)
    {
        var trimmed = (path ?? string.Empty).Trim().Trim('\\');
        if (hive is CoreHive.HKCU)
        {
            return trimmed.Length == 0 ? _interactiveUserSid : $"{_interactiveUserSid}\\{trimmed}";
        }

        return trimmed;
    }
}
