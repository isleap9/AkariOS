using System.Runtime.InteropServices;
using AkariOS.Core;

namespace AkariOS.App.Shell;

/// <summary>The live desktop wallpaper API (IDesktopWallpaper COM): slideshow album/fit/interval/shuffle and solid colour.</summary>
public static class DesktopBackgroundLive
{
    private const int ShuffleImages = 1;
    private const uint FileSystemPath = 0x80058000;
    private static readonly Guid DesktopWallpaperClsid = new("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD");
    private static readonly Guid ShellItemIid = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");
    private static readonly Guid ShellItemArrayIid = new("B63EA76D-1F85-456F-A19C-48159EFA858B");

    public static void SetSlideshow(string folder, int position, int intervalMs, bool shuffle)
    {
        if (SystemGuard.UnderTest || !OperatingSystem.IsWindows()) return;
        using var desktop = Open();
        using var album = ShellItems.ForFolder(folder);
        desktop.Instance.SetSlideshow(album.Instance);
        desktop.Instance.SetSlideshowOptions(shuffle ? ShuffleImages : 0, (uint)Math.Max(0, intervalMs));
        desktop.Instance.SetPosition(position);
    }

    public static string? CurrentSlideshowFolder()
    {
        if (SystemGuard.UnderTest || !OperatingSystem.IsWindows()) return null;
        try
        {
            using var desktop = Open();
            var items = desktop.Instance.GetSlideshow();
            if (items is null) return null;
            try
            {
                if (items.GetCount() == 0) return null;
                var item = items.GetItemAt(0);
                try { return item.GetDisplayName(FileSystemPath); }
                finally { Release(item); }
            }
            finally { Release(items); }
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or NotSupportedException) { return null; }
    }

    public static void SetPosition(int position)
    {
        if (SystemGuard.UnderTest || !OperatingSystem.IsWindows()) return;
        using var desktop = Open();
        desktop.Instance.SetPosition(position);
    }

    public static void SetSlideshowOptions(int intervalMs, bool shuffle)
    {
        if (SystemGuard.UnderTest || !OperatingSystem.IsWindows()) return;
        using var desktop = Open();
        desktop.Instance.SetSlideshowOptions(shuffle ? ShuffleImages : 0, (uint)Math.Max(0, intervalMs));
    }

    public static void SetBackgroundColor(uint colorRef)
    {
        if (SystemGuard.UnderTest || !OperatingSystem.IsWindows()) return;
        using var desktop = Open();
        desktop.Instance.SetBackgroundColor(colorRef);
    }

    private static Wallpaper Open()
    {
        var type = Type.GetTypeFromCLSID(DesktopWallpaperClsid) ?? throw new InvalidOperationException("The desktop wallpaper COM class is not registered.");
        var instance = Activator.CreateInstance(type) ?? throw new InvalidOperationException("The desktop wallpaper COM object could not be created.");
        if (instance is not IDesktopWallpaperNative desktop)
        {
            Release(instance);
            throw new InvalidOperationException("The desktop wallpaper COM object does not expose IDesktopWallpaper.");
        }
        return new Wallpaper(desktop);
    }

    private static void Release(object? com)
    {
        if (com is not null && Marshal.IsComObject(com)) Marshal.ReleaseComObject(com);
    }

    private sealed class Wallpaper(IDesktopWallpaperNative instance) : IDisposable
    {
        public IDesktopWallpaperNative Instance { get; } = instance;
        public void Dispose() => Release(Instance);
    }

    private sealed class ShellItems(IShellItemArrayNative instance) : IDisposable
    {
        public IShellItemArrayNative Instance { get; } = instance;
        public static ShellItems ForFolder(string folder)
        {
            var itemIid = ShellItemIid;
            var arrayIid = ShellItemArrayIid;
            Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(folder, IntPtr.Zero, ref itemIid, out var item));
            try
            {
                Marshal.ThrowExceptionForHR(SHCreateShellItemArrayFromShellItem(item, ref arrayIid, out var items));
                return new ShellItems(items);
            }
            finally { Release(item); }
        }
        public void Dispose() => Release(Instance);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemNative
    {
        void BindToHandler(IntPtr bindContext, ref Guid handler, ref Guid riid, out IntPtr result);
        void GetParent(out IntPtr parent);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetDisplayName(uint sigdnName);
        void GetAttributes(uint mask, out uint attributes);
        int Compare(IntPtr other, uint hint);
    }

    [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemArrayNative
    {
        void BindToHandler(IntPtr bindContext, ref Guid handler, ref Guid riid, out IntPtr result);
        void GetPropertyStore(int flags, ref Guid riid, out IntPtr result);
        void GetPropertyDescriptionList(IntPtr keyType, ref Guid riid, out IntPtr result);
        void GetAttributes(int attributeFlags, uint mask, out uint attributes);
        uint GetCount();
        IShellItemNative GetItemAt(uint index);
        void EnumItems(out IntPtr items);
    }

    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaperNative
    {
        void SetWallpaper(IntPtr monitorId, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetWallpaper(IntPtr monitorId);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetMonitorDevicePathAt(uint monitorIndex);
        uint GetMonitorDevicePathCount();
        void GetMonitorRect(IntPtr monitorId, IntPtr displayRect);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
        void SetPosition(int position);
        int GetPosition();
        void SetSlideshow(IShellItemArrayNative items);
        IShellItemArrayNative GetSlideshow();
        void SetSlideshowOptions(int options, uint slideshowTick);
        void GetSlideshowOptions(out int options, out uint slideshowTick);
        void AdvanceSlideshow(IntPtr monitorId, int direction);
        int GetStatus();
        void Enable(int enable);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateItemFromParsingName(string path, IntPtr bindContext, ref Guid riid, out IShellItemNative item);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int SHCreateShellItemArrayFromShellItem(IShellItemNative item, ref Guid riid, out IShellItemArrayNative items);
}
