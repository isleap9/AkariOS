using AkariOS.Core.Presets;

namespace AkariOS.App.ViewModels;

/// <summary>The text of One-click's confirmation dialog: the picks in a few lines, then the warning.</summary>
public static class OneClickText
{
    /// <summary>The browsers One-click offers, in the order shown.</summary>
    public static readonly IReadOnlyList<(string Id, string Name)> Browsers =
    [
        ("install-helium", "Helium"),
        ("install-google-chrome", "Google Chrome"),
        ("install-brave", "Brave"),
        ("install-firefox", "Firefox"),
    ];

    public static string BrowserName(string? id)
    {
        foreach (var (browserId, name) in Browsers)
            if (string.Equals(browserId, id, StringComparison.OrdinalIgnoreCase)) return name;
        return id ?? "no browser";
    }

    /// <summary>What One-click Standard will do, followed by its consequences.</summary>
    public static string StandardConfirm(OneClickChoices p)
    {
        var lines = new List<string> { "This will:" };
        var browser = BrowserName(p.Browser);
        if (p.Browser is null)
            lines.Add("- Install no browser");
        else if (p.Browser == OneClickPicks.Edge)
            lines.Add($"- Install {browser} and keep Microsoft Edge");
        else
            lines.Add($"- Install {browser} and {(p.KeepEdge ? "keep" : "remove")} Microsoft Edge");

        var apps = new List<string>
        {
            p.KeepOneDrive ? "keep OneDrive" : "remove OneDrive",
            p.StoreApps switch
            {
                "All" => "remove the Store apps",
                "Everyday" => "keep the everyday Store apps",
                _ => "keep the Store apps",
            },
            p.KeepXbox ? "keep the Xbox apps" : "remove the Xbox apps",
        };
        lines.Add("- Apps: " + string.Join(", ", apps));
        lines.Add(p.Security switch
        {
            "Vbs" => "- Security: only virtualization-based security is turned off",
            "Windows" => "- Security: leave Windows Security as it is",
            _ => "- Security: apply the AkariOS security settings",
        });
        lines.Add(p.Drivers
            ? "- Drivers: clean the graphics and audio drivers in Safe Mode"
            : "- Drivers: keep the graphics and audio drivers");
        lines.Add(p.Update switch
        {
            "SecurityOnly" => "- Windows Update: security updates only",
            "Windows" => "- Windows Update: leave it as it is",
            _ => "- Windows Update: pause for a year",
        });

        var look = new List<string>
        {
            p.Notifications ? "notifications off" : "notifications kept",
            p.Ipv4Only ? "IPv4 only" : "IPv6 kept",
            p.Theme switch
            {
                "AkariOS" => "AkariOS theme",
                "Dark" => "dark mode only",
                _ => "theme left as it is",
            },
            p.Wallpaper switch
            {
                "AkariOS" => "AkariOS wallpaper",
                "Black" => "black wallpaper",
                _ => "wallpaper left as it is",
            },
            p.Taskbar == "AkariOS" ? "AkariOS taskbar" : "taskbar layout left as it is",
            p.Animations ? "animations off" : "animations kept",
        };
        if (p.TimerResolution) look.Add("timer resolution service");
        lines.Add("- Interface: " + string.Join(", ", look));
        lines.Add("");
        lines.Add(OneClickPicks.ConfirmText(p));
        return string.Join("\n", lines);
    }

    /// <summary>What One-click Lite will do, followed by its consequences.</summary>
    public static string LiteConfirm(LiteChoices p)
    {
        var lines = new List<string> { "This will:" };
        var browser = BrowserName(p.Browser);
        if (p.Browser is null)
            lines.Add("- Install no browser; keep Microsoft Edge and WebView2");
        else if (p.Browser == OneClickPicks.Edge)
            lines.Add("- Install Microsoft Edge; keep WebView2");
        else
            lines.Add(p.RemoveWebView2
                ? $"- Install {browser} and remove Microsoft Edge and WebView2"
                : $"- Install {browser} and remove Microsoft Edge (WebView2 stays)");

        var apps = new List<string>();
        if (p.Install7Zip) apps.Add("install 7-Zip");
        if (p.RemoveApps) apps.Add("remove the lite Store app list");
        if (p.RemoveXbox) apps.Add("remove Xbox and Game Bar");
        if (p.RemoveOneDrive) apps.Add("remove OneDrive");
        if (apps.Count > 0) lines.Add("- Apps: " + string.Join(", ", apps));
        lines.Add("- Settings: apply the lite privacy, interface, system and cleanup tweaks");
        lines.Add("");
        lines.Add(OneClickPicks.LiteConfirmText(p));
        return string.Join("\n", lines);
    }
}
