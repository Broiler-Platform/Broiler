using Broiler.DependencyGraph.Core.Model;

namespace Broiler.DependencyGraph.Core.Analysis;

public sealed record RawProjectAnalysis
{
    public required string FullPath { get; init; }
    public required string RelativePath { get; init; }
    public required string ProjectId { get; init; }
    public required string Name { get; init; }
    public required string Language { get; init; }
    public string? Submodule { get; init; }
    public EvaluationMethod EvaluationMethod { get; init; } = EvaluationMethod.MsBuild;
    public string? EvaluationError { get; init; }
    public string? Sdk { get; init; }
    public string? OutputType { get; init; }
    public string? AssemblyName { get; init; }
    public string? RootNamespace { get; init; }
    public string? PackageId { get; init; }
    public PackageIdSource PackageIdSource { get; init; } = PackageIdSource.None;
    public string? PackageVersion { get; init; }
    public bool IsPackable { get; init; }
    public bool IsTestProject { get; init; }
    public bool IsRoslynComponent { get; init; }
    public bool UsesCentralPackageManagement { get; init; }
    public string? CentralPackageManagementFile { get; init; }
    public string? AssetsFileFullPath { get; init; }
    public IReadOnlyList<string> TargetFrameworks { get; init; } = [];
    public IReadOnlyList<string> ImportedRepoFiles { get; init; } = [];
    public IReadOnlyList<RawProjectReference> ProjectReferences { get; init; } = [];
    public IReadOnlyList<RawPackageReference> PackageReferences { get; init; } = [];
    public IReadOnlyDictionary<string, CentralPackageVersionEntry> CentralPackageVersions { get; init; }
        = new Dictionary<string, CentralPackageVersionEntry>(StringComparer.OrdinalIgnoreCase);
    public IReadOnlyList<GraphDiagnostic> Diagnostics { get; init; } = [];
}

public sealed record CentralPackageVersionEntry
{
    public required string PackageId { get; init; }
    public required string Version { get; init; }
    public required string SourceFile { get; init; }
    public int? LineNumber { get; init; }
}

public sealed record RawProjectReference
{
    public required string RawInclude { get; init; }
    public required string ResolvedFullPath { get; init; }
    public string? TargetRelativePath { get; init; }
    public bool TargetExistsOnDisk { get; init; }
    public bool IsActive { get; init; } = true;
    public bool IsConditional { get; init; }
    public string? Condition { get; init; }
    public string? ReferenceOutputAssembly { get; init; }
    public string? PrivateAssets { get; init; }
    public string? OutputItemType { get; init; }
    public IReadOnlyList<string> TargetFrameworks { get; init; } = [];
    public string? SourceFile { get; init; }
    public int? SourceLine { get; init; }
}

public sealed record RawPackageReference
{
    public required string PackageId { get; init; }
    public string? DeclaredVersion { get; init; }
    public string? VersionOverride { get; init; }
    public string? VersionSource { get; init; }
    public bool IsActive { get; init; } = true;
    public bool IsConditional { get; init; }
    public bool IsImplicit { get; init; }
    public string? Condition { get; init; }
    public string? PrivateAssets { get; init; }
    public string? IncludeAssets { get; init; }
    public string? ExcludeAssets { get; init; }
    public IReadOnlyList<string> TargetFrameworks { get; init; } = [];
    public string? SourceFile { get; init; }
    public int? SourceLine { get; init; }
}
