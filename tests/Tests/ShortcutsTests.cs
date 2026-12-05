using WinToolkit.Application;
using Xunit;

namespace WinToolkit.Tests;

public sealed class ShortcutsTests
{
    [Theory]
    [InlineData("recovery")]
    [InlineData("firmware")]
    public void RestartRequiresConfirmation(string id) =>
        Assert.Throws<InvalidOperationException>(() => Shortcuts.Resolve(id, false, true));

    [Fact]
    public void FirmwareRejectsLegacyBoot() =>
        Assert.Throws<PlatformNotSupportedException>(() => Shortcuts.Resolve("firmware", true, false));

    [Fact]
    public void SafeModeUsesOneTimeRecoveryMenu() =>
        Assert.Equal(new[]{"/r","/o","/t","0"}, Shortcuts.Resolve("recovery", true, false).Arguments);

    [Fact]
    public void OpeningDiskManagerDoesNotRequestRestart() =>
        Assert.False(Shortcuts.Resolve("diskmgmt", false, false).Restart);
}
