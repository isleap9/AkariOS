using System.ComponentModel;
using System.Runtime.InteropServices;
using AkariOS.Core.Apps;

namespace AkariOS.Core.Machine;

/// <summary>The real one (guarded): started with Explorer's own token, so it runs as the user at the desktop without this
/// app's admin rights.</summary>
public sealed unsafe partial class UserProcess : IUserProcess
{
    private const uint QueryLimited = 0x1000;
    private const uint TokenForCopy = 0x0002 | 0x0008;                       // TOKEN_DUPLICATE | TOKEN_QUERY
    private const uint TokenForProcess = 0x0001 | 0x0002 | 0x0008 | 0x0080 | 0x0100;   // assign, duplicate, query, default, session id
    private const uint Infinite = 0xFFFFFFFF;

    public UserProcess() => SystemGuard.Check("Programs as the user");

    public int Run(string file, string arguments) => Create(file, arguments, null, wait: true);

    /// <summary>Started as the user without waiting for it (Competitive Mode's game or Steam): its process id.</summary>
    public int Launch(string file, string arguments, string? folder) => Create(file, arguments, folder, wait: false);

    // wait: its exit code once it ends; else its process id at once
    private static int Create(string file, string arguments, string? folder, bool wait)
    {
        nint process = 0, token = 0, copy = 0;
        var info = default(ProcessInformation);
        try
        {
            var window = GetShellWindow();
            if (window == 0) throw new InvalidOperationException("Explorer isn't running");
            if (GetWindowThreadProcessId(window, out var pid) == 0) throw new Win32Exception();
            process = OpenProcess(QueryLimited, false, pid);
            if (process == 0) throw new Win32Exception();
            if (!OpenProcessToken(process, TokenForCopy, out token)) throw new Win32Exception();
            // SecurityImpersonation, a primary token
            if (!DuplicateTokenEx(token, TokenForProcess, 0, 2, 1, out copy)) throw new Win32Exception();
            var startup = new StartupInfo { Size = sizeof(StartupInfo) };
            // the command line may be written to by the call: a buffer of our own
            var line = $"\"{file}\" {arguments}".TrimEnd() + '\0';
            fixed (char* command = line.ToCharArray())
                if (!CreateProcessWithTokenW(copy, 0, null, command, 0, 0, folder, &startup, &info)) throw new Win32Exception();
            if (!wait) return unchecked((int)info.ProcessId);
            WaitForSingleObject(info.Process, Infinite);
            return GetExitCodeProcess(info.Process, out var code) ? unchecked((int)code) : throw new Win32Exception();
        }
        finally
        {
            foreach (var h in new[] { info.Thread, info.Process, copy, token, process })
                if (h != 0) CloseHandle(h);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StartupInfo
    {
        public int Size;
        public char* Reserved;
        public char* Desktop;
        public char* Title;
        public int X, Y, XSize, YSize, XChars, YChars, Fill, Flags;
        public short ShowWindow, Reserved2Size;
        public byte* Reserved2;
        public nint Input, Output, Error;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInformation
    {
        public nint Process, Thread;
        public uint ProcessId, ThreadId;
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetShellWindow();

    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial uint GetWindowThreadProcessId(nint window, out uint pid);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial nint OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint pid);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(nint process, uint access, out nint token);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DuplicateTokenEx(nint token, uint access, nint attributes, int level, int type, out nint copy);

    [LibraryImport("advapi32.dll", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CreateProcessWithTokenW(nint token, uint logon, string? app, char* command, uint flags, nint environment, string? folder,
        StartupInfo* startup, ProcessInformation* info);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial uint WaitForSingleObject(nint handle, uint milliseconds);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetExitCodeProcess(nint process, out uint code);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
