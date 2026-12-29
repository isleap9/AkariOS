using AkariOS.Catalog;
using AkariOS.Catalog.Optimize.Update;
using AkariOS.Core.Catalog;
using AkariOS.Core.Runs;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog.Tests;

/// <summary>Catalog coverage and the four merged Windows Update settings handlers from Files/UpdateSettings.ps1.</summary>
public sealed class UpdateSettingsTests : IDisposable
{
    private readonly TweakHarness _h = new();
    public void Dispose() => _h.Dispose();

    [Fact]
    public void Every_tweak_that_needs_code_has_its_handler()
    {
        var loaded = BuiltInCatalog.Load(CatalogAssembly.Codes);
        Assert.Empty(loaded.Tweaks.Where(t => t.NeedsCode && t.Code is null).Select(t => t.Id));
        Assert.All(new[] { "update-delivery-optimization", "update-store-auto-update", "update-no-driver-updates", "update-notification-level" },
            id => Assert.NotNull(CatalogAssembly.Codes.GetValueOrDefault(id)));
    }

    [Fact]
    public void Delivery_optimization_uses_the_service_account_and_policy_values()
    {
        const string service = @"Registry::HKEY_USERS\S-1-5-20\Software\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings";
        const string policy = @"HKLM:\SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization";
        Assert.Equal("Default", new DeliveryOptimization().ChoiceValue(_h.Tweak("update-delivery-optimization"), _h.Engine.Context));
        Assert.Equal(OutcomeKind.Applied, _h.Run("update-delivery-optimization", TweakMode.Apply).Kind);
        Assert.Equal((99u, 99u), (_h.Get(service, "DownloadMode"), _h.Get(policy, "DODownloadMode")));
        Assert.Equal(TweakState.Optimized, _h.State("update-delivery-optimization"));
        Assert.Equal("Disabled", new DeliveryOptimization().ChoiceValue(_h.Tweak("update-delivery-optimization"), _h.Engine.Context));
        _h.Run("update-delivery-optimization", TweakMode.Apply, "LanOnly");
        Assert.Equal((1u, 1u), (_h.Get(service, "DownloadMode"), _h.Get(policy, "DODownloadMode")));
        Assert.Equal(TweakState.Custom, _h.State("update-delivery-optimization"));
        _h.Run("update-delivery-optimization", TweakMode.Revert);
        Assert.Null(_h.Get(service, "DownloadMode"));
        Assert.Null(_h.Get(policy, "DODownloadMode"));
    }

    [Fact]
    public void Store_auto_update_writes_and_reverts_the_store_setting_and_policy()
    {
        const string store = @"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsStore\WindowsUpdate";
        const string policy = @"HKLM:\SOFTWARE\Policies\Microsoft\WindowsStore";
        Assert.Equal(TweakState.Default, _h.State("update-store-auto-update"));
        Assert.Equal(OutcomeKind.Applied, _h.Run("update-store-auto-update", TweakMode.Apply).Kind);
        Assert.Equal((2u, 2u), (_h.Get(store, "AutoDownload"), _h.Get(policy, "AutoDownload")));
        Assert.Equal(TweakState.Optimized, _h.State("update-store-auto-update"));
        Assert.Equal(OutcomeKind.Reverted, _h.Run("update-store-auto-update", TweakMode.Revert).Kind);
        Assert.Null(_h.Get(store, "AutoDownload"));
        Assert.Null(_h.Get(policy, "AutoDownload"));
    }

    [Fact]
    public void Driver_updates_writes_home_safe_rows_and_pro_policies_then_reverts_them()
    {
        Assert.Equal(OutcomeKind.Applied, _h.Run("update-no-driver-updates", TweakMode.Apply).Kind);
        Assert.Equal(1u, _h.Get(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata", "PreventDeviceMetadataFromNetwork"));
        Assert.Equal(0u, _h.Get(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig"));
        Assert.Equal(1u, _h.Get(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\Device Metadata", "PreventDeviceMetadataFromNetwork"));
        Assert.Equal(1u, _h.Get(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate"));
        Assert.Equal(0u, _h.Get(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "IncludeRecommendedUpdates"));
        Assert.Equal(TweakState.Optimized, _h.State("update-no-driver-updates"));
        Assert.Equal(OutcomeKind.Reverted, _h.Run("update-no-driver-updates", TweakMode.Revert).Kind);
        Assert.Equal(0u, _h.Get(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Device Metadata", "PreventDeviceMetadataFromNetwork"));
        Assert.Equal(1u, _h.Get(@"HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\DriverSearching", "SearchOrderConfig"));
        Assert.Null(_h.Get(@"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "ExcludeWUDriversInQualityUpdate"));
    }

    [Fact]
    public void Notification_level_sets_policies_and_all_clears_them()
    {
        const string policy = @"HKLM:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        const string hkcu = @"HKCU:\SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        Assert.Equal("All", new NotificationLevel().ChoiceValue(_h.Tweak("update-notification-level"), _h.Engine.Context));
        _h.Set(hkcu, "SetUpdateNotificationLevel", 1, "DWord");
        _h.Run("update-notification-level", TweakMode.Apply, "None");
        Assert.Null(_h.Get(hkcu, "SetUpdateNotificationLevel"));
        Assert.Equal((1u, 2u, 0u), (_h.Get(policy, "SetUpdateNotificationLevel"), _h.Get(policy, "UpdateNotificationLevel"), _h.Get(policy, "NoUpdateNotificationsDuringActiveHours")));
        Assert.Equal("None", new NotificationLevel().ChoiceValue(_h.Tweak("update-notification-level"), _h.Engine.Context));
        _h.Run("update-notification-level", TweakMode.Apply, "NoNotifications");
        Assert.Equal((1u, 1u), (_h.Get(policy, "UpdateNotificationLevel"), _h.Get(policy, "NoUpdateNotificationsDuringActiveHours") is not null ? 1u : 0u));
        _h.Run("update-notification-level", TweakMode.Revert);
        Assert.Null(_h.Get(policy, "SetUpdateNotificationLevel"));
        Assert.Null(_h.Get(policy, "UpdateNotificationLevel"));
        Assert.Null(_h.Get(policy, "NoUpdateNotificationsDuringActiveHours"));
    }
}
