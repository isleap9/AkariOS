using System.Text.Json;
using AkariOS.Core.Settings;

namespace AkariOS.Core.Startup
{
    public sealed record StartupEntry(
        string Id,
        string Name,
        string Command,
        string Publisher,
        string Location,
        string Scope,
        bool IsEnabled,
        bool CanRemove,
        bool CanToggle);

    public sealed record StartupScanResult(IReadOnlyList<StartupEntry> Entries, string? Error = null);

    public interface IStartupAppsService
    {
        Task<StartupScanResult> ScanAsync(CancellationToken cancellationToken = default);

        Task<OperationOutcome> SetEnabledAsync(StartupEntry entry, bool enabled, CancellationToken cancellationToken = default);

        Task<OperationOutcome> RemoveAsync(StartupEntry entry, CancellationToken cancellationToken = default);
    }
}

namespace AkariOS.Core.Management
{
    public enum ServiceStartType
    {
        Boot = 0,
        System = 1,
        Automatic = 2,
        Manual = 3,
        Disabled = 4,
    }

    public sealed record ServiceEntry(
        string Name,
        string DisplayName,
        string Description,
        ServiceStartType StartType,
        bool IsRunning,
        bool IsCritical,
        bool IsSuggested = false);

    public sealed record ServiceScanResult(IReadOnlyList<ServiceEntry> Services, string? Error = null);

    public interface IServiceManagementService
    {
        Task<ServiceScanResult> ScanAsync(CancellationToken cancellationToken = default);

        Task<OperationOutcome> SetStartTypeAsync(ServiceEntry service, ServiceStartType startType, CancellationToken cancellationToken = default);

        Task<OperationOutcome> StartAsync(ServiceEntry service, CancellationToken cancellationToken = default);

        Task<OperationOutcome> StopAsync(ServiceEntry service, CancellationToken cancellationToken = default);
    }

    public sealed record ScheduledTaskEntry(
        string Path,
        string Name,
        string Folder,
        bool IsEnabled,
        bool IsCritical);

    public sealed record ScheduledTaskScanResult(IReadOnlyList<ScheduledTaskEntry> Tasks, string? Error = null);

    public interface IScheduledTaskManagementService
    {
        Task<ScheduledTaskScanResult> ScanAsync(CancellationToken cancellationToken = default);

        Task<OperationOutcome> SetEnabledAsync(ScheduledTaskEntry task, bool enabled, CancellationToken cancellationToken = default);
    }

    public enum WindowsFeatureKind
    {
        OptionalFeature,
        Capability,
    }

    public sealed record WindowsFeatureEntry(
        string Id,
        string Name,
        WindowsFeatureKind Kind,
        bool IsEnabled,
        bool RestartNeeded = false);

    public sealed record WindowsFeatureScanResult(IReadOnlyList<WindowsFeatureEntry> Features, string? Error = null);

    public interface IWindowsFeaturesService
    {
        Task<WindowsFeatureScanResult> ScanAsync(CancellationToken cancellationToken = default);

        Task<OperationOutcome> SetEnabledAsync(WindowsFeatureEntry feature, bool enabled, CancellationToken cancellationToken = default);
    }

    public enum ToolRisk
    {
        Safe,
        Caution,
    }

    public sealed record ToolPreview(int Files, long Bytes, string Summary);

    public sealed record ToolDefinition(
        string Id,
        string Name,
        string Description,
        string Category,
        ToolRisk Risk,
        bool IsCleanup);

    public interface IToolboxService
    {
        IReadOnlyList<ToolDefinition> Tools { get; }

        Task<OperationOutcome> RunAsync(ToolDefinition tool, CancellationToken cancellationToken = default);

        Task<ToolPreview> PreviewCleanupAsync(ToolDefinition tool, CancellationToken cancellationToken = default);

        Task<OperationOutcome> RunCleanupAsync(ToolDefinition tool, CancellationToken cancellationToken = default);
    }

    public static class ManagementJson
    {
        public static IReadOnlyList<WindowsFeatureEntry> ParseFeatures(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return [];
            }

            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var result = new List<WindowsFeatureEntry>();
            if (root.TryGetProperty("Features", out var features) && features.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in features.EnumerateArray())
                {
                    var id = ReadText(item, "FeatureName");
                    var state = ReadText(item, "State");
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        result.Add(new WindowsFeatureEntry(id, id, WindowsFeatureKind.OptionalFeature,
                            string.Equals(state, "Enabled", StringComparison.OrdinalIgnoreCase),
                            ReadBool(item, "RestartNeeded")));
                    }
                }
            }

            if (root.TryGetProperty("Capabilities", out var caps) && caps.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in caps.EnumerateArray())
                {
                    var id = ReadText(item, "Name");
                    var state = ReadText(item, "State");
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        result.Add(new WindowsFeatureEntry(id, id, WindowsFeatureKind.Capability,
                            string.Equals(state, "Installed", StringComparison.OrdinalIgnoreCase)));
                    }
                }
            }

            return result;
        }

        public static IReadOnlyList<ScheduledTaskEntry> ParseTasks(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return [];
            }

            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            var items = root.ValueKind == JsonValueKind.Array ? root.EnumerateArray().ToList() : [root];
            var result = new List<ScheduledTaskEntry>();
            foreach (var item in items)
            {
                var name = ReadText(item, "TaskName");
                var path = ReadText(item, "TaskPath");
                if (string.IsNullOrEmpty(path)) path = "\\";
                var state = ReadText(item, "State");
                if (string.IsNullOrWhiteSpace(name))
                {
                    continue;
                }

                var fullPath = (path.EndsWith('\\') ? path : path + "\\") + name;
                result.Add(new ScheduledTaskEntry(fullPath, name, path, !string.Equals(state, "Disabled", StringComparison.OrdinalIgnoreCase),
                    fullPath.StartsWith("\\Microsoft\\Windows\\", StringComparison.OrdinalIgnoreCase)));
            }

            return result;
        }

        private static string ReadText(JsonElement item, string property)
        {
            if (!item.TryGetProperty(property, out var value))
            {
                return string.Empty;
            }

            return value.ValueKind switch
            {
                JsonValueKind.String => value.GetString() ?? string.Empty,
                JsonValueKind.Number => value.GetRawText(),
                JsonValueKind.True => "True",
                JsonValueKind.False => "False",
                _ => string.Empty,
            };
        }

        private static bool ReadBool(JsonElement item, string property)
        {
            if (!item.TryGetProperty(property, out var value))
            {
                return false;
            }

            return value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.String => bool.TryParse(value.GetString(), out var parsed) && parsed,
                JsonValueKind.Number => value.TryGetInt32(out var number) && number != 0,
                _ => false,
            };
        }
    }
}
