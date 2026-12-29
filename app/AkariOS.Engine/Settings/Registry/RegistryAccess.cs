using AkariOS.Core.Abstractions;
using System.Globalization;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;
using CoreValueType = AkariOS.Core.Registry.RegistryValueType;
using CoreRegistryHive = AkariOS.Core.Registry.CoreRegistryHive;
using WinHive = Microsoft.Win32.RegistryHive;
using WinValueKind = Microsoft.Win32.RegistryValueKind;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Raw full-path registry access. Values come back as native CLR data: DWORD as int, QWORD as long, strings,
/// string arrays and byte arrays. HKCU is redirected to the interactive user's hive by the live implementation.
/// </summary>
public interface IRegistryAccess
{
    bool KeyExists(string keyPath);

    object? GetValue(string keyPath, string? valueName);

    RegistryValueType? GetValueType(string keyPath, string? valueName);

    IReadOnlyList<string> GetSubKeyNames(string keyPath);

    IReadOnlyList<string> GetValueNames(string keyPath);

    bool SetValue(string keyPath, string valueName, object value, RegistryValueType type);

    bool DeleteValue(string keyPath, string valueName);

    bool EnsureKey(string keyPath);

    bool DeleteKey(string keyPath);

    /// <summary>Locks (SYSTEM read-only) or unlocks the key's ACL.</summary>
    bool SetKeyLock(string keyPath, bool locked);
}

/// <summary>
/// Live 64-bit registry access using full <c>HKEY_*</c> paths. HKCU always resolves to the interactive user's
/// <c>HKEY_USERS\&lt;SID&gt;</c> hive so an elevated process never writes the administrator's profile.
/// </summary>
public sealed class LiveRegistryAccess : IRegistryAccess
{
    private readonly string _interactiveUserSid;
    private readonly IAkariLogService _log;

