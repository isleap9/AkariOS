using AkariOS.Core.Software;

namespace AkariOS.Catalog.Software;

/// <summary>Windows optional features that can be disabled and enabled again.</summary>
internal static class OptionalFeaturesCatalog
{
    public static IReadOnlyList<SoftwareItem> All { get; } =
    [
        SW.Feat("feature-wsl", "Subsystem for Linux",
            "The Windows layer that lets Linux distributions and Linux command-line tools run on Windows. Remove it if you never use Linux tools, or keep it when you run WSL every day.",
            "Virtualization", "Microsoft-Windows-Subsystem-Linux"),

        SW.Feat("feature-hyperv-platform", "Windows Hypervisor Platform",
            "The core hypervisor interface without the Hyper-V management tools. Needed by some virtualizers and Android emulators; most people can leave it disabled.",
            "Virtualization", "Microsoft-Hyper-V-Hypervisor"),

        SW.Feat("feature-hyperv", "Hyper-V",
            "The full Hyper-V virtualization platform for running and managing virtual machines. Turn it on only on PCs that host or develop against virtual machines.",
            "Virtualization", "Microsoft-Hyper-V-All"),

        SW.Feat("feature-hyperv-tools", "Hyper-V Management Tools",
            "The Hyper-V Manager console and PowerShell module for controlling virtual machines. Useful only together with the Hyper-V platform.",
            "Virtualization", "Microsoft-Hyper-V-Tools-All", reboot: false),

        SW.Feat("feature-dotnet35", ".NET Framework 3.5",
            "The older .NET runtime that some legacy desktop programs and games still ask for. Windows can also enable it on demand when an app needs it.",
            "Development", "NetFx3"),

        SW.Feat("feature-windows-sandbox", "Windows Sandbox",
            "A throwaway, isolated desktop for trying out unknown programs without touching your real PC. Only available on Pro, Enterprise and Education editions.",
            "Security", "Containers-DisposableClientVM"),

        SW.Feat("feature-recall", "Recall",
            "The Windows feature that periodically saves snapshots of your screen so you can search them later. Disabling it removes the optional component; it can be enabled again from here.",
            "AI", "Recall", reboot: false),
    ];
}
