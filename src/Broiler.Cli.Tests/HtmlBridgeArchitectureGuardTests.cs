using System.Reflection;

namespace Broiler.Cli.Tests;

/// <summary>
/// P0.2 (HtmlBridge complexity-reduction roadmap, Phase 0): lock the dependency rules
/// from the roadmap so a later extraction cannot quietly point a canonical engine at
/// the browser adapter, or the adapter at the wrong layer.
///
/// Phase 0 exit criterion: "No canonical project references a bridge or JavaScript
/// assembly." The forward-looking rules (e.g. the bridge dropping Broiler.HTML.Image)
/// land in later phases; where a rule is not yet satisfied it is pinned here as an
/// explicit baseline tripwire rather than asserted prematurely.
/// </summary>
public class HtmlBridgeArchitectureGuardTests
{
    // The canonical DOM/CSS/Layout engines. None of these may reference the browser
    // adapter or a JavaScript engine — they must stay reusable outside a browser host.
    public static IEnumerable<object[]> CanonicalAssemblies =>
    [
        ["Broiler.Dom"],
        ["Broiler.CSS"],
        ["Broiler.CSS.Dom"],
        ["Broiler.Dom.Html"],
        ["Broiler.Layout"],
    ];

    [Theory]
    [MemberData(nameof(CanonicalAssemblies))]
    public void Canonical_Assembly_Does_Not_Reference_Bridge_Or_JavaScript(string assemblyName)
    {
        var forbidden = ReferencedBroilerAssemblies(assemblyName)
            .Where(static name =>
                name.StartsWith("Broiler.HtmlBridge", StringComparison.Ordinal) ||
                name.StartsWith("Broiler.JavaScript", StringComparison.Ordinal))
            .OrderBy(static name => name, StringComparer.Ordinal)
            .ToArray();

        Assert.Empty(forbidden);
    }

    // The canonical kernel Broiler.Dom is dependency-free (no other Broiler assemblies).
    [Fact(Timeout = 600000)]
    public void Broiler_Dom_Kernel_Has_No_Broiler_Dependencies()
    {
        Assert.Empty(ReferencedBroilerAssemblies("Broiler.Dom"));
    }

    // Broiler.Dom.Html is the canonical HTML parser/serializer; it must depend only on
    // the canonical DOM kernel.
    [Fact(Timeout = 600000)]
    public void Broiler_Dom_Html_Depends_Only_On_Canonical_Dom()
    {
        Assert.Equal(["Broiler.Dom"], ReferencedBroilerAssemblies("Broiler.Dom.Html"));
    }

    // The bridge legitimately depends on the canonical DOM/CSS engines. This pins that
    // the canonical set is present so a future refactor cannot accidentally sever the
    // adapter from the shared engines and reintroduce a private DOM/CSS.
    [Fact(Timeout = 600000)]
    public void Bridge_Dom_Builds_On_The_Canonical_Dom_And_Css_Engines()
    {
        var references = ReferencedBroilerAssemblies("Broiler.HtmlBridge.Dom");

        Assert.Contains("Broiler.Dom", references);
        Assert.Contains("Broiler.CSS", references);
        Assert.Contains("Broiler.CSS.Dom", references);
    }

    // roadmap Phase 1 (project-graph repair), exit criterion:
    // "Broiler.HtmlBridge.Dom no longer references Broiler.HTML.Image." The geometry path
    // now runs through the neutral ILayoutView contract, so no project in the bridge Dom's
    // transitive project graph may reach the image-rendering stack. Walk the csproj graph
    // (not just emitted assembly metadata, which never listed Image directly) to lock it.
    [Fact(Timeout = 600000)]
    public void Bridge_Dom_Project_Graph_Does_Not_Reach_Html_Image()
    {
        var reachable = TransitiveProjectReferences("Broiler.HtmlBridge.Dom");
        Assert.Contains("Broiler.HtmlBridge.Core", reachable);
        Assert.DoesNotContain(reachable, static name => name.StartsWith("Broiler.HTML", StringComparison.Ordinal));
    }

