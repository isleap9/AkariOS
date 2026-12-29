using AkariOS.Core.Machine;

namespace AkariOS.Core.Catalog;

/// <summary>One step before an AppHive write: open a page, wait, or stop programs.</summary>
public sealed record AppStep(string? Open, int SleepSeconds, IReadOnlyList<string> Stops);

/// <summary>One block of an AppHive Tweak, compiled from its old script data to plain C# fields.</summary>
public sealed record AppBlockData(IReadOnlyList<AppStep> Steps, string? RegText, string? Refusal, bool ChecksFile, string? NoFileMessage);

/// <summary>What the AppHive Tweaks (Store app settings hives) need: package family, Detect rows, and each block.</summary>
public sealed record AppHiveData(string Family, IReadOnlyList<AppSettingRow> Rows, AppBlockData? Detect, AppBlockData? Apply, AppBlockData? Revert);
