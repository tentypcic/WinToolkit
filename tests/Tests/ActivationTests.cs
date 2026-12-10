using System.Text.Json;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;
using Xunit;

namespace WinToolkit.Tests;

public sealed class ActivationTests
{
    private static ActivationEntry Entry(string description = "Windows, VOLUME_KMSCLIENT channel",int status = 1,uint? grace = 1440) =>
        new("Windows Pro","Windows","SoftwareLicensingProduct","test",description,null,status,grace,null,
            "configured.example",1688,"discovered.example",1688,10080);

    [Fact]
    public void OnlyLicensedKmsClientsHaveAnEstimatedKmsExpiry()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(now.AddDays(1),Entry().EstimatedKmsExpiry(now));
        Assert.Null(Entry("Windows, RETAIL channel").EstimatedKmsExpiry(now));
        Assert.Null(Entry(status: 5).EstimatedKmsExpiry(now));
        Assert.Null(Entry(grace: 0).EstimatedKmsExpiry(now));
        Assert.Null(Entry(grace: null).EstimatedKmsExpiry(now));
        Assert.Equal("OEM",Entry("Windows, OEM_DM channel").Channel);
        Assert.Contains("99",Entry(status: 99).Status(true));
    }

    [Fact]
    public async Task ActivationExportKeepsSourcesAndErrorsAndEscapesHtml()
    {
        var now = DateTimeOffset.UtcNow;
        var data = new ActivationSnapshot(now,[new("SPP",[Entry() with { Product = "<Office>" }],null),new("OSPP",[],"<denied>")]);
        var report = ActivationDiagnostics.ToReport(data,"test",true);
        var html = ComputerReports.Html(report,true);
        Assert.Contains("Raport aktywacji",html);
        Assert.Contains("&lt;Office&gt;",html);
        Assert.Contains("&lt;denied&gt;",html);
        Assert.Contains("configured.example",html);
        Assert.Contains("discovered.example",html);
        Assert.DoesNotContain("PartialProductKey",JsonSerializer.Serialize(report));
        Assert.Equal(now.AddDays(1),report.Sections[1].Rows[0].GetProperty("EstimatedVolumeExpiryUtc").GetDateTimeOffset());
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            string path = Path.Combine(dir.FullName,"activation.json");
            await ComputerReports.SaveAsync(report,path,true);
            var restored = JsonSerializer.Deserialize<ComputerReport>(await File.ReadAllTextAsync(path))!;
            Assert.Equal(now,restored.Started);
            Assert.Contains(restored.Sections,s => s.Error == "<denied>");
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    [Trait("Platform","Windows")]
    public async Task WindowsLocalActivationReadReturnsWindowsRecordsOrExplicitFailure()
    {
        var result = await ActivationDiagnostics.ReadAsync(default);
        Assert.Equal(2,result.Sources.Length);
        var spp = result.Sources[0];
        Assert.True(spp.Entries.Length > 0 || !string.IsNullOrEmpty(spp.Error),ActivationDiagnostics.Summary(result,false));
        Assert.All(result.Sources,s => Assert.NotNull(s.Entries));
        Assert.All(spp.Entries,e => Assert.Contains(e.Family,new[]{"Windows","Office"}));
    }
}
