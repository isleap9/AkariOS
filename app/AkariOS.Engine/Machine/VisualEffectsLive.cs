using System.Runtime.InteropServices;
using AkariOS.Core.Registry;
using AkariOS.Core.Tweaks;

namespace AkariOS.Core.Machine;

/// <summary>
/// Applies the visual-effects registry changes to the running desktop through SystemParametersInfo, so effects
/// change right away without signing out or restarting Explorer. The registry remains the saved state for Detection.
/// </summary>
public static class VisualEffectsLive
{
    private const uint SpiSetDragFullWindows = 0x0025;
    private const uint SpiSetFontSmoothing = 0x004B;
    private const uint SpiSetAnimation = 0x0049;
    private const uint SpiSetMenuAnimation = 0x1003;
    private const uint SpiSetComboBoxAnimation = 0x1005;
    private const uint SpiSetListBoxSmoothScrolling = 0x1007;
    private const uint SpiSetToolTipAnimation = 0x1017;
    private const uint SpiSetCursorShadow = 0x101B;
    private const uint SpiSetDropShadow = 0x1025;
    private const uint SpiSetClientAreaAnimation = 0x1043;
    private const uint SpiSetSelectionFade = 0x1045;

    [StructLayout(LayoutKind.Sequential)]
    private struct AnimationInfo
    {
        public uint Size;
        public int Minimize;
    }

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SpiPointer(uint action, uint param, IntPtr data, uint winIni);

    [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SpiAnimation(uint action, uint param, ref AnimationInfo data, uint winIni);

    /// <summary>Push the current visual-effects registry values to the live desktop (a no-op under tests).</summary>
    public static void Apply(TweakContext c)
    {
        if (SystemGuard.UnderTest) return;
        var reg = c.Registry;
        static string Text(RegistryEngine reg, string path, string name) => reg.GetValue(path, name)?.ToString() ?? "";
        const string desktop = @"HKCU:\Control Panel\Desktop";
        const string metrics = @"HKCU:\Control Panel\Desktop\WindowMetrics";

        var mask = reg.GetValue(desktop, "UserPreferencesMask") as byte[] ?? [0x9e, 0x3e, 0x07, 0x80, 0x12, 0, 0, 0];
        bool Bit(int index, byte bit) => index < mask.Length && (mask[index] & bit) != 0;

        var minAnimate = Text(reg, metrics, "MinAnimate") is var m && m.Length > 0 ? m != "0" : true;
        var info = new AnimationInfo { Size = (uint)Marshal.SizeOf<AnimationInfo>(), Minimize = minAnimate ? 1 : 0 };
        SpiAnimation(SpiSetAnimation, info.Size, ref info, 0);

        var dragFull = Text(reg, desktop, "DragFullWindows") is var d && d.Length > 0 ? d != "0" : true;
        SpiPointer(SpiSetDragFullWindows, dragFull ? 1u : 0u, IntPtr.Zero, 0);

        var smoothFonts = Text(reg, desktop, "FontSmoothing") is var f && f.Length > 0 ? f != "0" : true;
        SpiPointer(SpiSetFontSmoothing, smoothFonts ? 1u : 0u, IntPtr.Zero, 0);

        SetBool(SpiSetClientAreaAnimation, Bit(4, 0x02));
        SetBool(SpiSetMenuAnimation, Bit(0, 0x02));
        SetBool(SpiSetComboBoxAnimation, Bit(0, 0x04));
        SetBool(SpiSetListBoxSmoothScrolling, Bit(0, 0x08));
        SetBool(SpiSetSelectionFade, Bit(1, 0x04));
        SetBool(SpiSetToolTipAnimation, Bit(1, 0x08));
        SetBool(SpiSetCursorShadow, Bit(1, 0x20));
        SetBool(SpiSetDropShadow, Bit(2, 0x04));
    }

    private static void SetBool(uint action, bool on) =>
        SpiPointer(action, 0, on ? (IntPtr)1 : IntPtr.Zero, 0);
}
