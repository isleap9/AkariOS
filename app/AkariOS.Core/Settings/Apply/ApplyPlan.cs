namespace AkariOS.Core.Settings;

/// <summary>
/// A built plan partitioned by what the synchronous writer can carry out: <see cref="SyncOps"/> is executed by
/// <see cref="ApplyExecutor"/> through <see cref="IStateWriter"/>; <see cref="AsyncEffects"/> are awaited separately.
/// </summary>
public sealed record ApplyPlan(IReadOnlyList<ApplyOp> SyncOps, IReadOnlyList<Effect> AsyncEffects)
{
    public int Total => SyncOps.Count + AsyncEffects.Count;

    public static ApplyPlan From(IReadOnlyList<ApplyOp> ops)
    {
        if (!ops.Any(op => op is EffectOp { Effect.IsAsyncIo: true }))
        {
            return new ApplyPlan(ops, []);
        }

        var sync = new List<ApplyOp>(ops.Count);
        var deferred = new List<Effect>();
        foreach (var op in ops)
        {
            if (op is EffectOp { Effect.IsAsyncIo: true } effectOp)
            {
                deferred.Add(effectOp.Effect);
            }
            else
            {
                sync.Add(op);
            }
        }

        return new ApplyPlan(sync, deferred);
    }
}
