using Broiler.HtmlBridge;
using Broiler.JavaScript.Engine;
using Xunit;

namespace Broiler.Cli.Tests;

/// <summary>
/// Native modal <c>&lt;dialog&gt;</c> centring: the bridge applies the HTML UA
/// <c>dialog:modal { inset:0; margin:auto }</c> default (per axis, only where the modal has a definite
/// specified size) so the layout engine's §10.3.7/§10.6.4 auto-margin resolution centres the modal in
/// the viewport — replacing the previous "position:fixed, uncentred" behaviour. A content-sized axis is
/// left untouched (no stretch), and any author inset/margin suppresses the UA default.
/// </summary>
public sealed class NativeModalCenteringTests
{
    private const double ViewportWidth = 1024;
    private const double ViewportHeight = 768;

    private static (double left, double top, double width, double height) ShowModalRect(string css, string dialogContent = "Hi")
    {
        var html = $$"""
<!DOCTYPE html>
<html><head><style>{{css}}</style></head>
<body><dialog id="d">{{dialogContent}}</dialog></body></html>
""";
        using var context = new JSContext();
        var bridge = new DomBridge(HeadlessLayoutViewRegistration.SessionOptions);
        bridge.Attach(context, html, "file:///t.html");
        context.Eval("document.getElementById('d').showModal();");
        bridge.ResolveAnchorPositions();
        var raw = context.Eval(
            "var r=document.getElementById('d').getBoundingClientRect(); r.left+'|'+r.top+'|'+r.width+'|'+r.height")
            .ToString();
        var p = raw!.Split('|');
        return (Number(p[0]), Number(p[1]), Number(p[2]), Number(p[3]));

        static double Number(string text) =>
            double.Parse(text, System.Globalization.CultureInfo.InvariantCulture);
    }

    [Fact(Timeout = 600000)]
    public void DefiniteSize_Modal_Is_Centered_In_The_Viewport()
    {
        var (left, top, width, height) = ShowModalRect("dialog { width: 200px; height: 100px; }");

        // Centred: left = (viewport - borderBoxWidth)/2, top = (viewport - borderBoxHeight)/2.
        Assert.Equal((ViewportWidth - width) / 2, left, 1);
        Assert.Equal((ViewportHeight - height) / 2, top, 1);
        // The box is not stretched to the viewport.
        Assert.True(width < ViewportWidth);
        Assert.True(height < ViewportHeight);
    }

    [Fact(Timeout = 600000)]
    public void ContentSized_Modal_ShrinkWraps_And_Centers_On_Both_Axes()
    {
        // No explicit size → the UA `width/height: fit-content` default shrink-wraps the modal to its
        // content (not stretched to the viewport), and the auto margins centre it on both axes — the
        // block axis via the engine's root post-pass, which sees the final content height.
        var (left, top, width, height) = ShowModalRect("", "short");

        Assert.True(width < ViewportWidth, $"content-sized modal width {width} should shrink-wrap, not fill the viewport");
        Assert.True(height < ViewportHeight, $"content-sized modal height {height} should shrink-wrap, not fill the viewport");
        Assert.Equal((ViewportWidth - width) / 2, left, 1);
        Assert.Equal((ViewportHeight - height) / 2, top, 1);
    }

    [Fact(Timeout = 600000)]
    public void Author_Insets_Leave_The_Ua_Auto_Margins_In_Force()
    {
        // Author insets replace the UA's zeros, but its `margin: auto` is still there and shares out
        // what is left between left: 40px and right: 0 (and between top: 30px and bottom: 0).
        var (left, top, _, _) = ShowModalRect("dialog { width: 200px; height: 100px; left: 40px; top: 30px; }");

        Assert.Equal(413, left, 1);
        Assert.Equal(330, top, 1);
    }

    [Fact(Timeout = 600000)]
    public void ExplicitWidth_And_ExplicitHeight_Center_On_Both_Axes()
    {
        // Both axes definite → centred on both.
        var (left, top, width, height) = ShowModalRect("dialog { width: 300px; height: 120px; }", "one line");

        Assert.True(width >= 300, $"explicit 300px width plus chrome, got {width}"); // border box adds padding/border
        Assert.True(height >= 120, $"explicit 120px height plus chrome, got {height}");
        Assert.Equal((ViewportWidth - width) / 2, left, 1);
        Assert.Equal((ViewportHeight - height) / 2, top, 1);
    }

    [Fact(Timeout = 600000)]
    public void ExplicitWidth_ContentHeight_Centers_On_Both_Axes()
    {
        // Explicit width centres horizontally; the unspecified height gets the UA fit-content default,
        // shrink-wraps to content, and the block-axis post-pass centres it vertically too.
        var (left, top, width, height) = ShowModalRect("dialog { width: 300px; }", "one line");

        Assert.True(width >= 300, $"explicit 300px width plus chrome, got {width}");
        Assert.True(height < ViewportHeight, "content height should shrink-wrap, not fill the viewport");
        Assert.Equal((ViewportWidth - width) / 2, left, 1);
        Assert.Equal((ViewportHeight - height) / 2, top, 1);
    }
}
