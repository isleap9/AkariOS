using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.ServiceProcess;

namespace AkariOS.Core.Registry;

/// <summary>Runs work as TrustedInstaller, for keys an admin can't change (Defender's): Invoke-AkariRegistryTrusted.</summary>
public interface ITrustedInstaller
{
    void Run(Action work);

    /// <summary>A program run as TrustedInstaller (Run-Trusted: schtasks for a task Windows keeps from an admin),
    /// waited for (a minute at most); its exit code.</summary>
    int Start(string exe, string arguments) => throw new NotSupportedException("this TrustedInstaller can't start programs");
}

/// <summary>
/// The real one: starts the TrustedInstaller service, borrows SYSTEM's token from winlogon.exe to open
/// TrustedInstaller.exe's, and runs the work on a thread impersonating it (registry calls on that thread are checked
/// against TrustedInstaller). No service command line is rewritten, unlike the PowerShell app's Run-Trusted.
/// </summary>
public sealed partial class TrustedInstaller : ITrustedInstaller
{
    public TrustedInstaller() => SystemGuard.Check("TrustedInstaller");

    public void Run(Action work)
    {
        EnablePrivilege("SeDebugPrivilege");
        EnablePrivilege("SeImpersonatePrivilege");
        var ti = StartService();
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using (var system = TokenOf(Process.GetProcessesByName("winlogon").First(p => p.SessionId == Process.GetCurrentProcess().SessionId)))
                    Impersonate(system);
                using (var trusted = TokenOf(Process.GetProcessById(ti)))
                    Impersonate(trusted);
                try { work(); }
                finally { RevertToSelf(); }
            }
            catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }
        });
        thread.Start();
        thread.Join();
        error?.Throw();
    }

    /// <summary>A process with a primary copy of TrustedInstaller.exe's token (CreateProcessWithTokenW, from a thread
    /// impersonating SYSTEM), no window, waited for a minute at most.</summary>
    public int Start(string exe, string arguments)
    {
        EnablePrivilege("SeDebugPrivilege");
        EnablePrivilege("SeImpersonatePrivilege");
        var ti = StartService();
        var code = -1;
        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                using (var system = TokenOf(Process.GetProcessesByName("winlogon").First(p => p.SessionId == Process.GetCurrentProcess().SessionId)))
                {
                    // CreateProcessAsUserW (the Safe Mode path: Secondary Logon isn't running there) needs these on the
                    // caller's effective token. Enable them on the SYSTEM impersonation token before impersonating;
                    // SetTokenInformation also needs SeTcbPrivilege. Best effort: creation reports what still lacks.
                    EnablePrivileges(system.Handle, "SeAssignPrimaryTokenPrivilege", "SeIncreaseQuotaPrivilege",
                        "SeTcbPrivilege", "SeIncreaseBasePriorityPrivilege");
                    Impersonate(system);
                }
                try
                {
                    using var primary = TokenOf(Process.GetProcessById(ti), TokenPrimary);
                    // TrustedInstaller.exe runs in session 0: a process created with its token would land there (and
                    // CreateProcessWithTokenW refuses a different session from the caller's). Move the duplicate to
                    // the console session first, while SYSTEM's token (SeTcbPrivilege) is impersonated. If that fails,
                    // CreateProcessAsUserW can still create it in TrustedInstaller's own session.
                    var session = unchecked((uint)Process.GetCurrentProcess().SessionId);
                    var moved = SetTokenInformation(primary.Handle, TokenSessionId, ref session, sizeof(uint));
                    var sessionError = moved ? 0 : Marshal.GetLastWin32Error();
                    var command = $"\"{exe}\" {arguments}";
                    // The process APIs may write to lpCommandLine: give each call its own unmanaged copy of the line.
                    var line = Marshal.StringToHGlobalUni(command);
                    try
                    {
                        var tokenError = sessionError;
                        ProcessInformation pi = default;
                        var firstSi = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
                        var created = moved && CreateProcessWithTokenW(primary.Handle, 0, IntPtr.Zero, line, CreateNoWindow,
                            IntPtr.Zero, IntPtr.Zero, ref firstSi, out pi);
                        if (!created)
                        {
                            if (moved) tokenError = Marshal.GetLastWin32Error();
                            // CreateProcessWithTokenW goes through the Secondary Logon service, which cannot run in
                            // Safe Mode (ERROR_NOT_SAFEBOOT_SERVICE, 1084), nor when that service is turned off.
                            // CreateProcessAsUserW creates the process directly with the token; the SYSTEM thread
                            // token has SeAssignPrimaryToken and SeIncreaseQuota enabled above.
                            Marshal.FreeHGlobal(line);
                            line = Marshal.StringToHGlobalUni(command);
                            var si = new StartupInfo { Size = Marshal.SizeOf<StartupInfo>() };
                            if (!CreateProcessAsUserW(primary.Handle, IntPtr.Zero, line, IntPtr.Zero, IntPtr.Zero, false, CreateNoWindow,
                                    IntPtr.Zero, IntPtr.Zero, ref si, out pi))
                            {
                                var error = Marshal.GetLastWin32Error();
                                throw new Win32Exception(error, $"{exe} did not start as TrustedInstaller ({new Win32Exception(error).Message}, error {error}; CreateProcessWithTokenW error {tokenError})");
                            }
                        }
                        try
                        {
                            WaitForSingleObject(pi.Process, 60_000);
                            code = GetExitCodeProcess(pi.Process, out var c) ? (int)c : -1;
                        }
                        finally { CloseHandle(pi.Process); CloseHandle(pi.Thread); }
                    }
                    finally { Marshal.FreeHGlobal(line); }
                }
                finally { RevertToSelf(); }
            }
            catch (Exception e) { error = ExceptionDispatchInfo.Capture(e); }
        });
        thread.Start();
        thread.Join();
        error?.Throw();
        return code;
    }

    private const int TokenPrimary = 1;
    private const int TokenSessionId = 12;
    private const uint CreateNoWindow = 0x08000000;

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfo
    {
        public int Size;
        public IntPtr Reserved, Desktop, Title;
        public int X, Y, XSize, YSize, XCountChars, YCountChars, FillAttribute, Flags;
        public short ShowWindow, Reserved2;
        public IntPtr Reserved3, StdInput, StdOutput, StdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr Process, Thread;
        public int ProcessId, ThreadId;
    }

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcessWithTokenW(IntPtr token, uint logonFlags, IntPtr application, IntPtr commandLine, uint creationFlags,
        IntPtr environment, IntPtr currentDirectory, ref StartupInfo startup, out ProcessInformation info);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcessAsUserW(IntPtr token, IntPtr application, IntPtr commandLine, IntPtr processAttributes, IntPtr threadAttributes,
        [MarshalAs(UnmanagedType.Bool)] bool inheritHandles, uint creationFlags, IntPtr environment, IntPtr currentDirectory,
        ref StartupInfo startup, out ProcessInformation info);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetTokenInformation(IntPtr token, int informationClass, ref uint information, int length);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial uint WaitForSingleObject(IntPtr handle, uint milliseconds);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(IntPtr process, out uint code);

    private static int StartService()
    {
        using var sc = new ServiceController("TrustedInstaller");
        if (sc.Status != ServiceControllerStatus.Running)
        {
            sc.Start();
            sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(20));
        }
        return Process.GetProcessesByName("TrustedInstaller").FirstOrDefault()?.Id
            ?? throw new InvalidOperationException("TrustedInstaller.exe is not running");
    }

    private sealed class Token(IntPtr handle) : IDisposable
    {
        public IntPtr Handle { get; } = handle;
        public void Dispose() => CloseHandle(Handle);
    }

    private static Token TokenOf(Process p, int type = TokenImpersonation)
    {
        using (p)
        {
            var process = OpenProcess(ProcessQueryInformation, false, (uint)p.Id);
            if (process == IntPtr.Zero) throw new Win32Exception(Marshal.GetLastWin32Error(), $"can't open {p.ProcessName}");
            try
            {
                if (!OpenProcessToken(process, TokenDuplicate | TokenQuery, out var token)) throw new Win32Exception(Marshal.GetLastWin32Error());
                try
                {
                    if (!DuplicateTokenEx(token, TokenAllAccess, IntPtr.Zero, SecurityImpersonation, type, out var dup))
                        throw new Win32Exception(Marshal.GetLastWin32Error());
                    return new Token(dup);
                }
                finally { CloseHandle(token); }
            }
            finally { CloseHandle(process); }
        }
    }

    private static void Impersonate(Token t)
    {
        if (!SetThreadToken(IntPtr.Zero, t.Handle)) throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    /// <summary>A privilege of a token turned on (the process's own, or an impersonation token being prepared).</summary>
    private static void EnableTokenPrivilege(IntPtr token, string name)
    {
        if (!LookupPrivilegeValueW(null, name, out var luid)) throw new Win32Exception(Marshal.GetLastWin32Error());
        var tp = new TokenPrivileges { Count = 1, Luid = luid, Attributes = SePrivilegeEnabled };
        Marshal.SetLastPInvokeError(0);
        if (!AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero)) throw new Win32Exception(Marshal.GetLastWin32Error());
        // AdjustTokenPrivileges returns true even when the token lacks the privilege: the error is ERROR_NOT_ALL_ASSIGNED (1300)
        var error = Marshal.GetLastPInvokeError();
        if (error != 0) throw new Win32Exception(error, $"the privilege {name} could not be enabled");
    }

    /// <summary>Best-effort enabling on a borrowed token: a missing one lets the operation report what it lacks.</summary>
    private static void EnablePrivileges(IntPtr token, params string[] names)
    {
        foreach (var name in names)
        {
            try { EnableTokenPrivilege(token, name); }
            catch (Win32Exception) { }
        }
    }

    /// <summary>A privilege of this process turned on (SeDebug here; the ISO Builder's hive loads: SeBackup, SeRestore).</summary>
    internal static void EnablePrivilege(string name)
    {
        if (!OpenProcessToken(Process.GetCurrentProcess().Handle, TokenAdjustPrivileges | TokenQuery, out var token)) throw new Win32Exception(Marshal.GetLastWin32Error());
        try { EnableTokenPrivilege(token, name); }
        finally { CloseHandle(token); }
    }

    private const uint ProcessQueryInformation = 0x0400;
    private const uint TokenAdjustPrivileges = 0x0020, TokenQuery = 0x0008, TokenDuplicate = 0x0002, TokenAllAccess = 0xF01FF;
    private const int SecurityImpersonation = 2, TokenImpersonation = 2;
    private const uint SePrivilegeEnabled = 0x2;

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TokenPrivileges
    {
        public uint Count;
        public Luid Luid;
        public uint Attributes;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr handle);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateTokenEx(IntPtr token, uint access, IntPtr attributes, int level, int type, out IntPtr dup);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetThreadToken(IntPtr thread, IntPtr token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool RevertToSelf();

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool LookupPrivilegeValueW(string? system, string name, out Luid luid);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AdjustTokenPrivileges(IntPtr token, [MarshalAs(UnmanagedType.Bool)] bool disableAll, ref TokenPrivileges state, uint length, IntPtr previous, IntPtr returned);
}
