using System.Text;

namespace AkariOS.Core.Settings;

/// <summary>
/// Recovers the byte buffer for a surgical REG_BINARY edit without destroying packed data. A value mis-saved as
/// REG_SZ is recovered from its UTF-16LE content; any other non-binary type is refused (null).
/// </summary>
public static class BinaryValueRecovery
{
    /// <summary>Windows character arrays (like UserPreferencesMask) are at least 12 bytes; short reads are padded.</summary>
    public const int MinimumLength = 12;

    public static byte[]? Resolve(object? currentValue, int byteIndex)
    {
        var minimumLength = Math.Max(MinimumLength, byteIndex + 1);
        return currentValue switch
        {
            byte[] bytes => bytes,
            null => new byte[minimumLength],
            string text => RecoverUtf16(text, minimumLength),
            _ => null,
        };
    }

    public static bool IsRecoveredFromString(object? currentValue) => currentValue is string;

    private static byte[] RecoverUtf16(string text, int minimumLength)
    {
        var recovered = Encoding.Unicode.GetBytes(text);
        var buffer = new byte[Math.Max(minimumLength, recovered.Length)];
        Array.Copy(recovered, buffer, recovered.Length);
        return buffer;
    }
}
