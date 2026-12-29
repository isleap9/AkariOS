using System.Text.RegularExpressions;

namespace AkariOS.Core.Settings;

public enum SettingValidationSeverity
{
    Warning,
    Error,
}

public sealed record SettingValidationIssue(
    string Code,
    SettingValidationSeverity Severity,
    string Message,
    string? SettingId = null);

public sealed class SettingValidationResult
{
    public List<SettingValidationIssue> Issues { get; init; } = [];

    public bool IsValid => Issues.All(issue => issue.Severity != SettingValidationSeverity.Error);

    public IEnumerable<SettingValidationIssue> Errors => Issues.Where(issue => issue.Severity == SettingValidationSeverity.Error);
}

/// <summary>Structural validation for a catalog of settings. Pure: no OS access.</summary>
public static class SettingCatalogValidator
{
    public static SettingValidationResult Validate(IReadOnlyList<Setting> settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var result = new SettingValidationResult();
        var byId = new Dictionary<string, Setting>(StringComparer.OrdinalIgnoreCase);

        foreach (var setting in settings)
        {
            if (string.IsNullOrWhiteSpace(setting.Id))
            {
                Add(result, "CAT-ID-001", $"A setting has no id ('{setting.Display.Name}').");
                continue;
            }

            if (!byId.TryAdd(setting.Id, setting))
            {
                Add(result, "CAT-ID-002", $"Duplicate setting id '{setting.Id}'.", setting.Id);
            }
        }

        foreach (var setting in settings)
        {
            ValidateOne(setting, byId, result);
        }

        return result;
    }

    private static void ValidateOne(Setting setting, IReadOnlyDictionary<string, Setting> byId, SettingValidationResult result)
    {
        if (string.IsNullOrWhiteSpace(setting.Display.Name))
        {
            Add(result, "CAT-DISPLAY-001", "Display name is required.", setting.Id);
        }

        if (string.IsNullOrWhiteSpace(setting.Display.Description))
        {
            Add(result, "CAT-DISPLAY-002", "Display description is required.", setting.Id);
        }

        ValidateAvailability(setting, result);
        ValidateTargets(setting, result);

        var targetKeys = setting.Targets.Select(target => target.Key).ToHashSet(StringComparer.Ordinal);
        ValidateStates(setting, targetKeys, result);
        ValidateControlShape(setting, result);
        ValidateEffects(setting, setting.Effects, "setting", result);
        ValidateEffects(setting, setting.CustomStateScripts, "custom scripts", result);

        foreach (var state in setting.States)
        {
            ValidateEffects(setting, state.Effects, $"state '{state.Label}'", result);
            ValidateLinks(setting, state, byId, result);
        }

        ValidateGate(setting, setting.EnabledWhen, "EnabledWhen", byId, result);
        ValidateGate(setting, setting.VisibleWhen, "VisibleWhen", byId, result);

        if (setting.UiParentId is not null && !byId.ContainsKey(setting.UiParentId))
        {
            Add(result, "CAT-PARENT-001", $"UiParentId '{setting.UiParentId}' does not exist.", setting.Id);
        }

        if (setting.Control == ControlKind.Action && setting.Effects.Count == 0)
        {
            Add(result, "CAT-ACTION-001", "An Action setting must declare at least one effect.", setting.Id);
        }

        var hasMechanism = setting.Targets.Count > 0
                           || setting.Effects.Count > 0
                           || setting.States.Any(state => state.Effects.Count > 0)
                           || setting.Detector is not null
                           || setting.HandlerId is not null
                           || setting.Options is not null
                           || setting.Numeric is not null
                           || setting.TextBox is not null
                           || setting.List is not null;
        if (!hasMechanism)
        {
            Add(result, "CAT-SETTING-001", "The setting has nothing to detect or apply.", setting.Id);
        }
    }

    private static void ValidateAvailability(Setting setting, SettingValidationResult result)
    {
        foreach (var range in setting.Availability.Builds)
        {
            if (!range.IsValid)
            {
                Add(result, "CAT-RANGE-001", $"Invalid availability build range {range.Min.Build}.{range.Min.Revision}-{range.Max.Build}.{range.Max.Revision}.", setting.Id);
            }
        }

        foreach (var target in setting.Targets)
        {
            foreach (var range in target.AppliesTo)
            {
                if (!range.IsValid)
                {
                    Add(result, "CAT-RANGE-002", $"Target '{target.Key}' has an invalid build range.", setting.Id);
                }
            }
        }
    }

    private static void ValidateTargets(Setting setting, SettingValidationResult result)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var dnsBoxes = new HashSet<(DnsSlot, DnsPart)>();

