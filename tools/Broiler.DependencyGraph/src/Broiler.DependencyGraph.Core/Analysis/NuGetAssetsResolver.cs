using Broiler.DependencyGraph.Core.Model;
using NuGet.ProjectModel;

namespace Broiler.DependencyGraph.Core.Analysis;

public sealed record ProjectAssetsResolution
{
    public required RestoreMetadataStatus Status { get; init; }
    public string? AssetsRelativePath { get; init; }
    public string? ErrorMessage { get; init; }
    public IReadOnlyDictionary<string, TfmAssetsResolution> TargetsByTfm { get; init; }
        = new Dictionary<string, TfmAssetsResolution>(StringComparer.OrdinalIgnoreCase);
}

public sealed record TfmAssetsResolution
{
    public required string TargetFramework { get; init; }
    public IReadOnlyDictionary<string, ResolvedAssetsPackage> Packages { get; init; }
        = new Dictionary<string, ResolvedAssetsPackage>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyDictionary<string, ResolvedAssetsProject> Projects { get; init; }
        = new Dictionary<string, ResolvedAssetsProject>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlySet<string> DirectSpecPackageIds { get; init; }
        = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
}

public sealed record ResolvedAssetsPackage
{
    public required string PackageId { get; init; }
    public required string ResolvedVersion { get; init; }
    public IReadOnlyList<AssetsDependencyEntry> Dependencies { get; init; } = [];
}

public sealed record ResolvedAssetsProject
{
    public required string Name { get; init; }
    public string? ProjectRelativePath { get; init; }
    public IReadOnlyList<AssetsDependencyEntry> Dependencies { get; init; } = [];
}

public sealed record AssetsDependencyEntry
{
    public required string Id { get; init; }
    public string? VersionRange { get; init; }
}

public static class NuGetAssetsResolver
{
    public static ProjectAssetsResolution Resolve(string repoRoot, string? assetsFullPath)
    {
        MsBuildEnvironment.EnsureRegistered();
        return ResolveCore(repoRoot, assetsFullPath);
    }

    private static ProjectAssetsResolution ResolveCore(string repoRoot, string? assetsFullPath)
    {
        if (string.IsNullOrWhiteSpace(assetsFullPath) || !File.Exists(assetsFullPath))
        {
            return new ProjectAssetsResolution
            {
                Status = RestoreMetadataStatus.Missing
            };
        }

        var relPath = PathUtilities.IsInsideDirectory(repoRoot, assetsFullPath)
            ? PathUtilities.ToRepoRelativePosix(repoRoot, assetsFullPath)
            : PathUtilities.NormalizeToPosix(assetsFullPath);

        try
        {
            var format = new LockFileFormat();
            var lockFile = format.Read(assetsFullPath);
            if (lockFile is null)
            {
                return new ProjectAssetsResolution
                {
                    Status = RestoreMetadataStatus.Invalid,
                    AssetsRelativePath = relPath,
                    ErrorMessage = "LockFileFormat.Read returned null."
                };
            }

            // Map library name -> relative project path from lockFile.Libraries (for type == "project")
            var projectLibraryPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var assetsDir = Path.GetDirectoryName(assetsFullPath) ?? repoRoot;
            var projectDir = Path.GetDirectoryName(assetsDir) ?? repoRoot;

            foreach (var lib in lockFile.Libraries)
            {
                if (string.Equals(lib.Type, "project", StringComparison.OrdinalIgnoreCase) &&
                    !string.IsNullOrWhiteSpace(lib.MSBuildProject))
                {
                    try
                    {
                        var osPath = lib.MSBuildProject.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
                        var full = Path.GetFullPath(Path.Combine(projectDir, osPath));
                        if (PathUtilities.IsInsideDirectory(repoRoot, full))
                            projectLibraryPaths[lib.Name] = PathUtilities.ToRepoRelativePosix(repoRoot, full);
                    }
                    catch
                    {
                        // Ignore unresolvable relative path
                    }
                }
            }

            // Collect direct PackageSpec dependencies per TFM
            var directByTfm = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
            if (lockFile.PackageSpec?.TargetFrameworks is not null)
            {
                foreach (var tfInfo in lockFile.PackageSpec.TargetFrameworks)
                {
                    var shortTfm = !string.IsNullOrWhiteSpace(tfInfo.TargetAlias)
                        ? tfInfo.TargetAlias
                        : tfInfo.FrameworkName.GetShortFolderName();

                    var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (var dep in tfInfo.Dependencies)
                    {
                        if (!dep.AutoReferenced)
                            set.Add(dep.Name);
                    }
                    directByTfm[shortTfm] = set;
                }
            }

            // Group targets by short TFM, preferring RID-agnostic targets
            var targetsByTfm = new Dictionary<string, TfmAssetsResolution>(StringComparer.OrdinalIgnoreCase);
            var orderedTargets = lockFile.Targets
                .OrderBy(t => string.IsNullOrEmpty(t.RuntimeIdentifier) ? 0 : 1)
                .ThenBy(t => t.Name, StringComparer.Ordinal);

            foreach (var target in orderedTargets)
            {
                var shortTfm = !string.IsNullOrWhiteSpace(target.TargetAlias)
                    ? target.TargetAlias
                    : target.TargetFramework.GetShortFolderName();

                // Prefer the RID-agnostic target if we already recorded it for this TFM
                if (targetsByTfm.ContainsKey(shortTfm))
                    continue;

                var packages = new Dictionary<string, ResolvedAssetsPackage>(StringComparer.OrdinalIgnoreCase);
                var projects = new Dictionary<string, ResolvedAssetsProject>(StringComparer.OrdinalIgnoreCase);

                foreach (var lib in target.Libraries)
                {
                    if (string.IsNullOrWhiteSpace(lib.Name))
                        continue;

                    var deps = lib.Dependencies
                        .Select(d => new AssetsDependencyEntry
                        {
                            Id = d.Id,
                            VersionRange = d.VersionRange?.OriginalString ?? d.VersionRange?.ToString()
                        })
                        .OrderBy(d => d.Id, StringComparer.OrdinalIgnoreCase)
                        .ToList();

                    if (string.Equals(lib.Type, "package", StringComparison.OrdinalIgnoreCase))
                    {
                        packages[lib.Name] = new ResolvedAssetsPackage
                        {
                            PackageId = lib.Name,
                            ResolvedVersion = lib.Version?.ToNormalizedString() ?? string.Empty,
                            Dependencies = deps
                        };
                    }
                    else if (string.Equals(lib.Type, "project", StringComparison.OrdinalIgnoreCase))
                    {
                        projectLibraryPaths.TryGetValue(lib.Name, out var projRel);
                        projects[lib.Name] = new ResolvedAssetsProject
                        {
                            Name = lib.Name,
                            ProjectRelativePath = projRel,
                            Dependencies = deps
                        };
                    }
                }

                directByTfm.TryGetValue(shortTfm, out var directSet);
                targetsByTfm[shortTfm] = new TfmAssetsResolution
                {
                    TargetFramework = shortTfm,
                    Packages = packages,
                    Projects = projects,
                    DirectSpecPackageIds = directSet ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase)
                };
            }

            return new ProjectAssetsResolution
            {
                Status = RestoreMetadataStatus.Available,
                AssetsRelativePath = relPath,
                TargetsByTfm = targetsByTfm
            };
        }
        catch (Exception ex)
        {
            return new ProjectAssetsResolution
            {
                Status = RestoreMetadataStatus.Invalid,
                AssetsRelativePath = relPath,
                ErrorMessage = ex.Message
            };
        }
    }
}
