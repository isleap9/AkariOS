using AkariOS.Core.Profiles;
using AkariOS.Core.Settings;

namespace AkariOS.Catalog;

public static class BuiltInProfiles
{
    public static IReadOnlyList<ProfileDocument> All { get; } = Create();

    private static IReadOnlyList<ProfileDocument> Create()
    {
        var settings = BuiltInSettingsCatalog.Settings;
        return
        [
            new ProfileDocument
            {
                Name = "Recommended",
                Description = "Websites and services follow AkariOS's recommended tuning choices where this build supports them.",
                Author = "AkariOS",
                Entries = settings
                    .Where(s => !s.IsPreference && s.Control is not ControlKind.Action && HasRecommended(s))
                    .Select(s => new ProfileEntry { SettingId = s.Id, Target = "recommended" })
                    .ToList(),
            },
            new ProfileDocument
            {
                Name = "Gaming",
                Description = "Power and gaming/performance settings tuned for play.",
                Author = "AkariOS",
                Entries = settings
                    .Where(s => !s.IsPreference && s.Category == "gaming-performance" && s.Control is not ControlKind.Action)
                    .Select(s => new ProfileEntry { SettingId = s.Id, Target = "recommended" })
                    .ToList(),
            },
            new ProfileDocument
            {
                Name = "Privacy",
                Description = "Privacy and security settings focused on fewer suggestions and less background reporting.",
                Author = "AkariOS",
                Entries = settings
                    .Where(s => !s.IsPreference && s.Category == "privacy" && s.Control is not ControlKind.Action)
                    .Select(s => new ProfileEntry { SettingId = s.Id, Target = "recommended" })
                    .ToList(),
            },
        ];
    }

    private static bool HasRecommended(Setting setting)
        => setting.States.Any(state => state.Roles.Any(role => role.Kind == RoleKind.Recommended))
           || setting.Numeric?.Recommended.Count > 0;
}
