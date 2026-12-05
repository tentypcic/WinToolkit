using System.IO.Compression;
using WinToolkit.Infrastructure;
using Xunit;

namespace WinToolkit.Tests;

public sealed class MaintenanceTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(10081)]
    public void TimerRejectsOutOfRange(int minutes) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowsMaintenance.ShutdownArguments(minutes, true));

    [Fact]
    public void SchedulingRequiresConsent() =>
        Assert.Throws<InvalidOperationException>(() => WindowsMaintenance.ShutdownArguments(10, false));

    [Fact]
    public void ConvertsMinutesToSeconds() =>
        Assert.Equal(new[]{"/s","/t","1800"}, WindowsMaintenance.ShutdownArguments(30, true));

    [Theory]
    [Trait("Platform", "Windows")]
    [InlineData("identity.admins")]
    [InlineData("identity.passwords")]
    public async Task WindowsAccountReportsReturnRows(string id)
    {
        var service = new WinToolkit.Application.OperationService(new WindowsRunner());
        var result = await service.ExecuteAsync(id, false, false, default);
        Assert.True(result.ExitCode == 0, result.Error);
        Assert.False(string.IsNullOrWhiteSpace(result.Output));
    }

    [Fact]
    public async Task BackupRoundTripAndFailureBoundaries()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var source = root.CreateSubdirectory("Source");
            source.CreateSubdirectory("Empty");
            File.WriteAllText(Path.Combine(source.FullName, "sample.txt"), "Serwis ą");
            var target = Path.Combine(root.FullName, "copy.zip");
            var summary = await FolderBackup.CreateAsync(source.FullName, target, default);
            Assert.Equal(1, summary.Files);
            using (var zip = ZipFile.OpenRead(target))
            {
                Assert.NotNull(zip.GetEntry("Empty/"));
                using var reader = new StreamReader(zip.GetEntry("sample.txt")!.Open());
                Assert.Equal("Serwis ą", reader.ReadToEnd());
            }
            await Assert.ThrowsAsync<IOException>(() => FolderBackup.CreateAsync(source.FullName, target, default));
            await Assert.ThrowsAsync<ArgumentException>(() => FolderBackup.CreateAsync(source.FullName, Path.Combine(source.FullName,"bad.zip"), default));
            var cancelled = Path.Combine(root.FullName,"cancel.zip");
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => FolderBackup.CreateAsync(source.FullName, cancelled, new CancellationToken(true)));
            Assert.False(File.Exists(cancelled));
            Assert.Empty(root.EnumerateFiles("*.partial"));
        }
        finally { root.Delete(true); }
    }
}
