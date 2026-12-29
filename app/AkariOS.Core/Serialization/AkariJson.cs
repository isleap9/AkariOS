using System.Text.Json;
using System.Text.Json.Serialization;

namespace AkariOS.Core.Serialization;

/// <summary>Shared JSON options for AkariOS's persisted and embedded documents.</summary>
public static class AkariJson
{
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            WriteIndented = true,
        };
        options.Converters.Add(new JsonStringEnumConverter());
        return options;
    }
}
