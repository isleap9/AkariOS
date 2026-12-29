using AkariOS.Core.Catalog;
using AkariOS.Core.Data;
using AkariOS.Core.Machine;
using AkariOS.Core.Registry;
using AkariOS.Core.Sources;
using AkariOS.Core.Tweaks;

namespace AkariOS.Catalog;

/// <summary>
/// Helpers a Tweak's C# uses for row construction, user folders and service checks; the data itself is C# in CatalogData.
/// </summary>
public static class FileData
{
    /// <summary>A top-level value of the Tweak's built-in data.</summary>
    public static object? Variable(Tweak t, TweakContext c, string name) =>
        CatalogData.TryVariable(t.Source, name, out var v) ? v : throw new InvalidOperationException($"{t.Source} has no ${name}");

    /// <summary>A list assigned to <c>$name = 'a', 'b', …</c> in the built-in data.</summary>
    public static IReadOnlyList<string> AssignedList(ISourceFiles files, string path, string name) => CatalogData.List(path, name);

    /// <summary>A Registry row as a code Tweak writes one.</summary>
    public static RegistryRow Row(string path, string name, string type, object? value, object? windowsDefault = null) =>
        new(path, name, type, value, OsValue.Both(windowsDefault), IsKeyRow: false);

    /// <summary>A key row: the key exists (created empty) on Apply, deleted with its contents on Revert.</summary>
    public static RegistryRow KeyRow(string path) => new(path, null, null, "Key", OsValue.Both(null), IsKeyRow: true);

    /// <summary>A removed key: deleted on Apply, made again on Revert (Windows has it).</summary>
    public static RegistryRow RemovedKeyRow(string path, OsValue windowsDefault) => new(path, null, null, null, windowsDefault, IsKeyRow: true);

    /// <summary>A removed value: deleted on Apply, Windows' own value written back on Revert.</summary>
    public static RegistryRow RemovedRow(string path, string name, string type, OsValue windowsDefault) => new(path, name, type, null, windowsDefault, IsKeyRow: false);

    /// <summary>The real user's folder (Shell Folders name: AppData, Local AppData, Programs…), or a failure.</summary>
    public static string UserFolder(TweakContext c, string name) =>
        UserFolders.Get(c.Registry, name, c.Services.UserSid) ?? throw new NotSupportedException($"the user's {name} folder isn't known");

    /// <summary>The Tweak's services part, or a failure saying the engine has none.</summary>
    public static T Need<T>(T? part, string what) where T : class => TweakServices.Need(part, what);
}
