using System.Reflection;
using Broiler.HtmlBridge.Dom.Features;

namespace Broiler.Cli.Tests;

/// <summary>
/// Guards the HtmlBridge complexity-reduction roadmap Phase 3 feature-module extraction of the SVG DOM
/// element interfaces (<see cref="SvgElementBinding"/>) — the <c>SVGAnimatedLength</c> stubs for the
/// dimensional presentation attributes, the <c>viewBox</c> <c>SVGAnimatedRect</c>, the
/// <c>SVGTextContentElement</c> text-metric methods, the <c>SVGSVGElement</c> animation timeline and the
/// SMIL animation-element no-ops. The lengths are read from the attributes; bounds and
/// text metrics come from the layout, through the one contract the module has, <c>ISvgGeometryHost</c>. Was the bridge's
/// <c>JsElementInterfacesCallback086Core</c>..<c>SetCurrentTime095Core</c>.
/// </summary>
public sealed class SvgElementBindingModuleTests
{
    [Fact(Timeout = 600000)]
    public void Svg_Feature_Module_Is_Internal_Static_With_One_Host_Contract()
    {
        var moduleType = typeof(SvgElementBinding);
        Assert.Equal("Broiler.HtmlBridge.Dom.Features", moduleType.Namespace);
        Assert.Equal("Broiler.HtmlBridge.Dom", moduleType.Assembly.GetName().Name);
        Assert.False(moduleType.IsPublic);
        Assert.True(moduleType.IsAbstract && moduleType.IsSealed); // C# static class

        var contract = Assert.Single(moduleType.Assembly.GetTypes()
            .Where(t => t.IsInterface && t.Namespace == "Broiler.HtmlBridge.Dom.Features"
                        && t.Name.StartsWith("ISvg", StringComparison.Ordinal)));
        Assert.Equal("ISvgGeometryHost", contract.Name);
    }

    [Fact(Timeout = 600000)]
    public void Svg_AnimatedLength_Reflects_Dimensional_Attribute()
    {
        var html = @"<!DOCTYPE html>
<html><body>
<div id=""result""></div>
<script>
var svgns = 'http://www.w3.org/2000/svg';
var rect = document.createElementNS(svgns, 'rect');
rect.setAttribute('width', '42');
rect.setAttribute('height', '17');
var r = [];
r.push(rect.width.baseVal.value === 42);
r.push(rect.width.animVal.value === 42);
r.push(rect.height.baseVal.value === 17);
r.push(rect.width.baseVal.SVG_LENGTHTYPE_NUMBER === 1);
document.getElementById('result').textContent = r.join(',');
</script>
</body></html>";

        var result = CaptureService.ExecuteScriptsWithDom(html, "file:///test.html");
        Assert.Contains(">true,true,true,true<", result);
    }

    [Fact(Timeout = 600000)]
    public void Svg_ViewBox_Parses_Into_AnimatedRect()
    {
        var html = @"<!DOCTYPE html>
<html><body>
<div id=""result""></div>
<script>
var svgns = 'http://www.w3.org/2000/svg';
var svg = document.createElementNS(svgns, 'svg');
svg.setAttribute('viewBox', '10 20 300 400');
var vb = svg.viewBox;
var r = [];
r.push(vb.baseVal.x === 10);
r.push(vb.baseVal.y === 20);
r.push(vb.baseVal.width === 300);
r.push(vb.animVal.height === 400);
document.getElementById('result').textContent = r.join(',');
</script>
</body></html>";

        var result = CaptureService.ExecuteScriptsWithDom(html, "file:///test.html");
        Assert.Contains(">true,true,true,true<", result);
    }

    [Fact(Timeout = 600000)]
    public void Svg_Text_Metrics_Measure_The_Text()
    {
        var html = @"<!DOCTYPE html>
<html><body>
<svg id=""svg"" width=""300"" height=""50""></svg>
<div id=""result""></div>
<script>
var svgns = 'http://www.w3.org/2000/svg';
var text = document.createElementNS(svgns, 'text');
text.setAttribute('font-size', '20');
text.textContent = 'abcde';           // 5 chars
document.getElementById('svg').appendChild(text);
var whole = text.getComputedTextLength();
var r = [];
r.push(text.getNumberOfChars() === 5);
r.push(whole > 0);
r.push(Math.abs(text.getSubStringLength(0, 5) - whole) < 0.01);
r.push(text.getSubStringLength(0, 2) > 0 && text.getSubStringLength(0, 2) < whole);
r.push(text.getStartPositionOfChar(0).x === 0);
r.push(Math.abs(text.getEndPositionOfChar(4).x - whole) < 0.01);
r.push(text.getRotationOfChar(0) === 0);
document.getElementById('result').textContent = r.join(',');
</script>
</body></html>";

        var result = CaptureService.ExecuteScriptsWithDom(html, "file:///test.html");
        Assert.Contains(">true,true,true,true,true,true,true<", result);
    }

    [Fact(Timeout = 600000)]
    public void Svg_CurrentTime_Round_Trips_Through_The_Timeline()
    {
        var html = @"<!DOCTYPE html>
<html><body>
<div id=""result""></div>
<script>
var svgns = 'http://www.w3.org/2000/svg';
var svg = document.createElementNS(svgns, 'svg');
var r = [];
r.push(svg.getCurrentTime() === 0);
svg.setCurrentTime(2.5);
r.push(svg.getCurrentTime() === 2.5);
document.getElementById('result').textContent = r.join(',');
</script>
</body></html>";

        var result = CaptureService.ExecuteScriptsWithDom(html, "file:///test.html");
        Assert.Contains(">true,true<", result);
    }
}
