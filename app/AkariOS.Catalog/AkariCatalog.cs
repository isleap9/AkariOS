using System.Globalization;
using AkariOS.Core;
using AkariOS.Core.Registry;
using AkariOS.Core.Settings;
using AkariOS.Core.Tweaks;
using EngineType = AkariOS.Core.Engine;

namespace AkariOS.Catalog;

/// <summary>
/// The AkariOS Tweak catalog exposed through WinMint's state/target/effect Setting model. Detection and apply
/// delegate to the AkariOS engine (States / Runner) while the WinMint pipeline owns the UI cards, workflow,
/// receipts and bulk actions. Registry-only Tweaks will become declarative; code-backed Tweaks use the bridge.
/// </summary>
public static class AkariCatalog
{
    private sealed record Built(CatalogManifest Manifest, IReadOnlyList<Setting> Settings, IReadOnlySet<string> Ids);

    private static readonly object Gate = new();
    private static Built? _built;
    private static EngineType? _engine;

    public static Tweak[] Tweaks { get; private set; } = [];

    public static ISpecialSettingHandler BridgeHandler { get; } = new AkariBridgeHandler();

    public static IReadOnlyList<Setting> Settings => Ensure().Settings;

    public static CatalogManifest Manifest => Ensure().Manifest;

    public static IReadOnlySet<string> TweakIds => Ensure().Ids;

    public static string StyleName(string section, string category) =>
        $"{section.ToLowerInvariant()}-{Slug(category)}";

    private static string Slug(string text) =>
        new string(text.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-').Replace("--", "-");

    public static void Configure(EngineType engine)
    {
        lock (Gate)
        {
            _engine = engine;
            _built = null;
        }
    }

    private static Built Ensure()
    {
        lock (Gate)
        {
            if (_built is not null) return _built;
            if (_engine is null) throw new InvalidOperationException("AkariCatalog.Configure must be called with the AkariOS engine first.");
            _built = Build(_engine);
            return _built;
        }
    }

    public static EngineType Engine => _engine ?? throw new InvalidOperationException("AkariCatalog.Configure must be called first.");

    public static Tweak? FindTweak(string id) => _engine?.Find(id);

    private static Built Build(EngineType engine)
    {
        var loaded = AkariOS.Core.Catalog.BuiltInCatalog.Load(CatalogAssembly.Codes);
        var raw = loaded.Tweaks.Where(t => t.Group is null && t.EntryKind is null
            && t.Section is not ("Apps" or "OneClick")
            && t.Kind is TweakKind.Toggle or TweakKind.Choice or TweakKind.Action).ToList();
        Tweaks = raw.ToArray();

        // WinMint's six Optimize categories: regroup the AkariOS Optimize categories and move Customize's
        // Notifications and Sound into Optimize.
        var placed = raw.Select(t =>
        {
            var (section, category) = Placement(t);
            return (Tweak: t, Section: section, Category: category);
        }).ToList();

        var sectionOrder = new[] { "Optimize", "Customize", "Hardware", "Advanced", "Tools" };
        var sections = placed.Select(x => x.Section).Distinct()
            .OrderBy(s => Array.IndexOf(sectionOrder, s) is var i && i >= 0 ? i : 999)
            .ThenBy(s => s, StringComparer.InvariantCultureIgnoreCase).ToList();

        string[] optimizeOrder = ["Privacy & Security", "Power", "Gaming & Performance", "Updates", "Notifications", "Sound"];

        var manifestSections = new List<CatalogSection>();
        var settings = new List<Setting>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var sectionIndex = 0;
        foreach (var section in sections)
        {
            sectionIndex++;
            var categories = new List<CatalogCategory>();
            var names = placed.Where(x => x.Section == section).Select(x => x.Category).Distinct().ToList();
            if (section == "Optimize")
                names = names.OrderBy(name => Array.IndexOf(optimizeOrder, name) is var i && i >= 0 ? i : 99)
                    .ThenBy(name => name, StringComparer.InvariantCultureIgnoreCase).ToList();
            var categoryIndex = 0;
            foreach (var category in names)
            {
                categoryIndex++;
                var id = StyleName(section, category);
                categories.Add(new CatalogCategory(id, category, $"{category} tweaks.", categoryIndex, "\uE713"));
            }

            manifestSections.Add(new CatalogSection(
                section.ToLowerInvariant(),
                section == "Hardware" ? "Graphics & Hardware" : section,
                section == "Optimize" ? "Privacy, power, gaming and performance, updates, notifications and sound." : $"{section} tweaks.",
                sectionIndex, categories));

            var perCategory = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in placed.Where(x => x.Section == section))
            {
                var styleId = StyleName(item.Section, item.Category);
                perCategory.TryGetValue(styleId, out var order);
                perCategory[styleId] = ++order;
                if (TryDeclarative(item.Tweak, item.Section, styleId, order) is { } declared)
                {
                    settings.Add(declared);
                }
                else
                {
                    ids.Add(item.Tweak.Id);
                    settings.Add(ToSetting(item.Tweak, item.Section, styleId, order, engine));
                }
            }
        }

        return new Built(new CatalogManifest(manifestSections), settings, ids);
    }

