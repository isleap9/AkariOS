using System.Management;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;
using AkariOS.Foundation.Engine.Settings;

namespace AkariOS.Core.Runs;

/// <summary>A restore point Akari made (described AkariOS, or Akari before Oct 2026).</summary>
public sealed record RestorePoint(string Description, DateTime? Date, uint Sequence);

public sealed record RestoreResult(bool Ok, string Message);

/// <summary>A restore point's unique description (Windows' MAX_DESC_W limit: 255 characters).</summary>
public static class RestorePointName
{
    public const int MaxLength = 255;

    public static string Unique(string description, DateTime now)
    {
        var suffix = $" - {now:yyyy-MM-dd HH:mm:ss}";
        var head = description.Length + suffix.Length <= MaxLength ? description : description[..(MaxLength - suffix.Length)];
        return head + suffix;
    }
}

/// <summary>System Restore itself: the only reads and writes of it. The real one is <see cref="LiveSystemRestore"/>.</summary>
public interface ISystemRestore
{
    /// <summary>Every restore point on the PC.</summary>
    IReadOnlyList<RestorePoint> List();

    /// <summary>Asks Windows for a restore point; throws when it refuses.</summary>
    void Create(string description);

    /// <summary>Turns System Protection on for the system drive.</summary>
    void EnableProtection();

    /// <summary>Whether System Protection is on for the system drive (the real one reads it from Windows).</summary>
    bool IsEnabledForSystemDrive() => true;

    /// <summary>Turns System Protection off for the system drive.</summary>
    void DisableProtection() { }
}

/// <summary>
/// Restore points (src/Core/Restore.ps1). Create never throws: when Windows refuses (System Protection off, or one
/// was made in the last 24 hours, which Windows skips without an error), it turns protection on, lifts the 24 hour
/// throttle for one more try and puts the throttle back.
/// </summary>
public sealed class RestorePoints(ISystemRestore restore, RegistryEngine registry, IAkariLog log)
{
    public const string Key = @"HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
    public const string Throttle = "SystemRestorePointCreationFrequency";

    /// <summary>The newest one Akari made, or null (Get-AkariRestorePoint).</summary>
    public RestorePoint? Latest()
    {
        try
        {
            return restore.List().Where(p => p.Description.StartsWith("Akari", StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(p => p.Sequence).FirstOrDefault();
        }
        catch (Exception e) when (e is ManagementException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException) { return null; }
    }

    public RestoreResult Create(string description = "AkariOS")
    {
        try
        {
            Checkpoint(description);
            log.Write("Restore point created");
            return new(true, "");
        }
        catch (Exception e) { log.Write($"Restore point: {e.Message} Trying again with System Protection on."); }

        var old = Safe(() => registry.GetValue(Key, Throttle));
        try
        {
            restore.EnableProtection();
            registry.SetValue(Key, Throttle, 0, "DWord");
            Checkpoint(description);
            log.Write("Restore point created");
            return new(true, "");
        }
        catch (Exception e)
        {
            log.Write($"Restore point failed: {e.Message}");
            return new(false, e.Message);
        }
        finally
        {
            try
            {
                if (old is null) registry.RemoveValue(Key, Throttle);
                else registry.SetValue(Key, Throttle, old, "DWord");
            }
            catch (Exception e) { log.WriteFile($"Restore point: the throttle could not be put back: {e.Message}"); }
        }
    }

    // a point Windows skips (made in the last 24 hours) is no error there: the list must have a new one
    private void Checkpoint(string description)
    {
        var before = Safe(() => restore.List().Max(p => (uint?)p.Sequence));
        restore.Create(description);
        var after = Safe(() => restore.List().Max(p => (uint?)p.Sequence));
        if (after is null || before is not null && after <= before)
            throw new InvalidOperationException("Windows skipped it: one was made in the last 24 hours.");
    }

    private static T? Safe<T>(Func<T> f)
    {
        try { return f(); } catch (Exception) { return default; }
    }
}

/// <summary>
/// The real System Restore, Winhance's creation flow: System Protection on and shadow storage sized when needed,
/// SRSetRestorePointW with the 24 hour throttle lifted for the call, then the new point verified through WMI; the
/// restore points are listed through WMI (root\default: SystemRestore).
/// </summary>
public sealed class LiveSystemRestore : ISystemRestore
{
    private readonly ISystemBackupService _backup;
    private readonly ISystemRestoreEnvironment _environment;

    public LiveSystemRestore(ISystemBackupService backup, ISystemRestoreEnvironment environment)
    {
        SystemGuard.Check("System Restore");
        _backup = backup;
        _environment = environment;
    }

    public IReadOnlyList<RestorePoint> List()
    {
        using var s = new ManagementObjectSearcher(new ManagementScope(@"\\.\root\default"), new ObjectQuery("SELECT * FROM SystemRestore"));
        var points = new List<RestorePoint>();
        foreach (var o in s.Get())
            using (o)
            {
                DateTime? date = null;
                try { date = ManagementDateTimeConverter.ToDateTime((string)o["CreationTime"]); } catch (Exception) { }
                points.Add(new RestorePoint((string)o["Description"] ?? "", date, (uint)o["SequenceNumber"]));
            }
        return points;
    }

    public void Create(string description)
    {
        // a unique description so verification finds this new point, never an older AkariOS one
        var name = RestorePointName.Unique(description, DateTime.Now);
        var outcome = _backup.CreateRestorePointAsync(name).GetAwaiter().GetResult();
        if (!outcome.Success || !outcome.RestorePointCreated)
            throw new InvalidOperationException(outcome.Message.Length > 0 ? outcome.Message : "The restore point could not be created.");
    }

    public void EnableProtection()
    {
        if (!_environment.EnableForCAsync().GetAwaiter().GetResult())
            throw new InvalidOperationException("System Protection could not be turned on.");
    }

    public void DisableProtection() => _environment.DisableForCAsync().GetAwaiter().GetResult();

    public bool IsEnabledForSystemDrive() => _environment.IsEnabledForC();
}
