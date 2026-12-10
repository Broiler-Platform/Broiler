namespace Broiler.DependencyGraph.Core.Model;

public sealed record DependencyGraphDocument
{
    public string SchemaVersion { get; init; } = "1.0.0";
    public required GraphMetadata Metadata { get; init; }
    public required GraphSummary Summary { get; init; }
    public IReadOnlyList<GraphNode> Nodes { get; init; } = [];
    public IReadOnlyList<GraphEdge> Edges { get; init; } = [];
    public IReadOnlyList<DirectoryGroup> Groups { get; init; } = [];
    public IReadOnlyList<GroupAggregateEdge> OverviewEdges { get; init; } = [];
    public IReadOnlyList<InternalPackageInfo> InternalPackages { get; init; } = [];
    public IReadOnlyList<SolutionInfo> Solutions { get; init; } = [];
    public IReadOnlyList<SubmoduleInfo> Submodules { get; init; } = [];
    public IReadOnlyList<BuildFileInfo> BuildFiles { get; init; } = [];
    public IReadOnlyList<DependencyCycle> Cycles { get; init; } = [];
    public IReadOnlyList<GraphDiagnostic> Diagnostics { get; init; } = [];
}

public sealed record GraphMetadata
{
    public required string RepositoryName { get; init; }
    public required string Configuration { get; init; }
    public bool IncludeTransitive { get; init; } = true;
    public IReadOnlyList<string> ExcludedPatterns { get; init; } = [];
    public string? MsBuildVersion { get; init; }
    public string? DotNetSdkVersion { get; init; }
}

public sealed record GraphSummary
{
    public int TotalNodes { get; init; }
    public int ProjectCount { get; init; }
    public int ExternalPackageCount { get; init; }
    public int AmbiguousInternalPackageCount { get; init; }
    public int UnresolvedProjectCount { get; init; }
    public int TotalEdges { get; init; }
    public int ProjectReferenceEdges { get; init; }
    public int InternalPackageReferenceEdges { get; init; }
    public int ExternalPackageReferenceEdges { get; init; }
    public int TransitiveInternalPackageEdges { get; init; }
    public int TransitiveExternalPackageEdges { get; init; }
    public int PackageDependencyEdges { get; init; }
    public int ConditionalInactiveEdges { get; init; }
    public int UnresolvedEdges { get; init; }
    public int SolutionCount { get; init; }
    public int ProjectsOutsideSolutions { get; init; }
    public int SubmoduleCount { get; init; }
    public int ProjectsWithRestoreMetadata { get; init; }
    public int ProjectsMissingRestoreMetadata { get; init; }
    public int ProjectsUsingXmlFallback { get; init; }
    public int VerifiedInternalPackageCount { get; init; }
    public int DuplicatePackageIdCount { get; init; }
    public int CycleCount { get; init; }
    public int DiagnosticCount { get; init; }
    public IReadOnlyList<string> AllTargetFrameworks { get; init; } = [];
}

public sealed record GraphNode
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required NodeKind Kind { get; init; }
    public ProjectKind ProjectKind { get; init; } = ProjectKind.Unknown;
    public string? Language { get; init; }
    public string? RelativePath { get; init; }
    public string? DirectoryGroup { get; init; }
    public IReadOnlyList<string> GroupPath { get; init; } = [];
    public string? Submodule { get; init; }
    public string? Sdk { get; init; }
    public string? OutputType { get; init; }
    public string? AssemblyName { get; init; }
    public string? RootNamespace { get; init; }
    public string? PackageId { get; init; }
    public PackageIdSource PackageIdSource { get; init; } = PackageIdSource.None;
    public string? PackageVersion { get; init; }
    public bool IsPackable { get; init; }
    public bool IsTestProject { get; init; }
    public bool IsImplicitlyDefined { get; init; }
    public bool UsesCentralPackageManagement { get; init; }
    public string? CentralPackageManagementFile { get; init; }
    public IReadOnlyList<string> TargetFrameworks { get; init; } = [];
    public IReadOnlyList<string> Solutions { get; init; } = [];
    public IReadOnlyList<string> ObservedVersions { get; init; } = [];
    public IReadOnlyList<string> ProducingProjectIds { get; init; } = [];
    public RestoreMetadataStatus RestoreMetadataStatus { get; init; } = RestoreMetadataStatus.Missing;
    public string? AssetsFilePath { get; init; }
    public EvaluationMethod EvaluationMethod { get; init; } = EvaluationMethod.MsBuild;
    public IReadOnlyList<string> ImportedBuildFiles { get; init; } = [];
    public IReadOnlyList<EvidenceRecord> Evidence { get; init; } = [];
}

