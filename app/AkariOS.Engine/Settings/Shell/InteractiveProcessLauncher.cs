using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Captures the interactive shell user's primary token from the explorer.exe process in the active console
/// session and launches processes with it, so an elevated app can relaunch Explorer at the user's integrity
/// (on the interactive desktop, with the user's environment). Guarded against use under test.
/// </summary>
public sealed class LiveInteractiveProcessLauncher : IInteractiveProcessLauncher
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint TokenDuplicate = 0x0002;
    private const uint TokenQuery = 0x0008;
    private const uint TokenAllAccess = 0xF01FF;
    private const int TokenSessionId = 12;
    private const int SecurityImpersonation = 2;
    private const int TokenPrimary = 1;
    private const uint LogonWithProfile = 0x00000001;
    private const uint CreateUnicodeEnvironment = 0x00000400;

    // Explorer must be relaunched on the interactive desktop; a null lpDesktop can leave the new process on
    // the caller's inherited desktop instead of the visible WinSta0\Default one.
    private const string InteractiveDesktop = "winsta0\\default";

    private readonly IAkariLogService _log;

    public LiveInteractiveProcessLauncher(IAkariLogService log)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
        LiveSystemGuard.ThrowIfUnderTest("launch processes as the interactive user");
    }

    public IShellRelaunchToken? CaptureShellToken()
    {
        var sessionId = WtsGetActiveConsoleSessionId();
        if (sessionId == 0xFFFFFFFF)
        {
            _log.Warning("No active console session; cannot capture the shell token.");
            return null;
        }

        try
        {
            foreach (var process in Process.GetProcessesByName("explorer"))
            {
                using (process)
                {
                    try
                    {
                        // Skip another logged-in user's shell when more than one session has an Explorer.
                        if (ProcessIdToSessionId((uint)process.Id, out var processSession) && processSession != sessionId)
                        {
                            continue;
                        }

                        var processHandle = OpenProcess(ProcessQueryLimitedInformation, false, process.Id);
                        var ownsProcessHandle = processHandle != IntPtr.Zero;
                        if (!ownsProcessHandle)
                        {
                            // Fallback for builds where the limited-information handle is refused: let the
                            // Process object open its own handle (disposed with the process below).
                            processHandle = process.Handle;
                        }

                        try
                        {
                            if (!OpenProcessToken(processHandle, TokenDuplicate | TokenQuery, out var token))
                            {
                                _log.Warning($"OpenProcessToken failed for explorer.exe (PID {process.Id}, error {Marshal.GetLastWin32Error()}).");
                                continue;
                            }

                            try
                            {
                                if (!GetTokenInformation(token, TokenSessionId, out uint tokenSession, sizeof(uint), out _)
                                    || tokenSession != sessionId)
                                {
                                    continue;
                                }

                                if (DuplicateTokenEx(token, TokenAllAccess, IntPtr.Zero, SecurityImpersonation, TokenPrimary, out var primary))
                                {
                                    _log.Info($"Captured the shell token from explorer.exe (PID {process.Id}).");
                                    return new ShellRelaunchToken(primary, _log);
                                }

                                _log.Warning($"Failed to duplicate the shell token (error {Marshal.GetLastWin32Error()}).");
                            }
                            finally
                            {
                                CloseHandle(token);
                            }
                        }
                        finally
                        {
                            if (ownsProcessHandle)
                            {
                                CloseHandle(processHandle);
                            }
                        }
                    }
                    catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException)
                    {
                        _log.Warning($"Reading explorer.exe (PID {process.Id}) failed: {ex.Message}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _log.Error("Failed to enumerate explorer.exe processes for the shell token.", ex);
        }

        _log.Warning("No usable explorer.exe was found to capture the shell token from.");
        return null;
    }

    public void LaunchPartiallyElevatedFallback(string fileName, string arguments = "")
    {
        using (var token = CaptureShellToken())
        {
            if (token is not null && token.TryLaunch(fileName, arguments))
            {
                return;
            }
        }

        // Last resort: a shell launch from this (elevated) process. It cannot bring back an unelevated shell on
        // every Windows build, so it is only tried after the token paths failed; failures are logged, not thrown.
        try
        {
            _log.Warning($"Launching '{fileName}' with a shell launch because no interactive token was usable.");
            Process.Start(new ProcessStartInfo(fileName)
            {
                Arguments = arguments,
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            _log.Error($"Shell launch of '{fileName}' failed.", ex);
        }
    }

    private static bool TryLaunchWithToken(IntPtr token, string fileName, string arguments, out uint processId, out int error)
    {
        processId = 0;
        error = 0;
        var commandLine = string.IsNullOrEmpty(arguments) ? $"\"{fileName}\"" : $"\"{fileName}\" {arguments}";
        var commandLinePtr = IntPtr.Zero;
        var desktopPtr = IntPtr.Zero;
        var environment = IntPtr.Zero;
        try
        {
            // CreateProcessWithTokenW writes into lpCommandLine and reads lpDesktop for the whole call, so both
            // live in unmanaged memory instead of marshaled managed strings.
            commandLinePtr = Marshal.StringToHGlobalUni(commandLine);
            desktopPtr = Marshal.StringToHGlobalUni(InteractiveDesktop);

            var creationFlags = 0u;
            if (CreateEnvironmentBlock(out environment, token, false) && environment != IntPtr.Zero)
            {
                creationFlags = CreateUnicodeEnvironment;
            }
            else
            {
                environment = IntPtr.Zero;
            }

            var startup = new StartupInfo
            {
                Size = Marshal.SizeOf<StartupInfo>(),
                Desktop = desktopPtr,
            };

            if (!CreateProcessWithTokenW(
                    token,
                    LogonWithProfile,
                    IntPtr.Zero,
                    commandLinePtr,
                    creationFlags,
                    environment,
                    IntPtr.Zero,
                    ref startup,
                    out var processInfo))
            {
                error = Marshal.GetLastWin32Error();
                return false;
            }

            processId = processInfo.ProcessId;
            CloseHandle(processInfo.Thread);
            CloseHandle(processInfo.Process);
            return true;
        }
        finally
        {
            if (environment != IntPtr.Zero)
            {
                DestroyEnvironmentBlock(environment);
            }

            if (desktopPtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(desktopPtr);
            }

            if (commandLinePtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(commandLinePtr);
            }
        }
    }

    private sealed class ShellRelaunchToken : IShellRelaunchToken
    {
        private readonly IAkariLogService _log;
        private IntPtr _token;

        public ShellRelaunchToken(IntPtr token, IAkariLogService log)
        {
            _token = token;
            _log = log;
        }

        public bool TryLaunch(string fileName, string arguments = "")
        {
            if (_token == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                if (!TryLaunchWithToken(_token, fileName, arguments, out var processId, out var error))
                {
                    _log.Warning($"CreateProcessWithTokenW failed for '{fileName}' (error {error}).");
                    return false;
                }

                _log.Info($"Launched '{fileName}' as the interactive shell user (PID {processId}).");
                return true;
            }
            catch (Exception ex)
            {
                _log.Error($"Failed to relaunch '{fileName}' with the shell token.", ex);
                return false;
            }
        }

        public void Dispose()
        {
            if (_token != IntPtr.Zero)
            {
                CloseHandle(_token);
                _token = IntPtr.Zero;
            }
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Size;
        public IntPtr Reserved;
        public IntPtr Desktop;
        public IntPtr Title;
        public int X;
        public int Y;
        public int XSize;
        public int YSize;
        public int XCountChars;
        public int YCountChars;
        public int FillAttribute;
        public int Flags;
        public short ShowWindow;
        public short Reserved2;
        public IntPtr Reserved2Pointer;
        public IntPtr StdInput;
        public IntPtr StdOutput;
        public IntPtr StdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public IntPtr Process;
        public IntPtr Thread;
        public uint ProcessId;
        public uint ThreadId;
    }

    [DllImport("kernel32.dll", EntryPoint = "WTSGetActiveConsoleSessionId")]
    private static extern uint WtsGetActiveConsoleSessionId();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ProcessIdToSessionId(uint processId, out uint sessionId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, int processId);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr handle);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool OpenProcessToken(IntPtr process, uint desiredAccess, out IntPtr token);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetTokenInformation(IntPtr token, int informationClass, out uint information, int informationLength, out int returnLength);

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DuplicateTokenEx(
        IntPtr existingToken,
        uint desiredAccess,
        IntPtr tokenAttributes,
        int impersonationLevel,
        int tokenType,
        out IntPtr newToken);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateProcessWithTokenW(
        IntPtr token,
        uint logonFlags,
        IntPtr applicationName,
        IntPtr commandLine,
        uint creationFlags,
        IntPtr environment,
        IntPtr currentDirectory,
        ref StartupInfo startupInfo,
        out ProcessInformation processInformation);

    [DllImport("userenv.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CreateEnvironmentBlock(out IntPtr environment, IntPtr token, [MarshalAs(UnmanagedType.Bool)] bool inherit);

    [DllImport("userenv.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyEnvironmentBlock(IntPtr environment);
}
