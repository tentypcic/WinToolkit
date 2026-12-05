using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using Microsoft.Win32;

namespace WinToolkit.Infrastructure;

[SupportedOSPlatform("windows")]
public sealed record Inventory(string OS, string Cpu, string Ram, string Disk, bool Elevated)
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Size, Load;
        public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile,
            TotalVirtual, AvailableVirtual, AvailableExtendedVirtual;
    }
    [DllImport("kernel32")]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    public static Inventory Capture()
    {
        var memory = new MemoryStatus { Size = (uint)Marshal.SizeOf<MemoryStatus>() };
        string ram = GlobalMemoryStatusEx(ref memory) ? $"{memory.TotalPhysical / 1073741824d:N1} GiB" : "—";
        var disk = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
        var cpu = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string;
        using var identity = WindowsIdentity.GetCurrent();
        var elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        var version = Environment.OSVersion.Version;
        return new($"Windows {(version.Build >= 22000 ? "11" : "10")} · {version.Build} · {RuntimeInformation.OSArchitecture}",
            cpu?.Trim() ?? "—", ram, $"{disk.Name}   {disk.AvailableFreeSpace / 1073741824d:N1} GiB", elevated);
    }
}
