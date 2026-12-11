using WinToolkit.Domain;
using Xunit;

namespace WinToolkit.Tests;

public sealed class DriveSpaceTests
{
    [Theory]
    [InlineData(1000, 1000, 0, false)]
    [InlineData(1000, 500, 50, false)]
    [InlineData(1000, 101, 89.9, false)]
    [InlineData(1000, 100, 90, true)]
    [InlineData(1000, 0, 100, true)]
    public void VolumeUsageIncludesFullAndEmptyBoundaries(long total, long free, double used, bool low)
    {
        var space = new DriveSpace(@"C:\", total, free);
        Assert.Equal(used, space.UsedPercent!.Value, 6);
        Assert.Equal(low, space.LowFreeSpace);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(1000, -1)]
    [InlineData(1000, 1001)]
    public void UnavailableOrInvalidCapacityDoesNotReportZeroUsage(long total, long free)
    {
        var space = new DriveSpace(@"C:\", total, free);
        Assert.Null(space.UsedPercent);
        Assert.False(space.LowFreeSpace);
    }
}
