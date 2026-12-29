using AkariOS.Core;
using AkariOS.Core.Abstractions;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>The engine's log as the settings services' <see cref="IAkariLogService"/>.</summary>
internal sealed class EngineLogService(IAkariLog log) : IAkariLogService
{
    public void Info(string message) => log.Write(message);

    public void Warning(string message) => log.Write(message);

    public void Error(string message, Exception? exception = null) =>
        log.WriteFile($"Error: {message}{(exception is null ? "" : $": {exception.Message}")}");
}