    public LiveRegistryAccess(string interactiveUserSid, IAkariLogService log)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(interactiveUserSid);
        _log = log ?? throw new ArgumentNullException(nameof(log));
        LiveSystemGuard.ThrowIfUnderTest("access the live registry");
        _interactiveUserSid = interactiveUserSid;
    }

    public bool KeyExists(string keyPath)
    {
        try
        {
            using var key = OpenKey(keyPath, writable: false);
            return key is not null;
        }
        catch (Exception ex)
        {
            _log.Error($"Registry probe failed for '{keyPath}'.", ex);
            return false;
        }
    }

    public object? GetValue(string keyPath, string? valueName)
    {
        try
        {
            using var key = OpenKey(keyPath, writable: false);
            if (key is null)
            {
                return null;
            }

            var name = valueName ?? string.Empty;
            var raw = key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (raw is null)
            {
                return null;
            }

            return key.GetValueKind(name) switch
            {
                WinValueKind.DWord => raw is int value ? value : unchecked((int)Convert.ToUInt32(raw, CultureInfo.InvariantCulture)),
                WinValueKind.QWord => raw is long value ? value : unchecked((long)Convert.ToUInt64(raw, CultureInfo.InvariantCulture)),
                WinValueKind.String or WinValueKind.ExpandString => raw as string ?? string.Empty,
                WinValueKind.MultiString => raw as string[] ?? [],
                WinValueKind.Binary or WinValueKind.None => raw as byte[] ?? [],
                _ => raw,
            };
        }
        catch (Exception ex)
        {
            _log.Error($"Registry read failed for '{keyPath}\\{valueName}'.", ex);
            return null;
        }
    }

    public RegistryValueType? GetValueType(string keyPath, string? valueName)
    {
        try
        {
            using var key = OpenKey(keyPath, writable: false);
            if (key is null || key.GetValue(valueName ?? string.Empty, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is null)
            {
                return null;
            }

            return key.GetValueKind(valueName ?? string.Empty) switch
            {
                WinValueKind.DWord => CoreValueType.DWord,
                WinValueKind.QWord => CoreValueType.QWord,
                WinValueKind.String => CoreValueType.String,
                WinValueKind.ExpandString => CoreValueType.ExpandString,
                WinValueKind.MultiString => CoreValueType.MultiString,
                WinValueKind.Binary or WinValueKind.None => CoreValueType.Binary,
                _ => null,
            };
        }
        catch (Exception ex)
        {
            _log.Error($"Registry value-type read failed for '{keyPath}\\{valueName}'.", ex);
            return null;
        }
    }

    public IReadOnlyList<string> GetSubKeyNames(string keyPath)
    {
        try
        {
            using var key = OpenKey(keyPath, writable: false);
            return key?.GetSubKeyNames() ?? [];
        }
        catch (Exception ex)
        {
            _log.Error($"Registry subkey listing failed for '{keyPath}'.", ex);
            return [];
        }
    }

    public IReadOnlyList<string> GetValueNames(string keyPath)
    {
        try
        {
            using var key = OpenKey(keyPath, writable: false);
            return key?.GetValueNames() ?? [];
        }
        catch (Exception ex)
        {
            _log.Error($"Registry value listing failed for '{keyPath}'.", ex);
            return [];
        }
    }

    public bool SetValue(string keyPath, string valueName, object value, RegistryValueType type)
    {
        try
        {
            using var key = OpenKey(keyPath, writable: true, create: true);
            if (key is null)
            {
                return false;
            }

            var name = valueName ?? string.Empty;
            switch (type)
            {
                case CoreValueType.DWord:
                    key.SetValue(name, unchecked((int)Convert.ToInt64(value, CultureInfo.InvariantCulture)), WinValueKind.DWord);
                    break;

                case CoreValueType.QWord:
                    key.SetValue(name, unchecked((long)Convert.ToUInt64(value, CultureInfo.InvariantCulture)), WinValueKind.QWord);
                    break;

                case CoreValueType.String:
                    key.SetValue(name, value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty, WinValueKind.String);
                    break;

                case CoreValueType.ExpandString:
                    key.SetValue(name, value as string ?? Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty, WinValueKind.ExpandString);
                    break;

                case CoreValueType.MultiString:
                    key.SetValue(name, value as string[] ?? throw new InvalidOperationException("Expected a string array for a multi-string value."), WinValueKind.MultiString);
                    break;

                case CoreValueType.Binary:
                    key.SetValue(name, value as byte[] ?? throw new InvalidOperationException("Expected a byte array for a binary value."), WinValueKind.Binary);
                    break;

                default:
                    _log.Warning($"Unsupported registry value type {type} for '{keyPath}\\{name}'.");
                    return false;
            }

            return true;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or global::System.Security.SecurityException)
        {
            _log.Warning($"Windows refused the registry write to '{keyPath}\\{valueName}': {ex.Message}");
            return false;
        }
        catch (Exception ex)
        {
            _log.Error($"Registry write failed for '{keyPath}\\{valueName}'.", ex);
            return false;
        }
    }

    public bool DeleteValue(string keyPath, string valueName)
    {
        try
        {
            using var key = OpenKey(keyPath, writable: true);
            if (key is null)
            {
                return true;
            }

            key.DeleteValue(valueName ?? string.Empty, throwOnMissingValue: false);
            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"Registry value delete failed for '{keyPath}\\{valueName}'.", ex);
            return false;
        }
    }

    public bool EnsureKey(string keyPath)
    {
        try
        {
            using var key = OpenKey(keyPath, writable: true, create: true);
            return key is not null;
        }
        catch (Exception ex)
        {
            _log.Error($"Registry key creation failed for '{keyPath}'.", ex);
            return false;
        }
    }

    public bool DeleteKey(string keyPath)
    {
        try
        {
            if (!RegistryKeyPath.TryParse(keyPath, out var hive, out var subKeyPath) || subKeyPath.Length == 0)
            {
                _log.Warning($"Refusing to delete registry key '{keyPath}'.");
                return false;
            }

            using var baseKey = OpenBase(hive);
            baseKey.DeleteSubKeyTree(TargetSubPath(hive, subKeyPath), throwOnMissingSubKey: false);
            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"Registry key delete failed for '{keyPath}'.", ex);
            return false;
        }
    }

    public bool SetKeyLock(string keyPath, bool locked)
    {
        var action = locked ? "lock" : "unlock";
        try
        {
            if (!RegistryKeyPath.TryParse(keyPath, out var hive, out var subKeyPath))
            {
                return false;
            }

            using var baseKey = OpenBase(hive);
            using var key = baseKey.OpenSubKey(
                TargetSubPath(hive, subKeyPath),
                RegistryKeyPermissionCheck.ReadWriteSubTree,
                RegistryRights.ChangePermissions | RegistryRights.ReadKey | RegistryRights.TakeOwnership);

            if (key is null)
            {
                _log.Warning($"Cannot {action} key '{keyPath}': key not found.");
                return false;
            }

            var security = key.GetAccessControl();
            var admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
            var system = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);

            security.SetOwner(admins);
            if (locked)
            {
                security.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
            }

            foreach (RegistryAccessRule rule in security.GetAccessRules(true, locked, typeof(SecurityIdentifier)))
            {
                security.RemoveAccessRule(rule);
            }

            if (!locked)
            {
                security.SetAccessRuleProtection(isProtected: false, preserveInheritance: false);
            }

            security.AddAccessRule(MakeRule(admins, RegistryRights.FullControl));
            security.AddAccessRule(MakeRule(system, locked ? RegistryRights.ReadKey : RegistryRights.FullControl));

            key.SetAccessControl(security);
            _log.Info(locked
                ? $"Locked registry key '{keyPath}' to read-only for SYSTEM."
                : $"Unlocked registry key '{keyPath}' and restored SYSTEM full control.");
            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to {action} registry key '{keyPath}'.", ex);
            return false;
        }
    }

    private RegistryKey? OpenKey(string keyPath, bool writable, bool create = false)
    {
        if (!RegistryKeyPath.TryParse(keyPath, out var hive, out var subKeyPath))
        {
            throw new ArgumentException($"Invalid registry key path: '{keyPath}'.", nameof(keyPath));
        }

        var baseKey = OpenBase(hive);
        try
        {
            var path = TargetSubPath(hive, subKeyPath);
            if (create)
            {
                return baseKey.CreateSubKey(path, writable);
            }

            return baseKey.OpenSubKey(path, writable);
        }
        finally
        {
            baseKey.Dispose();
        }
    }

    private static RegistryKey OpenBase(CoreRegistryHive hive)
    {
        const RegistryView view = RegistryView.Registry64;
        return hive switch
        {
            CoreRegistryHive.HKCU => RegistryKey.OpenBaseKey(WinHive.Users, view),
            CoreRegistryHive.HKU => RegistryKey.OpenBaseKey(WinHive.Users, view),
            CoreRegistryHive.HKLM => RegistryKey.OpenBaseKey(WinHive.LocalMachine, view),
            CoreRegistryHive.HKCR => RegistryKey.OpenBaseKey(WinHive.ClassesRoot, view),
            _ => throw new ArgumentOutOfRangeException(nameof(hive), hive, "Unsupported registry hive."),
        };
    }

    private string TargetSubPath(CoreRegistryHive hive, string subKeyPath)
    {
        var trimmed = subKeyPath.Trim('\\');
        if (hive == CoreRegistryHive.HKCU)
        {
            return trimmed.Length == 0
                ? _interactiveUserSid
                : $@"{_interactiveUserSid}\{trimmed}";
        }

        return trimmed;
    }

    private static RegistryAccessRule MakeRule(SecurityIdentifier sid, RegistryRights rights)
        => new(
            sid,
            rights,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit,
            PropagationFlags.None,
            AccessControlType.Allow);
}
