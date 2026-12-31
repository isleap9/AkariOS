using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;
public static class AkariDash
{
    [StructLayout(LayoutKind.Sequential)] public struct FileTime { public uint Low; public uint High; }
    [StructLayout(LayoutKind.Sequential)] public struct MemStatus { public uint Length; public uint MemoryLoad; public ulong TotalPhys; public ulong AvailPhys; public ulong TotalPageFile; public ulong AvailPageFile; public ulong TotalVirtual; public ulong AvailVirtual; public ulong AvailExtendedVirtual; }
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetSystemTimes(out FileTime idle, out FileTime kernel, out FileTime user);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx(ref MemStatus s);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool GetDiskFreeSpaceExW(string path, out ulong avail, out ulong total, out ulong free);
    static long V(FileTime t) { return ((long)t.High << 32) | (long)t.Low; }
    public static long[] CpuTimes() { FileTime i, k, u; if (!GetSystemTimes(out i, out k, out u)) return new long[] { 0, 0, 0 }; return new long[] { V(i), V(k), V(u) }; }
    public static long[] Memory() { MemStatus s = new MemStatus(); s.Length = (uint)Marshal.SizeOf(typeof(MemStatus)); if (!GlobalMemoryStatusEx(ref s)) return new long[] { 0, 0 }; return new long[] { (long)s.TotalPhys, (long)s.AvailPhys }; }
    public static long[] Disk(string root) { ulong a, t, f; if (!GetDiskFreeSpaceExW(root, out a, out t, out f) || t == 0) return new long[] { 0, 0, 0 }; return new long[] { (long)t, (long)a, (long)f }; }
    static string Reg(string path, string name) { try { using (RegistryKey k = Registry.LocalMachine.OpenSubKey(path)) { if (k == null) return ""; object v = k.GetValue(name); return v == null ? "" : v.ToString(); } } catch { return ""; } }
    public static string OsName() { string p = Reg("SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", "ProductName").Trim(); if (p.Length == 0) p = "Windows"; int b; if (int.TryParse(Reg("SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion", "CurrentBuild"), out b) && b >= 22000 && p.StartsWith("Windows 10")) p = "Windows 11" + p.Substring(10); return p; }
    public static string CpuName() { string raw = Reg("HARDWARE\\DESCRIPTION\\System\\CentralProcessor\\0", "ProcessorNameString"); if (raw.Trim().Length == 0) raw = Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER"); if (raw == null) raw = ""; raw = System.Text.RegularExpressions.Regex.Replace(raw.Trim(), "\\s+", " "); return raw.Length > 0 ? raw : "Unknown processor"; }
    public static string GpuName()
    {
        try
        {
            System.Collections.Generic.List<string> names = new System.Collections.Generic.List<string>();
            using (RegistryKey k = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Control\\Class\\{4d36e968-e325-11ce-bfc1-08002be10318}"))
            {
                if (k != null) foreach (string sub in k.GetSubKeyNames())
                {
                    if (sub.Length != 4) continue;
                    using (RegistryKey a = k.OpenSubKey(sub))
                    {
                        if (a == null) continue;
                        object v = a.GetValue("DriverDesc");
                        string d = v == null ? "" : v.ToString().Trim();
                        if (d.Length > 0 && !names.Contains(d)) names.Add(d);
                    }
                }
            }
            return names.Count > 0 ? string.Join(" + ", names.ToArray()) : "Graphics";
        }
        catch { return "Graphics"; }
    }
}

