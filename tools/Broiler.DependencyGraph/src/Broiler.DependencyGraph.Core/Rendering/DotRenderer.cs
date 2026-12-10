using System.Globalization;
using System.Text;
using Broiler.DependencyGraph.Core.Analysis;
using Broiler.DependencyGraph.Core.Model;

namespace Broiler.DependencyGraph.Core.Rendering;

public static class DotRenderer
{
    public static string Render(DependencyGraphDocument doc, RenderOptions? options = null)
    {
        options ??= new RenderOptions();
        return options.Mode == RenderMode.Overview
            ? RenderOverview(doc, options)
            : RenderComplete(doc, options);
    }

    private static string RenderOverview(DependencyGraphDocument doc, RenderOptions options)
    {
        var filteredNodes = FilterProjectNodes(doc, options);
        var filteredNodeIds = new HashSet<string>(filteredNodes.Select(n => n.Id), StringComparer.Ordinal);
        var filteredEdges = FilterEdges(doc, options, filteredNodeIds, allowExternal: false);

        var submodulePaths = doc.Submodules.ToDictionary(s => s.RelativePath, s => s.Name, StringComparer.OrdinalIgnoreCase);
        var (groups, aggEdges) = DependencyGraphScanner.BuildDirectoryGroupsAndOverview(
            filteredNodes,
            filteredEdges,
            submodulePaths,
            Math.Max(1, options.GroupDepth));

        var targetGroups = groups
            .Where(g => g.Depth == Math.Max(1, options.GroupDepth) ||
                        (g.Depth < Math.Max(1, options.GroupDepth) && g.DirectProjectCount > 0 && g.ChildGroupIds.Count == 0))
            .OrderBy(g => g.Path, StringComparer.Ordinal)
            .ToList();

        var targetGroupIds = new HashSet<string>(targetGroups.Select(g => g.Id), StringComparer.Ordinal);
        var visibleAggEdges = aggEdges
            .Where(e => targetGroupIds.Contains(e.SourceGroupId) && targetGroupIds.Contains(e.TargetGroupId))
            .OrderBy(e => e.SourceGroupId, StringComparer.Ordinal)
            .ThenBy(e => e.TargetGroupId, StringComparer.Ordinal)
            .ToList();

        var sb = new StringBuilder(16 * 1024);
        var title = options.Title ?? $"{doc.Metadata.RepositoryName} — Dependency Overview (Depth {options.GroupDepth})";

        sb.AppendLine("digraph DependencyOverview {");
        sb.AppendLine($"  label=\"{EscapeDot(title)}\";");
        sb.AppendLine("  labelloc=\"t\";");
        sb.AppendLine("  fontsize=18;");
        sb.AppendLine("  fontname=\"Segoe UI, Helvetica, Arial, sans-serif\";");
        sb.AppendLine($"  rankdir={options.RankDirection};");
        sb.AppendLine("  compound=true;");
        sb.AppendLine("  splines=true;");
        sb.AppendLine("  overlap=false;");
        sb.AppendLine("  nodesep=0.45;");
        sb.AppendLine("  ranksep=1.1;");
        sb.AppendLine("  bgcolor=\"#ffffff\";");
        sb.AppendLine("  node [shape=box, style=\"rounded,filled\", fontname=\"Segoe UI, Helvetica, Arial, sans-serif\", fontsize=11, margin=\"0.16,0.10\"];");
        sb.AppendLine("  edge [fontname=\"Segoe UI, Helvetica, Arial, sans-serif\", fontsize=9];");
        sb.AppendLine();

        // Emit group nodes
        foreach (var g in targetGroups)
        {
            var dotId = PathUtilities.SanitizeDotId(g.Id);
            var badge = g.IsSubmodule ? "\n[submodule]" : string.Empty;
            var fill = g.IsSubmodule ? "#eef2ff" : "#ecfdf5";
            var border = g.IsSubmodule ? "#4f46e5" : "#059669";
            var label = $"{g.Path}\n({g.ProjectCount} {(g.ProjectCount == 1 ? "project" : "projects")}){badge}";
            sb.AppendLine($"  {dotId} [label=\"{EscapeDot(label)}\", fillcolor=\"{fill}\", color=\"{border}\", penwidth=1.6];");
        }

        sb.AppendLine();

        // Emit aggregated inter-group edges
        foreach (var e in visibleAggEdges)
        {
            var srcId = PathUtilities.SanitizeDotId(e.SourceGroupId);
            var dstId = PathUtilities.SanitizeDotId(e.TargetGroupId);

            var parts = new List<string>();
            if (e.ProjectReferenceCount > 0) parts.Add($"{e.ProjectReferenceCount} proj");
            if (e.InternalPackageReferenceCount > 0) parts.Add($"{e.InternalPackageReferenceCount} pkg");
            var label = parts.Count > 1
                ? $"{e.TotalCount} ({string.Join(", ", parts)})"
                : $"{e.TotalCount}";

            string color;
            string style;
            string arrowhead;
            if (e.ProjectReferenceCount > 0 && e.InternalPackageReferenceCount > 0)
            {
                color = "#0f766e";
                style = "solid";
                arrowhead = "normal";
            }
            else if (e.InternalPackageReferenceCount > 0)
            {
                color = "#7c3aed";
                style = "dashed";
                arrowhead = "vee";
            }
            else
            {
                color = "#2563eb";
                style = "solid";
                arrowhead = "normal";
            }

            var penwidth = Math.Min(4.0, 1.2 + Math.Log2(e.TotalCount + 1) * 0.65);
            sb.AppendLine($"  {srcId} -> {dstId} [label=\"{EscapeDot(label)}\", color=\"{color}\", style=\"{style}\", arrowhead=\"{arrowhead}\", penwidth={penwidth.ToString("F2", CultureInfo.InvariantCulture)}];");
        }

        sb.AppendLine();
        AppendOverviewLegend(sb);
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static string RenderComplete(DependencyGraphDocument doc, RenderOptions options)
    {
        var includeExternal = options.EffectiveIncludeExternal;
        var projectNodes = FilterProjectNodes(doc, options);
        var allowedNodeIds = new HashSet<string>(projectNodes.Select(n => n.Id), StringComparer.Ordinal);

        // Include ambiguous internal & unresolved project nodes if referenced
        var nonProjectNodes = doc.Nodes
            .Where(n => n.Kind != NodeKind.Project)
            .ToDictionary(n => n.Id, n => n, StringComparer.Ordinal);

        var candidateEdges = FilterEdges(doc, options, allowedNodeIds, includeExternal);

        var referencedExtraNodeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var e in candidateEdges)
        {
            if (nonProjectNodes.ContainsKey(e.SourceId)) referencedExtraNodeIds.Add(e.SourceId);
            if (nonProjectNodes.ContainsKey(e.TargetId)) referencedExtraNodeIds.Add(e.TargetId);
        }

        var visibleExternalNodes = referencedExtraNodeIds
            .Select(id => nonProjectNodes[id])
            .Where(n => n.Kind == NodeKind.ExternalPackage)
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .ToList();

        var visibleAmbiguousNodes = referencedExtraNodeIds
            .Select(id => nonProjectNodes[id])
            .Where(n => n.Kind == NodeKind.InternalPackage)
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .ToList();

        var visibleUnresolvedNodes = referencedExtraNodeIds
            .Select(id => nonProjectNodes[id])
            .Where(n => n.Kind == NodeKind.UnresolvedProject)
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .ToList();

        var sb = new StringBuilder(64 * 1024);
        var title = options.Title ?? $"{doc.Metadata.RepositoryName} — Complete Dependency Graph";

        sb.AppendLine("digraph Dependencies {");
        sb.AppendLine($"  label=\"{EscapeDot(title)}\";");
        sb.AppendLine("  labelloc=\"t\";");
        sb.AppendLine("  fontsize=18;");
        sb.AppendLine("  fontname=\"Segoe UI, Helvetica, Arial, sans-serif\";");
        sb.AppendLine($"  rankdir={options.RankDirection};");
        sb.AppendLine("  compound=true;");
        sb.AppendLine("  splines=true;");
        sb.AppendLine("  newrank=true;");
        sb.AppendLine("  nodesep=0.30;");
        sb.AppendLine("  ranksep=0.90;");
        sb.AppendLine("  bgcolor=\"#ffffff\";");
        sb.AppendLine("  node [shape=box, style=\"rounded,filled\", fontname=\"Segoe UI, Helvetica, Arial, sans-serif\", fontsize=10, margin=\"0.12,0.07\"];");
        sb.AppendLine("  edge [fontname=\"Segoe UI, Helvetica, Arial, sans-serif\", fontsize=8];");
        sb.AppendLine();

        // Build hierarchical clusters from project GroupPath
        var rootCluster = new ClusterNode("root", "");
        foreach (var proj in projectNodes.OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            var cur = rootCluster;
            var segments = proj.GroupPath.Count > 0 ? proj.GroupPath : [proj.DirectoryGroup ?? "root"];
            string pathSoFar = string.Empty;
            foreach (var seg in segments)
            {
                pathSoFar = string.IsNullOrEmpty(pathSoFar) ? seg : $"{pathSoFar}/{seg}";
                if (!cur.Children.TryGetValue(seg, out var child))
                {
                    child = new ClusterNode(seg, pathSoFar);
                    cur.Children[seg] = child;
                }
                cur = child;
            }
            cur.Projects.Add(proj);
        }

        foreach (var child in rootCluster.Children.Values.OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            EmitCluster(sb, child, indentLevel: 1);
        }

        foreach (var rootProj in rootCluster.Projects)
        {
            EmitProjectNode(sb, rootProj, "  ");
        }

        if (visibleAmbiguousNodes.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("  subgraph cluster_ambiguous_internal {");
            sb.AppendLine("    label=\"Ambiguous Internal Packages (Duplicate PackageId)\";");
            sb.AppendLine("    style=\"rounded,dashed\"; color=\"#d97706\"; bgcolor=\"#fffbeb\";");
            foreach (var n in visibleAmbiguousNodes)
            {
                var dotId = PathUtilities.SanitizeDotId(n.Id);
                sb.AppendLine($"    {dotId} [label=\"{EscapeDot(n.Name + "\n[duplicate PackageId]")}\", shape=hexagon, fillcolor=\"#fef3c7\", color=\"#d97706\"];");
            }
            sb.AppendLine("  }");
        }

        if (visibleUnresolvedNodes.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("  subgraph cluster_unresolved {");
            sb.AppendLine("    label=\"Unresolved Project References\";");
            sb.AppendLine("    style=\"rounded,dotted\"; color=\"#dc2626\"; bgcolor=\"#fef2f2\";");
            foreach (var n in visibleUnresolvedNodes)
            {
                var dotId = PathUtilities.SanitizeDotId(n.Id);
                sb.AppendLine($"    {dotId} [label=\"{EscapeDot(n.Name + "\n[unresolved]")}\", shape=octagon, fillcolor=\"#fee2e2\", color=\"#dc2626\"];");
            }
            sb.AppendLine("  }");
        }

        if (visibleExternalNodes.Count > 0)
        {
            sb.AppendLine();
            sb.AppendLine("  subgraph cluster_external_packages {");
            sb.AppendLine("    label=\"External NuGet Packages\";");
            sb.AppendLine("    style=\"rounded,filled\"; color=\"#94a3b8\"; fillcolor=\"#f8fafc\";");
            foreach (var n in visibleExternalNodes)
            {
                var dotId = PathUtilities.SanitizeDotId(n.Id);
                var ver = n.ObservedVersions.Count == 1
                    ? $"\n{n.ObservedVersions[0]}"
                    : n.ObservedVersions.Count > 1
                        ? $"\n({n.ObservedVersions.Count} versions)"
                        : string.Empty;
                sb.AppendLine($"    {dotId} [label=\"{EscapeDot(n.Name + ver)}\", shape=ellipse, fillcolor=\"#ffffff\", color=\"#64748b\", fontsize=9];");
            }
            sb.AppendLine("  }");
        }

        sb.AppendLine();

        // Emit edges deterministically
        foreach (var e in candidateEdges)
        {
            var srcId = PathUtilities.SanitizeDotId(e.SourceId);
            var dstId = PathUtilities.SanitizeDotId(e.TargetId);
            var (color, style, arrowhead, penwidth) = GetEdgeStyle(e);

            var labelParts = new List<string>();
            if (e.Kind == DependencyKind.InternalPackageReference && !string.IsNullOrEmpty(e.DeclaredVersion ?? e.ResolvedVersion))
                labelParts.Add(e.ResolvedVersion ?? e.DeclaredVersion!);
            if (e.ResolutionStatus == ResolutionStatus.ConditionalInactive)
                labelParts.Add("[cond]");
            else if (e.ResolutionStatus == ResolutionStatus.Unresolved)
                labelParts.Add("[unresolved]");
            else if (e.ResolutionStatus == ResolutionStatus.Ambiguous)
                labelParts.Add("[ambiguous]");

            var labelAttr = labelParts.Count > 0 ? $", label=\"{EscapeDot(string.Join(" ", labelParts))}\"" : string.Empty;
            sb.AppendLine($"  {srcId} -> {dstId} [color=\"{color}\", style=\"{style}\", arrowhead=\"{arrowhead}\", penwidth={penwidth.ToString("F1", CultureInfo.InvariantCulture)}{labelAttr}];");
        }

        sb.AppendLine();
        AppendCompleteLegend(sb);
        sb.AppendLine("}");
        return sb.ToString();
    }

