using System.Globalization;
using System.Text;
using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Append-only plain-text receipt log (UTF-8 with BOM, CRLF, newest at the bottom). A failed receipt must never
/// block the operation, so every write is best effort and logged.
/// </summary>
public sealed class ChangeReceiptLog : IChangeReceiptLog
{
    private static readonly Encoding Utf8Bom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);

    private readonly string _filePath;
    private readonly IAkariLogService _log;
    private readonly Func<DateTime> _now;
    private readonly object _gate = new();
    private int _batchDepth;
    private string? _pendingBatchHeader;

    public ChangeReceiptLog(IAkariLogService log, string filePath, Func<DateTime>? now = null)
    {
        _log = log ?? throw new ArgumentNullException(nameof(log));
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        _filePath = filePath;
        _now = now ?? (() => DateTime.Now);
    }

    public void LogSettingChange(string displayName, string? groupName, string before, string after)
        => WriteEntry($"{FormatLabel(displayName, groupName)}: {before} → {after}");

    public void LogSettingAction(string displayName, string? groupName)
        => WriteEntry(FormatLabel(displayName, groupName));

    public IDisposable BeginBatch(string header)
    {
        lock (_gate)
        {
            _batchDepth++;
            if (_batchDepth == 1)
            {
                _pendingBatchHeader = header;
            }
        }

        return new BatchScope(this);
    }

    public string GetFilePath()
    {
        lock (_gate)
        {
            try
            {
                EnsureFileExistsNoLock();
            }
            catch (Exception ex)
            {
                _log.Warning($"Failed to create the change receipt file: {ex.Message}");
            }
        }

        return _filePath;
    }

    private static string FormatLabel(string displayName, string? groupName)
        => string.IsNullOrEmpty(groupName) ? displayName : $"{groupName} - {displayName}";

    private void WriteEntry(string line)
    {
        lock (_gate)
        {
            try
            {
                EnsureFileExistsNoLock();
                var builder = new StringBuilder();
                if (_pendingBatchHeader is not null)
                {
                    builder.Append($"[{Timestamp()}] {_pendingBatchHeader}:\r\n");
                    _pendingBatchHeader = null;
                }

                var indent = _batchDepth > 0 ? "    " : string.Empty;
                builder.Append($"{indent}[{Timestamp()}] {line}\r\n");
                File.AppendAllText(_filePath, builder.ToString(), Utf8Bom);
            }
            catch (Exception ex)
            {
                _log.Warning($"Failed to write a change receipt: {ex.Message}");
            }
        }
    }

    private void EnsureFileExistsNoLock()
    {
        if (File.Exists(_filePath))
        {
            return;
        }

        var directory = Path.GetDirectoryName(_filePath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        // AppendAllText with a BOM-emitting encoding writes the preamble only when the file is new.
        File.AppendAllText(
            _filePath,
            "Changes made by AkariOS are listed below (newest at the bottom).\r\n\r\n",
            Utf8Bom);
    }

    private string Timestamp() => _now().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    private sealed class BatchScope : IDisposable
    {
        private ChangeReceiptLog? _owner;

        public BatchScope(ChangeReceiptLog owner) => _owner = owner;

        public void Dispose()
        {
            var owner = Interlocked.Exchange(ref _owner, null);
            if (owner is null)
            {
                return;
            }

            lock (owner._gate)
            {
                owner._batchDepth--;
                if (owner._batchDepth <= 0)
                {
                    owner._batchDepth = 0;
                    owner._pendingBatchHeader = null;
                }
            }
        }
    }
}
