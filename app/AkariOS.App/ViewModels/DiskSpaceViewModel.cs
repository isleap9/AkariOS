using AkariOS.App.Shell;
using AkariOS.Core;
using AkariOS.Core.Machine;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace AkariOS.App.ViewModels;

/// <summary>A folder or file of a scan, with its share of the drive's files.</summary>
public sealed partial class DiskRow(DiskEntry entry, long whole, IShellOpen open)
{
    public DiskEntry Entry => entry;
    public string Name => entry.Name;
    public string Where => entry.Path;
    public string SizeText => DiskUsage.Size(entry.Bytes);
    public string Share => DiskUsage.Share(entry.Bytes, whole);
    public double Bar => whole <= 0 ? 0 : 100.0 * entry.Bytes / whole;
    public string Detail => entry.IsFolder ? $"{entry.Files:N0} files" : Path.GetDirectoryName(entry.Path) ?? "";
    public string Glyph => entry.IsFolder ? "" : "";

    /// <summary>The folder in Explorer (a file: the folder it is in).</summary>
    [RelayCommand]
    private void Open() => open.Folder(entry.IsFolder ? entry.Path : Path.GetDirectoryName(entry.Path) ?? entry.Path);
}

/// <summary>
/// Optimize › Tools › Cleanup, under the disconnected devices (native only): what fills a drive, its biggest folders and
/// files (<see cref="DiskUsage"/>). Read only: nothing is deleted here; Open shows a folder in Explorer.
/// </summary>
public sealed partial class DiskSpaceViewModel(Engine engine, IBackground background, IShellOpen open, Func<IReadOnlyList<string>>? roots = null) : ObservableObject
{
    private readonly Func<IReadOnlyList<string>> _roots = roots ?? engine.Services.DriveRoots;
    private CancellationTokenSource? _stop;

    public IReadOnlyList<string> Drives { get; private set; } = [];

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand))]
    public partial string Drive { get; set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ScanCommand), nameof(StopCommand))]
    [NotifyPropertyChangedFor(nameof(IsIdle))]
    public partial bool IsScanning { get; private set; }

    public bool IsIdle => !IsScanning;

    [ObservableProperty] public partial string Status { get; private set; } = "Pick a drive and scan it to see what takes its space.";
    [ObservableProperty] public partial IReadOnlyList<DiskRow> Folders { get; private set; } = [];
    [ObservableProperty] public partial IReadOnlyList<DiskRow> Files { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResult))]
    public partial DiskScan? Result { get; private set; }

    public bool HasResult => Result is not null;

    /// <summary>The page was opened: the drives listed.</summary>
    public void Show()
    {
        if (Drives.Count > 0) return;
        try { Drives = [.. _roots().Order(StringComparer.OrdinalIgnoreCase)]; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Drives = []; }
        OnPropertyChanged(nameof(Drives));
        if (Drive.Length == 0 && Drives.Count > 0)
            Drive = Drives.FirstOrDefault(d => string.Equals(d, engine.Services.SystemDrive, StringComparison.OrdinalIgnoreCase)) ?? Drives[0];
    }

    private bool CanScan => !IsScanning && Drive.Length > 0;

    [RelayCommand(CanExecute = nameof(CanScan))]
    private void Scan()
    {
        IsScanning = true;
        _stop = new CancellationTokenSource();
        var (root, stop) = (Drive, _stop.Token);
        Status = $"Scanning {root}…";
        var progress = new Seen(background, n =>
        {
            if (IsScanning) Status = $"Scanning {root}… {n:N0} files so far";
        });
        background.Run(() =>
        {
            try { return DiskUsage.Scan(root, progress, stop); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { return e; }
        }, r =>
        {
            IsScanning = false;
            _stop?.Dispose();
            _stop = null;
            if (r is not DiskScan scan)
            {
                Status = $"{root} couldn't be scanned: {(r as Exception)?.Message ?? "it stopped"}";
                return;
            }
            Result = scan;
            Folders = [.. scan.Folders.Take(25).Select(f => new DiskRow(f, scan.Bytes, open))];
            Files = [.. scan.LargestFiles.Select(f => new DiskRow(f, scan.Bytes, open))];
            Status = $"{(scan.Stopped ? "Stopped: what was read so far. " : "")}{DiskUsage.Size(scan.Bytes)} in {scan.Files:N0} files on {scan.Root}, read in {scan.Took.TotalSeconds:0} s. Folders Windows keeps to itself are left out.";
        });
    }

    private bool CanStop => IsScanning;

    [RelayCommand(CanExecute = nameof(CanStop))]
    private void Stop() => _stop?.Cancel();

    // the scan's count, handed to the UI thread
    private sealed class Seen(IBackground background, Action<long> show) : IProgress<long>
    {
        public void Report(long value) => background.Post(() => show(value));
    }
}
