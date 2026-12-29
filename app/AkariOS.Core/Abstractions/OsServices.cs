using AkariOS.Core.Registry;

namespace AkariOS.Core.Abstractions;

public interface IUserSession
{
    /// <summary>SID of the interactive logged-in user (not necessarily the elevated process identity).</summary>
    string Sid { get; }

    string AccountName { get; }

    string ProfileDirectory { get; }

    /// <summary>The interactive user's <c>AppData\Local</c> directory.</summary>
    string LocalAppDataDirectory { get; }

    /// <summary>Registry root for the interactive user, e.g. <c>HKEY_USERS\S-1-5-21-...</c>.</summary>
    string RegistryHivePath { get; }
}

public sealed record UserSessionInfo(
    string Sid,
    string AccountName,
    string ProfileDirectory,
    string LocalAppDataDirectory,
    string RegistryHivePath) : IUserSession;

public interface IUserSessionResolver
{
    UserSessionInfo Resolve();
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public sealed record RegistryValue(RegistryValueType Type, object Data);

public interface IRegistryStore
{
    bool KeyExists(CoreRegistryHive hive, string path);

    RegistryValue? GetValue(CoreRegistryHive hive, string path, string? name);

    IReadOnlyList<string> GetValueNames(CoreRegistryHive hive, string path);

    void SetValue(CoreRegistryHive hive, string path, string? name, RegistryValueType type, object value);

    void DeleteValue(CoreRegistryHive hive, string path, string? name);

    void CreateKey(CoreRegistryHive hive, string path);

    void DeleteKey(CoreRegistryHive hive, string path);
}


public interface IAkariLogService
{
    void Info(string message);
    void Warning(string message);
    void Error(string message, Exception? exception = null);
}
