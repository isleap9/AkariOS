using System.Globalization;
using AkariOS.Core.Registry;

namespace AkariOS.Core.Settings;

/// <summary>Parses full registry key paths such as <c>HKEY_CURRENT_USER\Software\...</c>.</summary>
public static class RegistryKeyPath
{
    public const string CurrentUser = "HKEY_CURRENT_USER";
    public const string LocalMachine = "HKEY_LOCAL_MACHINE";
    public const string ClassesRoot = "HKEY_CLASSES_ROOT";
    public const string Users = "HKEY_USERS";

    private static readonly (string Root, CoreRegistryHive Hive)[] Roots =
    [
        (CurrentUser, CoreRegistryHive.HKCU),
        ("HKCU", CoreRegistryHive.HKCU),
        (LocalMachine, CoreRegistryHive.HKLM),
        ("HKLM", CoreRegistryHive.HKLM),
        (ClassesRoot, CoreRegistryHive.HKCR),
        ("HKCR", CoreRegistryHive.HKCR),
        (Users, CoreRegistryHive.HKU),
        ("HKU", CoreRegistryHive.HKU),
    ];

    public static string RootName(CoreRegistryHive hive) => hive switch
    {
        CoreRegistryHive.HKCU => CurrentUser,
        CoreRegistryHive.HKLM => LocalMachine,
        CoreRegistryHive.HKCR => ClassesRoot,
        CoreRegistryHive.HKU => Users,
        _ => throw new ArgumentOutOfRangeException(nameof(hive), hive, "Unknown registry hive."),
    };

    public static string Combine(CoreRegistryHive hive, string path)
        => string.IsNullOrEmpty(path) ? RootName(hive) : $"{RootName(hive)}\\{path.TrimStart('\\')}";

    public static bool TryParse(string? fullPath, out CoreRegistryHive hive, out string subKeyPath)
    {
        hive = default;
        subKeyPath = string.Empty;

        if (string.IsNullOrWhiteSpace(fullPath))
        {
            return false;
        }

        var trimmed = fullPath.Trim();
        var separator = trimmed.IndexOf('\\');
        var root = separator < 0 ? trimmed : trimmed[..separator];
        var rest = separator < 0 ? string.Empty : trimmed[(separator + 1)..].Trim('\\');

        foreach (var (name, candidate) in Roots)
        {
            if (string.Equals(root, name, StringComparison.OrdinalIgnoreCase))
            {
                hive = candidate;
                subKeyPath = rest;
                return true;
            }
        }

        return false;
    }

    /// <summary>True for a machine-wide Group Policy path; Windows ships these empty, so a value exists only if set.</summary>
    public static bool IsPolicyPath(string path)
        => path.Contains(@"\SOFTWARE\Policies\", StringComparison.OrdinalIgnoreCase);
}

public static class SettingsValueComparer
{
    /// <summary>
    /// Numeric-lenient comparison: registry reads box integers as int, long, uint, byte or bool, while catalog
    /// declarations are plain numbers. Binary values compare structurally; everything else compares by text.
    /// </summary>
    public static bool AreEqual(object? left, object? right)
    {
        if (left is null && right is null)
        {
            return true;
        }

        if (left is null || right is null)
        {
            return false;
        }

        if (left is byte[] leftBytes && right is byte[] rightBytes)
        {
            return leftBytes.AsSpan().SequenceEqual(rightBytes);
        }

        if (Equals(left, right))
        {
            return true;
        }

        try
        {
            return Convert.ToInt64(left, CultureInfo.InvariantCulture)
                   == Convert.ToInt64(right, CultureInfo.InvariantCulture);
        }
        catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
        {
            return string.Equals(left.ToString(), right.ToString(), StringComparison.OrdinalIgnoreCase);
        }
    }
}