    private static (string Section, string Category) Placement(Tweak t)
    {
        if (t.Section == "Optimize")
        {
            return t.Category switch
            {
                "Privacy" => ("Optimize", "Privacy & Security"),
                "Power" or "Power plan" => ("Optimize", "Power"),
                "Gaming" or "Performance" or "Visual effects" or "Network" => ("Optimize", "Gaming & Performance"),
                "Update" => ("Optimize", "Updates"),
                _ => ("Optimize", t.Category),
            };
        }
        if (t.Section == "Customize" && t.Category is "Notifications" or "Sound")
            return ("Optimize", t.Category);
        return (t.Section, t.Category);
    }

    /// <summary>
    /// WinMint-style declarative Setting for a registry-only Toggle or Choice: real RegTargets and States that
    /// detect and apply through the typed pipeline (no bridge detector or special handler).
    /// </summary>
    private static Setting? TryDeclarative(Tweak t, string section, string categoryId, int order)
    {
        if (t.NeedsCode || t.Blocks.Count > 0 || t.RowsAreCode) return null;
        if (t.Kind != TweakKind.Toggle && t.Kind != TweakKind.Choice) return null;
        if (t.Registry is not { Count: > 0 } rows) return null;
        if (rows.Any(r => r.Mask is not null)) return null;
        if (t.Kind == TweakKind.Choice && (rows.Count != 1 || t.Choices.Count == 0 || t.Editable || rows[0].Entry is not null)) return null;

        var targets = new List<Target>();
        var states = new List<SettingState>();

        if (t.Kind == TweakKind.Toggle)
        {
            var onSet = new Dictionary<string, StateValue>();
            var offSet = new Dictionary<string, StateValue>();
            for (var i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (!TryTarget(row, out var path, out var valueName, out var type)) return null;
                var on = StateValueFor(row, row.Value);
                var d10 = row.Default.Win10;
                var d11 = row.Default.Win11;
                if (Equals(d10, d11) || (d10 is byte[] b10 && d11 is byte[] b11 && b10.AsSpan().SequenceEqual(b11)))
                {
                    var key = $"r{i}";
                    targets.Add(new RegTarget(key, path, valueName, type) { CompositeStringKey = row.Entry });
                    onSet[key] = on;
                    offSet[key] = StateValueFor(row, d11);
                }
                else
                {
                    var k11 = $"r{i}w11";
                    var k10 = $"r{i}w10";
                    targets.Add(new RegTarget(k11, path, valueName, type) { AppliesTo = [BuildRange.Windows11], CompositeStringKey = row.Entry });
                    targets.Add(new RegTarget(k10, path, valueName, type) { AppliesTo = [BuildRange.Windows10], CompositeStringKey = row.Entry });
                    onSet[k11] = on;
                    onSet[k10] = on;
                    offSet[k11] = StateValueFor(row, d11);
                    offSet[k10] = StateValueFor(row, d10);
                }
            }

            states.Add(new SettingState { Label = TwoState.ToggleOn, Caption = "On", Roles = [StateRole.Recommended], Set = onSet });
            states.Add(new SettingState { Label = TwoState.ToggleOff, Caption = "Off", Roles = [StateRole.WindowsDefault], Set = offSet });
        }
        else
        {
            var row = rows[0];
            if (row.IsKeyRow || !TryTarget(row, out var path, out var valueName, out var type)) return null;
            targets.Add(new RegTarget("v", path, valueName, type));
            var win10Default = States.DefaultOn(t, 7601);
            var win11Default = States.DefaultOn(t, 22000);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var choiceIndex = 0;
            foreach (var choice in t.Choices)
            {
                choiceIndex++;
                var state = ChoiceState(choice, choiceIndex, used, t.Recommended, win10Default, win11Default);
                state = state with
                {
                    Set = new Dictionary<string, StateValue>
                    {
                        ["v"] = choice.Value is null ? StateValue.Absent : StateValue.Of(choice.Value),
                    },
                };
                states.Add(state);
            }
        }

        return new Setting
        {
            Id = t.Id,
            Display = DisplayOf(t),
            Section = section.ToLowerInvariant(),
            Category = categoryId,
            Order = order,
            Risk = RiskOf(t),
            Targets = targets,
            States = states,
            Availability = AvailabilityOf(t),
            Apply = ApplyOf(t),
        };
    }

