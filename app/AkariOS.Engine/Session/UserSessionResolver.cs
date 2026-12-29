using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using AkariOS.Core.Abstractions;

namespace AkariOS.Foundation.Engine.Session;

public sealed record WindowsUserIdentity(string Sid, string? AccountName);

/// <summary>Abstraction over finding the interactive desktop user (explorer.exe owner).</summary>
public interface IInteractiveUserProbe
{
    WindowsUserIdentity? TryGetInteractiveUser();
}

/// <summary>Abstraction over reading a user's profile folder from the SID.</summary>
public interface IProfileDirectoryProbe
{
    string? TryGetProfileDirectory(string sid);
}

/// <summary>
/// Resolves the interactive logged-in user, their profile and LocalAppData directory.
/// UAC may run the elevated process as a different administrator, so the HKCU-equivalent
/// hive and data paths follow the interactive user when they can be found.
/// </summary>
public sealed class UserSessionResolver : IUserSessionResolver
{
    private static readonly Regex SidPattern = new(@"^S-1-\d+(?:-\d+)+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly WindowsUserIdentity _currentUser;
    private readonly IInteractiveUserProbe _interactiveUser;
    private readonly IProfileDirectoryProbe _profileDirectories;
    private readonly Func<string> _fallbackProfileDirectory;

    public UserSessionResolver(
        WindowsUserIdentity currentUser,
        IInteractiveUserProbe interactiveUser,
        IProfileDirectoryProbe profileDirectories,
        Func<string>? fallbackProfileDirectory = null)
    {
        _currentUser = currentUser ?? throw new ArgumentNullException(nameof(currentUser));
        _interactiveUser = interactiveUser ?? throw new ArgumentNullException(nameof(interactiveUser));
        _profileDirectories = profileDirectories ?? throw new ArgumentNullException(nameof(profileDirectories));
        _fallbackProfileDirectory = fallbackProfileDirectory ?? (() => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    /// <summary>Creates the live resolver. Blocked when the live-system test guard is active.</summary>
    public static UserSessionResolver Live()
    {
        LiveSystemGuard.ThrowIfUnderTest("resolve the interactive user session");
        var current = NativeUserProbe.GetCurrentProcessIdentity();
        return new UserSessionResolver(current, new ExplorerInteractiveUserProbe(), new RegistryProfileDirectoryProbe());
    }

    public UserSessionInfo Resolve()
    {
        var interactive = _interactiveUser.TryGetInteractiveUser();
        var chosen = IsValid(interactive) ? interactive! : _currentUser;
        if (!IsValid(chosen))
        {
            throw new InvalidOperationException("No valid user SID could be resolved for the current or interactive user.");
        }

        var profile = NormalizeProfile(_profileDirectories.TryGetProfileDirectory(chosen.Sid));

        if (profile is null && IsValid(interactive) && IsValid(_currentUser) && !SameSid(interactive!, _currentUser))
        {
            // The desktop user's profile could not be located; fall back as one consistent
            // pair (current process identity + its profile) rather than mixing SIDs and folders.
            chosen = _currentUser;
            profile = NormalizeProfile(_profileDirectories.TryGetProfileDirectory(chosen.Sid));
        }

        profile ??= NormalizeProfile(_fallbackProfileDirectory())
            ?? throw new InvalidOperationException("The user profile directory could not be resolved.");

        var localAppData = Path.Combine(profile, "AppData", "Local");
        return new UserSessionInfo(
            chosen.Sid,
            chosen.AccountName ?? string.Empty,
            profile,
            localAppData,
            $@"HKEY_USERS\{chosen.Sid}");
    }

    private static bool IsValid(WindowsUserIdentity? identity)
        => identity is not null
           && !string.IsNullOrWhiteSpace(identity.Sid)
           && SidPattern.IsMatch(identity.Sid);

    private static bool SameSid(WindowsUserIdentity a, WindowsUserIdentity b)
        => string.Equals(a.Sid, b.Sid, StringComparison.OrdinalIgnoreCase);

    private static string? NormalizeProfile(string? profile)
    {
        if (string.IsNullOrWhiteSpace(profile))
        {
            return null;
        }

        try
        {
            var full = Path.GetFullPath(profile.Trim());
            var root = Path.GetPathRoot(full) ?? string.Empty;
            return full.Length > root.Length
                ? full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                : full;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return null;
        }
    }
}

/// <summary>Win32 probes. Not used by tests; guarded by <see cref="LiveSystemGuard"/>.</summary>
public sealed class ExplorerInteractiveUserProbe : IInteractiveUserProbe
{
    public WindowsUserIdentity? TryGetInteractiveUser()
    {
        LiveSystemGuard.ThrowIfUnderTest("probe explorer.exe owner");
        try
        {
            var currentSession = Process.GetCurrentProcess().SessionId;
            var candidates = Process.GetProcessesByName("explorer")
                .OrderBy(p => p.SessionId == currentSession ? 0 : 1)
                .ThenByDescending(p => p.StartTime)
                .ToList();

            foreach (var candidate in candidates)
            {
                using var process = candidate;
                if (process.SessionId == 0)
                {
                    continue;
                }

                var sid = NativeUserProbe.TryGetProcessSid(process.Handle);
                if (!string.IsNullOrWhiteSpace(sid))
                {
                    return new WindowsUserIdentity(sid!, null);
                }
            }
        }
        catch
        {
            // Fall through to the current process identity.
        }

        return null;
    }
}

public sealed class RegistryProfileDirectoryProbe : IProfileDirectoryProbe
{
    public string? TryGetProfileDirectory(string sid)
    {
        LiveSystemGuard.ThrowIfUnderTest("read profile directory from the registry");
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(Microsoft.Win32.RegistryHive.LocalMachine, RegistryView.Registry64);
            using var key = baseKey.OpenSubKey($@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList\{sid}");
            var raw = key?.GetValue("ProfileImagePath") as string;
            return string.IsNullOrWhiteSpace(raw) ? null : Environment.ExpandEnvironmentVariables(raw);
        }
        catch
        {
            return null;
        }
    }
}

internal static class NativeUserProbe
{
    private const uint TokenQuery = 0x0008;
    private const int TokenUser = 1;

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool GetTokenInformation(
        IntPtr tokenHandle,
        int tokenInformationClass,
        IntPtr tokenInformation,
        int tokenInformationLength,
        out int returnLength);

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool ConvertSidToStringSidW(IntPtr sid, out IntPtr stringSid);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    public static WindowsUserIdentity GetCurrentProcessIdentity()
    {
        var sid = TryGetProcessSid(GetCurrentProcess());
        if (string.IsNullOrWhiteSpace(sid))
        {
            throw new InvalidOperationException("The current process user SID could not be resolved.");
        }

        return new WindowsUserIdentity(sid, Environment.UserName);
    }

    public static string? TryGetProcessSid(IntPtr processHandle)
    {
        if (processHandle == IntPtr.Zero || !OpenProcessToken(processHandle, TokenQuery, out var token))
        {
            return null;
        }

        try
        {
            _ = GetTokenInformation(token, TokenUser, IntPtr.Zero, 0, out var size);
            if (size <= 0)
            {
                return null;
            }

            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                if (!GetTokenInformation(token, TokenUser, buffer, size, out _))
                {
                    return null;
                }

                var sidPointer = Marshal.ReadIntPtr(buffer);
                if (sidPointer == IntPtr.Zero || !ConvertSidToStringSidW(sidPointer, out var stringPointer))
                {
                    return null;
                }

                try
                {
                    return Marshal.PtrToStringUni(stringPointer);
                }
                finally
                {
                    LocalFree(stringPointer);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            CloseHandle(token);
        }
    }
}
