using WinToolkit.Domain;
using WinToolkit.Infrastructure;
using Xunit;

namespace WinToolkit.Tests;

public sealed class NetworkProfilesTests
{
    [Theory]
    [InlineData("192.168.0.10","255.255.255.0","",true)]
    [InlineData("192.168.0.10","255.255.255.0","192.168.0.1",true)]
    [InlineData("192.168.0.10","255.0.255.0","",false)]
    [InlineData("192.168.0.255","255.255.255.0","",false)]
    [InlineData("192.168.0.0","255.255.255.0","",false)]
    [InlineData("192.168.0.10","255.255.255.0","192.168.1.1",false)]
    [InlineData("1.2.3","255.255.255.0","",false)]
    public void ValidatesAddressing(string address, string mask, string gateway, bool valid) =>
        Assert.Equal(valid,new Ipv4Config(false,address,mask,gateway).IsValid());

    [Fact]
    public void ProfilesSurviveRestartAndStayBoundToAdapter()
    {
        var dir = Directory.CreateTempSubdirectory();
        try
        {
            var store = new ProfileStore(dir.FullName);
            var card = Guid.NewGuid();
            var office = new NetworkProfile(Guid.NewGuid(), card, "Office", Ipv4Config.Automatic);
            var plc = new NetworkProfile(Guid.NewGuid(), card, "PLC", new(false,"192.168.0.10","255.255.255.0",""));
            store.Save(office);
            store.Save(plc);
            Assert.Equal(2, new ProfileStore(dir.FullName).Load(card).Count);
            Assert.Empty(store.Load(Guid.NewGuid()));
            Assert.Throws<IOException>(() => store.Save(plc));
            store.Save(plc with { Name = "FANUC" }, true);
            store.Delete(office);
            Assert.Equal("FANUC", Assert.Single(store.Load(card)).Name);
        }
        finally { dir.Delete(true); }
    }

    [Fact]
    [Trait("Platform","Windows")]
    public void WindowsCanReadAdaptersWithoutChangingThem() =>
        Assert.NotEmpty(NetworkConfiguration.Read());
}
