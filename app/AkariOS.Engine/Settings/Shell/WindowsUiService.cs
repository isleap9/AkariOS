using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Live shell operations: process control, shell window probes, broadcasts, Num Lock sync and the graceful
/// shell-exit request. Guarded against use under test.
/// </summary>
public sealed class WindowsUiService : IWindowsUiService
{
    private const string ShellTrayWindowClass = "Shell_TrayWnd";
    private const string TrayNotifyWindowClass = "TrayNotifyWnd";
    private const string TaskbarRebarWindowClass = "ReBarWindow32";
    private const string ShellProcessName = "explorer";
    private const string KeyboardKey = @"HKEY_CURRENT_USER\Control Panel\Keyboard";

    private const uint HwndBroadcast = 0xFFFF;
    private const uint WmSettingChange = 0x001A;
    private const uint WmSysColorChange = 0x0012;
    private const uint WmThemeChanged = 0x031A;
    private const uint WmShellGracefulExit = 0x05B4;
    private const uint SmtoAbortIfHung = 0x0002;
    private const int NumLockIndicator = 0x02;
    private const int VirtualKeyNumLock = 0x90;
    private const uint KeyEventExtendedKey = 0x0001;
    private const uint KeyEventKeyUp = 0x0002;
    private const uint InputKeyboard = 1;
    private const ushort NumLockScanCode = 0x45;

    private readonly IRegistryAccess _registry;
    private readonly IAkariLogService _log;

