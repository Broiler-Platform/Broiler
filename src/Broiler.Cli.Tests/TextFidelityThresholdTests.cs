using System.Drawing;
using Broiler.HTML.Image;
using BColor = Broiler.Graphics.Color.BColor;

namespace Broiler.Cli.Tests;

public class TextFidelityThresholdTests
{
    private static readonly object FontLoadLock = new();
    private static bool _ahemLoaded;

    [Fact(Timeout = 600000)]
    public void PixelDiffRunner_Compare_Matches_Ahem_Text_Prototype_Exactly()
    {
        EnsureAhemLoaded();

        const string html = """
            <html><body style='margin:0;background:#ffffff'>
            <div style='margin-left:10px;margin-top:12px;font:20px/1 Ahem;color:#000000'>XXX</div>
            </body></html>
            """;

        using var rendered = HtmlRender.RenderToImageWithStyleSet(html, 100, 60, backgroundColor: BColor.White);
        using var expected = new BBitmap(100, 60);
        expected.Clear(BColor.White);
        FillRect(expected, 10, 12, 60, 20, new BColor(0, 0, 0, 255));

        using var diff = PixelDiffRunner.Compare(rendered, expected);

        Assert.True(diff.IsMatch);
        Assert.Equal(0, diff.DiffPixelCount);
        Assert.Equal(0d, diff.DiffRatio);
        Assert.Null(diff.DiffBitmap);
    }

    private static void EnsureAhemLoaded()
    {
        lock (FontLoadLock)
        {
            if (_ahemLoaded)
                return;

            HtmlRender.LoadFontFromFile(Path.Combine(GetRepoRoot(), "tests", "wpt", "fonts", "Ahem.ttf"), "Ahem");
            _ahemLoaded = true;
        }
    }

    private static string GetRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null &&
               !(File.Exists(Path.Combine(current.FullName, ".gitmodules")) &&
                 File.Exists(Path.Combine(current.FullName, "Directory.Build.props"))))
            current = current.Parent;

        return current?.FullName
            ?? throw new DirectoryNotFoundException("Could not locate the repository root from the test output directory.");
    }

    private static void FillRect(BBitmap bitmap, int x, int y, int width, int height, BColor color)
    {
        for (int py = y; py < y + height; py++)
        {
            for (int px = x; px < x + width; px++)
                bitmap.SetPixel(px, py, color);
        }
    }
}
