using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Extensions.DependencyInjection;
using AkariOS.Framework.Navigation;
using AkariOS.Framework.Services;

namespace AkariOS.Framework;

/// <summary>
/// Extension methods for registering the MVVM framework services in a DI container.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the framework services: settings, theme, culture,
    /// info bar and the community toolkit messenger.
    /// The app registers its own <see cref="IDialogService"/> and <see cref="INavigationService"/>.
    /// </summary>
    public static IServiceCollection AddMvvmFramework(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);

        services.AddSingleton<ISettingsStorage, FileSettingsStorage>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<ICultureService, CultureService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IInfoBarService, InfoBarService>();

        return services;
    }
}
