using System.Text;
using Broiler.DependencyGraph.Core.Model;

namespace Broiler.DependencyGraph.Core.Rendering;

public static class SummaryRenderer
{
    public static string RenderMarkdown(DependencyGraphDocument doc)
    {
        var sb = new StringBuilder(32 * 1024);
        var s = doc.Summary;
        var nodesById = doc.Nodes.ToDictionary(n => n.Id, n => n, StringComparer.Ordinal);

        sb.AppendLine($"# Dependency Graph Summary — {doc.Metadata.RepositoryName}");
        sb.AppendLine();
        sb.AppendLine("This report documents the discovered projects, packages, dependency edges, and unresolved or limited scenarios exactly as observed from repository metadata, MSBuild evaluation, and NuGet restore assets.");
        sb.AppendLine();

        // 1. Overview metrics
        sb.AppendLine("## 1. Repository Metrics");
        sb.AppendLine();
        sb.AppendLine("| Metric | Count |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine($"| Projects discovered | {s.ProjectCount} |");
        sb.AppendLine($"| Solutions discovered (.sln / .slnx) | {s.SolutionCount} |");
        sb.AppendLine($"| Projects outside any solution | {s.ProjectsOutsideSolutions} |");
        sb.AppendLine($"| Git submodules discovered | {s.SubmoduleCount} |");
        sb.AppendLine($"| Shared MSBuild & build files | {doc.BuildFiles.Count} |");
        sb.AppendLine($"| External NuGet packages | {s.ExternalPackageCount} |");
        sb.AppendLine($"| Verified internal NuGet packages (packable projects) | {s.VerifiedInternalPackageCount} |");
        sb.AppendLine($"| Duplicate PackageId collisions | {s.DuplicatePackageIdCount} |");
        sb.AppendLine($"| Projects with `project.assets.json` | {s.ProjectsWithRestoreMetadata} |");
        sb.AppendLine($"| Projects missing `project.assets.json` | {s.ProjectsMissingRestoreMetadata} |");
        sb.AppendLine($"| Projects using XML fallback evaluation | {s.ProjectsUsingXmlFallback} |");
        sb.AppendLine($"| Detected internal dependency cycles | {s.CycleCount} |");
        sb.AppendLine();

        // 2. Dependency edges breakdown
        sb.AppendLine("## 2. Dependency Edges Breakdown");
        sb.AppendLine();
        sb.AppendLine("| Dependency Kind / Status | Count |");
        sb.AppendLine("| --- | ---: |");
        sb.AppendLine($"| Total edges | {s.TotalEdges} |");
        sb.AppendLine($"| Direct `ProjectReference` | {s.ProjectReferenceEdges} |");
        sb.AppendLine($"| Direct `InternalPackageReference` (repo-produced NuGet) | {s.InternalPackageReferenceEdges} |");
        sb.AppendLine($"| Direct `ExternalPackageReference` | {s.ExternalPackageReferenceEdges} |");
        sb.AppendLine($"| Transitive `TransitiveInternalPackageReference` | {s.TransitiveInternalPackageEdges} |");
        sb.AppendLine($"| Transitive `TransitiveExternalPackageReference` | {s.TransitiveExternalPackageEdges} |");
        sb.AppendLine($"| Package-to-package `PackageDependency` | {s.PackageDependencyEdges} |");
        sb.AppendLine($"| Conditional inactive references | {s.ConditionalInactiveEdges} |");
        sb.AppendLine($"| Unresolved references | {s.UnresolvedEdges} |");
        sb.AppendLine();

        // 3. Target frameworks & project kinds
        var projects = doc.Nodes.Where(n => n.Kind == NodeKind.Project).ToList();
        sb.AppendLine("## 3. Target Frameworks & Project Breakdown");
        sb.AppendLine();
        sb.AppendLine($"- **Target frameworks observed ({s.AllTargetFrameworks.Count}):** " +
                      (s.AllTargetFrameworks.Count > 0
                          ? string.Join(", ", s.AllTargetFrameworks.Select(t => $"`{t}`"))
                          : "_none_"));

        var byLang = projects.GroupBy(p => p.Language ?? "Unknown").OrderBy(g => g.Key, StringComparer.Ordinal);
        sb.AppendLine("- **Projects by language:** " + string.Join(", ", byLang.Select(g => $"{g.Key}: {g.Count()}")));

        var byKind = projects.GroupBy(p => p.ProjectKind).OrderBy(g => g.Key.ToString(), StringComparer.Ordinal);
        sb.AppendLine("- **Projects by kind:** " + string.Join(", ", byKind.Select(g => $"{g.Key}: {g.Count()}")));

        var multiTargeted = projects.Where(p => p.TargetFrameworks.Count > 1).ToList();
        sb.AppendLine($"- **Multi-targeted projects:** {multiTargeted.Count}");
        var cpmProjects = projects.Where(p => p.UsesCentralPackageManagement).ToList();
        sb.AppendLine($"- **Projects using Central Package Management (`Directory.Packages.props`):** {cpmProjects.Count}");
        sb.AppendLine();

        // 4. Top-level directory groups
        var depth1Groups = doc.Groups.Where(g => g.Depth == 1).OrderBy(g => g.Path, StringComparer.Ordinal).ToList();
        var outgoingByGroup = doc.OverviewEdges.GroupBy(e => e.SourceGroupId).ToDictionary(g => g.Key, g => g.Sum(x => x.TotalCount));
        var incomingByGroup = doc.OverviewEdges.GroupBy(e => e.TargetGroupId).ToDictionary(g => g.Key, g => g.Sum(x => x.TotalCount));

        sb.AppendLine("## 4. Top-Level Directory Groups");
        sb.AppendLine();
        sb.AppendLine("| Group | Submodule | Projects | Outgoing Internal Deps | Incoming Internal Deps |");
        sb.AppendLine("| --- | --- | ---: | ---: | ---: |");
        foreach (var g in depth1Groups)
        {
            var outCount = outgoingByGroup.GetValueOrDefault(g.Id);
            var inCount = incomingByGroup.GetValueOrDefault(g.Id);
            sb.AppendLine($"| `{g.Path}` | {(g.IsSubmodule ? "Yes" : "No")} | {g.ProjectCount} | {outCount} | {inCount} |");
        }
        sb.AppendLine();

        // 5. Internal NuGet packages consumed across the repository
        var consumedInternal = doc.InternalPackages
            .Where(p => p.DirectConsumerCount > 0 || p.TransitiveConsumerCount > 0 || p.IsAmbiguous)
            .OrderByDescending(p => p.DirectConsumerCount)
            .ThenByDescending(p => p.TransitiveConsumerCount)
            .ThenBy(p => p.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        sb.AppendLine($"## 5. Consumed Internal NuGet Packages ({consumedInternal.Count} of {doc.InternalPackages.Count} packable)");
        sb.AppendLine();
        if (consumedInternal.Count == 0)
        {
            sb.AppendLine("_No internal packages are consumed via PackageReference in this repository._");
        }
        else
        {
            sb.AppendLine("| Package ID | Producing Project(s) | Direct Consumers | Transitive Consumers | Status |");
            sb.AppendLine("| --- | --- | ---: | ---: | --- |");
            foreach (var ip in consumedInternal.Take(100))
            {
                var prods = string.Join(", ", ip.ProducingProjectIds.Select(id =>
                    nodesById.TryGetValue(id, out var n) ? $"`{n.RelativePath}`" : $"`{id}`"));
                var status = ip.IsAmbiguous ? "Ambiguous (Duplicate)" : ip.PackageIdSource.ToString();
                sb.AppendLine($"| `{ip.PackageId}` | {prods} | {ip.DirectConsumerCount} | {ip.TransitiveConsumerCount} | {status} |");
            }
            if (consumedInternal.Count > 100)
                sb.AppendLine($"| _… {consumedInternal.Count - 100} additional internal packages in JSON export_ | | | | |");
        }
        sb.AppendLine();

        // 6. Explicit list of unresolved, conditional, duplicate, cyclic, and unsupported scenarios
        sb.AppendLine("## 6. Unresolved, Limited, and Special Dependency Scenarios");
        sb.AppendLine();

        var diagGroups = doc.Diagnostics
            .GroupBy(d => d.Code, StringComparer.Ordinal)
            .OrderBy(g => g.Key, StringComparer.Ordinal)
            .ToList();

        if (diagGroups.Count == 0)
        {
            sb.AppendLine("_No diagnostics, unresolved references, or scan limitations were recorded._");
        }
        else
        {
            sb.AppendLine("### Diagnostic Counts by Code");
            sb.AppendLine();
            sb.AppendLine("| Code | Severity | Count |");
            sb.AppendLine("| --- | --- | ---: |");
            foreach (var dg in diagGroups)
            {
                sb.AppendLine($"| `{dg.Key}` | {dg.First().Severity} | {dg.Count()} |");
            }
            sb.AppendLine();

            void AppendDiagnosticSection(string heading, string code, int maxItems = 50)
            {
                var items = doc.Diagnostics.Where(d => d.Code == code).ToList();
                if (items.Count == 0) return;
                sb.AppendLine($"### {heading} ({items.Count})");
                sb.AppendLine();
                foreach (var item in items.Take(maxItems))
                {
                    var projName = !string.IsNullOrEmpty(item.ProjectId) && nodesById.TryGetValue(item.ProjectId, out var pn)
                        ? $"**{pn.Name}** "
                        : "";
                    var loc = !string.IsNullOrEmpty(item.FilePath) ? $"(`{item.FilePath}`): " : "";
                    sb.AppendLine($"- {projName}{loc}{item.Message}");
                }
                if (items.Count > maxItems)
                    sb.AppendLine($"- _… {items.Count - maxItems} additional entries (see `graph.json` `diagnostics` array for complete list)._");
                sb.AppendLine();
            }

            AppendDiagnosticSection("Unresolved Project References", "UNRESOLVED_PROJECT_REFERENCE", 100);
            AppendDiagnosticSection("Duplicate Package Identifiers", "DUPLICATE_PACKAGE_ID", 100);
            AppendDiagnosticSection("Cyclic Dependencies", "CYCLIC_DEPENDENCY", 100);
            AppendDiagnosticSection("MSBuild Evaluation Fallbacks (XML Inspection)", "EVALUATION_FALLBACK", 100);
            AppendDiagnosticSection("Target Framework Evaluation Failures", "TFM_EVALUATION_FAILED", 100);
            AppendDiagnosticSection("Unresolved Package Versions", "UNRESOLVED_PACKAGE_VERSION", 100);
            AppendDiagnosticSection("Stale Restore Metadata (Declared Reference Missing From Assets)", "STALE_RESTORE_METADATA", 50);
            AppendDiagnosticSection("Invalid Restore Metadata Files", "INVALID_RESTORE_METADATA", 50);
            AppendDiagnosticSection("Conditional Inactive References", "CONDITIONAL_INACTIVE_REFERENCE", 50);
            AppendDiagnosticSection("Projects Missing Restore Metadata (`project.assets.json`)", "MISSING_RESTORE_METADATA", 40);
            AppendDiagnosticSection("Projects Outside Solution Files", "PROJECT_OUTSIDE_SOLUTION", 40);
            AppendDiagnosticSection("Unresolved MSBuild Imports", "UNRESOLVED_IMPORT", 50);
        }

        return sb.ToString();
    }
}