public sealed record GraphEdge
{
    public required string Id { get; init; }
    public required string SourceId { get; init; }
    public required string TargetId { get; init; }
    public required DependencyKind Kind { get; init; }
    public bool IsDirect { get; init; }
    public bool IsInternal { get; init; }
    public bool IsConditional { get; init; }
    public bool IsImplicit { get; init; }
    public ResolutionStatus ResolutionStatus { get; init; } = ResolutionStatus.Resolved;
    public string? PackageId { get; init; }
    public string? DeclaredVersion { get; init; }
    public string? ResolvedVersion { get; init; }
    public string? VersionSource { get; init; }
    public string? Condition { get; init; }
    public string? PrivateAssets { get; init; }
    public string? ReferenceOutputAssembly { get; init; }
    public IReadOnlyList<string> TargetFrameworks { get; init; } = [];
    public IReadOnlyList<string> ViaNodeIds { get; init; } = [];
    public IReadOnlyList<EvidenceRecord> Evidence { get; init; } = [];
}

public sealed record EvidenceRecord
{
    public required string Source { get; init; }
    public string? FilePath { get; init; }
    public int? LineNumber { get; init; }
    public string? TargetFramework { get; init; }
    public string? Detail { get; init; }
}

public sealed record DirectoryGroup
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Path { get; init; }
    public string? ParentGroupId { get; init; }
    public int Depth { get; init; }
    public bool IsSubmodule { get; init; }
    public string? SubmoduleName { get; init; }
    public int ProjectCount { get; init; }
    public int DirectProjectCount { get; init; }
    public IReadOnlyList<string> ProjectIds { get; init; } = [];
    public IReadOnlyList<string> ChildGroupIds { get; init; } = [];
}

public sealed record GroupAggregateEdge
{
    public required string SourceGroupId { get; init; }
    public required string TargetGroupId { get; init; }
    public int TotalCount { get; init; }
    public int ProjectReferenceCount { get; init; }
    public int InternalPackageReferenceCount { get; init; }
    public int ConditionalInactiveCount { get; init; }
    public int UnresolvedCount { get; init; }
    public IReadOnlyList<string> EdgeIds { get; init; } = [];
}

public sealed record InternalPackageInfo
{
    public required string PackageId { get; init; }
    public IReadOnlyList<string> ProducingProjectIds { get; init; } = [];
    public bool IsAmbiguous { get; init; }
    public string? PackageVersion { get; init; }
    public PackageIdSource PackageIdSource { get; init; }
    public int DirectConsumerCount { get; init; }
    public int TransitiveConsumerCount { get; init; }
    public IReadOnlyList<string> DirectConsumerProjectIds { get; init; } = [];
}

public sealed record SolutionInfo
{
    public required string RelativePath { get; init; }
    public required string Name { get; init; }
    public required string Format { get; init; }
    public string? Submodule { get; init; }
    public IReadOnlyList<string> ProjectIds { get; init; } = [];
    public IReadOnlyList<string> MissingProjectPaths { get; init; } = [];
}

public sealed record SubmoduleInfo
{
    public required string Name { get; init; }
    public required string RelativePath { get; init; }
    public string? Url { get; init; }
    public string? Branch { get; init; }
    public string? ParentSubmodule { get; init; }
    public int ProjectCount { get; init; }
}

public sealed record BuildFileInfo
{
    public required string RelativePath { get; init; }
    public required BuildFileKind Kind { get; init; }
    public string? Submodule { get; init; }
    public bool ManagesPackageVersionsCentrally { get; init; }
    public int CentralPackageVersionCount { get; init; }
    public IReadOnlyList<string> ImportedByProjectIds { get; init; } = [];
}

public sealed record DependencyCycle
{
    public required string Id { get; init; }
    public required string Scope { get; init; }
    public IReadOnlyList<string> NodeIds { get; init; } = [];
    public IReadOnlyList<string> EdgeIds { get; init; } = [];
}

public sealed record GraphDiagnostic
{
    public required string Code { get; init; }
    public required DiagnosticSeverity Severity { get; init; }
    public required string Message { get; init; }
    public string? ProjectId { get; init; }
    public string? FilePath { get; init; }
    public string? Detail { get; init; }
}
