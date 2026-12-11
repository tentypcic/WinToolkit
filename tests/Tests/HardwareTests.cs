using System.Text.Json;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;
using Xunit;

namespace WinToolkit.Tests;

public sealed class HardwareTests
{
    private static BatteryReading Battery(uint? design = 50000,uint? full = 40000,uint? remaining = 20000,uint? flags = 0) =>
        new("ACPI/battery0","Battery","root/wmi",flags,design,full,remaining,100,12000,11100,12000,0,true,true,false,null);

    [Fact]
    public void BatteryCalculationsKeepVoltageAndCapacityUnitsDistinct()
    {
        var battery = Battery();
        Assert.Equal(80,battery.HealthPercent!.Value);
        Assert.Equal(20,battery.WearPercent!.Value);
        Assert.Equal(50,battery.ChargePercent!.Value);
        Assert.Equal(12,battery.Voltage!.Value);
        Assert.Equal(11.1,battery.DesignVoltage!.Value,3);
        Assert.Equal(12,battery.ChargeWatts!.Value);
        Assert.Null(Battery(flags: 0x40000000).ChargeWatts);
        Assert.Null(Battery(flags: null).ChargeWatts);
        Assert.Equal(80,Battery(flags: 0x40000000).HealthPercent!.Value);
        Assert.Equal("mWh",battery.CapacityUnit);
    }

    [Fact]
    public void MissingValuesAndFirmwareOutliersNeverBecomeFalseHealthVerdicts()
    {
        Assert.Null(Battery(design: 0).HealthPercent);
        Assert.Null(Battery(full: uint.MaxValue).HealthPercent);
        Assert.Equal(0,Battery(remaining: 0).ChargePercent!.Value);
    }

    [Fact]
    public void CapacityAboveDesignHasNoNegativeWearAndUnknownVoltageStaysUnavailable()
    {
        var battery = Battery(full: 55000);
        Assert.Equal(110,battery.HealthPercent!.Value);
        Assert.Null(battery.WearPercent);
        Assert.Null((battery with { VoltageMilliVolts = uint.MaxValue }).Voltage);
        Assert.Null((battery with { DesignVoltageMilliVolts = 0 }).DesignVoltage);
        Assert.Null((battery with { ChargeRate = int.MinValue }).ChargeWatts);
    }

    [Fact]
    public async Task HardwareReportRetainsSeparateBatteriesSourceErrorsAndMeasurementUnits()
    {
        var now = DateTimeOffset.UtcNow;
        var sensor = new HardwareSensor("/cpu/0/voltage/0","CPU <VID>","CPU","Voltage",1.1,null,null,"test provider");
        var snapshot = new HardwareSnapshot(now,new(true,true,80,true,null),
            [Battery(),Battery(full: 25000) with { Id = "ACPI/battery1" }],[sensor],
            [new("optional provider",0,"<unavailable>")]);
        var report = HardwareDiagnostics.ToReport(snapshot,"test",true);
        var section = report.Sections.Single(s => s.Id == "hardware-batteries");
        Assert.Equal(2,section.Rows.Length);
        Assert.Equal(50,section.Rows[1].GetProperty("HealthPercent").GetDouble());
        Assert.Equal("V",sensor.Unit);
        var html = ComputerReports.Html(report,true);
        Assert.Contains("CPU &lt;VID&gt;",html);
        Assert.Contains("&lt;unavailable&gt;",html);
        Assert.Contains("Raport baterii",html);
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(dir.FullName,"hardware.json");
            await ComputerReports.SaveAsync(report,path,true);
            var restored = JsonSerializer.Deserialize<ComputerReport>(await File.ReadAllTextAsync(path))!;
            Assert.Equal(now,restored.Started);
            Assert.Equal(2,restored.Sections.Single(s => s.Id == "hardware-batteries").Rows.Length);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    [Trait("Platform","Windows")]
    public async Task NativeBatteryReportPublishesHtmlOrPreservesTheExistingFile()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(dir.FullName,"battery.html");
            await File.WriteAllTextAsync(path,"previous report");
            try
            {
                await HardwareDiagnostics.SaveWindowsBatteryReportAsync(path,default);
                Assert.Contains("<html",(await File.ReadAllTextAsync(path)).ToLowerInvariant());
            }
            catch (IOException)
            {
                Assert.Equal("previous report",await File.ReadAllTextAsync(path));
            }
            Assert.Single(dir.EnumerateFiles());
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    [Trait("Platform","Windows")]
    public async Task WindowsSnapshotWorksWithoutBatteryOrOptionalSensorProviders()
    {
        var result = await HardwareDiagnostics.ReadAsync(default);
        Assert.NotEmpty(result.Sources);
        Assert.Contains(result.Sources,s => s.Name == "GetSystemPowerStatus" && s.Error == null);
        Assert.Contains(result.Sources,s => s.Name == "root/cimv2/Win32_Battery" && s.Error == null);
        Assert.NotNull(result.Batteries);
        Assert.NotNull(result.Sensors);
    }
}
