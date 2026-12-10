using System.Text.RegularExpressions;
using System.Xml.Linq;
using Broiler.DependencyGraph.Core.Model;
using Microsoft.VisualStudio.SolutionPersistence.Model;
using Microsoft.VisualStudio.SolutionPersistence.Serializer;

namespace Broiler.DependencyGraph.Core.Discovery;

public sealed record DiscoveredRepository
{
    public required string RepositoryRoot { get; init; }
    public required string RepositoryName { get; init; }
    public IReadOnlyList<DiscoveredProjectFile> Projects { get; init; } = [];
    public IReadOnlyList<DiscoveredSolutionFile> Solutions { get; init; } = [];
    public IReadOnlyList<SubmoduleInfo> Submodules { get; init; } = [];
    public IReadOnlyList<DiscoveredBuildFile> BuildFiles { get; init; } = [];
    public IReadOnlyList<GraphDiagnostic> Diagnostics { get; init; } = [];
}

public sealed record DiscoveredProjectFile
{
    public required string FullPath { get; init; }
    public required string RelativePath { get; init; }
    public required string Name { get; init; }
    public required string Language { get; init; }
    public string? Submodule { get; init; }
}

public sealed record DiscoveredSolutionFile
{
    public required string FullPath { get; init; }
    public required string RelativePath { get; init; }
    public required string Name { get; init; }
    public required string Format { get; init; }
    public string? Submodule { get; init; }
    public IReadOnlyList<string> ProjectRelativePaths { get; init; } = [];
    public IReadOnlyList<string> MissingProjectPaths { get; init; } = [];
}

public sealed record DiscoveredBuildFile
{
    public required string FullPath { get; init; }
    public required string RelativePath { get; init; }
    public required BuildFileKind Kind { get; init; }
    public string? Submodule { get; init; }
}

