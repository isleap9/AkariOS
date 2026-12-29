using AkariOS.Core.Abstractions;
using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>
/// Executes process-launching effects after the synchronous plan has run: script effects through Windows
/// PowerShell, registry content through reg.exe. Effects run sequentially because they mutate machine state.
/// </summary>
public sealed class WindowsAsyncEffectRunner : IAsyncEffectRunner
{
    private readonly IPowerShellRunner _powerShell;
    private readonly IRegImportService _regImport;
    private readonly IAkariLogService _log;

    public WindowsAsyncEffectRunner(IPowerShellRunner powerShell, IRegImportService regImport, IAkariLogService log)
    {
        _powerShell = powerShell ?? throw new ArgumentNullException(nameof(powerShell));
        _regImport = regImport ?? throw new ArgumentNullException(nameof(regImport));
        _log = log ?? throw new ArgumentNullException(nameof(log));
    }

    public async Task<bool> RunAsync(Effect effect)
    {
        try
        {
            switch (effect)
            {
                case ScriptEffect script:
                    await _powerShell.RunScriptInMemoryAsync(script.Script).ConfigureAwait(false);
                    return true;

                case RegContentEffect registryContent:
                    await _regImport.RunRegImportAsync(registryContent.Content).ConfigureAwait(false);
                    return true;

                default:
                    _log.Warning($"No async runner for effect kind {effect.GetType().Name}.");
                    return false;
            }
        }
        catch (Exception ex)
        {
            _log.Error($"Async effect {effect.GetType().Name} failed: {ex.Message}", ex);
            return false;
        }
    }

    public async Task<IReadOnlyList<string>> RunAllAsync(IReadOnlyList<Effect> effects)
    {
        ArgumentNullException.ThrowIfNull(effects);
        var failures = new List<string>();
        foreach (var effect in effects)
        {
            if (!await RunAsync(effect).ConfigureAwait(false))
            {
                failures.Add($"Effect failed: {effect.GetType().Name}");
            }
        }

        return failures;
    }
}