    private static void EmitCluster(StringBuilder sb, ClusterNode cluster, int indentLevel)
    {
        var indent = new string(' ', indentLevel * 2);
        var clusterId = "cluster_" + PathUtilities.SanitizeDotId(cluster.FullPath);
        var bgColor = indentLevel == 1 ? "#f8fafc" : indentLevel == 2 ? "#f1f5f9" : "#ffffff";

        sb.AppendLine($"{indent}subgraph {clusterId} {{");
        sb.AppendLine($"{indent}  label=\"{EscapeDot(cluster.Name)}\";");
        sb.AppendLine($"{indent}  style=\"rounded,filled\";");
        sb.AppendLine($"{indent}  color=\"#cbd5e1\";");
        sb.AppendLine($"{indent}  fillcolor=\"{bgColor}\";");
        sb.AppendLine($"{indent}  fontsize={(indentLevel == 1 ? 12 : 10)};");

        foreach (var proj in cluster.Projects.OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            EmitProjectNode(sb, proj, indent + "  ");
        }

        foreach (var child in cluster.Children.Values.OrderBy(c => c.Name, StringComparer.Ordinal))
        {
            EmitCluster(sb, child, indentLevel + 1);
        }

        sb.AppendLine($"{indent}}}");
    }

    private static void EmitProjectNode(StringBuilder sb, GraphNode proj, string indent)
    {
        var dotId = PathUtilities.SanitizeDotId(proj.Id);
        var (fill, border, shape) = proj.ProjectKind switch
        {
            ProjectKind.Executable => ("#ecfdf5", "#10b981", "box"),
            ProjectKind.Web => ("#f0fdfa", "#0d9488", "box"),
            ProjectKind.Test => ("#fefce8", "#ca8a04", "note"),
            ProjectKind.Generator => ("#faf5ff", "#9333ea", "component"),
            ProjectKind.Benchmark => ("#fff7ed", "#ea580c", "box"),
            _ => ("#eff6ff", "#3b82f6", "box")
        };

        var tfmLine = proj.TargetFrameworks.Count > 0
            ? "\n" + string.Join(", ", proj.TargetFrameworks)
            : string.Empty;
        var pkgNote = proj.IsPackable && !string.IsNullOrEmpty(proj.PackageId) &&
                      !proj.PackageId.Equals(proj.Name, StringComparison.OrdinalIgnoreCase)
            ? $"\npkg: {proj.PackageId}"
            : string.Empty;

        var label = $"{proj.Name}{tfmLine}{pkgNote}";
        sb.AppendLine($"{indent}{dotId} [label=\"{EscapeDot(label)}\", shape={shape}, fillcolor=\"{fill}\", color=\"{border}\"];");
    }