public static partial class RepositoryDiscovery
{
    private static readonly HashSet<string> ProjectExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".csproj", ".fsproj", ".vbproj"
    };

    private static readonly HashSet<string> SolutionExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".sln", ".slnx"
    };

    [GeneratedRegex(@"^\s*\[submodule\s+""(?<name>[^""]+)""\s*\]", RegexOptions.Compiled)]
    private static partial Regex SubmoduleHeaderRegex();

    [GeneratedRegex(@"^\s*(?<key>[a-zA-Z0-9_-]+)\s*=\s*(?<value>.+?)\s*$", RegexOptions.Compiled)]
    private static partial Regex GitConfigEntryRegex();

    [GeneratedRegex(@"Project\(""[^""]+""\)\s*=\s*""[^""]*""\s*,\s*""(?<path>[^""]+)""\s*,", RegexOptions.Compiled)]
    private static partial Regex SlnProjectRegex();

    public static async Task<DiscoveredRepository> DiscoverAsync(ScanOptions options, CancellationToken cancellationToken = default)
    {
        var repoRoot = Path.GetFullPath(options.RepositoryPath);
        if (!Directory.Exists(repoRoot))
            throw new DirectoryNotFoundException($"Repository path does not exist: '{repoRoot}'.");

        var repoName = Path.GetFileName(repoRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        if (string.IsNullOrEmpty(repoName))
            repoName = repoRoot;

        var effectiveExcludes = options.GetEffectiveExcludes();
        var excludedDirNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var excludedRelativePaths = new List<string>();
        foreach (var ex in effectiveExcludes)
        {
            if (ex.Contains('/'))
                excludedRelativePaths.Add(ex);
            else
                excludedDirNames.Add(ex);
        }

        var diagnostics = new List<GraphDiagnostic>();

        // 1. Discover git submodules recursively from .gitmodules files
        var submodules = DiscoverSubmodules(repoRoot, excludedDirNames, excludedRelativePaths);

        // Sort submodules longest path first so nested submodules match before parent submodules
        var submodulesByLength = submodules
            .OrderByDescending(s => s.RelativePath.Length)
            .ThenBy(s => s.RelativePath, StringComparer.Ordinal)
            .ToList();

        string? FindSubmodule(string relativePosixPath)
        {
            foreach (var sm in submodulesByLength)
            {
                var prefix = sm.RelativePath + "/";
                if (relativePosixPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ||
                    relativePosixPath.Equals(sm.RelativePath, StringComparison.OrdinalIgnoreCase))
                {
                    return sm.Name;
                }
            }
            return null;
        }

        var projects = new List<DiscoveredProjectFile>();
        var solutionPaths = new List<string>();
        var buildFiles = new List<DiscoveredBuildFile>();

        // 2. Walk directory tree read-only
        var stack = new Stack<string>();
        stack.Push(repoRoot);

        while (stack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var currentDir = stack.Pop();

            IEnumerable<string> subDirs;
            try
            {
                subDirs = Directory.EnumerateDirectories(currentDir);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                diagnostics.Add(new GraphDiagnostic
                {
                    Code = "DIRECTORY_ACCESS_ERROR",
                    Severity = DiagnosticSeverity.Warning,
                    FilePath = PathUtilities.ToRepoRelativePosix(repoRoot, currentDir),
                    Message = $"Could not enumerate directory: {ex.Message}"
                });
                continue;
            }

            foreach (var dir in subDirs)
            {
                var dirName = Path.GetFileName(dir);
                if (excludedDirNames.Contains(dirName))
                    continue;

                var relDir = PathUtilities.ToRepoRelativePosix(repoRoot, dir);
                if (IsExcludedRelativePath(relDir, excludedRelativePaths))
                    continue;

                stack.Push(dir);
            }

            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(currentDir);
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                continue;
            }

            foreach (var file in files)
            {
                var fileName = Path.GetFileName(file);
                var ext = Path.GetExtension(file);
                var relPath = PathUtilities.ToRepoRelativePosix(repoRoot, file);

                if (ProjectExtensions.Contains(ext))
                {
                    var language = ext.ToLowerInvariant() switch
                    {
                        ".csproj" => "C#",
                        ".fsproj" => "F#",
                        ".vbproj" => "VB",
                        _ => "Unknown"
                    };

                    projects.Add(new DiscoveredProjectFile
                    {
                        FullPath = Path.GetFullPath(file),
                        RelativePath = relPath,
                        Name = Path.GetFileNameWithoutExtension(file),
                        Language = language,
                        Submodule = FindSubmodule(relPath)
                    });
                }
                else if (SolutionExtensions.Contains(ext))
                {
                    solutionPaths.Add(Path.GetFullPath(file));
                }
                else if (fileName.Equals("Directory.Build.props", StringComparison.OrdinalIgnoreCase))
                {
                    buildFiles.Add(new DiscoveredBuildFile
                    {
                        FullPath = Path.GetFullPath(file),
                        RelativePath = relPath,
                        Kind = BuildFileKind.DirectoryBuildProps,
                        Submodule = FindSubmodule(relPath)
                    });
                }
                else if (fileName.Equals("Directory.Build.targets", StringComparison.OrdinalIgnoreCase))
                {
                    buildFiles.Add(new DiscoveredBuildFile
                    {
                        FullPath = Path.GetFullPath(file),
                        RelativePath = relPath,
                        Kind = BuildFileKind.DirectoryBuildTargets,
                        Submodule = FindSubmodule(relPath)
                    });
                }
                else if (fileName.Equals("Directory.Packages.props", StringComparison.OrdinalIgnoreCase))
                {
                    buildFiles.Add(new DiscoveredBuildFile
                    {
                        FullPath = Path.GetFullPath(file),
                        RelativePath = relPath,
                        Kind = BuildFileKind.DirectoryPackagesProps,
                        Submodule = FindSubmodule(relPath)
                    });
                }
            }
        }

        // 3. Parse solution files (.sln and .slnx)
        var solutions = new List<DiscoveredSolutionFile>();
        foreach (var slnFullPath in solutionPaths.OrderBy(p => p, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var relPath = PathUtilities.ToRepoRelativePosix(repoRoot, slnFullPath);
            var ext = Path.GetExtension(slnFullPath).ToLowerInvariant();
            var slnInfo = await ParseSolutionAsync(repoRoot, slnFullPath, relPath, ext, FindSubmodule(relPath), diagnostics, cancellationToken);
            solutions.Add(slnInfo);
            buildFiles.Add(new DiscoveredBuildFile
            {
                FullPath = slnFullPath,
                RelativePath = relPath,
                Kind = ext == ".slnx" ? BuildFileKind.SolutionXml : BuildFileKind.Solution,
                Submodule = slnInfo.Submodule
            });
        }

        // Update submodule project counts
        var projectCountsBySubmodule = projects
            .Where(p => p.Submodule is not null)
            .GroupBy(p => p.Submodule!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var finalSubmodules = submodules
            .Select(s => s with { ProjectCount = projectCountsBySubmodule.GetValueOrDefault(s.Name) })
            .OrderBy(s => s.RelativePath, StringComparer.Ordinal)
            .ToList();

        return new DiscoveredRepository
        {
            RepositoryRoot = repoRoot,
            RepositoryName = repoName,
            Projects = projects.OrderBy(p => p.RelativePath, StringComparer.Ordinal).ToList(),
            Solutions = solutions.OrderBy(s => s.RelativePath, StringComparer.Ordinal).ToList(),
            Submodules = finalSubmodules,
            BuildFiles = buildFiles.OrderBy(b => b.RelativePath, StringComparer.Ordinal).ToList(),
            Diagnostics = diagnostics
        };
    }

    private static bool IsExcludedRelativePath(string relDir, List<string> excludedRelativePaths)
    {
        foreach (var pattern in excludedRelativePaths)
        {
            if (relDir.Equals(pattern, StringComparison.OrdinalIgnoreCase) ||
                relDir.StartsWith(pattern + "/", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static List<SubmoduleInfo> DiscoverSubmodules(
        string repoRoot,
        HashSet<string> excludedDirNames,
        List<string> excludedRelativePaths)
    {
        var results = new List<SubmoduleInfo>();
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void ScanGitModules(string baseDir, string? parentSubmodule)
        {
            var gitModulesFile = Path.Combine(baseDir, ".gitmodules");
            if (!File.Exists(gitModulesFile))
                return;

            string[] lines;
            try
            {
                lines = File.ReadAllLines(gitModulesFile);
            }
            catch
            {
                return;
            }

            string? currentName = null;
            string? currentPath = null;
            string? currentUrl = null;
            string? currentBranch = null;

            void FlushCurrent()
            {
                if (string.IsNullOrWhiteSpace(currentName) || string.IsNullOrWhiteSpace(currentPath))
                    return;

                var fullSubDir = Path.GetFullPath(Path.Combine(baseDir, currentPath));
                var relSubDir = PathUtilities.ToRepoRelativePosix(repoRoot, fullSubDir);

                if (excludedDirNames.Contains(Path.GetFileName(fullSubDir)) ||
                    IsExcludedRelativePath(relSubDir, excludedRelativePaths))
                {
                    return;
                }

                if (visited.Add(relSubDir))
                {
                    var displayName = parentSubmodule is null ? currentName : $"{parentSubmodule}/{currentName}";
                    results.Add(new SubmoduleInfo
                    {
                        Name = displayName,
                        RelativePath = relSubDir,
                        Url = currentUrl,
                        Branch = currentBranch,
                        ParentSubmodule = parentSubmodule
                    });

                    if (Directory.Exists(fullSubDir))
                        ScanGitModules(fullSubDir, displayName);
                }
            }

            foreach (var rawLine in lines)
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith('#') || line.StartsWith(';'))
                    continue;

                var headerMatch = SubmoduleHeaderRegex().Match(line);
                if (headerMatch.Success)
                {
                    FlushCurrent();
                    currentName = headerMatch.Groups["name"].Value.Trim();
                    currentPath = null;
                    currentUrl = null;
                    currentBranch = null;
                    continue;
                }

                if (currentName is not null)
                {
                    var kvMatch = GitConfigEntryRegex().Match(line);
                    if (kvMatch.Success)
                    {
                        var key = kvMatch.Groups["key"].Value.ToLowerInvariant();
                        var val = kvMatch.Groups["value"].Value.Trim();
                        switch (key)
                        {
                            case "path": currentPath = val; break;
                            case "url": currentUrl = val; break;
                            case "branch": currentBranch = val; break;
                        }
                    }
                }
            }

            FlushCurrent();
        }

        ScanGitModules(repoRoot, null);
        return results;
    }

    private static async Task<DiscoveredSolutionFile> ParseSolutionAsync(
        string repoRoot,
        string slnFullPath,
        string slnRelPath,
        string ext,
        string? submodule,
        List<GraphDiagnostic> diagnostics,
        CancellationToken cancellationToken)
    {
        var slnDir = Path.GetDirectoryName(slnFullPath) ?? repoRoot;
        var projectRelPaths = new HashSet<string>(StringComparer.Ordinal);
        var missingPaths = new HashSet<string>(StringComparer.Ordinal);

        var rawProjectPaths = new List<string>();
        bool parsedWithLibrary = false;

        try
        {
            var serializer = SolutionSerializers.GetSerializerByMoniker(slnFullPath);
            if (serializer is not null)
            {
                SolutionModel model = await serializer.OpenAsync(slnFullPath, cancellationToken);
                foreach (var proj in model.SolutionProjects)
                {
                    if (!string.IsNullOrWhiteSpace(proj.FilePath))
                        rawProjectPaths.Add(proj.FilePath);
                }
                parsedWithLibrary = true;
            }
        }
        catch (Exception ex)
        {
            diagnostics.Add(new GraphDiagnostic
            {
                Code = "SOLUTION_PARSE_FALLBACK",
                Severity = DiagnosticSeverity.Warning,
                FilePath = slnRelPath,
                Message = $"SolutionPersistence failed for '{slnRelPath}', using fallback parser: {ex.Message}"
            });
        }

        if (!parsedWithLibrary)
        {
            try
            {
                if (ext == ".slnx")
                {
                    var doc = XDocument.Load(slnFullPath);
                    foreach (var el in doc.Descendants("Project"))
                    {
                        var p = el.Attribute("Path")?.Value;
                        if (!string.IsNullOrWhiteSpace(p))
                            rawProjectPaths.Add(p);
                    }
                }
                else
                {
                    var text = await File.ReadAllTextAsync(slnFullPath, cancellationToken);
                    foreach (Match m in SlnProjectRegex().Matches(text))
                    {
                        var p = m.Groups["path"].Value;
                        if (ProjectExtensions.Contains(Path.GetExtension(p)))
                            rawProjectPaths.Add(p);
                    }
                }
            }
            catch (Exception ex)
            {
                diagnostics.Add(new GraphDiagnostic
                {
                    Code = "SOLUTION_PARSE_ERROR",
                    Severity = DiagnosticSeverity.Warning,
                    FilePath = slnRelPath,
                    Message = $"Failed to parse solution '{slnRelPath}': {ex.Message}"
                });
            }
        }

        foreach (var rawPath in rawProjectPaths)
        {
            var normalizedOsPath = rawPath.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
            var combined = Path.GetFullPath(Path.Combine(slnDir, normalizedOsPath));
            var extProj = Path.GetExtension(combined);
            if (!ProjectExtensions.Contains(extProj))
                continue;

            if (File.Exists(combined) && PathUtilities.IsInsideDirectory(repoRoot, combined))
            {
                projectRelPaths.Add(PathUtilities.ToRepoRelativePosix(repoRoot, combined));
            }
            else
            {
                var normalizedMissing = PathUtilities.IsInsideDirectory(repoRoot, combined)
                    ? PathUtilities.ToRepoRelativePosix(repoRoot, combined)
                    : PathUtilities.NormalizeToPosix(rawPath);
                missingPaths.Add(normalizedMissing);
            }
        }

        return new DiscoveredSolutionFile
        {
            FullPath = slnFullPath,
            RelativePath = slnRelPath,
            Name = Path.GetFileNameWithoutExtension(slnFullPath),
            Format = ext == ".slnx" ? "slnx" : "sln",
            Submodule = submodule,
            ProjectRelativePaths = projectRelPaths.OrderBy(p => p, StringComparer.Ordinal).ToList(),
            MissingProjectPaths = missingPaths.OrderBy(p => p, StringComparer.Ordinal).ToList()
        };
    }
}
