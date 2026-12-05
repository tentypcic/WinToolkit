using WinToolkit.Application;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;
using Xunit;

namespace WinToolkit.Tests;

public sealed class OperationsTests
{
    private sealed class FakeRunner : IRunner
    {
        public int Calls { get; private set; }
        public Task<RunResult> RunAsync(Operation op, CancellationToken token)
        {
            Calls++;
            return Task.FromResult(new RunResult(op.Id, DateTimeOffset.UtcNow, TimeSpan.Zero, 0, "OK", ""));
        }
    }

    [Theory]
    [InlineData(true, false, typeof(UnauthorizedAccessException))]
    [InlineData(false, true, typeof(InvalidOperationException))]
    public async Task ChangesRequirePermissionAndConsent(bool consent, bool admin, Type error)
    {
        var runner = new FakeRunner();
        await Assert.ThrowsAsync(error, () => new OperationService(runner).ExecuteAsync("network.flush", consent, admin, default));
        Assert.Equal(0, runner.Calls);
    }

    [Theory]
    [InlineData("network.flush", true, true)]
    [InlineData("network.ip", false, false)]
    public async Task AllowedOperationRunsExactlyOnce(string id, bool consent, bool admin)
    {
        var runner = new FakeRunner();
        var result = await new OperationService(runner).ExecuteAsync(id, consent, admin, default);
        Assert.Equal(id, result.Id);
        Assert.Equal(1, runner.Calls);
    }

    [Fact]
    public async Task UnknownOperationNeverStarts()
    {
        var runner = new FakeRunner();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => new OperationService(runner).ExecuteAsync("custom", true, true, default));
        Assert.Equal(0, runner.Calls);
    }

    [Fact]
    public async Task AlreadyCancelledOperationNeverStarts()
    {
        var runner = new FakeRunner();
        await Assert.ThrowsAsync<OperationCanceledException>(() => new OperationService(runner).ExecuteAsync("network.ip", false, false, new CancellationToken(true)));
        Assert.Equal(0, runner.Calls);
    }

    [Fact]
    public async Task HistorySurvivesConcurrentWritesAndCorruptNeighbour()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var store = new HistoryStore(dir.FullName);
            var result = new RunResult("system.info", DateTimeOffset.UtcNow, TimeSpan.FromSeconds(1), 0, "Zażółć", "");
            await Task.WhenAll(store.SaveAsync(result), store.SaveAsync(result));
            await File.WriteAllTextAsync(Path.Combine(dir.FullName,"broken.json"), "{");
            var loaded = await new HistoryStore(dir.FullName).RecentAsync();
            Assert.Equal(2, loaded.Count);
            Assert.All(loaded, r => Assert.Equal(result, r));
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    [Trait("Platform","Windows")]
    public async Task WindowsIpconfigProducesOutput()
    {
        Assert.True(OperatingSystem.IsWindows(), "Run on Windows or exclude Platform=Windows.");
        var result = await new OperationService(new WindowsRunner()).ExecuteAsync("network.ip", false, false, default);
        Assert.Equal(0, result.ExitCode);
        Assert.False(string.IsNullOrWhiteSpace(result.Output));
    }
}
