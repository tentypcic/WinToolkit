using System.Text.Json;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;
using Xunit;

namespace WinToolkit.Tests;

public sealed class ComputerReportTests
{
    private static ComputerReport Example() => new(1,"<machine>","user & name","0.6.0",
        DateTimeOffset.UtcNow,DateTimeOffset.UtcNow,
        [new("drivers",[JsonSerializer.SerializeToElement(new { Name = "<script>alert(1)</script>", Version = "ą & 1" })],"<blocked>"),
         new("store",[],null)]);

    [Fact]
    public void HtmlEscapesMachineRowsAndErrorsAndKeepsEmptySections()
    {
        var html = ComputerReports.Html(Example(),true);
        Assert.DoesNotContain("<script>",html);
        Assert.Contains("&lt;machine&gt;",html);
        Assert.Contains("&lt;blocked&gt;",html);
        Assert.Contains("Brak wpisów",html);
        Assert.Contains("Sterowniki urządzeń",html);
        Assert.Contains("<thead>",html);
    }

    [Fact]
    public async Task HtmlAndJsonSaveTheSameSnapshotAndCanReplaceAnExistingReport()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            var report = Example();
            var json = Path.Combine(folder.FullName,"report.json");
            var html = Path.Combine(folder.FullName,"report.html");
            await ComputerReports.SaveAsync(report,json,true);
            await ComputerReports.SaveAsync(report,json,false);
            await ComputerReports.SaveAsync(report,html,true);
            var roundTrip = JsonSerializer.Deserialize<ComputerReport>(await File.ReadAllTextAsync(json))!;
            Assert.Equal(report.Started,roundTrip.Started);
            Assert.Equal(report.Computer,roundTrip.Computer);
            Assert.Equal("ą & 1",roundTrip.Sections[0].Rows[0].GetProperty("Version").GetString());
            Assert.Contains("&lt;machine&gt;",await File.ReadAllTextAsync(html));
            Assert.Empty(folder.EnumerateFiles("*.tmp"));
        }
        finally { folder.Delete(true); }
    }

    [Fact]
    public async Task CancelledChecksDoNotPublishScores()
    {
        var token = new CancellationToken(true);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => PerformanceChecks.CpuAsync(token));
        Assert.ThrowsAny<OperationCanceledException>(() => PerformanceChecks.Memory(token));
    }

    [Fact]
    public void MemoryMeasurementIncludesTheDeclaredWorkload()
    {
        var result = PerformanceChecks.Memory(default);
        Assert.True(result.Completed);
        Assert.Equal(32,result.BufferMiB);
        Assert.Equal(1,result.Workers);
        Assert.True(result.Seconds >= PerformanceChecks.DurationSeconds);
        Assert.True(result.MiBPerSecond > 0);
    }

    [Fact]
    [Trait("Platform","Windows")]
    public async Task WindowsInventoryProducesStructuredDataForAllScopes()
    {
        var report = await ComputerReports.CollectAsync(new(),"test",default);
        Assert.Contains(report.Sections,s => s.Id == "system" && s.Error == null && s.Rows.Length > 0);
        Assert.Contains(report.Sections,s => s.Id == "cpu" && s.Error == null && s.Rows.Length > 0);
        Assert.Contains(report.Sections,s => s.Id == "drivers" && s.Error == null && s.Rows.Length > 0);
        Assert.Equal(4,report.Sections.Count(s => s.Id.StartsWith("programs-")));
        Assert.Contains(report.Sections,s => s.Id == "store");
        Assert.All(report.Sections,s => Assert.NotNull(s.Rows));
    }

    [Fact]
    [Trait("Platform","Windows")]
    public async Task WindowsStatisticsHavePlausibleMemoryAndCpu()
    {
        var reader = new RuntimeStatistics();
        Assert.Null(reader.Read().CpuPercent);
        await Task.Delay(150);
        var sample = reader.Read();
        Assert.True(sample.TotalMemory > 0);
        Assert.True(sample.AvailableMemory <= sample.TotalMemory);
        Assert.True(sample.ToolkitWorkingSet > 0);
        if (sample.CpuPercent != null) Assert.InRange(sample.CpuPercent.Value,0,100);
        var cpu = await PerformanceChecks.CpuAsync(default);
        Assert.True(cpu.Completed);
        Assert.InRange(cpu.Workers,1,4);
        Assert.True(cpu.MiBPerSecond > 0);
    }
}