    private static (string Color, string Style, string Arrowhead, double PenWidth) GetEdgeStyle(GraphEdge e)
    {
        if (e.ResolutionStatus == ResolutionStatus.Unresolved)
            return ("#dc2626", "dotted", "normal", 1.8);
        if (e.ResolutionStatus == ResolutionStatus.ConditionalInactive)
            return ("#0891b2", "dashed", "empty", 1.2);
        if (e.ResolutionStatus == ResolutionStatus.Ambiguous)
            return ("#d97706", "dashed", "diamond", 1.6);

        return e.Kind switch
        {
            DependencyKind.ProjectReference => ("#2563eb", "solid", "normal", 1.6),
            DependencyKind.InternalPackageReference => ("#7c3aed", "dashed", "vee", 1.5),
            DependencyKind.ExternalPackageReference => ("#64748b", "dotted", "open", 1.1),
            DependencyKind.TransitiveInternalPackageReference => ("#d97706", "dashed", "empty", 1.0),
            DependencyKind.TransitiveExternalPackageReference => ("#94a3b8", "dotted", "empty", 0.9),
            DependencyKind.ProducesPackage => ("#d97706", "solid", "dot", 1.3),
            _ => ("#64748b", "solid", "normal", 1.0)
        };
    }

    private static List<GraphNode> FilterProjectNodes(DependencyGraphDocument doc, RenderOptions options)
    {
        return doc.Nodes
            .Where(n => n.Kind == NodeKind.Project)
            .Where(n => options.IncludeTests || !n.IsTestProject)
            .Where(n => string.IsNullOrWhiteSpace(options.TargetFrameworkFilter) ||
                        n.TargetFrameworks.Contains(options.TargetFrameworkFilter, StringComparer.OrdinalIgnoreCase))
            .OrderBy(n => n.Id, StringComparer.Ordinal)
            .ToList();
    }

