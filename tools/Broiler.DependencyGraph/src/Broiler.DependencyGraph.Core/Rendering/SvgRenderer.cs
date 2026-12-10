using System.Diagnostics;
using System.Globalization;
using System.Security;
using System.Text;
using Broiler.DependencyGraph.Core.Analysis;
using Broiler.DependencyGraph.Core.Model;

namespace Broiler.DependencyGraph.Core.Rendering;

public sealed record SvgRenderResult
{
    public required string SvgContent { get; init; }
    public required string EngineUsed { get; init; }
    public string? Note { get; init; }
}

public static class SvgRenderer
{
    public static async Task<SvgRenderResult> RenderAsync(
        DependencyGraphDocument doc,
        RenderOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        options ??= new RenderOptions();

        if (options.SvgEngine is SvgEngine.Auto or SvgEngine.Graphviz)
        {
            var dotExe = FindGraphvizDot(options.GraphvizPath);
            if (dotExe is not null)
            {
                var dotContent = DotRenderer.Render(doc, options);
                var svg = await RunGraphvizAsync(dotExe, dotContent, cancellationToken);
                return new SvgRenderResult
                {
                    SvgContent = svg,
                    EngineUsed = $"graphviz ({dotExe})"
                };
            }

            if (options.SvgEngine == SvgEngine.Graphviz)
            {
                throw new InvalidOperationException(
                    "Graphviz 'dot' executable was not found on PATH or at --graphviz-path. " +
                    "Install Graphviz (https://graphviz.org/download/) or use --svg-engine builtin.");
            }
        }

        // Pure-.NET deterministic layered SVG fallback
        var builtinSvg = RenderBuiltinSvg(doc, options);
        return new SvgRenderResult
        {
            SvgContent = builtinSvg,
            EngineUsed = "builtin-layered-svg",
            Note = options.SvgEngine == SvgEngine.Auto
                ? "Graphviz 'dot' was not detected on PATH; generated deterministic vector SVG with the built-in layered layout engine."
                : null
        };
    }

