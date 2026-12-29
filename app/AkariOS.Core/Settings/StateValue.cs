namespace AkariOS.Core.Settings;

/// <summary>
/// One state's expectation for one target. Carries both the write payload and the values that count as detected,
/// so detection and apply always come from the same declaration.
/// </summary>
public sealed record StateValue
{
    private StateValue(
        IReadOnlyList<object?> acceptedValues,
        bool acceptsAbsent,
        bool acceptsAnyPresent,
        object? writePayload,
        bool deleteOnWrite)
    {
        AcceptedValues = acceptedValues;
        AcceptsAbsent = acceptsAbsent;
        AcceptsAnyPresent = acceptsAnyPresent;
        WritePayload = writePayload;
        DeleteOnWrite = deleteOnWrite;
    }

    public IReadOnlyList<object?> AcceptedValues { get; }

    /// <summary>A missing value counts as this state.</summary>
    public bool AcceptsAbsent { get; init; }

    public bool AcceptsAnyPresent { get; }

    /// <summary>The value written on apply; null with <see cref="DeleteOnWrite"/> false means "ensure exists".</summary>
    public object? WritePayload { get; }

    public bool DeleteOnWrite { get; }

    public static StateValue Of(object value)
        => new([value], acceptsAbsent: false, acceptsAnyPresent: false, writePayload: value, deleteOnWrite: false);

    /// <summary>Detects any of the listed values; writes the first non-null one.</summary>
    public static StateValue OneOf(params object?[] values)
    {
        if (values.All(v => v is null))
        {
            throw new ArgumentException(
                "OneOf requires at least one non-null value. Use Of(x).OrAbsent() or Absent for absent semantics.",
                nameof(values));
        }

        return new(values.ToArray(), acceptsAbsent: false, acceptsAnyPresent: false,
            writePayload: values.First(v => v is not null), deleteOnWrite: false);
    }

    /// <summary>Detects only an absent value, and deletes the value (or key) on apply.</summary>
    public static StateValue Absent { get; } =
        new([], acceptsAbsent: true, acceptsAnyPresent: false, writePayload: null, deleteOnWrite: true);

    /// <summary>Detects any present value; writes nothing but ensures the key exists.</summary>
    public static StateValue Exists { get; } =
        new([], acceptsAbsent: false, acceptsAnyPresent: true, writePayload: null, deleteOnWrite: false);

    /// <summary>The value being absent also counts as this state; the write payload is unchanged.</summary>
    public StateValue OrAbsent() => this with { AcceptsAbsent = true };

    public bool Matches(object? currentReading, bool present)
    {
        if (!present)
        {
            return AcceptsAbsent;
        }

        if (AcceptsAnyPresent)
        {
            return true;
        }

        return AcceptedValues.Any(accepted => SettingsValueComparer.AreEqual(currentReading, accepted));
    }
}
