using System.Runtime.InteropServices;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Live visual-feedback and desktop repaint calls through user32. Message duration is skipped when this process
/// runs elevated as a different user than the desktop user. Guarded against use under test.
/// </summary>
public sealed class WindowsSystemParametersControl : ISystemParametersControl
{
    private const uint SpiSetDeskWallpaper = 0x0014;
    private const uint SpiSetDragFullWindows = 0x0025;
    private const uint SpiSetFontSmoothing = 0x004B;
    private const uint SpiSetMessageDuration = 0x2015;
    private const uint SpiGetMessageDuration = 0x2015;
    private const uint SpiSetClientAreaAnimation = 0x1042;
    private const uint SpiSetMenuAnimation = 0x1003;
    private const uint SpiSetComboBoxAnimation = 0x1005;
    private const uint SpiSetListBoxSmoothScrolling = 0x1007;
    private const uint SpiSetSelectionFade = 0x1045;
    private const uint SpiSetToolTipAnimation = 0x1017;
    private const uint SpiSetCursorShadow = 0x101B;
    private const uint SpiSetDropShadow = 0x1025;
    private const uint SpiSetAnimation = 0x1049;
    private const uint SpifUpdateIniFile = 0x0001;
    private const uint SpifSendChange = 0x0002;
    private const int ColorBackground = 1;

    private readonly IInteractiveUserIdentity _identity;

    public WindowsSystemParametersControl(IInteractiveUserIdentity identity)
    {
        _identity = identity ?? throw new ArgumentNullException(nameof(identity));
        LiveSystemGuard.ThrowIfUnderTest("change live system parameters");
    }

    public bool ApplyLive(SystemParameter parameter, bool on)
    {
        switch (parameter)
        {
            case SystemParameter.MinimizeAnimation:
            {
                var info = new AnimationInfo
                {
                    Size = (uint)Marshal.SizeOf<AnimationInfo>(),
                    Minimize = on ? 1 : 0,
                };
                return SystemParametersInfoAnimation(SpiSetAnimation, info.Size, ref info, 0);
            }

            case SystemParameter.DragFullWindows:
                return SystemParametersInfoPointer(SpiSetDragFullWindows, on ? 1u : 0u, IntPtr.Zero, 0);

            case SystemParameter.FontSmoothing:
                return SystemParametersInfoPointer(SpiSetFontSmoothing, on ? 1u : 0u, IntPtr.Zero, 0);

            default:
            {
                var action = parameter switch
                {
                    SystemParameter.ClientAreaAnimation => SpiSetClientAreaAnimation,
                    SystemParameter.MenuAnimation => SpiSetMenuAnimation,
                    SystemParameter.ComboBoxAnimation => SpiSetComboBoxAnimation,
                    SystemParameter.ListBoxSmoothScrolling => SpiSetListBoxSmoothScrolling,
                    SystemParameter.SelectionFade => SpiSetSelectionFade,
                    SystemParameter.ToolTipAnimation => SpiSetToolTipAnimation,
                    SystemParameter.CursorShadow => SpiSetCursorShadow,
                    SystemParameter.DropShadow => SpiSetDropShadow,
                    _ => 0u,
                };
                return action != 0
                       && SystemParametersInfoPointer(action, 0, (IntPtr)(on ? 1 : 0), 0);
            }
        }
    }

    public bool SetMessageDuration(int seconds)
    {
        if (_identity.IsOtsElevation || seconds < 0)
        {
            return false;
        }

        return SystemParametersInfoPointer(
            SpiSetMessageDuration,
            0,
            (IntPtr)seconds,
            SpifUpdateIniFile | SpifSendChange);
    }

    public int? GetMessageDuration()
    {
        if (_identity.IsOtsElevation)
        {
            return null;
        }

        return SystemParametersInfoGetUInt(SpiGetMessageDuration, 0, out var seconds, 0)
            ? unchecked((int)seconds)
            : null;
    }

    public bool SendWallpaperChange(string path)
    {
        var buffer = Marshal.StringToHGlobalUni(path ?? string.Empty);
        try
        {
            // SPIF_UPDATEINIFILE stays out: the registry write already persists the value, and under elevation
            // it would persist to the wrong profile.
            return SystemParametersInfoPointer(SpiSetDeskWallpaper, 0, buffer, SpifSendChange);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    public bool SetBackgroundColor(uint colorRef)
        => SetSysColors(1, [ColorBackground], [colorRef]);

    [StructLayout(LayoutKind.Sequential)]
    private struct AnimationInfo
    {
        public uint Size;
        public int Minimize;
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoPointer(uint action, uint param, IntPtr data, uint winIni);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoAnimation(uint action, uint param, ref AnimationInfo data, uint winIni);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SystemParametersInfoGetUInt(uint action, uint param, out uint data, uint winIni);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetSysColors(int count, int[] indices, uint[] colors);
}
