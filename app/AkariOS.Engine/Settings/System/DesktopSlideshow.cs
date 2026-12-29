using System.Runtime.InteropServices;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>Raw shell wallpaper COM calls for the slideshow.</summary>
public interface IDesktopSlideshowBackend
{
    void Set(string folder, int position, int intervalMs, bool shuffle);

    string? CurrentFolder();
}

/// <summary>
/// Logic wrapper over the slideshow backend: refuses under over-the-shoulder elevation (COM acts on the calling
/// process's profile), verifies the album folder exists, and applies the saved fit, interval and shuffle values.
/// </summary>
public sealed class DesktopSlideshowSetter : ISlideshowSetter
{
    private const int DefaultIntervalMs = 1_800_000;

    private readonly IDesktopSlideshowBackend _backend;
    private readonly IRegistryAccess _registry;
    private readonly IInteractiveUserIdentity _identity;
    private readonly IAkariLogService _log;

    public DesktopSlideshowSetter(
        IDesktopSlideshowBackend backend,
        IRegistryAccess registry,
        IInteractiveUserIdentity identity,
        IAkariLogService log)
    {
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _identity = identity ?? throw new ArgumentNullException(nameof(identity));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public bool Set(string folder)
    {
        if (_identity.IsOtsElevation)
        {
            _log.Error("A slideshow cannot be set while this process runs as a different user than the desktop user.");
            return false;
        }

        if (!Directory.Exists(folder))
        {
            _log.Error($"Slideshow album folder not found: '{folder}'.");
            return false;
        }

        var interval = _registry.GetValue(DesktopRefresher.SlideshowKey, "Interval") as int? ?? DefaultIntervalMs;
        var shuffle = _registry.GetValue(DesktopRefresher.SlideshowKey, "Shuffle") is int value && value != 0;
        var position = DesktopRefresher.WallpaperPosition(
            _registry.GetValue(DesktopRefresher.DesktopKey, "WallpaperStyle") as string,
            _registry.GetValue(DesktopRefresher.DesktopKey, "TileWallpaper") as string);

        try
        {
            _backend.Set(folder, position, interval, shuffle);
            _log.Info($"Desktop background set to a slideshow of '{folder}'.");
            return true;
        }
        catch (Exception ex)
        {
            _log.Error($"Could not set the slideshow of '{folder}': {ex.Message}", ex);
            return false;
        }
    }

    public string? CurrentFolder()
    {
        try
        {
            return _backend.CurrentFolder() is { Length: > 0 } folder ? folder : null;
        }
        catch (Exception ex) when (ex is COMException or InvalidOperationException)
        {
            return null;
        }
    }
}

/// <summary>Live IDesktopWallpaper slideshow backend. Guarded against use under test.</summary>
public sealed class WindowsDesktopSlideshowBackend : IDesktopSlideshowBackend
{
    private const int ShuffleImages = 1;
    private const uint FileSystemPath = 0x80058000;
    private static readonly Guid DesktopWallpaperClsid = new("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD");
    private static readonly Guid ShellItemIid = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");
    private static readonly Guid ShellItemArrayIid = new("B63EA76D-1F85-456F-A19C-48159EFA858B");

    public WindowsDesktopSlideshowBackend()
    {
        LiveSystemGuard.ThrowIfUnderTest("set the desktop slideshow");
    }

    public void Set(string folder, int position, int intervalMs, bool shuffle)
    {
        using var desktop = Wallpaper.Open();
        using var album = ShellItemArray.ForFolder(folder);
        // SetSlideshow takes the container item itself, not the pictures inside it.
        desktop.Instance.SetSlideshow(album.Instance);
        desktop.Instance.SetSlideshowOptions(shuffle ? ShuffleImages : 0, (uint)intervalMs);
        desktop.Instance.SetPosition(position);
    }

    public string? CurrentFolder()
    {
        using var desktop = Wallpaper.Open();
        var items = desktop.Instance.GetSlideshow();
        if (items is null)
        {
            return null;
        }

        try
        {
            if (items.GetCount() == 0)
            {
                return null;
            }

            var item = items.GetItemAt(0);
            try
            {
                return item.GetDisplayName(FileSystemPath);
            }
            finally
            {
                Release(item);
            }
        }
        finally
        {
            Release(items);
        }
    }

    private static void Release(object? comObject)
    {
        if (comObject is not null && Marshal.IsComObject(comObject))
        {
            Marshal.ReleaseComObject(comObject);
        }
    }

    private sealed class Wallpaper : IDisposable
    {
        private Wallpaper(IDesktopWallpaperNative instance) => Instance = instance;

        public IDesktopWallpaperNative Instance { get; }

        public static Wallpaper Open()
        {
            var type = Type.GetTypeFromCLSID(DesktopWallpaperClsid)
                ?? throw new InvalidOperationException("The Windows desktop wallpaper COM class is not registered.");
            var instance = Activator.CreateInstance(type)
                ?? throw new InvalidOperationException("The Windows desktop wallpaper COM class could not be created.");
            if (instance is not IDesktopWallpaperNative desktop)
            {
                Release(instance);
                throw new InvalidOperationException("The desktop wallpaper COM object does not expose IDesktopWallpaper.");
            }

            return new Wallpaper(desktop);
        }

        public void Dispose() => Release(Instance);
    }

    private sealed class ShellItemArray : IDisposable
    {
        private ShellItemArray(IShellItemArrayNative instance) => Instance = instance;

        public IShellItemArrayNative Instance { get; }

        public static ShellItemArray ForFolder(string folder)
        {
            var itemIid = ShellItemIid;
            var arrayIid = ShellItemArrayIid;
            Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(folder, IntPtr.Zero, ref itemIid, out var item));
            try
            {
                Marshal.ThrowExceptionForHR(SHCreateShellItemArrayFromShellItem(item, ref arrayIid, out var items));
                return new ShellItemArray(items);
            }
            finally
            {
                Release(item);
            }
        }

        public void Dispose() => Release(Instance);
    }

    [ComImport]
    [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemNative
    {
        void BindToHandler(IntPtr bindContext, ref Guid handler, ref Guid riid, out IntPtr result);
        void GetParent(out IntPtr parent);
        [return: MarshalAs(UnmanagedType.LPWStr)]
        string GetDisplayName(uint sigdnName);
        void GetAttributes(uint mask, out uint attributes);
        int Compare(IntPtr other, uint hint);
    }

    [ComImport]
    [Guid("B63EA76D-1F85-456F-A19C-48159EFA858B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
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

    [ComImport]
    [Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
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
    private static extern int SHCreateItemFromParsingName(
        string path,
        IntPtr bindContext,
        ref Guid riid,
        out IShellItemNative item);

    [DllImport("shell32.dll", ExactSpelling = true)]
    private static extern int SHCreateShellItemArrayFromShellItem(
        IShellItemNative item,
        ref Guid riid,
        out IShellItemArrayNative items);
}