    private static List<GraphEdge> FilterEdges(
        DependencyGraphDocument doc,
        RenderOptions options,
        HashSet<string> allowedProjectIds,
        bool allowExternal)
    {
        var nonProjectKinds = doc.Nodes
            .Where(n => n.Kind != NodeKind.Project)
            .ToDictionary(n => n.Id, n => n.Kind, StringComparer.Ordinal);

        bool NodeVisible(string nodeId)
        {
            if (allowedProjectIds.Contains(nodeId)) return true;
            if (nonProjectKinds.TryGetValue(nodeId, out var k))
            {
                return k switch
                {
                    NodeKind.ExternalPackage => allowExternal,
                    NodeKind.InternalPackage => true,
                    NodeKind.UnresolvedProject => true,
                    _ => false
                };
            }
            return false;
        }

        return doc.Edges
            .Where(e => e.Kind != DependencyKind.PackageDependency)
            .Where(e => options.IncludeTransitive || e.IsDirect)
            .Where(e => options.IncludeConditionalInactive || e.ResolutionStatus != ResolutionStatus.ConditionalInactive)
            .Where(e => string.IsNullOrWhiteSpace(options.TargetFrameworkFilter) ||
                        e.TargetFrameworks.Count == 0 ||
                        e.TargetFrameworks.Contains(options.TargetFrameworkFilter, StringComparer.OrdinalIgnoreCase))
            .Where(e => NodeVisible(e.SourceId) && NodeVisible(e.TargetId))
            .OrderBy(e => e.SourceId, StringComparer.Ordinal)
            .ThenBy(e => e.TargetId, StringComparer.Ordinal)
            .ThenBy(e => e.Kind.ToString(), StringComparer.Ordinal)
            .ToList();
    }

