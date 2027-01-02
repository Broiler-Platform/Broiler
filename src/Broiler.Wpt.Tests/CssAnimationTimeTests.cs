namespace Broiler.Wpt.Tests;

/// <summary>
/// The runner draws a CSS animation as it is when the reference generator's Chromium takes its picture: in its first frame, or
/// after the delay that a <c>reftest-wait</c> test asks for. <c>Broiler.Layout</c> by itself draws it as it ends.
/// </summary>
/// <remarks>The expected colours are the ones that Chromium 159 has 16.7 ms after these times.</remarks>
public sealed class CssAnimationTimeTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "broiler-animation-time-" + Guid.NewGuid().ToString("N"));

    public CssAnimationTimeTests() => Directory.CreateDirectory(Path.Combine(_directory, "references"));

    public void Dispose()
    {
        Program.ResetTestHooks();
        try { Directory.Delete(_directory, recursive: true); } catch { /* best-effort cleanup */ }
    }

    private string Write(string name, string body)
    {
        string file = Path.Combine(_directory, name);
        File.WriteAllText(file, "<!DOCTYPE html><html><body style=\"margin:0\">" + body + "</body></html>");
        return file;
    }

    /// <summary>A square that goes from black to a light grey in ten seconds, and is red before and after that.</summary>
    [Theory(Timeout = 600000)]
    [InlineData("", 0)]
    [InlineData("takeScreenshotDelayed(5000);", 100)]
    [InlineData("takeScreenshotDelayed(12000);", -1)]
    public void AnAnimationIsDrawnAsItIsAtTheTimeOfTheScreenshot(string script, int grey)
    {
        string colour = grey < 0 ? "red" : $"rgb({grey}, {grey}, {grey})";
        string test = Write("t.html",
            "<style>@keyframes k { from { background-color: rgb(0, 0, 0) } to { background-color: rgb(200, 200, 200) } }" +
            "div { width: 100px; height: 100px; background-color: red;" +
            " animation-name: k; animation-duration: 10s; animation-timing-function: linear }</style>" +
            "<div></div><script>function takeScreenshotDelayed() {} " + script + "</script>");
        string still = Write("still.html", $"<div style=\"width:100px;height:100px;background:{colour}\"></div>");
        var runner = new WptTestRunner(100, 100);

        // Both ways in which the runner draws a page: for itself, and to compare it with a picture.
        using var expected = runner.RenderHtmlFileBitmapPublic(still, null);
        using var actual = runner.RenderHtmlFileBitmapPublic(test, null);
        Assert.Equal(expected.GetPixel(50, 50), actual.GetPixel(50, 50));

        expected.Save(Path.Combine(_directory, "references", "t.png"));
        var result = runner.RunTest(test, Path.Combine(_directory, "references"));
        Assert.True(result.Passed, $"{result.MatchPercent}% {result.Message}");
    }
}