    // (The former Bridge_Rendering_Project_Graph_Does_Not_Reach_Html_Image guard was removed with the
    // Broiler.HtmlBridge.Rendering project itself: Phase 6 / Phase 8 F1 (P8.9) dissolved that assembly into
    // Broiler.HtmlBridge.Dom, so Bridge_Dom_Project_Graph_Does_Not_Reach_Html_Image above now covers the
    // whole bridge Dom graph — including the former Rendering sources — in one check.)

    // The narrow layout read-model contract the bridge depends on lives in the canonical
    // Broiler.Layout, not in a bridge or renderer assembly.
    [Fact(Timeout = 600000)]
    public void Layout_Owns_The_LayoutView_Contract()
    {
        Assert.Equal("Broiler.Layout", typeof(Broiler.Layout.ILayoutView).Assembly.GetName().Name);
        Assert.True(typeof(Broiler.Layout.ILayoutView).IsAssignableFrom(
            typeof(Broiler.Headless.HeadlessLayoutView)));
    }

    // roadmap Phase 1 (project-graph repair), exit criterion: "One Broiler.Dom assembly node
    // and one Graphics implementation in a solution build." A specialized solution may omit a
    // kernel it does not consume, but it must never list the same canonical kernel more than once.
    [Theory]
    [InlineData("Broiler.Dom.csproj")]
    [InlineData("Broiler.Graphics.csproj")]
    public void Solutions_Do_Not_Duplicate_Canonical_Kernel_Nodes(string projectFileName)
    {
        var solutionPaths = Directory.GetFiles(
            FindRepositoryRoot(),
            "Broiler.*.slnx",
            SearchOption.TopDirectoryOnly);
        Assert.NotEmpty(solutionPaths);

        var pattern = new System.Text.RegularExpressions.Regex(
            "Path=\"[^\"]*/" + System.Text.RegularExpressions.Regex.Escape(projectFileName) + "\"");
        foreach (var solutionPath in solutionPaths)
        {
            var count = pattern.Matches(File.ReadAllText(solutionPath)).Count;
            Assert.True(
                count <= 1,
                $"{Path.GetFileName(solutionPath)} contains {count} nodes for {projectFileName}.");
        }
    }

    // Set of Broiler assembly names reachable through the csproj <ProjectReference> graph
    // rooted at the given project, with the packages those projects name. Literal relative Includes are resolved; MSBuild
    // property-based Includes are skipped rather than MSBuild-evaluated.
    private static HashSet<string> TransitiveProjectReferences(string rootProjectName)
    {
        var repositoryRoot = FindRepositoryRoot();
        var start = FindProjectFile(repositoryRoot, rootProjectName)
            ?? throw new FileNotFoundException($"Could not locate {rootProjectName}.csproj");

        var result = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var queue = new Queue<string>();
        queue.Enqueue(start);
        visited.Add(start);

        var includePattern = new System.Text.RegularExpressions.Regex(
            "<(Project|Package)Reference\\s+Include=\"([^\"]+)\"", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        while (queue.Count > 0)
        {
            var projectFile = queue.Dequeue();
            var directory = Path.GetDirectoryName(projectFile)!;
            foreach (System.Text.RegularExpressions.Match match in includePattern.Matches(File.ReadAllText(projectFile)))
            {
                var include = match.Groups[2].Value;
                if (match.Groups[1].Value.Equals("Package", StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(include); // another component, which is as far as this repository's graph goes
                    continue;
                }

                if (include.Contains('$', StringComparison.Ordinal))
                    continue; // property-based path (Dom/Graphics kernel) — never reaches the image stack

                var normalized = include.Replace('\\', Path.DirectorySeparatorChar);
                var fullPath = Path.GetFullPath(Path.Combine(directory, normalized));
                if (!File.Exists(fullPath) || !visited.Add(fullPath))
                    continue;

                result.Add(Path.GetFileNameWithoutExtension(fullPath));
                queue.Enqueue(fullPath);
            }
        }

        return result;
    }

    private static string? FindProjectFile(string repositoryRoot, string projectName)
    {
        var candidate = Path.Combine(repositoryRoot, "Broiler.HtmlBridge", "src", projectName, projectName + ".csproj");
        return File.Exists(candidate) ? candidate : null;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, ".gitmodules")) &&
                File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
                return directory.FullName;

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate repository root containing .gitmodules and Directory.Build.props.");
    }

