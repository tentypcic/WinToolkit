using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;
using Xunit;

namespace WinToolkit.Tests;

public sealed class PerformanceExpansionTests
{
    private static PerformanceRun Example() => new("method/v1","CPU","one",DateTimeOffset.UtcNow,1,
        [new("throughput",12,"MiB/s")],[new(.5,"CPU",12)],["<script>unsafe</script>"]);
    private static PerformanceReport Report() => new(2,"machine","hardware","1.0",DateTimeOffset.UtcNow,[Example()]);

    [Fact]
    public void ReportsEscapeNotesAndPreserveMeasurementsAndChartPoints()
    {
        var report = Report();
        string html = PerformanceReports.Html(report,true);
        Assert.DoesNotContain("<script>",html); Assert.Contains("&lt;script&gt;",html); Assert.Contains("<svg",html);
        var roundTrip = PerformanceReports.Parse(PerformanceReports.Json(report));
        Assert.Equal(12,roundTrip.Runs[0].Measurements[0].Value);
        Assert.Equal(.5,roundTrip.Runs[0].Points[0].Seconds);
    }
    [Fact]
    public void ComparisonsRejectDifferentMachinesMethodsAndUnits()
    {
        var report = Report();
        Assert.False(PerformanceComparison.Compatible(report,report with { Hardware = "other" }));
        Assert.False(PerformanceComparison.Compatible(report with { Hardware = "unavailable" },report with { Hardware = "unavailable" }));
        Assert.False(PerformanceComparison.Compatible(report,report with { Computer = "other" }));
        Assert.NotEqual(Example().ComparisonKey,(Example() with { Method = "method/v2" }).ComparisonKey);
        Assert.Null(PerformanceComparison.Change(new("throughput",30,"MiB/s"),new("throughput",10,"ms")));
        Assert.Null(PerformanceComparison.Change(new("throughput",30,"MiB/s"),new("throughput",0,"MiB/s")));
        Assert.Equal(50,PerformanceComparison.Change(new("throughput",30,"MiB/s"),new("throughput",20,"MiB/s")));
    }
    [Fact]
    public void ReportImportRejectsMissingArraysAndNegativeMeasurements()
    {
        Assert.Throws<InvalidDataException>(() => PerformanceReports.Parse(PerformanceReports.Json(Report() with { Runs = [] })));
        var bad = Report() with { Runs = [Example() with { Measurements = [new("throughput",-1,"MiB/s")] }] };
        Assert.Throws<InvalidDataException>(() => PerformanceReports.Parse(PerformanceReports.Json(bad)));
        bad = Report() with { Runs = [Example() with { Points = null! }] };
        Assert.Throws<InvalidDataException>(() => PerformanceReports.Parse(PerformanceReports.Json(bad)));
    }
    [Fact]
    public async Task CancelledComputeDoesNotProduceAResult()
    {
        using var cancel = new CancellationTokenSource(); cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ComputeBenchmarks.CpuAsync(1,cancel.Token));
        Assert.ThrowsAny<OperationCanceledException>(() => ComputeBenchmarks.Memory(cancel.Token));
    }
    [Fact]
    public async Task ComputeMethodsRecordTheirParametersAndVerifiedWork()
    {
        var cpu = await ComputeBenchmarks.CpuAsync(1,default,seconds:1);
        var memory = ComputeBenchmarks.Memory(default,seconds:1);
        Assert.Contains("w1",cpu.Method); Assert.Contains("s1",cpu.Method); Assert.True(cpu.Measurements[0].Value > 0);
        Assert.Contains("33554432",memory.Method); Assert.True(memory.Measurements[0].Value > 0);
        Assert.NotEmpty(cpu.Points); Assert.NotEmpty(memory.Points);
    }
    [Fact]
    public void ServerDirectoryKeepsOnlyHttpsSameOriginEndpoints()
    {
        byte[] json = Encoding.UTF8.GetBytes("""
            [{"name":"Good","server":"//test.example/backend/","dlURL":"garbage.php","ulURL":"empty.php","pingURL":"empty.php"},
             {"name":"Plain","server":"http://test.example/","dlURL":"garbage.php","ulURL":"empty.php","pingURL":"empty.php"},
             {"name":"Cross","server":"https://test.example/","dlURL":"https://other.example/x","ulURL":"empty.php","pingURL":"empty.php"}]
            """);
        var servers = InternetBenchmarks.ParseServers(json);
        Assert.Single(servers); Assert.Equal("https://test.example/backend/garbage.php",servers[0].Download.AbsoluteUri);
    }
    private sealed class TestHttpHandler(bool truncate = false,bool rejectUpload = false,bool ignoreUpload = false) : HttpMessageHandler
    {
        public long Uploaded { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (request.Method == HttpMethod.Post)
            {
                Assert.Equal("application/octet-stream",request.Content!.Headers.ContentType?.MediaType);
                using var sink = new MemoryStream(); if (!ignoreUpload) await request.Content.CopyToAsync(sink,token); Uploaded = sink.Length;
                return new(rejectUpload ? HttpStatusCode.BadRequest : HttpStatusCode.OK) { Content = new ByteArrayContent([]) };
            }
            var bytes = request.RequestUri!.AbsolutePath.Contains("garbage") ? new byte[truncate ? 1024 : 4*1048576] : [];
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
            response.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream"); return response;
        }
    }
    private static SpeedServer TestServer() => new("Test",new("https://test.example/garbage.php"),new("https://test.example/empty.php"),new("https://test.example/ping"));
    [Fact]
    public async Task InternetCountsOnlyCompletePayloadAndRequiresUploadAcknowledgment()
    {
        var handler = new TestHttpHandler(); using var client = new HttpClient(handler);
        var result = await InternetBenchmarks.RunAsync(client,TestServer(),4,default);
        Assert.Equal(4*1048576,handler.Uploaded);
        Assert.Equal(4*1048576,result.Measurements.Single(m => m.Id == "download-bytes").Value);
        Assert.All(result.Measurements,m => Assert.True(double.IsFinite(m.Value) && m.Value >= 0));
        using var badClient = new HttpClient(new TestHttpHandler(rejectUpload:true));
        await Assert.ThrowsAsync<HttpRequestException>(() => InternetBenchmarks.RunAsync(badClient,TestServer(),4,default));
        using var shortClient = new HttpClient(new TestHttpHandler(truncate:true));
        await Assert.ThrowsAsync<EndOfStreamException>(() => InternetBenchmarks.RunAsync(shortClient,TestServer(),4,default));
    }
    [Fact]
    public async Task LanTransfersBothWaysAndRejectsAnUnauthorizedPeerWithoutStoppingTheServer()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        string key = LanBenchmarks.NewKey();
        var ready = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task server = LanBenchmarks.ServeAsync(IPAddress.Loopback,0,key,cancel.Token,port => ready.SetResult(port));
        try
        {
            int port = await ready.Task.WaitAsync(cancel.Token);
            await Assert.ThrowsAnyAsync<IOException>(() => LanBenchmarks.RunAsync("127.0.0.1",port,LanBenchmarks.NewKey(),4,cancel.Token));
            var result = await LanBenchmarks.RunAsync("127.0.0.1",port,key,4,cancel.Token);
            Assert.Equal(2,result.Measurements.Count(m => m.Unit == "Mbit/s"));
            Assert.All(result.Measurements,m => Assert.True(double.IsFinite(m.Value) && m.Value >= 0));
            Assert.DoesNotContain(key,JsonSerializer.Serialize(result));
            Assert.False(LanBenchmarks.PrivateAddress(IPAddress.Parse("8.8.8.8")));
        }
        finally { cancel.Cancel(); try { await server; } catch (OperationCanceledException) { } }
    }
    private sealed class CancelPreparation(CancellationTokenSource cancel) : IProgress<PerformanceProgress>
    { public void Report(PerformanceProgress progress) { if (progress.Phase == "prepare") cancel.Cancel(); } }
    [Fact]
    [Trait("Platform","Windows")]
    public void DiskTestUsesNewFileAndRemovesItOnCompletionAndCancellation()
    {
        var folder = Directory.CreateTempSubdirectory("WinToolkit-disk-test-");
        string keep = Path.Combine(folder.FullName,"keep.txt"); File.WriteAllText(keep,"user data");
        try
        {
            var result = DiskBenchmarks.Run(folder.FullName,default,fileMiB:8,randomOperations:16,secondsPerPhase:1);
            Assert.Equal(8,result.Measurements.Length); Assert.All(result.Measurements,m => Assert.True(m.Value > 0));
            Assert.Empty(folder.EnumerateFiles("WinToolkit-benchmark-*.tmp"));
            using var cancel = new CancellationTokenSource();
            Assert.ThrowsAny<OperationCanceledException>(() => DiskBenchmarks.Run(folder.FullName,cancel.Token,new CancelPreparation(cancel),8,16,1));
            Assert.Empty(folder.EnumerateFiles("WinToolkit-benchmark-*.tmp")); Assert.Equal("user data",File.ReadAllText(keep));
        }
        finally { folder.Delete(true); }
    }
    [Fact]
    public async Task CpuCancellationStopsRunningDedicatedWorkers()
    {
        using var cancel = new CancellationTokenSource(TimeSpan.FromMilliseconds(150));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ComputeBenchmarks.CpuAsync(2,cancel.Token));
    }
    [Fact]
    public async Task AnEarlySuccessfulResponseCannotPretendToHaveAcceptedTheUpload()
    {
        using var client = new HttpClient(new TestHttpHandler(ignoreUpload:true));
        await Assert.ThrowsAsync<InvalidDataException>(() => InternetBenchmarks.RunAsync(client,TestServer(),4,default));
    }
    [Fact]
    public void ReferenceAndMonitoringSurviveRoundTripAndAreValidated()
    {
        var baseline = Example();
        var current = baseline with { Measurements = [new("throughput",18,"MiB/s")] };
        var report = Report() with { Runs = [current], Reference = [baseline], Monitoring = [new(DateTimeOffset.UtcNow,null,50,null,null,1,2)], Adapter = "Ethernet" };
        var restored = PerformanceReports.Parse(PerformanceReports.Json(report));
        Assert.Single(restored.Reference); Assert.Single(restored.Monitoring);
        Assert.Contains("Reference / change",PerformanceReports.Html(restored,false));
        Assert.Throws<InvalidDataException>(() => PerformanceReports.Parse(PerformanceReports.Json(report with { Reference = null! })));
        Assert.Throws<InvalidDataException>(() => PerformanceReports.Parse(PerformanceReports.Json(report with { Monitoring = [new(DateTimeOffset.UtcNow,101,50,0,0,0,0)] })));
        Assert.Null(PerformanceComparison.Change(new("throughput",double.MaxValue,"MiB/s"),new("throughput",double.Epsilon,"MiB/s")));
    }
    [Fact]
    public async Task LanRejectsPublicAddressesAndUnsupportedPayloadSizesBeforeConnecting()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => LanBenchmarks.RunAsync("8.8.8.8",5201,LanBenchmarks.NewKey(),4,default));
        await Assert.ThrowsAsync<ArgumentException>(() => LanBenchmarks.RunAsync("127.0.0.1",5201,LanBenchmarks.NewKey(),128,default));
        await Assert.ThrowsAsync<ArgumentException>(() => LanBenchmarks.ServeAsync(IPAddress.Parse("8.8.8.8"),5201,LanBenchmarks.NewKey(),default));
    }

    [Fact]
    public async Task PerformanceFilesRoundTripAndInvalidExportsPreserveExistingData()
    {
        var folder = Directory.CreateTempSubdirectory("WinToolkit-report-test-");
        try
        {
            string path = Path.Combine(folder.FullName,"performance.json");
            await PerformanceReports.SaveAsync(Report(),path,false);
            string before = await File.ReadAllTextAsync(path);
            var restored = await PerformanceReports.LoadAsync(path,default);
            Assert.Equal(12,restored.Runs[0].Measurements[0].Value);
            await Assert.ThrowsAsync<InvalidDataException>(() => PerformanceReports.SaveAsync(Report() with { Runs = [] },path,false));
            Assert.Equal(before,await File.ReadAllTextAsync(path));
            await PerformanceReports.SaveAsync(restored,Path.Combine(folder.FullName,"performance.html"),true);
            Assert.Contains("<svg",await File.ReadAllTextAsync(Path.Combine(folder.FullName,"performance.html")));
            Assert.Empty(folder.EnumerateFiles("*.tmp"));
        }
        finally { folder.Delete(true); }
    }

}
