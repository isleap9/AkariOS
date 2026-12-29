using AkariOS.Core.Catalog;
using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Customize.Apps;

/// <summary>
/// What the Customize › Apps Tweaks on a Store app's own settings hive share. The data (package family, Detect rows,
/// and each block's steps, .reg text and messages) is compiled into CatalogData.
/// </summary>
public static class AppHive
{
    private static AppHiveData Info(Tweak t) => CatalogData.AppHive(t.Id);

    /// <summary>The app's package family (MicrosoftWindows.Client.CBS_cw5n1h2txyewy…).</summary>
    public static string Family(Tweak t) => Info(t).Family;

    /// <summary>The Detect rows.</summary>
    public static IReadOnlyList<AppSettingRow> Rows(Tweak t) => Info(t).Rows;

    public static IAppSettings Settings(TweakContext c) => TweakServices.Need(c.Services.AppSettings, "app settings files");

    /// <summary>The real user's settings.dat of the app.</summary>
    public static string Dat(Tweak t, TweakContext c) => AppSettings.Dat(FileData.UserFolder(c, "Local AppData"), Family(t));

    public static TweakState State(Tweak t, TweakContext c) => AppSettings.State(Settings(c).Read(Dat(t, c)), Rows(t));

    private static AppBlockData? BlockOf(Tweak t, string name) => name switch
    {
        "Detect" => Info(t).Detect,
        "Apply" => Info(t).Apply,
        "Revert" => Info(t).Revert,
        _ => null,
    };

    /// <summary>The steps before a change: the page opened (a failure ignored), the pauses, the programs stopped.</summary>
    public static void Prepare(Tweak t, TweakContext c, string name)
    {
        if (BlockOf(t, name) is not { } block) return;
        foreach (var step in block.Steps)
        {
            if (step.Open is not null)
                try { TweakServices.Need(c.Services.Launcher, "Settings pages").Open(step.Open); }
                catch (Exception e) when (e is not NotSupportedException) { }
            else if (step.SleepSeconds > 0) c.Services.Sleep(TimeSpan.FromSeconds(step.SleepSeconds));
            else
                foreach (var n in step.Stops) TweakServices.Need(c.Services.Processes, "program stopping").Stop(n);
        }
    }

    /// <summary>A block that writes the app's hive: its steps, then its .reg text (or the one given) imported. A block
    /// that checks for the settings file first stops there without one; the block's own message when the hive won't
    /// open.</summary>
    public static void Change(Tweak t, TweakContext c, string name, string? regText = null)
    {
        if (BlockOf(t, name) is not { } block) throw new InvalidOperationException($"{t.Id} has no {name} block");
        Prepare(t, c, name);
        var dat = Dat(t, c);
        if (block.ChecksFile && !File.Exists(dat))
        {
            if (!string.IsNullOrEmpty(block.NoFileMessage)) c.Log.Write(block.NoFileMessage);
            return;
        }
        if (!Settings(c).Import(dat, regText ?? block.RegText ?? throw new InvalidOperationException($"{t.Id} has no {name} reg text")))
            throw new InvalidOperationException(!string.IsNullOrEmpty(block.Refusal) ? block.Refusal : $"{Family(t)}'s settings could not be opened");
    }
}