    private static bool TryTarget(RegistryRow row, out string path, out string? valueName, out RegistryValueType type)
    {
        path = WinRegPath(row.Path);
        valueName = row.IsKeyRow ? null : row.Name == "(default)" ? "" : row.Name ?? "";
        type = RegistryValueType.DWord;
        if (!path.StartsWith("HKEY_", StringComparison.OrdinalIgnoreCase)) return false;
        if (row.IsKeyRow)
        {
            type = RegistryValueType.Key;
            return true;
        }
        switch ((row.Type ?? "DWord").ToLowerInvariant())
        {
            case "dword": type = RegistryValueType.DWord; break;
            case "qword": type = RegistryValueType.QWord; break;
            case "string": type = RegistryValueType.String; break;
            case "expandstring": type = RegistryValueType.ExpandString; break;
            case "multistring": type = RegistryValueType.MultiString; break;
            case "binary": type = RegistryValueType.Binary; break;
            default: return false;
        }
        return true;
    }

    private static string WinRegPath(string path)
    {
        var p = path.StartsWith("Registry::", StringComparison.OrdinalIgnoreCase) ? path[10..] : path;
        var cut = p.IndexOfAny([':', '\\']);
        if (cut < 0) return p;
        var head = p[..cut].ToUpperInvariant();
        var rest = p[(cut + 1)..].TrimStart(':').Trim('\\');
        head = head switch
        {
            "HKLM" or "HKEY_LOCAL_MACHINE" => "HKEY_LOCAL_MACHINE",
            "HKCU" or "HKEY_CURRENT_USER" => "HKEY_CURRENT_USER",
            "HKU" or "HKEY_USERS" => "HKEY_USERS",
            "HKCR" or "HKEY_CLASSES_ROOT" => "HKEY_CLASSES_ROOT",
            "HKCC" or "HKEY_CURRENT_CONFIG" => "HKEY_CURRENT_CONFIG",
            _ => head,
        };
        return rest.Length == 0 ? head : $@"{head}\{rest}";
    }

    private static StateValue StateValueFor(RegistryRow row, object? value)
    {
        if (row.IsKeyRow)
        {
            if (value is null) return StateValue.Absent;
            return value is string s && s.Equals("Key", StringComparison.OrdinalIgnoreCase) ? StateValue.Exists : StateValue.Absent;
        }
        return value is null ? StateValue.Absent : StateValue.Of(value);
    }

