using System.Diagnostics;
using System.Globalization;

namespace AkariOS.Core.Machine;

/// <summary>A folder or file a scan found, with everything under it added up.</summary>
public sealed record DiskEntry(string Path, string Name, long Bytes, long Files, bool IsFolder);

/// <summary>What a scan found: its totals, the biggest folders right under the root, the biggest files anywhere.</summary>
public sealed record DiskScan(string Root, long Bytes, long Files, TimeSpan Took, bool Stopped, IReadOnlyList<DiskEntry> Folders, IReadOnlyList<DiskEntry> LargestFiles);

/// <summary>
/// Storage (native only, after Akari Dash's drive scanner): what fills a drive. Read only: nothing is changed or
/// deleted. Folders it may not read are skipped, and links (junctions, symbolic links) are not followed, so nothing is
/// counted twice. Sizes are the files' lengths, as Explorer's "Size".
/// </summary>
public static class DiskUsage
{
    public const int LargestCount = 50;

    public static DiskScan Scan(string root, IProgress<long>? seen = null, CancellationToken stop = default)
    {
        var clock = Stopwatch.StartNew();
        var largest = new PriorityQueue<DiskEntry, long>();
        long files = 0, bytes = 0, reported = 0;
        var folders = new List<DiskEntry>();

        void Count(FileInfo f)
        {
            long size;
            try { size = f.Length; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }
            files++;
            bytes += size;
            largest.Enqueue(new DiskEntry(f.FullName, f.Name, size, 1, false), size);
            if (largest.Count > LargestCount) largest.Dequeue();
            if (files - reported >= 2000)
            {
                reported = files;
                seen?.Report(files);
            }
        }

        var top = new DirectoryInfo(root);
        var stopped = false;
        try
        {
            foreach (var f in Files(top)) Count(f);
            foreach (var d in Folders(top))
            {
                stop.ThrowIfCancellationRequested();
                var (fb, ff) = (bytes, files);
                Walk(d, Count, stop);
                folders.Add(new DiskEntry(d.FullName, d.Name, bytes - fb, files - ff, true));
            }
        }
        catch (OperationCanceledException) { stopped = true; }

        seen?.Report(files);
        var big = new List<DiskEntry>();
        while (largest.Count > 0) big.Add(largest.Dequeue());
        big.Reverse();
        return new DiskScan(top.FullName, bytes, files, clock.Elapsed, stopped,
            [.. folders.OrderByDescending(f => f.Bytes).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase)], big);
    }

    // depth first, without recursion (a deep tree can't run out of stack)
    private static void Walk(DirectoryInfo start, Action<FileInfo> count, CancellationToken stop)
    {
        var todo = new Stack<DirectoryInfo>();
        todo.Push(start);
        while (todo.Count > 0)
        {
            stop.ThrowIfCancellationRequested();
            var d = todo.Pop();
            foreach (var f in Files(d)) count(f);
            foreach (var sub in Folders(d)) todo.Push(sub);
        }
    }

    private static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = FileAttributes.ReparsePoint, ReturnSpecialDirectories = false,
    };

    private static IEnumerable<FileInfo> Files(DirectoryInfo d) => Safe(() => d.EnumerateFiles("*", Options));

    private static IEnumerable<DirectoryInfo> Folders(DirectoryInfo d) => Safe(() => d.EnumerateDirectories("*", Options));

    // a folder that vanishes or refuses while it is read is skipped
    private static IEnumerable<T> Safe<T>(Func<IEnumerable<T>> list)
    {
        IEnumerator<T> e;
        try { e = list().GetEnumerator(); }
        catch (Exception x) when (x is IOException or UnauthorizedAccessException or System.Security.SecurityException) { yield break; }
        using (e)
            while (true)
            {
                try
                {
                    if (!e.MoveNext()) yield break;
                }
                catch (Exception x) when (x is IOException or UnauthorizedAccessException or System.Security.SecurityException) { yield break; }
                yield return e.Current;
            }
    }

    /// <summary>"1.4 GB", as Explorer writes sizes (1024 based).</summary>
    public static string Size(long bytes)
    {
        string[] units = ["bytes", "KB", "MB", "GB", "TB"];
        double v = bytes;
        var i = 0;
        while (v >= 1024 && i < units.Length - 1) (v, i) = (v / 1024, i + 1);
        return i == 0 ? $"{bytes} bytes" : $"{v.ToString(v >= 100 ? "0" : "0.#", CultureInfo.CurrentCulture)} {units[i]}";
    }

    /// <summary>Its share of the scan, "12 %" ("<1 %" for a little).</summary>
    public static string Share(long part, long whole) =>
        whole <= 0 ? "" : part * 100 / whole is var p and > 0 ? $"{p} %" : part > 0 ? "<1 %" : "0 %";
}
