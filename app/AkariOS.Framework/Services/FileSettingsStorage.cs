using System.Text.Json;

namespace AkariOS.Framework.Services;

/// <summary>
/// File-based <see cref="ISettingsStorage"/> that keeps a single JSON document
/// under %LOCALAPPDATA%\{AppName}\settings.json.
/// </summary>
public sealed class FileSettingsStorage : ISettingsStorage
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
    };

    private readonly string _filePath;
    private readonly object _lock = new();

    /// <summary>
    /// Creates a file-backed store. When <paramref name="baseDirectory"/> is given, the
    /// settings file is placed directly in that directory; otherwise it uses
    /// <c>%LOCALAPPDATA%\{appName}\settings.json</c>.
    /// </summary>
    public FileSettingsStorage(string? appName = null, string? baseDirectory = null)
    {
        var folder = baseDirectory ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            appName ?? "AkariOS.Framework");

        Directory.CreateDirectory(folder);
        _filePath = Path.Combine(folder, "settings.json");
    }

    /// <summary>The full path of the JSON settings file.</summary>
    public string FilePath => _filePath;

    public Task<string?> ReadAsync(string key)
    {
        lock (_lock)
        {
            var dictionary = Load();
            return Task.FromResult(dictionary.TryGetValue(key, out var value) ? value : null);
        }
    }

    public Task WriteAsync(string key, string? value)
    {
        lock (_lock)
        {
            var dictionary = Load();
            if (value is null)
            {
                dictionary.Remove(key);
            }
            else
            {
                dictionary[key] = value;
            }

            Save(dictionary);
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(string key)
    {
        lock (_lock)
        {
            var dictionary = Load();
            dictionary.Remove(key);
            Save(dictionary);
        }

        return Task.CompletedTask;
    }

    private Dictionary<string, string> Load()
    {
        if (!File.Exists(_filePath))
        {
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var json = File.ReadAllText(_filePath);
            var dictionary = JsonSerializer.Deserialize<Dictionary<string, string>>(json, SerializerOptions);
            return dictionary ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            // A missing, corrupt or unreadable file falls back to empty settings.
            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private void Save(Dictionary<string, string> dictionary)
    {
        var json = JsonSerializer.Serialize(dictionary, SerializerOptions);

        // Write to a temp file then atomically move it into place, so a crash mid-write
        // can never leave a corrupt settings.json behind.
        var tempPath = _filePath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, _filePath, overwrite: true);
    }
}
