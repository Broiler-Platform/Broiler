namespace Broiler.Cli.Tests;

public class AcidRenderComparisonInfrastructureTests
{
    private static string RepoRoot => Path.GetFullPath(Path.Combine(
        AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", ".."));

    [Fact(Timeout = 600000)]
    public void Acid3_Playwright_Capture_Uses_Viewport_Screenshot()
    {
        var scriptPath = Path.Combine(RepoRoot, "scripts", "acid3-pixel-test.sh");
        Assert.True(File.Exists(scriptPath), $"Script not found at {scriptPath}");

        var script = File.ReadAllText(scriptPath);
        Assert.Contains("fullPage: false", script);
        Assert.DoesNotContain("fullPage: true", script);
    }
}
