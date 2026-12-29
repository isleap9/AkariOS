using System.IO;
using System.Security.Principal;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace AkariOS.App.Shell;

public sealed record WindowsAccount(string Name, string Subtitle, ImageSource? Picture);

/// <summary>
/// Reads the interactive Windows account name, account type and picture for the Settings-style sidebar header.
/// Read-only; falls back to the person glyph and a generic label when anything is unavailable.
/// </summary>
public static class WindowsAccountProfile
{
    public static WindowsAccount Load()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var raw = identity.Name ?? "";
        var slash = raw.LastIndexOf('\\');
        var domain = slash >= 0 ? raw[..slash] : "";
        var name = slash >= 0 ? raw[(slash + 1)..] : raw;
        if (string.IsNullOrWhiteSpace(name)) name = Environment.UserName;
        var sid = identity.User?.Value ?? "";
        return new WindowsAccount(name, Subtitle(sid, domain), Picture(sid));
    }

    private static string Subtitle(string sid, string domain)
    {
        try
        {
            if (!string.IsNullOrEmpty(sid))
            {
                using var key = Registry.Users.OpenSubKey($@"{sid}\Software\Microsoft\IdentityCRL\StoredIdentities");
                if (key is not null && key.SubKeyCount > 0) return "Microsoft account";
            }
        }
        catch
        {
            // fall through to the local/domain label
        }
        return !string.IsNullOrWhiteSpace(domain) && !string.Equals(domain, Environment.MachineName, StringComparison.OrdinalIgnoreCase)
            ? "Domain account"
            : "Local account";
    }

    private static ImageSource? Picture(string sid)
    {
        if (string.IsNullOrEmpty(sid)) return null;
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey($@"SOFTWARE\Microsoft\Windows\CurrentVersion\AccountPicture\Users\{sid}");
            foreach (var value in new[] { "Image192", "Image64", "Image48", "Image40", "Image32" })
            {
                if (key?.GetValue(value) is string path && !string.IsNullOrWhiteSpace(path) && File.Exists(path))
                    return new BitmapImage(new Uri(path)) { DecodePixelWidth = 96 };
            }
        }
        catch
        {
            // fall back to the glyph
        }
        return null;
    }
}
