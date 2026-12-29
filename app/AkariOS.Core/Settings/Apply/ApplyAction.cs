namespace AkariOS.Core.Settings;

/// <summary>
/// A follow-on change requested by a relationship. Force applies even when the setting is already in that state;
/// IsReset marks a reverse-cascade reset to default (so a target's ResetSet override deletes instead of writing).
/// </summary>
public sealed record ApplyAction(string SettingId, string StateLabel, bool Force = false, bool IsReset = false);
