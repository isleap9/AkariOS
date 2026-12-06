# Disk space (plan docs/plans/2026-12-06-port-native-features.md part 2; the native AkariOS.Core/Machine/DiskUsage.cs,
# after Akari Dash's drive scanner): what fills a drive, its biggest folders right under the root and its 50 biggest
# files anywhere. Read only: nothing is changed or deleted. Folders it may not read are skipped and links (junctions,
# symbolic links) are not followed, so nothing is counted twice; sizes are the files' lengths, as Explorer's "Size".
# The walk is C# (Add-Type, compiled the first time a scan runs): a PowerShell loop over a drive's files took minutes.
# Loaded in the GUI and its job (Akari.ps1, Start-AkariJob).

$AkariDiskLargestCount = 50

$AkariDiskSource = @'
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;

namespace Akari
{
    public sealed class DiskEntry
    {
        public string Path; public string Name; public long Bytes; public long Files; public bool IsFolder;
    }

    public sealed class DiskScan
    {
        public string Root; public long Bytes; public long Files; public double Seconds; public bool Stopped;
        public List<DiskEntry> Folders = new List<DiskEntry>();
        public List<DiskEntry> LargestFiles = new List<DiskEntry>();
    }

    public static class DiskUsage
    {
        sealed class Stop : Exception { }

        // shared: a synchronized hashtable; Stop = true stops the walk, Seen = the files counted so far
        public static DiskScan Scan(string root, int largestCount, IDictionary shared)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var scan = new DiskScan();
            var top = new DirectoryInfo(root);
            scan.Root = top.FullName;
            var largest = new List<DiskEntry>();
            long reported = 0;
            Action<FileInfo> count = delegate(FileInfo f)
            {
                long size;
                try { size = f.Length; } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
                scan.Files++;
                scan.Bytes += size;
                if (largest.Count < largestCount || size > largest[largest.Count - 1].Bytes)
                {
                    var e = new DiskEntry { Path = f.FullName, Name = f.Name, Bytes = size, Files = 1, IsFolder = false };
                    int i = largest.Count;
                    while (i > 0 && largest[i - 1].Bytes < size) i--;
                    largest.Insert(i, e);
                    if (largest.Count > largestCount) largest.RemoveAt(largest.Count - 1);
                }
                if (shared != null && scan.Files - reported >= 2000) { reported = scan.Files; shared["Seen"] = scan.Files; }
            };
            try
            {
                foreach (var f in Files(top)) count(f);
                foreach (var d in Folders(top))
                {
                    Check(shared);
                    long fb = scan.Bytes, ff = scan.Files;
                    Walk(d, count, shared);
                    scan.Folders.Add(new DiskEntry { Path = d.FullName, Name = d.Name, Bytes = scan.Bytes - fb, Files = scan.Files - ff, IsFolder = true });
                }
            }
            catch (Stop) { scan.Stopped = true; }
            if (shared != null) shared["Seen"] = scan.Files;
            scan.Folders.Sort(delegate(DiskEntry a, DiskEntry b)
            {
                int c = b.Bytes.CompareTo(a.Bytes);
                return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            });
            scan.LargestFiles = largest;
            scan.Seconds = clock.Elapsed.TotalSeconds;
            return scan;
        }

        static void Check(IDictionary shared)
        {
            if (shared != null && shared["Stop"] is bool && (bool)shared["Stop"]) throw new Stop();
        }

        // depth first, without recursion (a deep tree can't run out of stack)
        static void Walk(DirectoryInfo start, Action<FileInfo> count, IDictionary shared)
        {
            var todo = new Stack<DirectoryInfo>();
            todo.Push(start);
            while (todo.Count > 0)
            {
                Check(shared);
                var d = todo.Pop();
                foreach (var f in Files(d)) count(f);
                foreach (var sub in Folders(d)) todo.Push(sub);
            }
        }

        static IEnumerable<FileInfo> Files(DirectoryInfo d)
        {
            foreach (var i in Safe(d)) { var f = i as FileInfo; if (f != null) yield return f; }
        }

        static IEnumerable<DirectoryInfo> Folders(DirectoryInfo d)
        {
            foreach (var i in Safe(d)) { var s = i as DirectoryInfo; if (s != null) yield return s; }
        }

        // a folder's items, links left out; a folder that vanishes or refuses while it is read is skipped
        static IEnumerable<FileSystemInfo> Safe(DirectoryInfo d)
        {
            IEnumerator<FileSystemInfo> e;
            try { e = d.EnumerateFileSystemInfos().GetEnumerator(); }
            catch (IOException) { yield break; } catch (UnauthorizedAccessException) { yield break; } catch (System.Security.SecurityException) { yield break; }
            using (e)
                while (true)
                {
                    try { if (!e.MoveNext()) yield break; }
                    catch (IOException) { yield break; } catch (UnauthorizedAccessException) { yield break; } catch (System.Security.SecurityException) { yield break; }
                    FileSystemInfo x = e.Current;
                    bool link;
                    try { link = (x.Attributes & FileAttributes.ReparsePoint) != 0; } catch (IOException) { continue; } catch (UnauthorizedAccessException) { continue; }
                    if (!link) yield return x;
                }
        }
    }
}
'@

# the walk's type, compiled once per session (runspace)
function Add-AkariDiskType {
    if (-not ('Akari.DiskUsage' -as [type])) { Add-Type -TypeDefinition $AkariDiskSource -Language CSharp }
}

# scans a drive (or any folder): Akari.DiskScan { Root; Bytes; Files; Seconds; Stopped; Folders; LargestFiles }, each
# entry { Path; Name; Bytes; Files; IsFolder }; $Shared.Stop = $true stops it ($Stopped, what was read so far kept)
function Get-AkariDiskUsage([string]$Root, $Shared = $null) {
    Add-AkariDiskType
    [Akari.DiskUsage]::Scan($Root, $AkariDiskLargestCount, $Shared)
}

# the drives a scan can pick: fixed and removable ones that are ready (tests mock it)
function Get-AkariDiskDrives {
    @([IO.DriveInfo]::GetDrives() | Where-Object { $_.IsReady -and "$($_.DriveType)" -in 'Fixed', 'Removable' } | ForEach-Object { $_.RootDirectory.FullName })
}

# (pure) "1.4 GB", as Explorer writes sizes (1024 based)
function Format-AkariBytes([long]$Bytes) {
    $units = 'bytes', 'KB', 'MB', 'GB', 'TB'
    $v = [double]$Bytes; $i = 0
    while ($v -ge 1024 -and $i -lt $units.Count - 1) { $v /= 1024; $i++ }
    if ($i -eq 0) { return "$Bytes bytes" }
    "$($v.ToString($(if ($v -ge 100) { '0' } else { '0.#' }), [Globalization.CultureInfo]::CurrentCulture)) $($units[$i])"
}

# (pure) its share of the scan, "12 %" ("<1 %" for a little)
function Get-AkariDiskShare([long]$Part, [long]$Whole) {
    if ($Whole -le 0) { return '' }
    $p = [long][Math]::Floor($Part * 100 / $Whole)
    if ($p -gt 0) { "$p %" } elseif ($Part -gt 0) { '<1 %' } else { '0 %' }
}
