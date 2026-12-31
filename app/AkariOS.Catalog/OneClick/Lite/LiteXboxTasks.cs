using AkariOS.Core.Machine;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.OneClick.Lite;

/// <summary>The lite setup script's Remove-Xbox task (XblGameSaveTask disabled).</summary>
[TweakCode("lite-xbox-tasks")]
public sealed class LiteXboxTasks : ITweakCode
{
    public void Apply(Tweak tweak, TweakContext c, object? value) =>
        LiteTasks.SetOne(c, @"\Microsoft\XblGameSave", "XblGameSaveTask");
}
