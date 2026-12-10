using System.Xml.Linq;
using Broiler.DependencyGraph.Cli;
using Broiler.DependencyGraph.Core.Analysis;
using Broiler.DependencyGraph.Core.Discovery;
using Broiler.DependencyGraph.Core.Model;
using Broiler.DependencyGraph.Core.Rendering;

namespace Broiler.DependencyGraph.Tests;

public sealed class RendererAndCliTests
{
    public RendererAndCliTests()
    {
        MsBuildEnvironment.EnsureRegistered();
    }

    [Fact]
    public async Task AllRenderers_ProduceValidDeterministicOutputs()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile("ModuleA/Core/Core.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <IsPackable>true</IsPackable>
                <PackageId>ModuleA.Core</PackageId>
              </PropertyGroup>
            </Project>
            """);
        repo.WriteFile("ModuleB/App/App.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="ModuleA.Core" Version="1.0.0" />
                <PackageReference Include="Humanizer" Version="2.14.1" />
              </ItemGroup>
            </Project>
            """);

        var scanner = new DependencyGraphScanner();
        var doc = await scanner.ScanAsync(new ScanOptions { RepositoryPath = repo.Root });

        // Complete DOT (verify invariant decimal formatting even under comma-decimal culture)
        var prevCulture = System.Globalization.CultureInfo.CurrentCulture;
        string dotComplete, dotOverview;
        try
        {
            System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            dotComplete = DotRenderer.Render(doc, new RenderOptions { Mode = RenderMode.Complete });
            dotOverview = DotRenderer.Render(doc, new RenderOptions { Mode = RenderMode.Overview });
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = prevCulture;
        }

        Assert.Contains("digraph Dependencies", dotComplete);
        Assert.Contains("cluster_ModuleA", dotComplete);
        Assert.Contains("cluster_ModuleB", dotComplete);
        Assert.Contains("cluster_external_packages", dotComplete);
        Assert.DoesNotContain("penwidth=1,", dotComplete);
        Assert.DoesNotContain("\\\\n", dotComplete);
        Assert.Equal(dotComplete, DotRenderer.Render(doc, new RenderOptions { Mode = RenderMode.Complete }));

        // Overview DOT
        Assert.Contains("digraph DependencyOverview", dotOverview);
        Assert.Contains("group_ModuleB", dotOverview);
        Assert.Contains("group_ModuleA", dotOverview);
        Assert.DoesNotContain("penwidth=1,", dotOverview);
        Assert.DoesNotContain("\\\\n", dotOverview);

        // Builtin SVG (valid XML)
        var svgOverview = await SvgRenderer.RenderAsync(doc, new RenderOptions { Mode = RenderMode.Overview, SvgEngine = SvgEngine.Builtin });
        var svgDoc = XDocument.Parse(svgOverview.SvgContent);
        Assert.Equal("svg", svgDoc.Root?.Name.LocalName);

        var svgComplete = await SvgRenderer.RenderAsync(doc, new RenderOptions { Mode = RenderMode.Complete, SvgEngine = SvgEngine.Builtin });
        Assert.Equal("svg", XDocument.Parse(svgComplete.SvgContent).Root?.Name.LocalName);

        // Interactive HTML (self-contained, no external script/stylesheet links)
        var html = HtmlRenderer.Render(doc);
        Assert.Contains("<!DOCTYPE html>", html);
        Assert.Contains("id=\"depgraph-data\"", html);
        Assert.Contains("ModuleA.Core", html);
        Assert.DoesNotContain("<script src=", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<link rel=\"stylesheet\" href=", html, StringComparison.OrdinalIgnoreCase);

        // Markdown summary
        var summary = SummaryRenderer.RenderMarkdown(doc);
        Assert.Contains("# Dependency Graph Summary", summary);
        Assert.Contains("ModuleA.Core", summary);
        Assert.Contains("MISSING_RESTORE_METADATA", summary);
    }

    [Fact]
    public async Task Cli_ScanAndRenderEndToEnd_WorksAndHandlesErrors()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile("src/Lib/Lib.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            </Project>
            """);

        var outDir = Path.Combine(repo.Root, "out");
        var graphJson = Path.Combine(outDir, "graph.json");
        var htmlOut = Path.Combine(outDir, "deps.html");
        var dotOut = Path.Combine(outDir, "deps.dot");
        var svgOut = Path.Combine(outDir, "deps.svg");
        var mdOut = Path.Combine(outDir, "summary.md");

        var stdout = new StringWriter();
        var stderr = new StringWriter();

        Assert.Equal(0, await CliRunner.RunAsync(["scan", repo.Root, "--output", graphJson, "--exclude", "out"], stdout, stderr));
        Assert.True(File.Exists(graphJson));

        Assert.Equal(0, await CliRunner.RunAsync(["render", graphJson, "--format", "html", "--output", htmlOut], stdout, stderr));
        Assert.True(File.Exists(htmlOut));

        Assert.Equal(0, await CliRunner.RunAsync(["render", graphJson, "--format", "dot", "--mode", "overview", "--output", dotOut], stdout, stderr));
        Assert.True(File.Exists(dotOut));

        Assert.Equal(0, await CliRunner.RunAsync(["render", graphJson, "--format", "svg", "--svg-engine", "builtin", "--output", svgOut], stdout, stderr));
        Assert.True(File.Exists(svgOut));

        Assert.Equal(0, await CliRunner.RunAsync(["summary", graphJson, "--output", mdOut], stdout, stderr));
        Assert.True(File.Exists(mdOut));

        // Invalid args return exit code 2
        Assert.Equal(2, await CliRunner.RunAsync(["unknown-cmd"], stdout, stderr));
    }
}
