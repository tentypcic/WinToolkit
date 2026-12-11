namespace WinToolkit.Domain;

public sealed record DriveSpace(string Root, long TotalBytes, long FreeBytes)
{
    // Invalid or unavailable capacities must not appear as an empty drive.
    public double? UsedPercent => TotalBytes > 0 && FreeBytes >= 0 && FreeBytes <= TotalBytes
        ? 100d * (1d - FreeBytes / (double)TotalBytes)
        : null;
    public bool LowFreeSpace => UsedPercent is >= 90;
}
