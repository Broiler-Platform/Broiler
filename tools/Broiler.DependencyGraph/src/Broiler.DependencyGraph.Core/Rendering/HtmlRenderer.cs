using System.Reflection;
using System.Security;
using Broiler.DependencyGraph.Core.Model;

namespace Broiler.DependencyGraph.Core.Rendering;

public static class HtmlRenderer
{
    private const string HtmlResource = "Broiler.DependencyGraph.Core.Rendering.Assets.viewer.html";
    private const string CssResource = "Broiler.DependencyGraph.Core.Rendering.Assets.viewer.css";
    private const string JsResource = "Broiler.DependencyGraph.Core.Rendering.Assets.viewer.js";

    public static string Render(DependencyGraphDocument doc, RenderOptions? options = null)
    {
        options ??= new RenderOptions();
        var title = options.Title ?? $"{doc.Metadata.RepositoryName} — .NET Dependency Graph";

        var htmlTemplate = ReadResource(HtmlResource);
        var css = ReadResource(CssResource);
        var js = ReadResource(JsResource);

        // Compact deterministic JSON embedded safely inside <script type="application/json">
        var json = GraphSerializer.Serialize(doc, indented: false)
            .Replace("</script>", "<\\/script>", StringComparison.OrdinalIgnoreCase)
            .Replace("<!--", "<\\!--", StringComparison.Ordinal);

        return htmlTemplate
            .Replace("{{TITLE}}", SecurityElement.Escape(title) ?? title, StringComparison.Ordinal)
            .Replace("{{CSS}}", css, StringComparison.Ordinal)
            .Replace("{{JS}}", js, StringComparison.Ordinal)
            .Replace("{{GRAPH_JSON}}", json, StringComparison.Ordinal);
    }

    private static string ReadResource(string name)
    {
        var asm = Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Embedded resource '{name}' not found.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
