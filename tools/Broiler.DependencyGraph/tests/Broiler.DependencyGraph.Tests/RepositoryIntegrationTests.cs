using Broiler.DependencyGraph.Core.Analysis;
using Broiler.DependencyGraph.Core.Discovery;
using Broiler.DependencyGraph.Core.Model;

namespace Broiler.DependencyGraph.Tests;

public sealed class RepositoryIntegrationTests
{
    public RepositoryIntegrationTests()
    {
        MsBuildEnvironment.EnsureRegistered();
    }

    [Fact]
    public async Task RealRepositorySubmodule_BroilerHtml_ScansAccuratelyAndDeterministically()
    {
        var repoRoot = FindRepoRoot();
        if (repoRoot is null)
            return;

        var htmlSubmodule = Path.Combine(repoRoot, "Broiler.HTML");
        if (!Directory.Exists(htmlSubmodule))
            return;

        var scanner = new DependencyGraphScanner();
        var options = new ScanOptions
        {
            RepositoryPath = htmlSubmodule,
            Configuration = "Debug",
            IncludeTransitive = true
        };

        var doc1 = await scanner.ScanAsync(options);
        var doc2 = await scanner.ScanAsync(options);

        // Deterministic serialization on real repo files
        Assert.Equal(GraphSerializer.Serialize(doc1), GraphSerializer.Serialize(doc2));

        // Verify real discovered projects & CPM in Broiler.HTML
        Assert.True(doc1.Summary.ProjectCount >= 5, $"Expected >= 5 projects in Broiler.HTML, got {doc1.Summary.ProjectCount}");
        Assert.Contains(doc1.Nodes, n => n.Kind == NodeKind.Project && n.Name == "Broiler.HTML.Core");
        var coreProj = doc1.Nodes.Single(n => n.Kind == NodeKind.Project && n.Name == "Broiler.HTML.Core");
        Assert.True(coreProj.UsesCentralPackageManagement);
        Assert.Contains("net10.0", coreProj.TargetFrameworks);

        // Verify every edge points to valid nodes in the graph and carries evidence
        var nodeIds = new HashSet<string>(doc1.Nodes.Select(n => n.Id), StringComparer.Ordinal);
        foreach (var edge in doc1.Edges)
        {
            Assert.Contains(edge.SourceId, nodeIds);
            Assert.Contains(edge.TargetId, nodeIds);
            Assert.NotEmpty(edge.Evidence);
        }
    }

    private static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Broiler.Cli.slnx")) &&
                File.Exists(Path.Combine(dir.FullName, ".gitmodules")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        return null;
    }
}
