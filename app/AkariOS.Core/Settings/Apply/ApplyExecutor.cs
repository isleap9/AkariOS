namespace AkariOS.Core.Settings;

/// <summary>
/// Runs a plan's synchronous operations through the writer. Every operation is attempted: a failure is recorded
/// and the next operation still runs, mirroring the declarative apply model.
/// </summary>
public static class ApplyExecutor
{
    public static ApplyResult Execute(ApplyPlan plan, IStateWriter writer)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(writer);

        var failures = new List<string>();

        foreach (var op in plan.SyncOps)
        {
            try
            {
                var ok = op switch
                {
                    RegistryWriteOp { Target: MessageDurationTarget duration } write
                        => write.Value is int seconds && writer.SetMessageDuration(duration, seconds),
                    RegistryWriteOp write => writer.WriteRegistry(write.Target, write.Path, write.Value),
                    RegistryDeleteOp delete => writer.DeleteRegistry(delete.Target, delete.Path),
                    RegistryEnsureKeyOp ensure => writer.EnsureRegistryKey(ensure.Target, ensure.Path),
                    RegistryUnlockKeyOp unlock => writer.UnlockKey(unlock.Target, unlock.Path),
                    RegistryLockKeyOp lockOp => writer.LockKey(lockOp.Target, lockOp.Path),
                    RegistryBitSetOp bit => writer.SetRegistryBit(bit.Target, bit.Path, bit.ByteIndex, bit.BitMask, bit.Set),
                    RegistryByteSetOp @byte => writer.SetRegistryByte(@byte.Target, @byte.Path, @byte.ByteIndex, @byte.Value),
                    RegistryStringFlagSetOp flag => writer.SetRegistryStringFlag(flag.Target, flag.Path, flag.FlagMask, flag.AbsentBase, flag.Set),
                    RegistryListItemSetOp item => writer.SetRegistryListItem(item.Target, item.Path, item.Prefix, item.Item, item.Present),
                    RegistryCompositeSetOp composite => writer.SetRegistryComposite(composite.Target, composite.Path, composite.CompositeKey, composite.SubValue),
                    RegistryPerSubkeyWriteOp subkeyWrite => writer.WriteRegistryPerSubkey(subkeyWrite.Target, subkeyWrite.ParentPath, subkeyWrite.Value),
                    RegistryPerSubkeyDeleteOp subkeyDelete => writer.DeleteRegistryPerSubkey(subkeyDelete.Target, subkeyDelete.ParentPath),
                    TaskSetOp task => writer.SetTask(task.Target, task.Enabled),
                    PowerCfgSetOp power => writer.WritePowerCfgValue(power.Target, power.Context, power.Value),
                    SlideshowSetOp slideshow => writer.SetSlideshow(slideshow.Target, slideshow.Folder),
                    DnsSetOp dns => writer.SetDns(dns.Servers),
                    EffectOp effect => writer.RunEffect(effect.Effect),
                    _ => throw new InvalidOperationException($"No writer call for {op.GetType().Name}."),
                };

                if (!ok)
                {
                    failures.Add($"Op failed: {op}");
                }
            }
            catch (Exception ex)
            {
                failures.Add($"Op threw: {op} - {ex.Message}");
            }
        }

        return new ApplyResult(plan.SyncOps.Count, failures.Count, failures);
    }
}

public sealed record ApplyResult(int Total, int Failed, IReadOnlyList<string> Failures)
{
    public bool AllSucceeded => Failed == 0;
}
