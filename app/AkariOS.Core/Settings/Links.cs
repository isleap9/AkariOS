namespace AkariOS.Core.Settings;

public enum LinkKind
{
    /// <summary>The owning setting needs the other setting in the required state (auto-applied when missing).</summary>
    Requires,

    /// <summary>Applying the owning setting also forces the other setting into the required state.</summary>
    Enables,
}

/// <summary>A dependency between two settings, fired when the state that declares it is applied.</summary>
public sealed record Link(string OtherId, LinkKind Kind, string RequiredState)
{
    /// <summary>
    /// When true (default), changing the other setting away from the required state moves this setting to a safe
    /// state. Auto-enable links set this false: they force the other setting, but never cascade back.
    /// </summary>
    public bool ReverseCascade { get; init; } = true;

    public bool Force { get; init; }
}

/// <summary>States of another setting that enable or reveal this one.</summary>
public sealed record StateGate(string OtherId, IReadOnlyList<string> States);