    private static SettingState ChoiceState(ChoiceValue choice, int index, HashSet<string> used,
        object? recommended, object? win10Default, object? win11Default)
    {
        var label = ChoiceKey(choice.Value);
        if (string.IsNullOrWhiteSpace(label) || !used.Add(label)) label = $"choice-{index}";
        used.Add(label);
        var roles = new List<StateRole>();
        if (RegistryEngine.Matches(choice.Value, recommended)) roles.Add(StateRole.Recommended);
        if (RegistryEngine.Matches(choice.Value, win11Default))
            roles.Add(new StateRole(RoleKind.WindowsDefault) { AppliesTo = [BuildRange.Windows11] });
        if (RegistryEngine.Matches(choice.Value, win10Default))
            roles.Add(new StateRole(RoleKind.WindowsDefault) { AppliesTo = [BuildRange.Windows10] });
        return new SettingState
        {
            Label = label,
            Caption = choice.Label.Length > 0 ? choice.Label : label,
            Roles = roles,
        };
    }

    private static Display DisplayOf(Tweak t) => new()
    {
        Name = t.Name,
        Description = string.IsNullOrWhiteSpace(t.Description) ? t.Name : t.Description,
        Glyph = "\uE713",
    };

    private static RiskLevel RiskOf(Tweak t) => t.Risk switch
    {
        Risk.Caution => RiskLevel.Caution,
        Risk.Advanced => RiskLevel.Advanced,
        _ => RiskLevel.Safe,
    };

    private static Availability AvailabilityOf(Tweak t)
    {
        var availability = new Availability();
        if (t.Requires.Contains("Win10") && !t.Requires.Contains("Win11")) availability = availability with { Builds = [BuildRange.Windows10] };
        else if (t.Requires.Contains("Win11")) availability = availability with { Builds = [BuildRange.Windows11] };
        return availability;
    }

    private static ApplyBehavior ApplyOf(Tweak t) => new()
    {
        RequiresConfirmation = t.Confirm is not null || t.Risk != Risk.Safe,
        RequiresReboot = t.Reboot,
        Restart = t.Explorer ? new RestartProcess(RestartProcess.ExplorerName) : null,
    };

    private static Setting ToSetting(Tweak t, string section, string categoryId, int order, EngineType engine)
    {
        var states = new List<SettingState>();
        if (t.Kind == TweakKind.Toggle)
        {
            states.Add(new SettingState { Label = TwoState.ToggleOn, Caption = "On", Roles = [StateRole.Recommended] });
            states.Add(new SettingState { Label = TwoState.ToggleOff, Caption = "Off", Roles = [StateRole.WindowsDefault] });
        }
        else if (t.Kind == TweakKind.Choice)
        {
            var win10Default = States.DefaultOn(t, 7601);
            var win11Default = States.DefaultOn(t, 22000);
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var choiceIndex = 0;
            foreach (var choice in t.Choices)
            {
                choiceIndex++;
                var label = ChoiceKey(choice.Value);
                if (string.IsNullOrWhiteSpace(label) || !used.Add(label)) label = $"choice-{choiceIndex}";
                used.Add(label);
                var roles = new List<StateRole>();
                if (RegistryEngine.Matches(choice.Value, t.Recommended)) roles.Add(StateRole.Recommended);
                if (RegistryEngine.Matches(choice.Value, win11Default))
                    roles.Add(new StateRole(RoleKind.WindowsDefault) { AppliesTo = [BuildRange.Windows11] });
                if (RegistryEngine.Matches(choice.Value, win10Default))
                    roles.Add(new StateRole(RoleKind.WindowsDefault) { AppliesTo = [BuildRange.Windows10] });
                states.Add(new SettingState
                {
                    Label = label,
                    Caption = choice.Label.Length > 0 ? choice.Label : label,
                    Roles = roles,
                });
            }
        }

        var effects = t.Kind == TweakKind.Action
            ? new List<Effect> { new ScriptEffect("# handled by the AkariOS bridge") }
            : [];

        var availability = new Availability();
        if (t.Requires.Contains("Win10") && !t.Requires.Contains("Win11")) availability = availability with { Builds = [BuildRange.Windows10] };
        else if (t.Requires.Contains("Win11")) availability = availability with { Builds = [BuildRange.Windows11] };

        return new Setting
        {
            Id = t.Id,
            Display = new Display
            {
                Name = t.Name,
                Description = string.IsNullOrWhiteSpace(t.Description) ? t.Name : t.Description,
                Glyph = "\uE713",
            },
            Section = section.ToLowerInvariant(),
            Category = categoryId,
            Order = order,
            Risk = t.Risk switch { Risk.Caution => RiskLevel.Caution, Risk.Advanced => RiskLevel.Advanced, _ => RiskLevel.Safe },
            States = states,
            Effects = effects,
            Detector = new AkariBridgeDetector(engine),
            HandlerId = t.Id,
            Availability = availability,
            Apply = new ApplyBehavior
            {
                RequiresConfirmation = t.Confirm is not null || t.Risk != Risk.Safe,
                RequiresReboot = t.Reboot,
                Restart = t.Explorer ? new RestartProcess(RestartProcess.ExplorerName) : null,
            },
        };
    }

