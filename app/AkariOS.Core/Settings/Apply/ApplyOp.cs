namespace AkariOS.Core.Settings;

/// <summary>One concrete write derived from a setting state and a target. Plans are data; the writer performs them.</summary>
public abstract record ApplyOp;

public sealed record RegistryWriteOp(RegTarget Target, string Path, object Value) : ApplyOp;

public sealed record RegistryDeleteOp(RegTarget Target, string Path) : ApplyOp;

public sealed record RegistryEnsureKeyOp(RegTarget Target, string Path) : ApplyOp;

public sealed record RegistryUnlockKeyOp(RegTarget Target, string Path) : ApplyOp;

/// <summary>Read-only for SYSTEM so Windows cannot revert the value; only emitted when the written value matches LockWhenValue.</summary>
public sealed record RegistryLockKeyOp(RegTarget Target, string Path) : ApplyOp;

public sealed record RegistryBitSetOp(RegTarget Target, string Path, int ByteIndex, byte BitMask, bool Set) : ApplyOp;

public sealed record RegistryByteSetOp(RegTarget Target, string Path, int ByteIndex, byte Value) : ApplyOp;

public sealed record RegistryStringFlagSetOp(RegTarget Target, string Path, int FlagMask, int AbsentBase, bool Set) : ApplyOp;

public sealed record RegistryListItemSetOp(RegTarget Target, string Path, string Prefix, string Item, bool Present) : ApplyOp;

public sealed record RegistryCompositeSetOp(RegTarget Target, string Path, string CompositeKey, string? SubValue) : ApplyOp;

public sealed record RegistryPerSubkeyWriteOp(RegTarget Target, string ParentPath, object Value) : ApplyOp;

public sealed record RegistryPerSubkeyDeleteOp(RegTarget Target, string ParentPath) : ApplyOp;

public sealed record TaskSetOp(TaskTarget Target, bool Enabled) : ApplyOp;

public sealed record PowerCfgSetOp(PowerCfgTarget Target, PowerContext Context, int Value) : ApplyOp;

public sealed record SlideshowSetOp(DesktopSlideshowTarget Target, string Folder) : ApplyOp;

/// <summary>Writes the whole DNS server list at once; an empty list means automatic (DHCP) servers.</summary>
public sealed record DnsSetOp(IReadOnlyList<DnsServer> Servers) : ApplyOp;

public sealed record EffectOp(Effect Effect) : ApplyOp;
