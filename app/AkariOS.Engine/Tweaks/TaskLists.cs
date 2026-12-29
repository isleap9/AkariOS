using System.Globalization;
using AkariOS.Core.Data;
using AkariOS.Core.Catalog;
using AkariOS.Core.Sources;

namespace AkariOS.Core.Tweaks;

/// <summary>A scheduled task on this PC (Get-AkariTasks): Path = its folder with a trailing \ ("\Microsoft\Windows\X\").</summary>
public sealed record TaskInfo(string Path, string Name, bool Enabled, string State, string Description, string Author);

/// <summary>A tasks.psd1 row: a folder, a name (a wildcard), who turns it off and why.</summary>
public sealed record TaskSuggestion(string Path, string Name, string Source, string Note);

/// <summary>The Scheduled tasks page's rules (the pure parts of src/UI/TasksPage.ps1, Oracle-tested).</summary>
public static class TaskLists
{
    /// <summary>$AkariTaskFilters: Microsoft = Windows' own folder, Other = the rest (apps' updaters).</summary>
    public static IReadOnlyList<string> Filters { get; } = ["All", "Enabled", "Disabled", "Microsoft", "Other"];

    /// <summary>$AkariTaskSuggestPath.</summary>
    public const string DataPath = "src/Tweaks/Advanced/Scheduled tasks/Files/tasks.psd1";

    /// <summary>Get-AkariTaskKey: its folder and name.</summary>
    public static string Key(TaskInfo t) => $"{t.Path}{t.Name}";

    /// <summary>The tasks.psd1 rows (Get-AkariTaskSuggestions): the tasks FR33THY and ZOICWARE turn off, by folder
    /// and exact or wildcard name, with who and why.</summary>
    public static IReadOnlyList<TaskSuggestion> Suggestions(ISourceFiles files)
    {
        var data = CatalogData.FileOrNull(DataPath);
        if (data is null) return [];
        return
        [
            .. DataValues.AsList(data.Get("Tasks")).OfType<DataMap>().Select(r => new TaskSuggestion(
                DataValues.Text(r.Get("Path")) ?? "", DataValues.Text(r.Get("Name")) ?? "",
                DataValues.Text(r.Get("Source")) ?? "", DataValues.Text(r.Get("Note")) ?? "")),
        ];
    }

    /// <summary>The Select menu's plan: tasks to disable from AkariOS's recommendation, or disabled tasks to enable
    /// for Windows default.</summary>
    public static IReadOnlyList<(TaskInfo Task, bool Enabled)> Plan(IEnumerable<TaskInfo> tasks, string profile, IReadOnlyList<TaskSuggestion> suggest) =>
        profile == "AkariOS"
            ? [.. tasks.Where(t => t.Enabled && Suggestion(t, suggest) is not null).Select(t => (t, false))]
            : [.. tasks.Where(t => !t.Enabled).Select(t => (t, true))];

    /// <summary>Get-AkariTaskSuggestion: the first row that names the task, or null.</summary>
    public static TaskSuggestion? Suggestion(TaskInfo t, IEnumerable<TaskSuggestion> suggest) =>
        suggest.FirstOrDefault(r => string.Equals(t.Path, r.Path, StringComparison.OrdinalIgnoreCase) && DataValues.Like(t.Name, r.Name));

    private static readonly StringComparer ByName = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);

    /// <summary>Get-AkariTaskView: the tasks the filter and the search (name, folder, description) leave, by folder then
    /// name; with suggest, only the tasks it names (null = every task).</summary>
    public static IReadOnlyList<TaskInfo> View(IEnumerable<TaskInfo> tasks, string filter, string query, IReadOnlyList<TaskSuggestion>? suggest)
    {
        var q = query.Trim();
        return tasks.Where(t =>
        {
            if (suggest is not null && Suggestion(t, suggest) is null) return false;
            var hit = filter switch
            {
                "Enabled" => t.Enabled,
                "Disabled" => !t.Enabled,
                "Microsoft" => DataValues.Like(t.Path, @"\Microsoft\*"),
                "Other" => !DataValues.Like(t.Path, @"\Microsoft\*"),
                _ => true,
            };
            return hit && (q.Length == 0 || $"{t.Name} {t.Path} {t.Description}".Contains(q, StringComparison.OrdinalIgnoreCase));
        }).OrderBy(t => t.Path, ByName).ThenBy(t => t.Name, ByName).ToList();
    }
}
