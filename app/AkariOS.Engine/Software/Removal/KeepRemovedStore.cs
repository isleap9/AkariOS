using System.Diagnostics;
using System.Text;
using System.Text.Json;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;
using AkariOS.Core.Software;

namespace AkariOS.Foundation.Engine.Software;

/// <summary>Which entries each keep-removed script covers. Item ids refer to the built-in software catalog.</summary>
public sealed record KeepRemovedState
{
    public IReadOnlyList<string> StandardItems { get; init; } = [];

    public IReadOnlyList<string> EdgeItems { get; init; } = [];

    public IReadOnlyList<string> OneDriveItems { get; init; } = [];

    public static KeepRemovedState Empty { get; } = new();

    public IEnumerable<string> AllItemIds => StandardItems.Concat(EdgeItems).Concat(OneDriveItems);

    public bool IsEmpty => StandardItems.Count == 0 && EdgeItems.Count == 0 && OneDriveItems.Count == 0;

    public bool Contains(string itemId) => AllItemIds.Contains(itemId, StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Stores the keep-removed bookkeeping (JSON under the software data folder) and the scripts themselves
/// (under <c>software\scripts</c>). Pure file operations with a base directory so tests use temp folders.
/// </summary>
public sealed class KeepRemovedStore
{
    private const int SchemaVersion = 1;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, PropertyNameCaseInsensitive = true };

    public KeepRemovedStore(string softwareDirectory)
    {
        if (string.IsNullOrWhiteSpace(softwareDirectory))
        {
            throw new ArgumentException("A software data directory is required.", nameof(softwareDirectory));
        }

        SoftwareDirectory = softwareDirectory;
        ScriptsDirectory = Path.Combine(softwareDirectory, "scripts");
        StateFilePath = Path.Combine(softwareDirectory, "keep-removed.json");
    }

    public string SoftwareDirectory { get; }

    public string ScriptsDirectory { get; }

    public string StateFilePath { get; }

    public string PathFor(string scriptName) => Path.Combine(ScriptsDirectory, RemovalScriptBuilder.ScriptFileName(scriptName));

    public KeepRemovedState Load()
    {
        if (!File.Exists(StateFilePath))
        {
            return KeepRemovedState.Empty;
        }

        try
        {
            var document = JsonSerializer.Deserialize<StateDocument>(File.ReadAllText(StateFilePath), JsonOptions);
            if (document is null)
            {
                return KeepRemovedState.Empty;
            }

            return new KeepRemovedState
            {
                StandardItems = Clean(document.StandardItems),
                EdgeItems = Clean(document.EdgeItems),
                OneDriveItems = Clean(document.OneDriveItems),
            };
        }
        catch (Exception ex) when (ex is JsonException or IOException)
        {
            return KeepRemovedState.Empty;
        }
    }

    public void Save(KeepRemovedState state)
    {
        Directory.CreateDirectory(SoftwareDirectory);
        var document = new StateDocument
        {
            Version = SchemaVersion,
            StandardItems = [.. state.StandardItems],
            EdgeItems = [.. state.EdgeItems],
            OneDriveItems = [.. state.OneDriveItems],
        };
        var temp = StateFilePath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(document, JsonOptions));
        File.Move(temp, StateFilePath, overwrite: true);
    }

    /// <summary>Adds catalog items to the script that owns them (standard, Edge or OneDrive).</summary>
    public KeepRemovedState AddItems(KeepRemovedState current, IEnumerable<SoftwareItem> items)
    {
        var standard = current.StandardItems.ToList();
        var edge = current.EdgeItems.ToList();
        var oneDrive = current.OneDriveItems.ToList();

        foreach (var item in items)
        {
            var target = item.RemovalScriptId?.ToLowerInvariant() switch
            {
                RemovalScriptMarkers.EdgeScriptId => edge,
                RemovalScriptMarkers.OneDriveScriptId => oneDrive,
                _ => standard,
            };

            if (!target.Contains(item.Id, StringComparer.OrdinalIgnoreCase))
            {
                target.Add(item.Id);
            }
        }

        var updated = new KeepRemovedState { StandardItems = standard, EdgeItems = edge, OneDriveItems = oneDrive };
        Save(updated);
        return updated;
    }

    /// <summary>Removes items from every script list (reinstalled or no longer kept removed).</summary>
    public KeepRemovedState RemoveItems(KeepRemovedState current, IEnumerable<string> itemIds)
    {
        var ids = itemIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var updated = new KeepRemovedState
        {
            StandardItems = current.StandardItems.Where(id => !ids.Contains(id)).ToList(),
            EdgeItems = current.EdgeItems.Where(id => !ids.Contains(id)).ToList(),
            OneDriveItems = current.OneDriveItems.Where(id => !ids.Contains(id)).ToList(),
        };
        Save(updated);
        return updated;
    }

