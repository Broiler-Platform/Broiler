using System.Text.Json.Serialization;

namespace Broiler.DependencyGraph.Core.Model;

[JsonConverter(typeof(JsonStringEnumConverter<NodeKind>))]
public enum NodeKind
{
    Project,
    ExternalPackage,
    InternalPackage,
    UnresolvedProject
}

[JsonConverter(typeof(JsonStringEnumConverter<ProjectKind>))]
public enum ProjectKind
{
    Unknown,
    Library,
    Executable,
    Test,
    Web,
    Generator,
    Benchmark
}

[JsonConverter(typeof(JsonStringEnumConverter<DependencyKind>))]
public enum DependencyKind
{
    ProjectReference,
    InternalPackageReference,
    ExternalPackageReference,
    TransitiveInternalPackageReference,
    TransitiveExternalPackageReference,
    PackageDependency,
    ProducesPackage
}

[JsonConverter(typeof(JsonStringEnumConverter<ResolutionStatus>))]
public enum ResolutionStatus
{
    Resolved,
    DeclaredOnly,
    ConditionalInactive,
    Unresolved,
    Ambiguous
}

[JsonConverter(typeof(JsonStringEnumConverter<RestoreMetadataStatus>))]
public enum RestoreMetadataStatus
{
    Available,
    Missing,
    Invalid
}

[JsonConverter(typeof(JsonStringEnumConverter<EvaluationMethod>))]
public enum EvaluationMethod
{
    MsBuild,
    XmlFallback
}

[JsonConverter(typeof(JsonStringEnumConverter<PackageIdSource>))]
public enum PackageIdSource
{
    None,
    ExplicitPackageId,
    MsBuildEvaluatedDefault,
    XmlFallbackDefault
}

[JsonConverter(typeof(JsonStringEnumConverter<DiagnosticSeverity>))]
public enum DiagnosticSeverity
{
    Info,
    Warning,
    Error
}

[JsonConverter(typeof(JsonStringEnumConverter<BuildFileKind>))]
public enum BuildFileKind
{
    DirectoryBuildProps,
    DirectoryBuildTargets,
    DirectoryPackagesProps,
    ImportedProps,
    ImportedTargets,
    Solution,
    SolutionXml
}
