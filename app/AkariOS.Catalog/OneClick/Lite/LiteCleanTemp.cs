using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>The lite setup script's temporary file cleanup (Disk Cleanup is lite-disk-cleanup).</summary>
[TweakCode("lite-clean-temp")]
public sealed class LiteCleanTemp : ITweakCode
{
    public void Apply(Tweak tweak, TweakContext c, object? value)
    {
        if (UserFolders.Get(c.Registry, "Local AppData", c.Services.UserSid) is { } local) Empty(Path.Combine(local, "Temp"), c);
    }

    private static void Empty(string folder, TweakContext c)
    {
        if (!Directory.Exists(folder)) return;
        foreach (var e in Directory.EnumerateFileSystemEntries(folder).ToList())
        {
            // a single-file app runs from native libraries unpacked under %TEMP%\.net: never delete those
            if (string.Equals(Path.GetFileName(e), ".net", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(Path.GetFullPath(Path.GetDirectoryName(e) ?? ""), Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase))
                continue;
            try
            {
                if (Directory.Exists(e)) Directory.Delete(e, recursive: true);
                else if (File.Exists(e)) File.Delete(e);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                c.Log.WriteFile($"Clean: {e} kept ({ex.Message})");
            }
        }
    }
}