    public WindowsUiService(IRegistryAccess registry, IAkariLogService log)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _log = log ?? throw new ArgumentNullException(nameof(log));
        LiveSystemGuard.ThrowIfUnderTest("control the Windows shell");
    }

    public bool IsProcessRunning(string processName)
    {
        try
        {
            var processes = Process.GetProcessesByName(processName);
            var running = processes.Length > 0;
            foreach (var process in processes)
            {
                process.Dispose();
            }

            return running;
        }
        catch (Exception ex)
        {
            _log.Error($"Error checking whether process '{processName}' is running.", ex);
            return false;
        }
    }

    public void KillProcess(string processName)
    {
        try
        {
            foreach (var process in Process.GetProcessesByName(processName))
            {
                try
                {
                    process.Kill();
                }
                catch (Exception ex) when (ex is InvalidOperationException or global::System.ComponentModel.Win32Exception)
                {
                    _log.Info($"Killing '{processName}': {ex.Message}");
                }
                finally
                {
                    process.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to kill process '{processName}'.", ex);
        }
    }

    public bool KillProcessAndWait(string processName, int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        try
        {
            foreach (var process in Process.GetProcessesByName(processName))
            {
                try
                {
                    process.Kill();
                    // Kill only requests termination; wait so the next "is it running" poll sees the truth.
                    var remaining = (int)Math.Max(0, deadline - Environment.TickCount64);
                    if (!process.WaitForExit(remaining))
                    {
                        _log.Warning($"Process '{processName}' did not exit within the timeout.");
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or global::System.ComponentModel.Win32Exception)
                {
                    _log.Info($"Killing '{processName}': {ex.Message}");
                }
                finally
                {
                    process.Dispose();
                }
            }

            return !IsProcessRunning(processName);
        }
        catch (Exception ex)
        {
            _log.Error($"Failed to kill process '{processName}'.", ex);
            return false;
        }
    }

    public bool IsShellWindowAlive()
    {
        try
        {
            return FindWindowW(ShellTrayWindowClass, null) != IntPtr.Zero;
        }
        catch (Exception ex)
        {
            // Fail closed: claiming a shell is alive off a failed probe would leave the user with no taskbar.
            _log.Warning($"Shell window probe failed: {ex.Message}");
            return false;
        }
    }

    public bool IsShellReady()
    {
        try
        {
            var taskbar = FindWindowW(ShellTrayWindowClass, null);
            if (taskbar == IntPtr.Zero)
            {
                return false;
            }

            return FindWindowExW(taskbar, IntPtr.Zero, TrayNotifyWindowClass, null) != IntPtr.Zero
                   && FindWindowExW(taskbar, IntPtr.Zero, TaskbarRebarWindowClass, null) != IntPtr.Zero;
        }
        catch (Exception ex)
        {
            _log.Warning($"Shell readiness probe failed: {ex.Message}");
            return false;
        }
    }

    public bool TryGracefulShellExit(int timeoutMs)
    {
        var deadline = Environment.TickCount64 + timeoutMs;
        try
        {
            var taskbar = FindWindowW(ShellTrayWindowClass, null);
            if (taskbar == IntPtr.Zero)
            {
                _log.Info("No taskbar window found; nothing to ask to exit gracefully.");
                return false;
            }

            // Take the process handles first: after the exit request there may be nothing left to enumerate.
            var processes = Process.GetProcessesByName(ShellProcessName);
            if (processes.Length == 0)
            {
                return false;
            }

            try
            {
                if (!PostMessageW(taskbar, WmShellGracefulExit, IntPtr.Zero, IntPtr.Zero))
                {
                    _log.Info("Posting the graceful shell-exit message failed.");
                    return false;
                }

                var allExited = true;
                foreach (var process in processes)
                {
                    try
                    {
                        var remaining = (int)Math.Max(0, deadline - Environment.TickCount64);
                        if (!process.WaitForExit(remaining))
                        {
                            allExited = false;
                        }
                    }
                    catch (Exception ex) when (ex is InvalidOperationException or global::System.ComponentModel.Win32Exception)
                    {
                        // Cannot prove it exited, so report failure and let the caller terminate it.
                        _log.Info($"Waiting for Explorer to exit gracefully: {ex.Message}");
                        allExited = false;
                    }
                }

                return allExited;
            }
            finally
            {
                foreach (var process in processes)
                {
                    process.Dispose();
                }
            }
        }
        catch (Exception ex)
        {
            _log.Error("Graceful Explorer exit failed; the caller falls back to terminating it.", ex);
            return false;
        }
    }

    public void BroadcastShellRefresh()
    {
        try
        {
            // Payload-free, so SendNotifyMessage returns immediately however many windows are open.
            SendNotifyMessageW((IntPtr)HwndBroadcast, WmSettingChange, IntPtr.Zero, IntPtr.Zero);
        }
        catch (Exception ex)
        {
            _log.Error("Error broadcasting the shell refresh.", ex);
        }
    }

    public void BroadcastThemeRefresh()
    {
        try
        {
            SendNotifyMessageW((IntPtr)HwndBroadcast, WmSysColorChange, IntPtr.Zero, IntPtr.Zero);
            SendNotifyMessageW((IntPtr)HwndBroadcast, WmThemeChanged, IntPtr.Zero, IntPtr.Zero);
            BroadcastSettingChange("ImmersiveColorSet", 100);
        }
        catch (Exception ex)
        {
            _log.Error("Error broadcasting the theme refresh.", ex);
        }
    }

    public void BroadcastAccessibilitySettingChange() => BroadcastSettingChange("Accessibility");

    public void BroadcastRegionalSettingChange() => BroadcastSettingChange("intl");

    public void BroadcastEnvironmentChange() => BroadcastSettingChange("Environment");

    public void MatchNumLockToSavedValue()
    {
        try
        {
            if (_registry.GetValue(KeyboardKey, "InitialKeyboardIndicators") is not string raw
                || !long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var saved))
            {
                return;
            }

            var wantOn = (saved & NumLockIndicator) != 0;
            var isOn = (GetKeyState(VirtualKeyNumLock) & 1) != 0;
            if (wantOn == isOn)
            {
                return;
            }

            // Num Lock is an extended key; scan code 0x45 is what the keyboard itself sends.
            Input[] inputs =
            [
                NumLockInput(KeyEventExtendedKey),
                NumLockInput(KeyEventExtendedKey | KeyEventKeyUp),
            ];
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>());
        }
        catch (Exception ex)
        {
            _log.Error("Error matching Num Lock to the saved setting.", ex);
        }
    }

    private static void BroadcastSettingChange(string area, uint timeoutMs = 1000)
    {
        var pointer = Marshal.StringToHGlobalUni(area);
        try
        {
            SendMessageTimeoutW((IntPtr)HwndBroadcast, WmSettingChange, IntPtr.Zero, pointer, SmtoAbortIfHung, timeoutMs, out _);
        }
        finally
        {
            Marshal.FreeHGlobal(pointer);
        }
    }

    private static Input NumLockInput(uint flags) => new()
    {
        Type = InputKeyboard,
        Data = new InputUnion
        {
            Keyboard = new KeyboardInput
            {
                VirtualKey = VirtualKeyNumLock,
                ScanCode = NumLockScanCode,
                Flags = KeyEventExtendedKey | flags,
            },
        },
    };

    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public InputUnion Data;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct InputUnion
    {
        [FieldOffset(0)]
        public MouseInput Mouse;

        [FieldOffset(0)]
        public KeyboardInput Keyboard;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MouseInput
    {
        public int Dx;
        public int Dy;
        public uint MouseData;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public IntPtr ExtraInfo;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindowW(string? className, string? windowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string? className, string? windowName);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SendNotifyMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SendMessageTimeoutW(
        IntPtr window,
        uint message,
        IntPtr wParam,
        IntPtr lParam,
        uint flags,
        uint timeout,
        out IntPtr result);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);


}