    private static void AppendOverviewLegend(StringBuilder sb)
    {
        sb.AppendLine("  subgraph cluster_legend {");
        sb.AppendLine("    label=\"Legend\";");
        sb.AppendLine("    style=\"rounded,filled\"; color=\"#cbd5e1\"; fillcolor=\"#f8fafc\"; fontsize=11;");
        sb.AppendLine("    legend_sub [label=\"Git Submodule Group\", fillcolor=\"#eef2ff\", color=\"#4f46e5\"];");
        sb.AppendLine("    legend_dir [label=\"Repository Directory Group\", fillcolor=\"#ecfdf5\", color=\"#059669\"];");
        sb.AppendLine("    legend_a [label=\"Consumer\", shape=plaintext, fillcolor=\"#f8fafc\"];");
        sb.AppendLine("    legend_b [label=\"Target\", shape=plaintext, fillcolor=\"#f8fafc\"];");
        sb.AppendLine("    legend_a -> legend_b [label=\"ProjectReference\", color=\"#2563eb\", style=solid];");
        sb.AppendLine("    legend_a -> legend_b [label=\"Internal NuGet\", color=\"#7c3aed\", style=dashed, arrowhead=vee];");
        sb.AppendLine("    legend_a -> legend_b [label=\"Mixed (Proj + NuGet)\", color=\"#0f766e\", style=solid];");
        sb.AppendLine("  }");
    }

