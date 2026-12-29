using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using AkariOS.Core;
using Microsoft.Win32;

namespace AkariOS.App.Shell;

/// <summary>The file dialogs, as paths (null = cancelled): the AkariOS settings files (*.json), answer files, folders.</summary>
public interface IFilePicker
{
    Task<string?> SaveJsonAsync(string suggestedName);
    Task<string?> OpenJsonAsync();

    /// <summary>An answer file to open (*.xml).</summary>
    Task<string?> OpenXmlAsync();

    /// <summary>A folder (Install USB's "Save to a folder...", the ISO Builder's work folder).</summary>
    Task<string?> FolderAsync();

    /// <summary>A Windows ISO (the ISO Builder's "Browse...").</summary>
    Task<string?> OpenIsoAsync();

    /// <summary>Where to save a zip (Settings > Recovery's support file).</summary>
    Task<string?> SaveZipAsync(string suggestedName);

    /// <summary>A program (*.exe): Optimize > Gaming's "Add a game...".</summary>
    Task<string?> OpenExeAsync();

    /// <summary>A wallpaper picture (.jpg, .png, .bmp).</summary>
    Task<string?> OpenImageAsync() => Task.FromResult<string?>(null);
}

/// <summary>
/// The real one, on Windows' own file dialogs (Microsoft.Win32): they work elevated with WPF. Guarded: tests use a fake.
/// </summary>
public sealed class WindowFilePicker : IFilePicker
{
    public WindowFilePicker() => SystemGuard.Check("File dialogs");

    private static string? Open(string filter)
    {
        var d = new OpenFileDialog { Filter = filter, CheckFileExists = true, Multiselect = false };
        return d.ShowDialog(Application.Current?.MainWindow) == true ? d.FileName : null;
    }

    private static string? Save(string suggestedName, string ext, string filter)
    {
        var d = new SaveFileDialog { FileName = suggestedName, DefaultExt = ext, AddExtension = true, Filter = filter };
        return d.ShowDialog(Application.Current?.MainWindow) == true ? d.FileName : null;
    }

    public Task<string?> SaveJsonAsync(string suggestedName) =>
        Task.FromResult(Save(suggestedName, ".json", "AkariOS settings (*.json)|*.json"));

    public Task<string?> SaveZipAsync(string suggestedName) =>
        Task.FromResult(Save(suggestedName, ".zip", "Zip file (*.zip)|*.zip"));

    public Task<string?> OpenJsonAsync() => Task.FromResult(Open("AkariOS settings (*.json)|*.json"));
    public Task<string?> OpenXmlAsync() => Task.FromResult(Open("Answer file (*.xml)|*.xml"));
    public Task<string?> OpenIsoAsync() => Task.FromResult(Open("Windows ISO (*.iso)|*.iso"));
    public Task<string?> OpenExeAsync() => Task.FromResult(Open("Program (*.exe)|*.exe"));
    public Task<string?> OpenImageAsync() => Task.FromResult(Open("Image (*.jpg;*.jpeg;*.png;*.bmp)|*.jpg;*.jpeg;*.png;*.bmp"));

    public Task<string?> FolderAsync()
    {
        var d = new OpenFolderDialog();
        return Task.FromResult(d.ShowDialog(Application.Current?.MainWindow) == true ? d.FolderName : null);
    }
}

/// <summary>Settings > Accent colour (Set-AkariAccent): Akari crimson or the Windows accent. Saved as <c>Appearance.Accent</c>.</summary>
public static class Accent
{
    public const string Key = "Appearance.Accent";
    public const string Akari = "Akari";
    public const string Windows = "Windows";

    public static IReadOnlyList<KeyValuePair<string, string>> Labels { get; } =
        [new(Akari, "Akari crimson"), new(Windows, "Windows accent")];

    /// <summary>Akari crimson: dark theme FF6B7D, light theme C8102E.</summary>
    public static IReadOnlyDictionary<string, Color> Crimson { get; } = new Dictionary<string, Color>
    {
        ["Acc"] = Color.FromRgb(0xFF, 0x6B, 0x7D),
        ["AccText"] = Color.FromRgb(0xFF, 0xA3, 0xAE),
    };
}
/// <summary>One line of Recent activity (Add-AkariActivity): what ran, where, how many changes, when.</summary>
public sealed record Activity(string Title, string Where, int Count, string Icon, DateTime When);

/// <summary>
/// Recent activity (Pages.ps1): the last runs, each with its count of changes, in activity.json next to akari.log
/// (at most 20, newest first; the PowerShell app's format).
/// </summary>
public sealed class ActivityLog(string path, IAkariLog log)
{
    public const int Max = 20;

    public static string Default => Path.Combine(AkariPaths.UserFolder, "activity.json");

    public IReadOnlyList<Activity> All()
    {
        try
        {
            if (!File.Exists(path)) return [];
            return JsonSerializer.Deserialize<List<Activity>>(File.ReadAllText(path)) ?? [];
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { return []; }
    }

    public void Add(string title, string where, int count, string icon, DateTime? when = null)
    {
        var list = All().Take(Max - 1).Prepend(new Activity(title, where, count, icon, when ?? DateTime.Now)).ToList();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, JsonSerializer.Serialize(list, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log.WriteFile($"Could not save the activity: {e.Message}"); }
        Added?.Invoke();
    }

    /// <summary>An activity was added (Home shows it).</summary>
    public event Action? Added;

    /// <summary>Get-AkariWhenText: "Just now", "12 minutes ago", "Today 14:05", "Yesterday", or the date.</summary>
    public static string WhenText(DateTime when, DateTime now)
    {
        var d = now - when;
        if (d.TotalMinutes < 1) return "Just now";
        if (d.TotalMinutes < 60)
        {
            var m = (int)Math.Floor(d.TotalMinutes);
            return $"{m} minute{(m != 1 ? "s" : "")} ago";
        }
        if (when.Date == now.Date) return "Today " + when.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);
        if (when.Date == now.Date.AddDays(-1)) return "Yesterday";
        return when.ToString("d MMM yyyy", System.Globalization.CultureInfo.InvariantCulture);
    }
}
