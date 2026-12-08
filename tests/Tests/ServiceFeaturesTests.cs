using System.Text.Json;
using WinToolkit.Domain;
using WinToolkit.Infrastructure;
using Xunit;

namespace WinToolkit.Tests;

public sealed class ServiceFeaturesTests
{
    [Fact]
    public void OldProfilesLeaveDnsAlone()
    {
        var old = JsonSerializer.Deserialize<Ipv4Config>("""{"Dhcp":true,"Address":"","Mask":"","Gateway":""}""")!;
        var manual = old with { Dns = "192.168.1.1,1.1.1.1" };
        Assert.True(old.IsValid());
        Assert.True(old.Matches(manual));
        Assert.False(manual.Matches(old));
        Assert.False((old with { Dns = "" }).Matches(manual));
        Assert.True(manual.IsValid());
    }

    [Theory]
    [InlineData("127.0.0.1",true)]
    [InlineData("1.1.1.1,1.1.1.1",false)]
    [InlineData("1.2.3",false)]
    [InlineData("224.0.0.1",false)]
    public void ValidatesDns(string dns,bool valid) => Assert.Equal(valid,Ipv4Config.ValidDns(dns));

    [Fact]
    public void CompareUsesHardwareIdentityAndReportsBothDirections()
    {
        var a = new UsbDevice("USB1","Adapter",null,null,"COM7");
        var b = a with { Id = "PORT2" };
        var c = a with { Id = "USB3" };
        var changes = UsbInventory.Compare([a,b],[a with { Id = "usb1" },c]);
        Assert.Contains(changes,x => x.Added && x.Device == c);
        Assert.Contains(changes,x => !x.Added && x.Device == b);
        Assert.Equal(2,changes.Length);
    }

    [Fact]
    [Trait("Platform","Windows")]
    public async Task UsbInventoryReadsPresentDevices() =>
        Assert.All(await UsbInventory.ReadAsync(default), x => Assert.False(string.IsNullOrWhiteSpace(x.Id)));
}
