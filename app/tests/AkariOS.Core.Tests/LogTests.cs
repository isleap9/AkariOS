using AkariOS.Core;

namespace AkariOS.Core.Tests;

/// <summary>AkariLog's file lines and the 2 MB rollover to akari.log.1 (Core/Log.cs, src/Core/Log.ps1's Write-ErrLog).</summary>
public sealed class LogTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"akari-log-{Guid.NewGuid():N}");

    public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }

    [Fact]
    public void Rolls_over_to_one_older_copy_at_the_size_cap()
    {
        Directory.CreateDirectory(_dir);
        var file = Path.Combine(_dir, "akari.log");
        var log = new AkariLog(file);
        log.WriteFile("first");
        Assert.Contains("first", File.ReadAllText(file));
        Assert.False(File.Exists(file + ".1"));

        File.WriteAllText(file, new string('a', (int)AkariLog.MaxBytes));
        log.WriteFile("second");
        Assert.Equal(new string('a', (int)AkariLog.MaxBytes), File.ReadAllText(file + ".1"));
        var current = File.ReadAllText(file);
        Assert.Contains("second", current);
        Assert.DoesNotContain("first", current);

        // the copy is replaced, not appended to: one older copy only
        File.WriteAllText(file, new string('b', (int)AkariLog.MaxBytes));
        log.WriteFile("third");
        Assert.Equal(new string('b', (int)AkariLog.MaxBytes), File.ReadAllText(file + ".1"));
        Assert.Contains("third", File.ReadAllText(file));
    }

    [Fact]
    public void Makes_the_folder_and_file_when_missing()
    {
        var file = Path.Combine(_dir, "nested", "akari.log");
        new AkariLog(file).WriteFile("hello");
        Assert.Contains("hello", File.ReadAllText(file));
    }
}