    private static string[] ReferencedBroilerAssemblies(string assemblyName) =>
        Assembly.Load(new AssemblyName(assemblyName))
            .GetReferencedAssemblies()
            .Select(static reference => reference.Name)
            .Where(static name => name?.StartsWith("Broiler.", StringComparison.Ordinal) == true)
            .Select(static name => name!)
            .Distinct()
            .OrderBy(static name => name, StringComparer.Ordinal)
            .ToArray();

    // Roadmap Phase 3 exit criterion: "No production source file exceeds 750 lines without a
    // documented exemption." This guard enforces that for the HtmlBridge assemblies (the god-object
    // focus of Phase 3): a NEW oversized file fails the test, forcing the work into a smaller module
    // (the P3.x feature-module pattern) rather than another giant partial. The exemptions below are
    // the pre-existing debt the decomposition is chipping away at — each is a file to SHRINK, not a
    // ceiling to grow into; when one drops to 750 lines its entry should be removed. Raising the
    // limit or adding an exemption is a deliberate, reviewed act, not the default.
    private const int MaxProductionFileLines = 750;

    // Documented Phase-3 debt: only explicitly listed files may exceed the limit. The guard remains
    // a ratchet for every other source file and also fails once an exemption becomes stale.
    private static readonly HashSet<string> OversizedFileExemptions = new(StringComparer.Ordinal)
    {
        // Phase 0 debt: render projection is now isolated, but the view-transition feature module
        // still contains separable capture, pseudo-tree, and timing clusters. Keep this single
        // explicit exemption until that mechanical split lands; all other files remain ratcheted.
        "src/Broiler.HtmlBridge.Dom/DomBridge.ViewTransition.cs",

        // LayoutMetrics.cs de-listed 2026-07-17: the last and largest debt file (2343 lines) was split
        // into four cohesive sibling partials — SVG geometry/text + element zoom/transform
        // (LayoutMetrics.SvgAndZoom.cs), the scrollIntoView / scroll-offset / visual-viewport /
        // scrollability surface (LayoutMetrics.Scrolling.cs), scroll-container / fixed-position /
        // scroll-offset geometry (LayoutMetrics.ScrollGeometry.cs), and CSS length/math + font/line-height
        // resolution (LayoutMetrics.CssLength.cs) — leaving the core box-metric accessors and the
        // shared-geometry cache behind and dropping it from 2343 to 676 lines. Exemption set now empty.
        // JsFunctionCallbacks/JsObjects.cs de-listed 2026-07-17: six feature modules
        // (P3.40–P3.45: CharacterData, node accessors, element attributes, node relationships,
        // Element selectors, element traversal) plus the EventTarget slice (P3.46: addEventListener/
        // removeEventListener/dispatchEvent/click/focus/blur) dropped it from 1599 to 727.
        // DomBridge/JsObjects.cs de-listed 2026-07-17: the three non-element node JS-wrapper
        // populators (PopulateCharacterDataJSObject, PopulateDocumentTypeJSObject,
        // PopulateDocumentFragmentJSObject) were split into DomBridge/JsObjects.NonElementNodes.cs,
        // leaving the element-wrapper ToJSObject dispatcher behind and dropping it from 1286 to 708.
        // JsFunctionCallbacks/Registration.cs de-listed 2026-07-17: nine feature modules
        // (P3.19–P3.27: console, crypto, sendBeacon, matchMedia, timers, write/writeln, node
        // factories, element queries, live collections, node mutation) dropped it from 1184 to 684.
        // SubDocuments.cs de-listed 2026-07-17: two cohesive clusters were split out — the generic
        // HTML-fragment DOM-mutation helpers (RemoveElementsRecursive, NormalizeNode, RemoveChildAt,
        // insertAdjacent/innerHTML/outerHTML builders) into DomBridge/HtmlFragmentMutation.cs, and
        // XML/XHTML sub-document construction plus sub-document script execution
        // (BuildSubDocumentFromXml, BuildDomElementFromXElement, ExecuteSubDocumentScripts) into
        // DomBridge/SubDocuments.XmlAndScripts.cs — dropping it from 1152 to 694 lines.
        // DomBridge.cs de-listed 2026-07-17: two cohesive behaviour clusters were split out of the
        // facade into sibling partials — the window-load lifecycle / window-event dispatch
        // (FireWindowLoadEvent, DispatchWindowEvent, BuildWindowFramesArray/CollectWindowFrames) into
        // DomBridge.WindowLoad.cs, and initial HTML/doctype/inline-style parsing (ParseHtml,
        // ParseStyle, IsAcceptableInlineValue, DocTypePattern) into DomBridge.HtmlParsing.cs —
        // dropping the facade from 1013 to 682 lines (within the 500-800 facade target).
        // DomBridge.Serialization.cs de-listed 2026-07-17: its cohesive SVG zoom-serialization
        // attribute-scaling cluster (ApplyZoomSerializationSvgAttributes and the ScaleSvg* / SVG
        // font-relative-unit resolution helpers, the SVG unit sets, and the three [GeneratedRegex]
        // point/path/font-shorthand patterns) was split into the sibling partial
        // DomBridge.Serialization.SvgZoom.cs, dropping it from 951 to 668 lines.
        // Utilities.cs de-listed 2026-07-17: its cohesive DOM name-validation / DOMException /
        // JS-constructor-globals cluster (ThrowDOMException, ValidateElementName/QualifiedName,
        // RegisterDOMException/Node/SVGLength, and the two XML-name regex patterns) was split into
        // the sibling partial Utilities.NameValidation.cs, dropping it from 894 to 626 lines.
        // AnimationResolver.cs de-listed 2026-07-17: its CSS timing-function/easing cluster was
        // split into the sibling partial AnimationResolver.Timing.cs, dropping it to 644 lines.
    };

