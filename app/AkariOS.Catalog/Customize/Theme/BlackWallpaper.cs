using System.Drawing;
using System.Drawing.Imaging;
using AkariOS.Core.Data;
using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.Theme;

/// <summary>src/Tweaks/Customize/Theme/BlackWallpaper.ps1: a black JPEG the size of the main screen
/// (Windows\Web\AkariBlack\black.jpg, its own file, not the lock screen's) as the wallpaper, Fill, set for the real user
/// and shown now. One-click's wallpaper question puts it in theme-akarios-wallpaper's place. Revert = Windows' own
/// img0.jpg and the folder deleted.</summary>
[TweakCode("theme-black-wallpaper")]
public sealed class BlackWallpaper : ITweakCode
{
    private const string Desktop = @"HKCU:\Control Panel\Desktop";
    private const string Wallpapers = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers";

    private static string Windows(TweakContext c) => TweakServices.Folder(c.Services.Windows, "Windows");
    private static string Ours(TweakContext c) => Path.Combine(Windows(c), @"Web\AkariBlack\black.jpg");
    private static string Img0(TweakContext c) => Path.Combine(Windows(c), @"Web\Wallpaper\Windows\img0.jpg");

    public TweakState Detect(Tweak tweak, TweakContext c)
    {
        var w = DataValues.Text(c.Registry.GetValue(Desktop, "Wallpaper"));
        var file = Ours(c);
        if (string.Equals(w, file, StringComparison.OrdinalIgnoreCase) && File.Exists(file)) return TweakState.Optimized;
        return string.Equals(w, Img0(c), StringComparison.OrdinalIgnoreCase) ? TweakState.Default : TweakState.Custom;
    }

    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        var desktop = FileData.Need(c.Services.Desktop, "desktop");
        var (w, h) = desktop.ScreenSize();
        var file = Ours(c);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        using (var bmp = new Bitmap(Math.Max(w, 1), Math.Max(h, 1)))
        {
            using (var g = Graphics.FromImage(bmp)) g.Clear(Color.Black);
            bmp.Save(file, ImageFormat.Jpeg);
        }
        c.Registry.SetValue(Wallpapers, "BackgroundType", 0, "DWord");
        c.Registry.SetValue(Desktop, "WallpaperStyle", "10", "String");
        c.Registry.SetValue(Desktop, "TileWallpaper", "0", "String");
        c.Registry.SetValue(Desktop, "Wallpaper", file, "String");
        desktop.SetWallpaper(file);
    }

    public void Revert(Tweak tweak, TweakContext c, object? value)
    {
        var img0 = Img0(c);
        c.Registry.SetValue(Wallpapers, "BackgroundType", 0, "DWord");
        c.Registry.SetValue(Desktop, "WallpaperStyle", "10", "String");
        c.Registry.SetValue(Desktop, "TileWallpaper", "0", "String");
        c.Registry.SetValue(Desktop, "Wallpaper", img0, "String");
        FileData.Need(c.Services.Desktop, "desktop").SetWallpaper(img0);
        var dir = Path.GetDirectoryName(Ours(c))!;
        try { if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { c.Log.Write($"Warning: {dir} kept ({e.Message})"); }
    }
}