        foreach (var target in setting.Targets)
        {
            if (string.IsNullOrWhiteSpace(target.Key))
            {
                Add(result, "CAT-TARGET-001", "Every target needs a key.", setting.Id);
            }
            else if (!keys.Add(target.Key))
            {
                Add(result, "CAT-TARGET-002", $"Duplicate target key '{target.Key}'.", setting.Id);
            }

            switch (target)
            {
                case RegTarget reg:
                    ValidateRegTarget(setting, reg, result);
                    break;

                case PowerCfgTarget power:
                    if (!Guid.TryParse(power.SubgroupGuid, out _) || !Guid.TryParse(power.SettingGuid, out _))
                    {
                        Add(result, "CAT-TARGET-003", $"PowerCfgTarget '{power.Key}' needs valid subgroup and setting GUIDs.", setting.Id);
                    }

                    break;

                case TaskTarget task:
                    if (string.IsNullOrWhiteSpace(task.TaskPath))
                    {
                        Add(result, "CAT-TARGET-004", $"TaskTarget '{task.Key}' needs a task path.", setting.Id);
                    }

                    break;

                case DnsTarget dns:
                    if (!dnsBoxes.Add((dns.Slot, dns.Part)))
                    {
                        Add(result, "CAT-TARGET-005", $"Duplicate DNS box {dns.Slot}/{dns.Part}.", setting.Id);
                    }

                    break;

                case DesktopSlideshowTarget:
                    break;

                default:
                    Add(result, "CAT-TARGET-006", $"Unknown target type {target.GetType().Name}.", setting.Id);
                    break;
            }
        }
    }

    private static void ValidateRegTarget(Setting setting, RegTarget reg, SettingValidationResult result)
    {
        if (reg.Paths.Count == 0)
        {
            Add(result, "CAT-REG-001", $"Registry target '{reg.Key}' needs at least one path.", setting.Id);
        }

        foreach (var path in reg.Paths)
        {
            if (!RegistryKeyPath.TryParse(path, out _, out _))
            {
                Add(result, "CAT-REG-002", $"Registry target '{reg.Key}' has an unrecognized path '{path}'.", setting.Id);
            }
        }

        if (reg.Type == Registry.RegistryValueType.Key && reg.ValueName is not null)
        {
            Add(result, "CAT-REG-003", $"Registry target '{reg.Key}' is a key target, so it cannot name a value.", setting.Id);
        }

        if (reg.ByteIndex is < 0)
        {
            Add(result, "CAT-REG-004", $"Registry target '{reg.Key}' has a negative byte index.", setting.Id);
        }

        if (reg.BitMask is not null && reg.ByteIndex is null)
        {
            Add(result, "CAT-REG-005", $"Registry target '{reg.Key}' has a bit mask without a byte index.", setting.Id);
        }

        if (reg.ByteOnly && reg.ByteIndex is null)
        {
            Add(result, "CAT-REG-006", $"Registry target '{reg.Key}' is byte-only without a byte index.", setting.Id);
        }

        if (reg.ByteOnly && reg.BitMask is not null)
        {
            Add(result, "CAT-REG-007", $"Registry target '{reg.Key}' cannot be byte-only and bit-masked at once.", setting.Id);
        }

        if (reg.PerNetworkInterface && reg.PerMonitor)
        {
            Add(result, "CAT-REG-008", $"Registry target '{reg.Key}' cannot be per-interface and per-monitor at once.", setting.Id);
        }

        if (reg.LockWhenValue is not null && reg.ReadOnly)
        {
            Add(result, "CAT-REG-009", $"Read-only registry target '{reg.Key}' cannot lock its key.", setting.Id);
        }

        if (reg.ListItem is not null && reg.CompositeStringKey is not null)
        {
            Add(result, "CAT-REG-010", $"Registry target '{reg.Key}' cannot be a list item and a composite value at once.", setting.Id);
        }
    }

    private static void ValidateStates(Setting setting, IReadOnlySet<string> targetKeys, SettingValidationResult result)
    {
        var labels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var fallbackCount = 0;

        foreach (var state in setting.States)
        {
            if (string.IsNullOrWhiteSpace(state.Label))
            {
                Add(result, "CAT-STATE-001", "Every state needs a label.", setting.Id);
                continue;
            }

            if (!labels.Add(state.Label))
            {
                Add(result, "CAT-STATE-002", $"Duplicate state label '{state.Label}'.", setting.Id);
            }

            if (state.IsFallback && ++fallbackCount > 1)
            {
                Add(result, "CAT-STATE-003", "A setting can declare at most one fallback state.", setting.Id);
            }

            foreach (var key in state.Set.Keys)
            {
                if (!targetKeys.Contains(key))
                {
                    Add(result, "CAT-STATE-004", $"State '{state.Label}' sets unknown target '{key}'.", setting.Id);
                }
            }

            if (state.ResetSet is not null)
            {
                foreach (var key in state.ResetSet.Keys)
                {
                    if (!targetKeys.Contains(key))
                    {
                        Add(result, "CAT-STATE-005", $"State '{state.Label}' resets unknown target '{key}'.", setting.Id);
                    }
                }
            }

            foreach (var role in state.Roles)
            {
                foreach (var range in role.AppliesTo)
                {
                    if (!range.IsValid)
                    {
                        Add(result, "CAT-ROLE-001", $"State '{state.Label}' has an invalid role build range.", setting.Id);
                    }
                }
            }
        }
    }

    private static void ValidateControlShape(Setting setting, SettingValidationResult result)
    {
        if (setting.Numeric is { } numeric)
        {
            if (numeric.Min > numeric.Max)
            {
                Add(result, "CAT-NUMERIC-001", $"Numeric minimum {numeric.Min} exceeds maximum {numeric.Max}.", setting.Id);
            }

            foreach (var value in numeric.Recommended.Concat(numeric.WindowsDefault))
            {
                if (value.Value < numeric.Min || value.Value > numeric.Max)
                {
                    Add(result, "CAT-NUMERIC-002", $"Numeric value {value.Value} is outside {numeric.Min}..{numeric.Max}.", setting.Id);
                }
            }
        }

        if (setting.TextBox is { } textBox)
        {
            try
            {
                _ = new Regex(textBox.Rule.Pattern, RegexOptions.CultureInvariant);
            }
            catch (ArgumentException ex)
            {
                Add(result, "CAT-TEXTBOX-001", $"Text rule pattern is invalid: {ex.Message}", setting.Id);
            }
        }

        if (setting.Numeric is not null
            && !setting.Targets.Any(target => target is PowerCfgTarget or RegTarget))
        {
            Add(result, "CAT-NUMERIC-003", "A slider needs a registry or powercfg target.", setting.Id);
        }

        if (setting.TextBox is not null
            && !setting.Targets.Any(target => target is RegTarget or DesktopSlideshowTarget))
        {
            Add(result, "CAT-TEXTBOX-002", "A text box needs a registry or slideshow target.", setting.Id);
        }
    }

    private static void ValidateEffects(Setting setting, IReadOnlyList<Effect> effects, string owner, SettingValidationResult result)
    {
        foreach (var effect in effects)
        {
            foreach (var range in effect.AppliesTo)
            {
                if (!range.IsValid)
                {
                    Add(result, "CAT-EFFECT-001", $"{owner} has an effect with an invalid build range.", setting.Id);
                }
            }

            switch (effect)
            {
                case ScriptEffect script when string.IsNullOrWhiteSpace(script.Script):
                    Add(result, "CAT-EFFECT-002", $"{owner} has an empty script effect.", setting.Id);
                    break;

                case RegContentEffect content when string.IsNullOrWhiteSpace(content.Content):
                    Add(result, "CAT-EFFECT-003", $"{owner} has empty registry content.", setting.Id);
                    break;

                case PowerPlanEffect plan when !Guid.TryParse(plan.Guid, out _):
                    Add(result, "CAT-EFFECT-004", $"{owner} has an invalid power plan GUID '{plan.Guid}'.", setting.Id);
                    break;

                case RegistryWriteEffect write:
                    if (!RegistryKeyPath.TryParse(write.Path, out _, out _))
                    {
                        Add(result, "CAT-EFFECT-005", $"{owner} writes to an unrecognized path '{write.Path}'.", setting.Id);
                    }

                    break;
            }
        }
    }

    private static void ValidateLinks(Setting setting, SettingState state, IReadOnlyDictionary<string, Setting> byId, SettingValidationResult result)
    {
        foreach (var link in state.Links)
        {
            if (!byId.TryGetValue(link.OtherId, out var other))
            {
                Add(result, "CAT-LINK-001", $"State '{state.Label}' links to unknown setting '{link.OtherId}'.", setting.Id);
                continue;
            }

            if (other.GetState(link.RequiredState) is null)
            {
                Add(result, "CAT-LINK-002", $"State '{state.Label}' requires unknown state '{link.RequiredState}' on '{link.OtherId}'.", setting.Id);
            }
        }

        if (state.Controls is null)
        {
            return;
        }

        foreach (var (childId, childState) in state.Controls)
        {
            if (!byId.TryGetValue(childId, out var child))
            {
                Add(result, "CAT-CONTROL-001", $"State '{state.Label}' controls unknown setting '{childId}'.", setting.Id);
                continue;
            }

            if (child.GetState(childState) is null)
            {
                Add(result, "CAT-CONTROL-002", $"State '{state.Label}' controls unknown state '{childState}' on '{childId}'.", setting.Id);
            }
        }
    }

    private static void ValidateGate(
        Setting setting,
        StateGate? gate,
        string name,
        IReadOnlyDictionary<string, Setting> byId,
        SettingValidationResult result)
    {
        if (gate is null)
        {
            return;
        }

        if (!byId.TryGetValue(gate.OtherId, out var other))
        {
            Add(result, "CAT-GATE-001", $"{name} refers to unknown setting '{gate.OtherId}'.", setting.Id);
            return;
        }

        foreach (var label in gate.States)
        {
            if (other.GetState(label) is null)
            {
                Add(result, "CAT-GATE-002", $"{name} refers to unknown state '{label}' on '{gate.OtherId}'.", setting.Id);
            }
        }
    }

    private static void Add(SettingValidationResult result, string code, string message, string? settingId = null)
        => result.Issues.Add(new SettingValidationIssue(code, SettingValidationSeverity.Error, message, settingId));
}