    [Fact(Timeout = 600000)]
    public void No_New_HtmlBridge_Production_File_Exceeds_The_Line_Limit()
    {
        var root = FindRepositoryRoot();
        // Broiler.HtmlBridge.Rendering was dissolved into Dom (Phase 6 / Phase 8 F1, P8.9), so the bridge is
        // now the three code assemblies Core/Dom/Scripting.
        string[] bridgeDirs =
        [
            "src/Broiler.HtmlBridge.Core", "src/Broiler.HtmlBridge.Dom",
            "src/Broiler.HtmlBridge.Scripting",
        ];

        var offenders = new List<string>();
        var staleExemptions = new List<string>();

        foreach (var dir in bridgeDirs)
        {
            var full = Path.Combine(root, dir);
            if (!Directory.Exists(full))
                continue;

            foreach (var file in Directory.EnumerateFiles(full, "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                    || file.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                    continue;

                var rel = Path.GetRelativePath(root, file).Replace('\\', '/');
                var lines = File.ReadAllLines(file).Length;
                bool exempt = OversizedFileExemptions.Contains(rel);

                if (lines > MaxProductionFileLines && !exempt)
                    offenders.Add($"{rel} ({lines} lines)");
                else if (lines <= MaxProductionFileLines && exempt)
                    staleExemptions.Add(rel);
            }
        }

        Assert.True(offenders.Count == 0,
            $"New/grown HtmlBridge source files exceed {MaxProductionFileLines} lines (roadmap Phase 3: split "
            + "into a feature module rather than growing the god object):\n  " + string.Join("\n  ", offenders));

        // A file that has been reduced under the limit should be taken off the debt list so the ratchet
        // keeps closing — surface it rather than silently allow it to grow back.
        Assert.True(staleExemptions.Count == 0,
            "These files no longer exceed the limit; remove them from OversizedFileExemptions:\n  "
            + string.Join("\n  ", staleExemptions));
    }
}