    public static string? FindGraphvizDot(string? explicitPath = null)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath))
            return File.Exists(explicitPath) ? explicitPath : null;

        var exeName = OperatingSystem.IsWindows() ? "dot.exe" : "dot";
        var pathEnv = Environment.GetEnvironmentVariable("PATH");
        if (!string.IsNullOrEmpty(pathEnv))
        {
            foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = Path.Combine(dir.Trim(), exeName);
                if (File.Exists(candidate))
                    return candidate;
            }
        }

        if (OperatingSystem.IsWindows())
        {
            string[] common =
            [
                @"C:\Program Files\Graphviz\bin\dot.exe",
                @"C:\Program Files (x86)\Graphviz\bin\dot.exe"
            ];
            foreach (var c in common)
            {
                if (File.Exists(c)) return c;
            }
        }
        else
        {
            string[] common = ["/usr/bin/dot", "/usr/local/bin/dot", "/opt/homebrew/bin/dot"];
            foreach (var c in common)
            {
                if (File.Exists(c)) return c;
            }
        }

        return null;
    }

    private static async Task<string> RunGraphvizAsync(string dotExe, string dotContent, CancellationToken cancellationToken)
    {
        var psi = new ProcessStartInfo
        {
            FileName = dotExe,
            Arguments = "-Tsvg",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardInputEncoding = new UTF8Encoding(false),
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false)
        };

        using var proc = Process.Start(psi)
            ?? throw new InvalidOperationException($"Failed to start Graphviz process '{dotExe}'.");

        var writeTask = Task.Run(async () =>
        {
            await proc.StandardInput.WriteAsync(dotContent.AsMemory(), cancellationToken);
            proc.StandardInput.Close();
        }, cancellationToken);

        var stdoutTask = proc.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderrTask = proc.StandardError.ReadToEndAsync(cancellationToken);

        await Task.WhenAll(writeTask, stdoutTask, stderrTask);
        await proc.WaitForExitAsync(cancellationToken);

        if (proc.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"Graphviz 'dot -Tsvg' exited with code {proc.ExitCode}: {stderrTask.Result}");
        }

        return stdoutTask.Result;
    }

    private static string RenderBuiltinSvg(DependencyGraphDocument doc, RenderOptions options)
    {
        return options.Mode == RenderMode.Overview
            ? RenderBuiltinOverviewSvg(doc, options)
            : RenderBuiltinCompleteSvg(doc, options);
    }

    private static string RenderBuiltinOverviewSvg(DependencyGraphDocument doc, RenderOptions options)
    {
        var projects = doc.Nodes
            .Where(n => n.Kind == NodeKind.Project)
            .Where(n => options.IncludeTests || !n.IsTestProject)
            .Where(n => string.IsNullOrWhiteSpace(options.TargetFrameworkFilter) ||
                        n.TargetFrameworks.Contains(options.TargetFrameworkFilter, StringComparer.OrdinalIgnoreCase))
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .ToList();

        var allowedIds = new HashSet<string>(projects.Select(n => n.Id), StringComparer.Ordinal);
        var filteredEdges = doc.Edges
            .Where(e => e.Kind is DependencyKind.ProjectReference or DependencyKind.InternalPackageReference)
            .Where(e => options.IncludeConditionalInactive || e.ResolutionStatus != ResolutionStatus.ConditionalInactive)
            .Where(e => allowedIds.Contains(e.SourceId) && allowedIds.Contains(e.TargetId))
            .ToList();

        var submodulePaths = doc.Submodules.ToDictionary(s => s.RelativePath, s => s.Name, StringComparer.OrdinalIgnoreCase);
        var depth = Math.Max(1, options.GroupDepth);
        var (groups, aggEdges) = DependencyGraphScanner.BuildDirectoryGroupsAndOverview(projects, filteredEdges, submodulePaths, depth);

        var targetGroups = groups
            .Where(g => g.Depth == depth || (g.Depth < depth && g.DirectProjectCount > 0 && g.ChildGroupIds.Count == 0))
            .OrderBy(g => g.Path, StringComparer.Ordinal)
            .ToList();

        var groupIds = targetGroups.Select(g => g.Id).ToList();
        var groupById = targetGroups.ToDictionary(g => g.Id, g => g, StringComparer.Ordinal);
        var visibleEdges = aggEdges
            .Where(e => groupById.ContainsKey(e.SourceGroupId) && groupById.ContainsKey(e.TargetGroupId))
            .ToList();

        // Compute topological layers (consumers on left, foundational targets on right)
        var layers = ComputeLayers(groupIds, visibleEdges.Select(e => (e.SourceGroupId, e.TargetGroupId)));

        const double cardW = 210;
        const double cardH = 62;
        const double colGap = 120;
        const double rowGap = 24;
        const double padX = 48;
        const double headerH = 86;
        const double footerH = 66;

        // Order nodes within each layer using 2 barycenter passes to minimize crossings
        var orderedLayers = MinimizeCrossings(layers, visibleEdges.Select(e => (e.SourceGroupId, e.TargetGroupId)));

        var maxRows = orderedLayers.Count > 0 ? orderedLayers.Max(l => l.Count) : 1;
        var totalW = Math.Max(900, padX * 2 + orderedLayers.Count * cardW + Math.Max(0, orderedLayers.Count - 1) * colGap);
        var contentH = maxRows * cardH + Math.Max(0, maxRows - 1) * rowGap;
        var totalH = headerH + contentH + footerH + 40;

        var pos = new Dictionary<string, (double X, double Y)>(StringComparer.Ordinal);
        for (int col = 0; col < orderedLayers.Count; col++)
        {
            var layer = orderedLayers[col];
            var colH = layer.Count * cardH + Math.Max(0, layer.Count - 1) * rowGap;
            var startY = headerH + (contentH - colH) / 2.0;
            var x = padX + col * (cardW + colGap);
            for (int row = 0; row < layer.Count; row++)
            {
                var y = startY + row * (cardH + rowGap);
                pos[layer[row]] = (x, y);
            }
        }

        var sb = new StringBuilder(32 * 1024);
        var title = options.Title ?? $"{doc.Metadata.RepositoryName} — Dependency Overview";
        var subtitle = $"{targetGroups.Count} groups · {projects.Count} projects · {visibleEdges.Count} inter-group links ({filteredEdges.Count} internal edges)";

        AppendSvgHeader(sb, totalW, totalH, title, subtitle);

        // Edges layer
        sb.AppendLine("  <g id=\"edges\">");
        foreach (var e in visibleEdges)
        {
            var (sx, sy) = pos[e.SourceGroupId];
            var (tx, ty) = pos[e.TargetGroupId];

            var x1 = sx + cardW;
            var y1 = sy + cardH / 2.0;
            var x2 = tx;
            var y2 = ty + cardH / 2.0;

            bool isBackEdge = tx <= sx;
            string pathData;
            double labelX, labelY;
            if (!isBackEdge)
            {
                var dx = Math.Max(40, (x2 - x1) * 0.45);
                pathData = F($"M {x1:F1} {y1:F1} C {x1 + dx:F1} {y1:F1}, {x2 - dx:F1} {y2:F1}, {x2 - 4:F1} {y2:F1}");
                labelX = (x1 + x2) / 2.0;
                labelY = (y1 + y2) / 2.0 - 5;
            }
            else
            {
                // Arc cleanly over/under for same-column or reverse edges
                var midX = (sx + tx) / 2.0 + cardW / 2.0;
                var arcY = Math.Min(sy, ty) - 34;
                pathData = F($"M {sx + cardW * 0.5:F1} {sy:F1} Q {midX:F1} {arcY:F1}, {tx + cardW * 0.5:F1} {ty - 3:F1}");
                labelX = midX;
                labelY = arcY + 12;
            }

            string color, dash, marker;
            if (e.ProjectReferenceCount > 0 && e.InternalPackageReferenceCount > 0)
            {
                color = "#0f766e"; dash = ""; marker = "url(#arrow-mixed)";
            }
            else if (e.InternalPackageReferenceCount > 0)
            {
                color = "#7c3aed"; dash = " stroke-dasharray=\"6,4\""; marker = "url(#arrow-intpkg)";
            }
            else
            {
                color = "#2563eb"; dash = ""; marker = "url(#arrow-proj)";
            }

            var strokeW = Math.Min(3.8, 1.3 + Math.Log2(e.TotalCount + 1) * 0.55);
            var tooltip = $"{groupById[e.SourceGroupId].Path} -> {groupById[e.TargetGroupId].Path}: {e.TotalCount} deps ({e.ProjectReferenceCount} ProjectReference, {e.InternalPackageReferenceCount} InternalPackageReference)";

            sb.AppendLine($"    <path d=\"{pathData}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"{F($"{strokeW:F2}")}\" stroke-opacity=\"0.78\"{dash} marker-end=\"{marker}\"><title>{Esc(tooltip)}</title></path>");

            if (e.TotalCount > 1 || visibleEdges.Count <= 90)
            {
                var badgeText = e.TotalCount.ToString(CultureInfo.InvariantCulture);
                var bw = Math.Max(20, badgeText.Length * 7 + 10);
                sb.AppendLine($"    <rect x=\"{F($"{labelX - bw / 2.0:F1}")}\" y=\"{F($"{labelY - 9:F1}")}\" width=\"{F($"{bw:F1}")}\" height=\"16\" rx=\"8\" fill=\"#ffffff\" stroke=\"{color}\" stroke-width=\"1\"/>");
                sb.AppendLine($"    <text x=\"{F($"{labelX:F1}")}\" y=\"{F($"{labelY + 3:F1}")}\" text-anchor=\"middle\" font-size=\"9.5\" font-weight=\"600\" fill=\"{color}\">{badgeText}</text>");
            }
        }
        sb.AppendLine("  </g>");

        // Nodes layer
        sb.AppendLine("  <g id=\"nodes\">");
        foreach (var g in targetGroups)
        {
            var (x, y) = pos[g.Id];
            var fill = g.IsSubmodule ? "#eef2ff" : "#ecfdf5";
            var border = g.IsSubmodule ? "#4f46e5" : "#059669";
            var accent = g.IsSubmodule ? "#6366f1" : "#10b981";
            var displayName = Truncate(g.Path, 25);
            var meta = $"{g.ProjectCount} {(g.ProjectCount == 1 ? "project" : "projects")}" + (g.IsSubmodule ? " · submodule" : "");

            sb.AppendLine($"    <g transform=\"translate({F($"{x:F1}")},{F($"{y:F1}")})\">");
            sb.AppendLine($"      <title>{Esc(g.Path)} ({g.ProjectCount} projects){(g.IsSubmodule ? " [Git Submodule]" : "")}</title>");
            sb.AppendLine($"      <rect width=\"{F($"{cardW:F1}")}\" height=\"{F($"{cardH:F1}")}\" rx=\"10\" fill=\"{fill}\" stroke=\"{border}\" stroke-width=\"1.6\" filter=\"url(#card-shadow)\"/>");
            sb.AppendLine($"      <rect width=\"6\" height=\"{F($"{cardH:F1}")}\" rx=\"3\" fill=\"{accent}\"/>");
            sb.AppendLine($"      <text x=\"16\" y=\"27\" font-size=\"12.5\" font-weight=\"700\" fill=\"#0f172a\">{Esc(displayName)}</text>");
            sb.AppendLine($"      <text x=\"16\" y=\"46\" font-size=\"10.5\" fill=\"#475569\">{Esc(meta)}</text>");
            sb.AppendLine("    </g>");
        }
        sb.AppendLine("  </g>");

        // Legend footer
        var ly = totalH - 40;
        sb.AppendLine($"  <g id=\"legend\" transform=\"translate({F($"{padX:F1}")},{F($"{ly:F1}")})\">");
        sb.AppendLine("    <rect x=\"0\" y=\"-16\" width=\"760\" height=\"32\" rx=\"8\" fill=\"#f8fafc\" stroke=\"#e2e8f0\"/>");
        sb.AppendLine("    <rect x=\"14\" y=\"-6\" width=\"12\" height=\"12\" rx=\"3\" fill=\"#eef2ff\" stroke=\"#4f46e5\" stroke-width=\"1.5\"/>");
        sb.AppendLine("    <text x=\"32\" y=\"4\" font-size=\"11\" fill=\"#334155\">Git Submodule</text>");
        sb.AppendLine("    <rect x=\"134\" y=\"-6\" width=\"12\" height=\"12\" rx=\"3\" fill=\"#ecfdf5\" stroke=\"#059669\" stroke-width=\"1.5\"/>");
        sb.AppendLine("    <text x=\"152\" y=\"4\" font-size=\"11\" fill=\"#334155\">Directory Group</text>");
        sb.AppendLine("    <line x1=\"264\" y1=\"0\" x2=\"294\" y2=\"0\" stroke=\"#2563eb\" stroke-width=\"2\" marker-end=\"url(#arrow-proj)\"/>");
        sb.AppendLine("    <text x=\"302\" y=\"4\" font-size=\"11\" fill=\"#334155\">ProjectReference</text>");
        sb.AppendLine("    <line x1=\"416\" y1=\"0\" x2=\"446\" y2=\"0\" stroke=\"#7c3aed\" stroke-width=\"2\" stroke-dasharray=\"5,3\" marker-end=\"url(#arrow-intpkg)\"/>");
        sb.AppendLine("    <text x=\"454\" y=\"4\" font-size=\"11\" fill=\"#334155\">Internal NuGet</text>");
        sb.AppendLine("    <line x1=\"554\" y1=\"0\" x2=\"584\" y2=\"0\" stroke=\"#0f766e\" stroke-width=\"2\" marker-end=\"url(#arrow-mixed)\"/>");
        sb.AppendLine("    <text x=\"592\" y=\"4\" font-size=\"11\" fill=\"#334155\">Mixed (Proj + NuGet)</text>");
        sb.AppendLine("  </g>");
        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    private static string RenderBuiltinCompleteSvg(DependencyGraphDocument doc, RenderOptions options)
    {
        var includeExternal = options.EffectiveIncludeExternal;
        var projectNodes = doc.Nodes
            .Where(n => n.Kind == NodeKind.Project)
            .Where(n => options.IncludeTests || !n.IsTestProject)
            .Where(n => string.IsNullOrWhiteSpace(options.TargetFrameworkFilter) ||
                        n.TargetFrameworks.Contains(options.TargetFrameworkFilter, StringComparer.OrdinalIgnoreCase))
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .ToList();

        var allowedProjectIds = new HashSet<string>(projectNodes.Select(n => n.Id), StringComparer.Ordinal);
        var nonProjects = doc.Nodes.Where(n => n.Kind != NodeKind.Project).ToDictionary(n => n.Id, n => n, StringComparer.Ordinal);

        var edges = doc.Edges
            .Where(e => e.Kind != DependencyKind.PackageDependency)
            .Where(e => options.IncludeTransitive || e.IsDirect)
            .Where(e => options.IncludeConditionalInactive || e.ResolutionStatus != ResolutionStatus.ConditionalInactive)
            .Where(e =>
            {
                bool srcOk = allowedProjectIds.Contains(e.SourceId) ||
                             (nonProjects.TryGetValue(e.SourceId, out var sn) && (sn.Kind != NodeKind.ExternalPackage || includeExternal));
                bool dstOk = allowedProjectIds.Contains(e.TargetId) ||
                             (nonProjects.TryGetValue(e.TargetId, out var dn) && (dn.Kind != NodeKind.ExternalPackage || includeExternal));
                return srcOk && dstOk;
            })
            .ToList();

        var extraIds = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var e in edges)
        {
            if (nonProjects.ContainsKey(e.SourceId)) extraIds.Add(e.SourceId);
            if (nonProjects.ContainsKey(e.TargetId)) extraIds.Add(e.TargetId);
        }

        // Group projects by top-level directory group into cluster boxes
        var clusters = projectNodes
            .GroupBy(p => p.DirectoryGroup ?? "root", StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => (Name: g.Key, IsExternal: false, Nodes: g.OrderBy(p => p.Name, StringComparer.Ordinal).ToList()))
            .ToList();

        if (extraIds.Count > 0)
        {
            clusters.Add(("External & Special Nodes", true, extraIds.Select(id => nonProjects[id]).OrderBy(n => n.Name, StringComparer.Ordinal).ToList()));
        }

        // Pack clusters into a clean multi-column masonry layout
        const double nodeW = 195;
        const double nodeH = 34;
        const double nodeGapX = 12;
        const double nodeGapY = 10;
        const double clusterPad = 14;
        const double clusterHeader = 28;
        const double clusterGap = 28;
        const double padX = 40;
        const double headerH = 84;
        const int maxColsPerCluster = 3;

        var clusterRects = new List<(string Name, bool IsExternal, double X, double Y, double W, double H, List<GraphNode> Nodes)>();
        var nodePos = new Dictionary<string, (double X, double Y, double W, double H)>(StringComparer.Ordinal);

        int gridCols = Math.Max(1, Math.Min(4, (int)Math.Ceiling(Math.Sqrt(clusters.Count))));
        var colHeights = new double[gridCols];
        var colWidths = new double[gridCols];

        // Precompute cluster dimensions
        var clusterDims = clusters.Select(c =>
        {
            int innerCols = Math.Min(maxColsPerCluster, Math.Max(1, (int)Math.Ceiling(Math.Sqrt(c.Nodes.Count))));
            int innerRows = (int)Math.Ceiling(c.Nodes.Count / (double)innerCols);
            double w = clusterPad * 2 + innerCols * nodeW + Math.Max(0, innerCols - 1) * nodeGapX;
            double h = clusterHeader + clusterPad + innerRows * nodeH + Math.Max(0, innerRows - 1) * nodeGapY + clusterPad;
            return (Cluster: c, InnerCols: innerCols, W: w, H: h);
        }).ToList();

        // Assign each cluster to the shortest column (deterministic)
        var colAssignments = new List<int>(clusterDims.Count);
        foreach (var cd in clusterDims)
        {
            int bestCol = 0;
            for (int c = 1; c < gridCols; c++)
            {
                if (colHeights[c] < colHeights[bestCol])
                    bestCol = c;
            }
            colAssignments.Add(bestCol);
            colHeights[bestCol] += cd.H + clusterGap;
            colWidths[bestCol] = Math.Max(colWidths[bestCol], cd.W);
        }

        var colX = new double[gridCols];
        double runningX = padX;
        for (int c = 0; c < gridCols; c++)
        {
            colX[c] = runningX;
            runningX += colWidths[c] + clusterGap;
        }

        var colCurY = new double[gridCols];
        Array.Fill(colCurY, headerH);

        for (int i = 0; i < clusterDims.Count; i++)
        {
            var cd = clusterDims[i];
            int col = colAssignments[i];
            double cx = colX[col];
            double cy = colCurY[col];
            colCurY[col] += cd.H + clusterGap;

            clusterRects.Add((cd.Cluster.Name, cd.Cluster.IsExternal, cx, cy, cd.W, cd.H, cd.Cluster.Nodes));

            for (int idx = 0; idx < cd.Cluster.Nodes.Count; idx++)
            {
                int r = idx / cd.InnerCols;
                int c = idx % cd.InnerCols;
                double nx = cx + clusterPad + c * (nodeW + nodeGapX);
                double ny = cy + clusterHeader + clusterPad + r * (nodeH + nodeGapY);
                nodePos[cd.Cluster.Nodes[idx].Id] = (nx, ny, nodeW, nodeH);
            }
        }

        var totalW = Math.Max(900, runningX + padX - clusterGap);
        var totalH = Math.Max(400, (colCurY.Length > 0 ? colCurY.Max() : headerH + 200) + 56);

        var sb = new StringBuilder(128 * 1024);
        var title = options.Title ?? $"{doc.Metadata.RepositoryName} — Complete Dependency Graph";
        var subtitle = $"{projectNodes.Count} projects · {extraIds.Count} packages/special nodes · {edges.Count} edges";

        AppendSvgHeader(sb, totalW, totalH, title, subtitle);

        // Clusters background
        sb.AppendLine("  <g id=\"clusters\">");
        foreach (var cr in clusterRects)
        {
            var bg = cr.IsExternal ? "#f8fafc" : "#f1f5f9";
            var stroke = cr.IsExternal ? "#94a3b8" : "#cbd5e1";
            sb.AppendLine($"    <rect x=\"{F($"{cr.X:F1}")}\" y=\"{F($"{cr.Y:F1}")}\" width=\"{F($"{cr.W:F1}")}\" height=\"{F($"{cr.H:F1}")}\" rx=\"10\" fill=\"{bg}\" stroke=\"{stroke}\" stroke-width=\"1.2\"/>");
            sb.AppendLine($"    <text x=\"{F($"{cr.X + 12:F1}")}\" y=\"{F($"{cr.Y + 20:F1}")}\" font-size=\"12\" font-weight=\"700\" fill=\"#1e293b\">{Esc(cr.Name)} ({cr.Nodes.Count})</text>");
        }
        sb.AppendLine("  </g>");

        // Edges
        sb.AppendLine("  <g id=\"edges\">");
        foreach (var e in edges)
        {
            if (!nodePos.TryGetValue(e.SourceId, out var s) || !nodePos.TryGetValue(e.TargetId, out var t))
                continue;

            var x1 = s.X + s.W / 2.0;
            var y1 = s.Y + s.H / 2.0;
            var x2 = t.X + t.W / 2.0;
            var y2 = t.Y + t.H / 2.0;
            var cx = (x1 + x2) / 2.0;
            var cy = Math.Min(y1, y2) - 18;

            var (color, dash, opacity) = e.ResolutionStatus == ResolutionStatus.Unresolved
                ? ("#dc2626", " stroke-dasharray=\"3,3\"", "0.75")
                : e.ResolutionStatus == ResolutionStatus.ConditionalInactive
                    ? ("#0891b2", " stroke-dasharray=\"5,3\"", "0.55")
                    : e.Kind switch
                    {
                        DependencyKind.ProjectReference => ("#2563eb", "", "0.45"),
                        DependencyKind.InternalPackageReference => ("#7c3aed", " stroke-dasharray=\"5,3\"", "0.45"),
                        DependencyKind.ExternalPackageReference => ("#64748b", " stroke-dasharray=\"2,3\"", "0.30"),
                        _ => ("#d97706", " stroke-dasharray=\"3,3\"", "0.30")
                    };

            sb.AppendLine($"    <path d=\"{F($"M {x1:F1} {y1:F1} Q {cx:F1} {cy:F1}, {x2:F1} {y2:F1}")}\" fill=\"none\" stroke=\"{color}\" stroke-width=\"1.1\" stroke-opacity=\"{opacity}\"{dash}><title>{Esc($"{e.SourceId} -> {e.TargetId} ({e.Kind}, {e.ResolutionStatus})")}</title></path>");
        }
        sb.AppendLine("  </g>");

        // Nodes
        sb.AppendLine("  <g id=\"nodes\">");
        foreach (var cr in clusterRects)
        {
            foreach (var n in cr.Nodes)
            {
                var p = nodePos[n.Id];
                var (fill, border) = n.Kind switch
                {
                    NodeKind.ExternalPackage => ("#ffffff", "#64748b"),
                    NodeKind.InternalPackage => ("#fef3c7", "#d97706"),
                    NodeKind.UnresolvedProject => ("#fee2e2", "#dc2626"),
                    _ => n.ProjectKind switch
                    {
                        ProjectKind.Executable => ("#ecfdf5", "#10b981"),
                        ProjectKind.Web => ("#f0fdfa", "#0d9488"),
                        ProjectKind.Test => ("#fefce8", "#ca8a04"),
                        ProjectKind.Generator => ("#faf5ff", "#9333ea"),
                        _ => ("#eff6ff", "#3b82f6")
                    }
                };
                var rx = n.Kind == NodeKind.ExternalPackage ? "16" : "6";
                sb.AppendLine($"    <g transform=\"translate({F($"{p.X:F1}")},{F($"{p.Y:F1}")})\">");
                sb.AppendLine($"      <title>{Esc(n.Name)}{(n.RelativePath is not null ? $" ({Esc(n.RelativePath)})" : "")}</title>");
                sb.AppendLine($"      <rect width=\"{F($"{p.W:F1}")}\" height=\"{F($"{p.H:F1}")}\" rx=\"{rx}\" fill=\"{fill}\" stroke=\"{border}\" stroke-width=\"1.2\"/>");
                sb.AppendLine($"      <text x=\"9\" y=\"21\" font-size=\"10.5\" font-weight=\"600\" fill=\"#0f172a\">{Esc(Truncate(n.Name, 26))}</text>");
                sb.AppendLine("    </g>");
            }
        }
        sb.AppendLine("  </g>");
        sb.AppendLine("</svg>");
        return sb.ToString();
    }

    private static void AppendSvgHeader(StringBuilder sb, double width, double height, string title, string subtitle)
    {
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine($"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{F($"{width:F0}")}\" height=\"{F($"{height:F0}")}\" viewBox=\"0 0 {F($"{width:F0}")} {F($"{height:F0}")}\" style=\"background:#ffffff;font-family:'Segoe UI',Helvetica,Arial,sans-serif;\">");
        sb.AppendLine("  <defs>");
        sb.AppendLine("    <filter id=\"card-shadow\" x=\"-4%\" y=\"-6%\" width=\"108%\" height=\"118%\">");
        sb.AppendLine("      <feDropShadow dx=\"0\" dy=\"1.5\" stdDeviation=\"2\" flood-color=\"#0f172a\" flood-opacity=\"0.08\"/>");
        sb.AppendLine("    </filter>");
        sb.AppendLine("    <marker id=\"arrow-proj\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto-start-reverse\"><path d=\"M 0 1.5 L 10 5 L 0 8.5 z\" fill=\"#2563eb\"/></marker>");
        sb.AppendLine("    <marker id=\"arrow-intpkg\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto-start-reverse\"><path d=\"M 0 1.5 L 10 5 L 0 8.5 z\" fill=\"#7c3aed\"/></marker>");
        sb.AppendLine("    <marker id=\"arrow-mixed\" viewBox=\"0 0 10 10\" refX=\"9\" refY=\"5\" markerWidth=\"7\" markerHeight=\"7\" orient=\"auto-start-reverse\"><path d=\"M 0 1.5 L 10 5 L 0 8.5 z\" fill=\"#0f766e\"/></marker>");
        sb.AppendLine("  </defs>");
        sb.AppendLine($"  <rect width=\"100%\" height=\"100%\" fill=\"#ffffff\"/>");
        sb.AppendLine($"  <text x=\"48\" y=\"36\" font-size=\"20\" font-weight=\"700\" fill=\"#0f172a\">{Esc(title)}</text>");
        sb.AppendLine($"  <text x=\"48\" y=\"58\" font-size=\"12\" fill=\"#64748b\">{Esc(subtitle)}</text>");
    }

    private static List<List<string>> ComputeLayers(
        IReadOnlyList<string> nodeIds,
        IEnumerable<(string Src, string Dst)> edges)
    {
        if (nodeIds.Count == 0)
            return [];

        var outAdj = nodeIds.ToDictionary(n => n, _ => new List<string>(), StringComparer.Ordinal);
        var inDeg = nodeIds.ToDictionary(n => n, _ => 0, StringComparer.Ordinal);

        foreach (var (src, dst) in edges)
        {
            if (src == dst || !outAdj.ContainsKey(src) || !outAdj.ContainsKey(dst))
                continue;
            outAdj[src].Add(dst);
            inDeg[dst]++;
        }

        var rank = nodeIds.ToDictionary(n => n, _ => 0, StringComparer.Ordinal);
        var queue = new Queue<string>(nodeIds.Where(n => inDeg[n] == 0).OrderBy(n => n, StringComparer.Ordinal));
        var visited = new HashSet<string>(StringComparer.Ordinal);

        while (visited.Count < nodeIds.Count)
        {
            if (queue.Count == 0)
            {
                // Break cycles deterministically by picking unvisited node with lowest remaining in-degree
                var next = nodeIds
                    .Where(n => !visited.Contains(n))
                    .OrderBy(n => inDeg[n])
                    .ThenBy(n => n, StringComparer.Ordinal)
                    .First();
                queue.Enqueue(next);
            }

            var u = queue.Dequeue();
            if (!visited.Add(u))
                continue;

            foreach (var v in outAdj[u])
            {
                if (!visited.Contains(v))
                {
                    rank[v] = Math.Max(rank[v], rank[u] + 1);
                    inDeg[v]--;
                    if (inDeg[v] <= 0)
                        queue.Enqueue(v);
                }
            }
        }

        int maxRank = rank.Values.Max();
        var layers = Enumerable.Range(0, maxRank + 1).Select(_ => new List<string>()).ToList();
        foreach (var n in nodeIds.OrderBy(n => n, StringComparer.Ordinal))
            layers[rank[n]].Add(n);

        return layers.Where(l => l.Count > 0).ToList();
    }

    private static List<List<string>> MinimizeCrossings(
        List<List<string>> layers,
        IEnumerable<(string Src, string Dst)> edges)
    {
        if (layers.Count <= 1)
            return layers;

        var edgeList = edges.ToList();
        var inMap = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var outMap = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (s, d) in edgeList)
        {
            if (!outMap.TryGetValue(s, out var ol)) { ol = []; outMap[s] = ol; }
            ol.Add(d);
            if (!inMap.TryGetValue(d, out var il)) { il = []; inMap[d] = il; }
            il.Add(s);
        }

        for (int pass = 0; pass < 3; pass++)
        {
            // Left-to-right barycenter sweep
            for (int col = 1; col < layers.Count; col++)
            {
                var prevPos = layers[col - 1].Select((id, idx) => (id, idx)).ToDictionary(x => x.id, x => (double)x.idx, StringComparer.Ordinal);
                layers[col] = layers[col]
                    .OrderBy(id =>
                    {
                        if (!inMap.TryGetValue(id, out var preds)) return double.MaxValue;
                        var coords = preds.Where(prevPos.ContainsKey).Select(p => prevPos[p]).ToList();
                        return coords.Count > 0 ? coords.Average() : double.MaxValue;
                    })
                    .ThenBy(id => id, StringComparer.Ordinal)
                    .ToList();
            }

            // Right-to-left barycenter sweep
            for (int col = layers.Count - 2; col >= 0; col--)
            {
                var nextPos = layers[col + 1].Select((id, idx) => (id, idx)).ToDictionary(x => x.id, x => (double)x.idx, StringComparer.Ordinal);
                layers[col] = layers[col]
                    .OrderBy(id =>
                    {
                        if (!outMap.TryGetValue(id, out var succs)) return double.MaxValue;
                        var coords = succs.Where(nextPos.ContainsKey).Select(p => nextPos[p]).ToList();
                        return coords.Count > 0 ? coords.Average() : double.MaxValue;
                    })
                    .ThenBy(id => id, StringComparer.Ordinal)
                    .ToList();
            }
        }

        return layers;
    }

    private static string Esc(string text) => SecurityElement.Escape(text) ?? string.Empty;

    private static string Truncate(string s, int max)
        => s.Length <= max ? s : s[..(max - 1)] + "…";

    private static string F(FormattableString s)
        => s.ToString(CultureInfo.InvariantCulture);
}
