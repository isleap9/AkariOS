using System.Text.Json;

namespace AkariOS.Core.Persistence;

internal sealed record JsonReadResult<T>(bool Exists, T? Value, Exception? Error);

/// <summary>Small atomic JSON file helper used by history and originals stores.</summary>
internal static class JsonFile
{
    public static JsonReadResult<T> Read<T>(string path, JsonSerializerOptions options)
    {
        if (!File.Exists(path))
        {
            return new JsonReadResult<T>(false, default, null);
        }

        try
        {
            var json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json))
            {
                return new JsonReadResult<T>(true, default, new InvalidDataException("The file is empty."));
            }

            return new JsonReadResult<T>(true, JsonSerializer.Deserialize<T>(json, options), null);
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return new JsonReadResult<T>(true, default, ex);
        }
    }

    public static void WriteAtomic<T>(string path, T value, JsonSerializerOptions options)
    {
        var directory = Path.GetDirectoryName(path)
            ?? throw new InvalidOperationException("The target file has no directory.");
        Directory.CreateDirectory(directory);

        var json = JsonSerializer.Serialize(value, options);
        var tempPath = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempPath, json);
            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // A leftover temp file is harmless; the real file was written atomically.
                }
            }
        }
    }

    /// <summary>Moves a corrupt file aside and returns the new path, or null when it could not be moved.</summary>
    public static string? Quarantine(string path, string suffix)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }

            var target = $"{path}.{suffix}-{DateTime.UtcNow:yyyyMMddHHmmss}";
            var unique = target;
            var counter = 1;
            while (File.Exists(unique))
            {
                unique = $"{target}-{counter++}";
            }

            File.Move(path, unique);
            return unique;
        }
        catch
        {
            return null;
        }
    }
}
