using System.Linq;
using Broiler.Launcher.Models;
using Xunit;

namespace Broiler.Launcher.Tests;

public class AppDefinitionTests
{
    [Fact]
    public void DefaultSuite_ContainsFiveBluebirdProductsAndExcludesExperimentalApps()
    {
        var apps = BroilerAppInfo.CreateDefaultSuite();

        Assert.Equal(5, apps.Count);
        Assert.Equal(
            [BroilerAppId.Browser, BroilerAppId.Mail, BroilerAppId.Writer, BroilerAppId.Cell, BroilerAppId.Plate],
            apps.Select(a => a.Id).ToArray());
        Assert.All(apps.Where(a => a.Id != BroilerAppId.Mail), a => Assert.True(a.SupportsLinux));
        Assert.False(apps.Single(a => a.Id == BroilerAppId.Mail).SupportsLinux);
        Assert.DoesNotContain(apps, a => a.ShortName.Contains("Fond", StringComparison.OrdinalIgnoreCase) || a.Title.Contains("Fond", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(apps, a => a.ShortName.Contains("Code", StringComparison.OrdinalIgnoreCase) || a.Title.Contains("Code", StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(BroilerAppId.Browser, "Broiler Browser", "Broiler.Browser.Windows.exe", "Broiler.Browser.Linux")]
    [InlineData(BroilerAppId.Mail, "Broiler Mail", "Broiler.Mail.Windows.exe", "Broiler.Mail.Linux")]
    [InlineData(BroilerAppId.Writer, "Broiler Writer", "Broiler.Writer.Windows.exe", "Broiler.Writer.Linux")]
    [InlineData(BroilerAppId.Cell, "Broiler Cells", "Broiler.Cells.Windows.exe", "Broiler.Cells.Linux")]
    [InlineData(BroilerAppId.Plate, "Broiler Plate", "Broiler.Plate.Windows.exe", "Broiler.Plate.Linux")]
    public void AppMetadata_MatchesExpectedConfigurations(BroilerAppId id, string expectedTitle, string expectedWindowsExe, string expectedLinuxBinary)
    {
        var app = BroilerAppInfo.CreateDefaultSuite().Single(a => a.Id == id);

        Assert.Equal(expectedTitle, app.Title);
        Assert.Equal(expectedWindowsExe, app.WindowsExeName);
        Assert.Equal(expectedLinuxBinary, app.LinuxBinaryName);
        Assert.NotNull(app.GetPlatform(true));
        if (id == BroilerAppId.Mail)
            Assert.Null(app.GetPlatform(false));
        else
            Assert.NotNull(app.GetPlatform(false));
        Assert.NotEmpty(app.Description);
        Assert.NotEmpty(app.BadgeText);
        Assert.NotEmpty(app.RelativeProbePaths);
    }
}
