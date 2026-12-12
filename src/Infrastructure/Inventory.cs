using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using Microsoft.Win32;
using WinToolkit.Domain;

namespace WinToolkit.Infrastructure;

[SupportedOSPlatform("windows")]
public sealed record Inventory(string OS, string Cpu, string Ram, string Disk, bool Elevated)
{
    public DriveSpace? SystemDrive { get; init; }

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
        DriveSpace? disk = null;
        try
        {
            var drive = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            disk = new(drive.Name, drive.TotalSize, drive.TotalFreeSpace);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Keep the remaining computer summary available if the volume cannot be read.
        }
        var cpu = Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string;
        using var identity = WindowsIdentity.GetCurrent();
        var elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        var version = Environment.OSVersion.Version;
        const string windowsKey = @"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        string? installation = Registry.GetValue(windowsKey,"InstallationType",null) as string;
        string family = installation?.StartsWith("Server",StringComparison.OrdinalIgnoreCase) == true
            ? Registry.GetValue(windowsKey,"ProductName",null) as string ?? "Windows Server"
            : $"Windows {(version.Build >= 22000 ? "11" : "10")}";
        return new($"{family} · {version.Build} · {RuntimeInformation.OSArchitecture}",
            cpu?.Trim() ?? "—", ram, disk?.UsedPercent != null
                ? $"{disk.Root}   {disk.FreeBytes / 1073741824d:N1} GiB" : "—", elevated)
            { SystemDrive = disk };
    }
}