    public static string ChoiceKey(object? value) => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "";

    /// <summary>The choice value a state label stands for.</summary>
    public static object? ChoiceValue(Tweak t, string label) =>
        t.Choices.FirstOrDefault(c => ChoiceKey(c.Value) == label)?.Value;
}

internal sealed class AkariBridgeDetector(EngineType engine) : IStateDetector
{
    public string? Detect(Setting setting, IDetectionContext context)
    {
        var tweak = AkariCatalog.FindTweak(setting.Id);
        if (tweak is null || tweak.Kind == TweakKind.Action) return null;
        var state = engine.States.Of(tweak);
        if (tweak.Kind == TweakKind.Toggle)
        {
            return state switch
            {
                TweakState.Optimized => TwoState.ToggleOn,
                TweakState.Default => TwoState.ToggleOff,
                _ => null,
            };
        }

        var current = engine.States.ChoiceValue(tweak);
        if (current is null) return null;
        foreach (var choice in tweak.Choices)
            if (RegistryEngine.Matches(current, choice.Value))
                return AkariCatalog.ChoiceKey(choice.Value);
        return null;
    }
}

internal sealed class AkariBridgeHandler : ISpecialSettingHandler
{
    public Task<bool> TryApplySpecialSettingAsync(string settingId, object? value, ISettingApplicationService? settingApplicationService = null)
    {
        var engine = AkariCatalog.Engine;
        var tweak = engine.Find(settingId) ?? throw new InvalidOperationException($"No AkariOS Tweak '{settingId}'.");
        TweakMode mode;
        object? choice = null;
        switch (tweak.Kind)
        {
            case TweakKind.Toggle:
                var enable = value switch
                {
                    bool b => b,
                    int i => i != 0,
                    string s when bool.TryParse(s, out var parsed) => parsed,
                    _ => throw new InvalidOperationException($"{settingId}: a toggle apply needs its on/off value."),
                };
                mode = enable ? TweakMode.Apply : TweakMode.Revert;
                break;
            case TweakKind.Choice:
                if (value is int index && index >= 0 && index < tweak.Choices.Count)
                {
                    var key = AkariCatalog.ChoiceKey(tweak.Choices[index].Value);
                    choice = AkariCatalog.ChoiceValue(tweak, key);
                }
                else if (value is string s2)
                {
                    choice = AkariCatalog.ChoiceValue(tweak, s2) ?? s2;
                }
                else throw new InvalidOperationException($"{settingId}: a choice apply needs its selection.");

                var defaultVal = States.DefaultOn(tweak, engine.System.Build);
                mode = RegistryEngine.Matches(choice, defaultVal) ? TweakMode.Revert : TweakMode.Apply;
                if (mode == TweakMode.Revert) choice = null;
                break;
            default:
                mode = TweakMode.Apply;
                break;
        }

        var outcome = engine.Runner.Run(tweak, mode, choice);
        if (outcome.Kind == AkariOS.Core.Runs.OutcomeKind.Failed)
            throw new InvalidOperationException(outcome.Message.Length > 0 ? outcome.Message : $"{tweak.Name} failed.");
        return Task.FromResult(true);
    }
}
