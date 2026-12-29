using AkariOS.Core;
using AkariOS.Core.Runs;
using AkariOS.Core.Settings;
using AkariOS.Framework.Services;

namespace AkariOS.App.Shell;

/// <summary>
/// The first launch's restore point offer, as Winhance does: once ever (settings <c>FirstRun.RestorePointOffered</c>,
/// marked before the dialog), asks whether to create a System Restore point now, unless an AkariOS restore point is
/// already on the PC. Creating runs the native flow (<see cref="Engine.SystemBackup"/>) on a background thread behind
/// the busy toast; success or failure is shown, and when a failed run turned System Protection on because it was off,
/// the failure asks whether to keep it on.
/// </summary>
public sealed class FirstRunRestore(Engine engine, IBackground background, IDialogService dialogs, ISettingsService settings, ShellState shell)
{
    public const string Key = "FirstRun.RestorePointOffered.v2";

    public const string Title = "System Protection";
    public const string SuccessTitle = "Restore Point Created";
    public const string FailureTitle = "Restore Point Failed";
    public const string ExistingNote = "An AkariOS restore point is already on this PC";

    public const string Message =
        "Welcome to AkariOS! Before making any changes, we recommend protecting your PC.\n\n" +
        "It is strongly recommended to create a System Restore point now. It lets you roll back system-level changes " +
        "AkariOS or Windows make.\n\n" +
        "If you skip this, you can still create a restore point later from Optimize > Tools > Create restore point. " +
        "Creating one now captures the state of your PC before AkariOS is first used.";

    public const string SuccessMessage =
        "A System Restore point has been created. You can go back to it at any time from Windows' System Restore.";

    public const string FailureMessage =
        "Failed to create a System Restore point. You can try again later from Optimize > Tools > Create restore point.";

    public const string ProtectionQuestion =
        "System Protection was off, so AkariOS turned it on for your Windows drive to create this restore point. " +
        "Do you want to keep it on, or turn it back off?";

    private bool _started;

    public async Task OfferAsync()
    {
        if (_started) return;
        _started = true;
        try
        {
            if (await settings.GetAsync(Key, false)) return;
            // marked first: a failure or a closed app never asks again
            await settings.SetAsync(Key, true);
            if (engine.RestorePoints?.Latest() is not null)
            {
                engine.Log.Write($"{ExistingNote}; not asking again");
                return;
            }
            if (!await dialogs.ConfirmAsync(Title, Message, "Create Restore Point", "Skip"))
            {
                engine.Log.Write("First run: restore point skipped");
                return;
            }
            if (engine.SystemBackup is not { } backup)
            {
                engine.Log.Write("First run: restore point unavailable");
                return;
            }
            engine.Log.Write("First run: creating a restore point");
            var busy = shell.Begin("Creating a system restore point…");
            var done = new TaskCompletionSource<RestorePointOutcome>();
            var name = RestorePointName.Unique("AkariOS", DateTime.Now);
            background.Run(() => backup.CreateRestorePointAsync(name).GetAwaiter().GetResult(),
                r => done.SetResult(r as RestorePointOutcome ?? new RestorePointOutcome(false, "The restore point could not be created.")));
            var result = await done.Task;
            shell.End(busy);
            if (result.Success && result.RestorePointCreated)
            {
                engine.Log.Write("Restore point created");
                await dialogs.ShowInfoAsync(SuccessTitle, SuccessMessage);
                return;
            }
            engine.Log.Write($"Restore point failed: {result.Message}");
            var message = FailureMessage + (result.Message.Length > 0 ? $"\n\n{result.Message}" : "");
            if (!result.TurnedOnSystemRestore)
            {
                await dialogs.ShowErrorAsync(FailureTitle, message);
                return;
            }
            if (await dialogs.ConfirmAsync(FailureTitle, $"{message}\n\n{ProtectionQuestion}", "Turn it back off", "Keep it on"))
            {
                await backup.TurnOffSystemRestoreAsync();
                engine.Log.Write("System Restore turned back off");
            }
        }
        catch (Exception e)
        {
            engine.Log.WriteFile($"Error: first-run restore point: {e}");
        }
    }
}