    public void WriteScript(string scriptName, string content)
    {
        Directory.CreateDirectory(ScriptsDirectory);
        var path = PathFor(scriptName);
        var temp = path + ".tmp";
        // UTF-8 with BOM so Windows PowerShell 5.1 reads non-ASCII content correctly.
        File.WriteAllText(temp, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        File.Move(temp, path, overwrite: true);
    }

    public string? ReadScript(string scriptName)
    {
        var path = PathFor(scriptName);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    public bool ScriptExists(string scriptName) => File.Exists(PathFor(scriptName));

    public void DeleteScript(string scriptName)
    {
        var path = PathFor(scriptName);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    private static List<string> Clean(List<string>? values)
        => (values ?? []).Where(value => !string.IsNullOrWhiteSpace(value)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private sealed class StateDocument
    {
        public int Version { get; set; } = SchemaVersion;
        public List<string>? StandardItems { get; set; }
        public List<string>? EdgeItems { get; set; }
        public List<string>? OneDriveItems { get; set; }
    }
}

/// <summary>Task Scheduler adapter using the built-in schtasks.exe (live; guarded). Task names live under <c>\AkariOS\</c>.</summary>
public sealed class SchTasksRemovalTaskRegistrar : IRemovalTaskRegistrar
{
    private const string TaskFolder = "AkariOS";
    private readonly IProcessLauncher _launcher;
    private readonly IAkariLogService _log;
    private readonly string _systemRoot;

    public SchTasksRemovalTaskRegistrar(IProcessLauncher launcher, IAkariLogService log, string? systemRoot = null)
    {
        LiveSystemGuard.ThrowIfUnderTest("register keep-removed scheduled tasks");
        _launcher = launcher;
        _log = log;
        _systemRoot = systemRoot ?? Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    }

    public static string FullTaskName(string taskName) => $@"\{TaskFolder}\{taskName}";

    public static string BuildCreateArguments(RemovalTaskSpec task, string systemRoot)
    {
        var powershell = Path.Combine(systemRoot, "System32", "WindowsPowerShell", "v1.0", "powershell.exe");
        var command = $"\"{powershell}\" -NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File \"{task.ScriptPath}\"";
        var schedule = task.RunAtStartup ? "/SC ONSTART /RU SYSTEM" : "/SC ONLOGON";
        return $"/Create /TN \"{FullTaskName(task.TaskName)}\" /TR \"{command}\" {schedule} /RL HIGHEST /F";
    }

    public static string BuildDeleteArguments(string taskName) => $"/Delete /TN \"{FullTaskName(taskName)}\" /F";

    public static string BuildQueryArguments(string taskName) => $"/Query /TN \"{FullTaskName(taskName)}\"";

    private string SchTasksPath => Path.Combine(_systemRoot, "System32", "schtasks.exe");

    public async Task<bool> RegisterAsync(RemovalTaskSpec task, CancellationToken cancellationToken = default)
    {
        var result = await _launcher.RunAsync(SchTasksPath, BuildCreateArguments(task, _systemRoot), null, cancellationToken).ConfigureAwait(false);
        if (result.ExitCode != 0)
        {
            _log.Warning($"Keep-removed task '{task.TaskName}' could not be registered: {result.StandardError.Trim()} {result.StandardOutput.Trim()}");
            return false;
        }

        _log.Info($"Keep-removed task '{task.TaskName}' registered for {task.ScriptPath}.");
        return true;
    }

    public async Task<bool> RemoveAsync(string taskName, CancellationToken cancellationToken = default)
    {
        var exists = await ExistsAsync(taskName, cancellationToken).ConfigureAwait(false);
        if (!exists)
        {
            return true;
        }

        var result = await _launcher.RunAsync(SchTasksPath, BuildDeleteArguments(taskName), null, cancellationToken).ConfigureAwait(false);
        return result.ExitCode == 0;
    }

    public async Task<bool> ExistsAsync(string taskName, CancellationToken cancellationToken = default)
    {
        var result = await _launcher.RunAsync(SchTasksPath, BuildQueryArguments(taskName), null, cancellationToken).ConfigureAwait(false);
        return result.ExitCode == 0;
    }
}

/// <summary>Live streaming process runner (same elevated context as AkariOS). Guarded against use in tests.</summary>
public sealed class WindowsStreamingProcessRunner : IStreamingProcessRunner
{
    public WindowsStreamingProcessRunner()
    {
        LiveSystemGuard.ThrowIfUnderTest("launch external processes");
    }

    public async Task<LaunchedProcessResult> RunAsync(
        string fileName,
        string arguments,
        Action<string>? onOutputLine = null,
        Action<string>? onErrorLine = null,
        CancellationToken cancellationToken = default)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = arguments,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

        var output = new StringBuilder();
        var errors = new StringBuilder();
        var gate = new object();
        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                return;
            }

            lock (gate)
            {
                output.AppendLine(e.Data);
            }

            onOutputLine?.Invoke(e.Data);
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null)
            {
                return;
            }

            lock (gate)
            {
                errors.AppendLine(e.Data);
            }

            onErrorLine?.Invoke(e.Data);
        };

        if (!process.Start())
        {
            throw new InvalidOperationException($"Could not start '{fileName}'.");
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using var registration = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                // Exited between the check and the kill.
            }
        });

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Give the killed process a moment to flush, then report cancellation.
            process.WaitForExit(2000);
            throw;
        }

        process.WaitForExit();
        lock (gate)
        {
            return new LaunchedProcessResult(process.ExitCode, output.ToString(), errors.ToString());
        }
    }
}
