using AkariOS.Core.Settings;

namespace AkariOS.Foundation.Engine.Settings;

/// <summary>Live file operations for the Windows Update policy handler. Guarded against use under test.</summary>
public sealed class WindowsUpdateFileSystem : IUpdateFileSystem
{
    public WindowsUpdateFileSystem()
    {
        LiveSystemGuard.ThrowIfUnderTest("manage Windows Update system files");
    }

    public string System32Directory => Environment.GetFolderPath(Environment.SpecialFolder.System);

    public bool FileExists(string path) => File.Exists(path);

    public void MoveFile(string source, string destination) => File.Move(source, destination);

    public void DeleteFile(string path) => File.Delete(path);
}
