using AkariOS.Core.Machine;

namespace AkariOS.Core.Tests;

/// <summary>The storage scan on a folder the test makes.</summary>
public sealed class DiskUsageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"akari-disk-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private void File(string path, int bytes)
    {
        var full = Path.Combine(_root, path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        System.IO.File.WriteAllBytes(full, new byte[bytes]);
    }

    private void Tree()
    {
        File("top.bin", 10);
        File(@"Games\a\big.pak", 5000);
        File(@"Games\a\b\c\deep.pak", 3000);
        File(@"Games\small.txt", 1);
        File(@"Photos\one.jpg", 700);
        Directory.CreateDirectory(Path.Combine(_root, "Empty"));
    }

    [Fact]
    public void Folders_add_up_everything_under_them_biggest_first()
    {
        Tree();
        var s = DiskUsage.Scan(_root, stop: CancellationToken.None);
        Assert.Equal((8711L, 5L, false), (s.Bytes, s.Files, s.Stopped));
        Assert.Equal(["Games 8001 3", "Photos 700 1", "Empty 0 0"], s.Folders.Select(f => $"{f.Name} {f.Bytes} {f.Files}"));
        Assert.Equal(["big.pak", "deep.pak", "one.jpg", "top.bin", "small.txt"], s.LargestFiles.Select(f => f.Name));
        Assert.All(s.Folders, f => Assert.True(f.IsFolder));
        Assert.False(s.LargestFiles[0].IsFolder);
    }

    [Fact]
    public void Only_the_largest_files_are_kept()
    {
        for (var i = 1; i <= DiskUsage.LargestCount + 5; i++) File($@"many\f{i:000}.bin", i);
        var s = DiskUsage.Scan(_root, stop: CancellationToken.None);
        Assert.Equal(DiskUsage.LargestCount, s.LargestFiles.Count);
        Assert.Equal(DiskUsage.LargestCount + 5, s.LargestFiles[0].Bytes);
        Assert.Equal(6, s.LargestFiles[^1].Bytes);
    }

    [Fact]
    public void A_stopped_scan_says_so()
    {
        Tree();
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        Assert.True(DiskUsage.Scan(_root, stop: stop.Token).Stopped);
    }

    [Fact]
    public void A_missing_folder_is_an_empty_scan()
    {
        var s = DiskUsage.Scan(Path.Combine(_root, "nothing"), stop: CancellationToken.None);
        Assert.Equal((0L, 0L), (s.Bytes, s.Files));
    }

    [Theory]
    [InlineData(512L, "512 bytes")]
    [InlineData(1536L, "1.5 KB")]
    [InlineData(157286400L, "150 MB")]
    [InlineData(1503238553L, "1.4 GB")]
    public void Sizes_read_as_Explorer_writes_them(long bytes, string text) =>
        Assert.Equal(text, DiskUsage.Size(bytes).Replace(',', '.'));

    [Fact]
    public void Shares_never_say_zero_for_something()
    {
        Assert.Equal("12 %", DiskUsage.Share(12, 100));
        Assert.Equal("<1 %", DiskUsage.Share(1, 1000));
        Assert.Equal("0 %", DiskUsage.Share(0, 1000));
        Assert.Equal("", DiskUsage.Share(5, 0));
    }
}
