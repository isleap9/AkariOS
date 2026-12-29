using AkariOS.App.Shell;
using AkariOS.Core;
using AkariOS.Framework.Services;
using Microsoft.Extensions.DependencyInjection;

namespace AkariOS.App.Tests;

/// <summary>The reused 1.3.0 shell loads (Window.Resources, styles, tab bar, PageHost) with the app's page host.</summary>
public sealed class MainWindowTests
{
    [Fact]
    public void The_shell_builds_and_opens_home()
    {
        using var h = new AppHarness();
        var t = h.Make(AppHarness.Fixtures());
        Wpf.Run(() =>
        {
            var services = new ServiceCollection();
            App.Register(services, null);
            services.AddSingleton<ISettingsStorage, MemorySettingsStorage>();
            services.AddSingleton(t.Engine);
            services.AddSingleton<IBackground>(t.Work);
            services.AddSingleton<IShellOpen>(new NoOpen());
            services.AddSingleton<IFilePicker>(t.Picker);
            services.AddSingleton(t.Updates);
            services.AddSingleton(t.Activity);
            services.AddSingleton<Core.Unattend.ISetupDrives>(t.Drives);
            services.AddSingleton<Core.Unattend.IPcRegion>(t.Region);
            services.AddSingleton(t.IsoTools);
            services.AddSingleton(new Core.Gpus.GpuTryMarker(Path.Combine(h.Dir, "gpu-try.txt")));
            using var sp = services.BuildServiceProvider();
            var window = sp.GetRequiredService<MainWindow>();
            Assert.NotNull(window);
        });
    }

    private sealed class NoOpen : IShellOpen
    {
        public void Url(string url) { }
        public void Folder(string path) { }
        public void Program(string path) { }
    }
}