    private static void AppendCompleteLegend(StringBuilder sb)
    {
        sb.AppendLine("  subgraph cluster_legend {");
        sb.AppendLine("    label=\"Legend\";");
        sb.AppendLine("    style=\"rounded,filled\"; color=\"#cbd5e1\"; fillcolor=\"#f8fafc\"; fontsize=11;");
        sb.AppendLine("    leg_lib [label=\"Library Project\", fillcolor=\"#eff6ff\", color=\"#3b82f6\"];");
        sb.AppendLine("    leg_exe [label=\"Executable / App\", fillcolor=\"#ecfdf5\", color=\"#10b981\"];");
        sb.AppendLine("    leg_test [label=\"Test Project\", shape=note, fillcolor=\"#fefce8\", color=\"#ca8a04\"];");
        sb.AppendLine("    leg_ext [label=\"External NuGet\", shape=ellipse, fillcolor=\"#ffffff\", color=\"#64748b\"];");
        sb.AppendLine("    leg_lib -> leg_exe [label=\"ProjectReference\", color=\"#2563eb\", style=solid];");
        sb.AppendLine("    leg_lib -> leg_test [label=\"Internal NuGet\", color=\"#7c3aed\", style=dashed, arrowhead=vee];");
        sb.AppendLine("    leg_lib -> leg_ext [label=\"External NuGet\", color=\"#64748b\", style=dotted, arrowhead=open];");
        sb.AppendLine("  }");
    }

    private static string EscapeDot(string text)
        => text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "").Replace("\n", "\\n");

    private sealed class ClusterNode(string name, string fullPath)
    {
        public string Name { get; } = name;
        public string FullPath { get; } = fullPath;
        public Dictionary<string, ClusterNode> Children { get; } = new(StringComparer.Ordinal);
        public List<GraphNode> Projects { get; } = [];
    }
}
