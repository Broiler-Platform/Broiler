using Broiler.DependencyGraph.Core.Discovery;
using Broiler.DependencyGraph.Core.Model;

namespace Broiler.DependencyGraph.Core.Analysis;

public sealed class DependencyGraphScanner
{
    public async Task<DependencyGraphDocument> ScanAsync(ScanOptions options, CancellationToken cancellationToken = default)
    {
        var log = options.Verbose ? options.Log : null;

        log?.Invoke($"Discovering repository at '{options.RepositoryPath}'...");
        var discovered = await RepositoryDiscovery.DiscoverAsync(options, cancellationToken);
        log?.Invoke($"Discovered {discovered.Projects.Count} projects, {discovered.Solutions.Count} solutions, {discovered.Submodules.Count} submodules.");

        var analyzer = new MsBuildProjectAnalyzer(discovered.RepositoryRoot, options.Configuration, log);
        var rawProjects = analyzer.AnalyzeProjects(discovered.Projects, cancellationToken);

        return BuildGraph(options, discovered, rawProjects, cancellationToken);
    }

    private DependencyGraphDocument BuildGraph(
        ScanOptions options,
        DiscoveredRepository discovered,
        IReadOnlyList<RawProjectAnalysis> rawProjects,
        CancellationToken cancellationToken)
    {
        var diagnostics = new List<GraphDiagnostic>(discovered.Diagnostics);
        foreach (var rp in rawProjects)
            diagnostics.AddRange(rp.Diagnostics);

        // Map project relative path -> RawProjectAnalysis
        var projectByRelPath = rawProjects.ToDictionary(p => p.RelativePath, p => p, StringComparer.OrdinalIgnoreCase);
        var projectById = rawProjects.ToDictionary(p => p.ProjectId, p => p, StringComparer.Ordinal);

        // Map project -> solutions containing it
        var solutionsByProjectId = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
        var solutionInfos = new List<SolutionInfo>(discovered.Solutions.Count);

        foreach (var sln in discovered.Solutions)
        {
            var memberProjIds = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var relProj in sln.ProjectRelativePaths)
            {
                if (projectByRelPath.TryGetValue(relProj, out var rp))
                {
                    memberProjIds.Add(rp.ProjectId);
                    if (!solutionsByProjectId.TryGetValue(rp.ProjectId, out var slnSet))
                    {
                        slnSet = new SortedSet<string>(StringComparer.Ordinal);
                        solutionsByProjectId[rp.ProjectId] = slnSet;
                    }
                    slnSet.Add(sln.RelativePath);
                }
            }

            solutionInfos.Add(new SolutionInfo
            {
                RelativePath = sln.RelativePath,
                Name = sln.Name,
                Format = sln.Format,
                Submodule = sln.Submodule,
                ProjectIds = memberProjIds.ToList(),
                MissingProjectPaths = sln.MissingProjectPaths
            });
        }

        // Report projects outside any solution
        foreach (var rp in rawProjects)
        {
            if (!solutionsByProjectId.ContainsKey(rp.ProjectId))
            {
                diagnostics.Add(new GraphDiagnostic
                {
                    Code = "PROJECT_OUTSIDE_SOLUTION",
                    Severity = DiagnosticSeverity.Info,
                    ProjectId = rp.ProjectId,
                    FilePath = rp.RelativePath,
                    Message = $"Project '{rp.Name}' is not included in any discovered .sln or .slnx file."
                });
            }
        }

        // Resolve project.assets.json per project (read-only)
        var assetsByProjectId = new Dictionary<string, ProjectAssetsResolution>(StringComparer.Ordinal);
        foreach (var rp in rawProjects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var res = NuGetAssetsResolver.Resolve(discovered.RepositoryRoot, rp.AssetsFileFullPath);
            assetsByProjectId[rp.ProjectId] = res;

            if (res.Status == RestoreMetadataStatus.Missing)
            {
                diagnostics.Add(new GraphDiagnostic
                {
                    Code = "MISSING_RESTORE_METADATA",
                    Severity = DiagnosticSeverity.Warning,
                    ProjectId = rp.ProjectId,
                    FilePath = rp.RelativePath,
                    Message = $"Restore metadata (obj/project.assets.json) not found for '{rp.Name}'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore."
                });
            }
            else if (res.Status == RestoreMetadataStatus.Invalid)
            {
                diagnostics.Add(new GraphDiagnostic
                {
                    Code = "INVALID_RESTORE_METADATA",
                    Severity = DiagnosticSeverity.Warning,
                    ProjectId = rp.ProjectId,
                    FilePath = res.AssetsRelativePath ?? rp.RelativePath,
                    Message = $"Failed to parse project.assets.json for '{rp.Name}': {res.ErrorMessage}"
                });
            }
        }

        // Build verified internal NuGet package index (by evaluated PackageId on packable projects)
        var producersByPackageId = new Dictionary<string, List<RawProjectAnalysis>>(StringComparer.OrdinalIgnoreCase);
        foreach (var rp in rawProjects)
        {
            if (rp.IsPackable && !string.IsNullOrWhiteSpace(rp.PackageId))
            {
                if (!producersByPackageId.TryGetValue(rp.PackageId, out var list))
                {
                    list = [];
                    producersByPackageId[rp.PackageId] = list;
                }
                list.Add(rp);
            }
        }

        // Detect duplicate PackageIds
        var ambiguousInternalNodes = new Dictionary<string, GraphNode>(StringComparer.OrdinalIgnoreCase);
        foreach (var (pkgId, producers) in producersByPackageId.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (producers.Count > 1)
            {
                var orderedProducers = producers.OrderBy(p => p.RelativePath, StringComparer.Ordinal).ToList();
                var prodList = string.Join(", ", orderedProducers.Select(p => p.RelativePath));
                diagnostics.Add(new GraphDiagnostic
                {
                    Code = "DUPLICATE_PACKAGE_ID",
                    Severity = DiagnosticSeverity.Warning,
                    Message = $"Duplicate PackageId '{pkgId}' is produced by {orderedProducers.Count} packable projects: {prodList}."
                });

                var pkgNodeId = PathUtilities.MakeAmbiguousInternalPackageNodeId(pkgId);
                ambiguousInternalNodes[pkgId] = new GraphNode
                {
                    Id = pkgNodeId,
                    Name = pkgId,
                    Kind = NodeKind.InternalPackage,
                    PackageId = pkgId,
                    IsPackable = true,
                    ProducingProjectIds = orderedProducers.Select(p => p.ProjectId).ToList(),
                    Evidence = orderedProducers.Select(p => new EvidenceRecord
                    {
                        Source = "DuplicatePackageIdProducer",
                        FilePath = p.RelativePath,
                        Detail = $"Packable project evaluates PackageId='{p.PackageId}' ({p.PackageIdSource})"
                    }).ToList()
                };
            }
        }

        // Track dynamic external package nodes, unresolved project nodes, and edges
        var externalPackages = new Dictionary<string, MutableExternalPackage>(StringComparer.OrdinalIgnoreCase);
        var unresolvedProjects = new Dictionary<string, GraphNode>(StringComparer.Ordinal);
        var edgesByKey = new Dictionary<string, MutableEdge>(StringComparer.Ordinal);

        void RecordExternalPackage(string pkgId, string? version, bool isImplicit)
        {
            if (!externalPackages.TryGetValue(pkgId, out var ext))
            {
                ext = new MutableExternalPackage(pkgId);
                externalPackages[pkgId] = ext;
            }
            if (!string.IsNullOrWhiteSpace(version))
                ext.ObservedVersions.Add(version.Trim());
            if (!isImplicit)
                ext.AllImplicit = false;
        }

        MutableEdge GetOrAddEdge(string sourceId, DependencyKind kind, string targetId)
        {
            var edgeId = PathUtilities.MakeEdgeId(sourceId, kind, targetId);
            if (!edgesByKey.TryGetValue(edgeId, out var edge))
            {
                edge = new MutableEdge(edgeId, sourceId, kind, targetId);
                edgesByKey[edgeId] = edge;
            }
            return edge;
        }

        // Add ProducesPackage edges for ambiguous internal packages
        foreach (var (_, ambNode) in ambiguousInternalNodes)
        {
            foreach (var prodId in ambNode.ProducingProjectIds)
            {
                var edge = GetOrAddEdge(prodId, DependencyKind.ProducesPackage, ambNode.Id);
                edge.IsDirect = true;
                edge.IsInternal = true;
                edge.PackageId = ambNode.PackageId;
                edge.ResolutionStatus = ResolutionStatus.Ambiguous;
                edge.Evidence.Add(new EvidenceRecord
                {
                    Source = "MsBuildPackageId",
                    FilePath = projectById[prodId].RelativePath,
                    Detail = $"Produces duplicate PackageId '{ambNode.PackageId}'"
                });
            }
        }

        // Track direct and transitive internal package consumers for InternalPackageInfo
        var internalDirectConsumers = new Dictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);
        var internalTransitiveConsumers = new Dictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);

        void TrackInternalConsumer(string pkgId, string projectId, bool isDirect)
        {
            var dict = isDirect ? internalDirectConsumers : internalTransitiveConsumers;
            if (!dict.TryGetValue(pkgId, out var set))
            {
                set = new SortedSet<string>(StringComparer.Ordinal);
                dict[pkgId] = set;
            }
            set.Add(projectId);
        }

        // Helper to resolve a NuGet package ID -> target node ID + whether internal + ambiguous
        (string TargetNodeId, bool IsInternal, bool IsAmbiguous) ResolvePackageTarget(string pkgId, string? version, bool isImplicit)
        {
            if (producersByPackageId.TryGetValue(pkgId, out var producers))
            {
                if (producers.Count == 1)
                    return (producers[0].ProjectId, true, false);
                return (ambiguousInternalNodes[pkgId].Id, true, true);
            }

            RecordExternalPackage(pkgId, version, isImplicit);
            return (PathUtilities.MakeExternalPackageNodeId(pkgId), false, false);
        }

        // Process every project's dependencies
        foreach (var rp in rawProjects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var assets = assetsByProjectId[rp.ProjectId];

            // 1. ProjectReference edges
            foreach (var pref in rp.ProjectReferences)
            {
                string targetNodeId;
                bool targetKnown = false;

                if (pref.TargetRelativePath is not null && projectByRelPath.TryGetValue(pref.TargetRelativePath, out var targetProj))
                {
                    targetNodeId = targetProj.ProjectId;
                    targetKnown = true;
                }
                else
                {
                    var normalizedUnresolved = pref.TargetRelativePath ?? PathUtilities.NormalizeToPosix(pref.RawInclude);
                    targetNodeId = PathUtilities.MakeUnresolvedProjectNodeId(normalizedUnresolved);
                    if (!unresolvedProjects.ContainsKey(targetNodeId))
                    {
                        unresolvedProjects[targetNodeId] = new GraphNode
                        {
                            Id = targetNodeId,
                            Name = Path.GetFileNameWithoutExtension(normalizedUnresolved),
                            Kind = NodeKind.UnresolvedProject,
                            RelativePath = normalizedUnresolved,
                            Evidence =
                            [
                                new EvidenceRecord
                                {
                                    Source = "UnresolvedProjectReference",
                                    FilePath = pref.SourceFile ?? rp.RelativePath,
                                    LineNumber = pref.SourceLine,
                                    Detail = $"Target project file not found or outside scanned repository: '{pref.RawInclude}'"
                                }
                            ]
                        };
                    }

                    if (pref.IsActive)
                    {
                        diagnostics.Add(new GraphDiagnostic
                        {
                            Code = "UNRESOLVED_PROJECT_REFERENCE",
                            Severity = DiagnosticSeverity.Error,
                            ProjectId = rp.ProjectId,
                            FilePath = pref.SourceFile ?? rp.RelativePath,
                            Message = $"ProjectReference '{pref.RawInclude}' in '{rp.Name}' could not be resolved to an existing project in the repository."
                        });
                    }
                }

                var edge = GetOrAddEdge(rp.ProjectId, DependencyKind.ProjectReference, targetNodeId);
                edge.IsDirect = true;
                edge.IsInternal = true;
                edge.IsConditional |= pref.IsConditional;
                edge.Condition ??= pref.Condition;
                edge.PrivateAssets ??= pref.PrivateAssets;
                edge.ReferenceOutputAssembly ??= pref.ReferenceOutputAssembly;
                foreach (var t in pref.TargetFrameworks)
                    edge.TargetFrameworks.Add(t);

                if (!pref.IsActive)
                {
                    edge.UpgradeStatus(ResolutionStatus.ConditionalInactive);
                    diagnostics.Add(new GraphDiagnostic
                    {
                        Code = "CONDITIONAL_INACTIVE_REFERENCE",
                        Severity = DiagnosticSeverity.Info,
                        ProjectId = rp.ProjectId,
                        FilePath = pref.SourceFile ?? rp.RelativePath,
                        Message = $"Conditional ProjectReference '{pref.RawInclude}' is inactive under current evaluation (Condition: {pref.Condition})."
                    });
                }
                else if (!targetKnown || !pref.TargetExistsOnDisk)
                {
                    edge.UpgradeStatus(ResolutionStatus.Unresolved);
                }
                else
                {
                    edge.UpgradeStatus(ResolutionStatus.Resolved);
                }

                edge.Evidence.Add(new EvidenceRecord
                {
                    Source = pref.IsActive ? "MsBuildProjectReference" : "ConditionalXmlProjectReference",
                    FilePath = pref.SourceFile ?? rp.RelativePath,
                    LineNumber = pref.SourceLine,
                    Detail = pref.IsConditional
                        ? $"ProjectReference Include=\"{pref.RawInclude}\" (Condition: {pref.Condition})"
                        : $"ProjectReference Include=\"{pref.RawInclude}\""
                });
            }

            // 2. Direct PackageReference edges
            var directDeclaredPkgIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var pkgRef in rp.PackageReferences)
            {
                if (pkgRef.IsActive)
                    directDeclaredPkgIds.Add(pkgRef.PackageId);

                // Look up resolved version from project.assets.json across matching TFMs
                string? resolvedVersion = null;
                var resolvedTfms = new List<string>();
                if (assets.Status == RestoreMetadataStatus.Available)
                {
                    var tfmsToCheck = pkgRef.TargetFrameworks.Count > 0
                        ? pkgRef.TargetFrameworks
                        : assets.TargetsByTfm.Keys.ToList();

                    foreach (var tfm in tfmsToCheck)
                    {
                        if (assets.TargetsByTfm.TryGetValue(tfm, out var tfmAssets) &&
                            tfmAssets.Packages.TryGetValue(pkgRef.PackageId, out var resolvedPkg))
                        {
                            resolvedVersion ??= resolvedPkg.ResolvedVersion;
                            resolvedTfms.Add(tfm);
                        }
                    }
                }

                var (targetNodeId, isInternal, isAmbiguous) = ResolvePackageTarget(
                    pkgRef.PackageId,
                    resolvedVersion ?? pkgRef.DeclaredVersion,
                    pkgRef.IsImplicit);

                var kind = isInternal
                    ? DependencyKind.InternalPackageReference
                    : DependencyKind.ExternalPackageReference;

                var edge = GetOrAddEdge(rp.ProjectId, kind, targetNodeId);
                edge.IsDirect = true;
                edge.IsInternal = isInternal;
                edge.IsConditional |= pkgRef.IsConditional;
                edge.IsImplicit = edge.IsImplicit && pkgRef.IsImplicit;
                edge.PackageId = pkgRef.PackageId;
                edge.DeclaredVersion ??= pkgRef.DeclaredVersion;
                edge.ResolvedVersion ??= resolvedVersion;
                edge.VersionSource ??= pkgRef.VersionSource;
                edge.Condition ??= pkgRef.Condition;
                edge.PrivateAssets ??= pkgRef.PrivateAssets;

                foreach (var t in pkgRef.TargetFrameworks)
                    edge.TargetFrameworks.Add(t);
                foreach (var t in resolvedTfms)
                    edge.TargetFrameworks.Add(t);

                if (isInternal && pkgRef.IsActive)
                    TrackInternalConsumer(pkgRef.PackageId, rp.ProjectId, isDirect: true);

                if (!pkgRef.IsActive)
                {
                    edge.UpgradeStatus(ResolutionStatus.ConditionalInactive);
                    diagnostics.Add(new GraphDiagnostic
                    {
                        Code = "CONDITIONAL_INACTIVE_REFERENCE",
                        Severity = DiagnosticSeverity.Info,
                        ProjectId = rp.ProjectId,
                        FilePath = pkgRef.SourceFile ?? rp.RelativePath,
                        Message = $"Conditional PackageReference '{pkgRef.PackageId}' is inactive under current evaluation (Condition: {pkgRef.Condition})."
                    });
                }
                else if (isAmbiguous)
                {
                    edge.UpgradeStatus(ResolutionStatus.Ambiguous);
                }
                else if (assets.Status == RestoreMetadataStatus.Available)
                {
                    if (resolvedVersion is not null)
                    {
                        edge.UpgradeStatus(ResolutionStatus.Resolved);
                    }
                    else if (string.IsNullOrWhiteSpace(pkgRef.DeclaredVersion))
                    {
                        edge.UpgradeStatus(ResolutionStatus.Unresolved);
                    }
                    else
                    {
                        // Declared in MSBuild, assets exist, but package not in assets target (e.g., stale restore or analyzer/build-only)
                        edge.UpgradeStatus(ResolutionStatus.Unresolved);
                        diagnostics.Add(new GraphDiagnostic
                        {
                            Code = "STALE_RESTORE_METADATA",
                            Severity = DiagnosticSeverity.Warning,
                            ProjectId = rp.ProjectId,
                            FilePath = assets.AssetsRelativePath ?? rp.RelativePath,
                            Message = $"Declared PackageReference '{pkgRef.PackageId}' ({pkgRef.DeclaredVersion}) in '{rp.Name}' was not found in project.assets.json."
                        });
                    }
                }
                else
                {
                    edge.UpgradeStatus(string.IsNullOrWhiteSpace(pkgRef.DeclaredVersion)
                        ? ResolutionStatus.Unresolved
                        : ResolutionStatus.DeclaredOnly);
                }

                edge.Evidence.Add(new EvidenceRecord
                {
                    Source = pkgRef.IsActive ? "MsBuildPackageReference" : "ConditionalXmlPackageReference",
                    FilePath = pkgRef.SourceFile ?? rp.RelativePath,
                    LineNumber = pkgRef.SourceLine,
                    Detail = $"PackageReference Include=\"{pkgRef.PackageId}\""
                        + (pkgRef.DeclaredVersion is not null ? $" Version=\"{pkgRef.DeclaredVersion}\"" : "")
                        + (pkgRef.VersionSource is not null ? $" [{pkgRef.VersionSource}]" : "")
                        + (pkgRef.IsConditional ? $" (Condition: {pkgRef.Condition})" : "")
                });

                if (resolvedVersion is not null && assets.AssetsRelativePath is not null)
                {
                    edge.Evidence.Add(new EvidenceRecord
                    {
                        Source = "NuGetAssetsFile",
                        FilePath = assets.AssetsRelativePath,
                        TargetFramework = resolvedTfms.Count > 0 ? string.Join(";", resolvedTfms.Distinct(StringComparer.Ordinal)) : null,
                        Detail = $"Resolved {pkgRef.PackageId}/{resolvedVersion} in project.assets.json"
                    });
                }
            }

            // 3. Transitive NuGet dependencies & PackageDependency edges from project.assets.json
            if (options.IncludeTransitive && assets.Status == RestoreMetadataStatus.Available)
            {
                foreach (var (tfm, tfmAssets) in assets.TargetsByTfm.OrderBy(kv => kv.Key, StringComparer.Ordinal))
                {
                    // Build reverse-parent map (childPkgId -> parent node IDs) within this TFM target
                    var parentsByChildPkg = new Dictionary<string, SortedSet<string>>(StringComparer.OrdinalIgnoreCase);

                    // Record package -> package dependencies from assets
                    foreach (var (pkgId, pkgInfo) in tfmAssets.Packages)
                    {
                        var (parentNodeId, _, _) = ResolvePackageTarget(pkgId, pkgInfo.ResolvedVersion, isImplicit: false);

                        foreach (var dep in pkgInfo.Dependencies)
                        {
                            if (!tfmAssets.Packages.TryGetValue(dep.Id, out var childPkg))
                                continue;

                            if (!parentsByChildPkg.TryGetValue(dep.Id, out var parentSet))
                            {
                                parentSet = new SortedSet<string>(StringComparer.Ordinal);
                                parentsByChildPkg[dep.Id] = parentSet;
                            }
                            parentSet.Add(parentNodeId);

                            var (childNodeId, childIsInternal, childAmbiguous) = ResolvePackageTarget(dep.Id, childPkg.ResolvedVersion, isImplicit: false);
                            var pkgEdge = GetOrAddEdge(parentNodeId, DependencyKind.PackageDependency, childNodeId);
                            pkgEdge.IsDirect = true;
                            pkgEdge.IsInternal = childIsInternal;
                            pkgEdge.PackageId = dep.Id;
                            pkgEdge.DeclaredVersion ??= dep.VersionRange;
                            pkgEdge.ResolvedVersion ??= childPkg.ResolvedVersion;
                            pkgEdge.TargetFrameworks.Add(tfm);
                            pkgEdge.UpgradeStatus(childAmbiguous ? ResolutionStatus.Ambiguous : ResolutionStatus.Resolved);

                            // Keep PackageDependency evidence bounded (record first few assets files that confirm it)
                            if (pkgEdge.Evidence.Count < 3 && assets.AssetsRelativePath is not null)
                            {
                                pkgEdge.Evidence.Add(new EvidenceRecord
                                {
                                    Source = "NuGetAssetsFile",
                                    FilePath = assets.AssetsRelativePath,
                                    TargetFramework = tfm,
                                    Detail = $"{pkgId}/{pkgInfo.ResolvedVersion} -> {dep.Id}/{childPkg.ResolvedVersion}"
                                });
                            }
                        }
                    }

                    // Also track project libraries inside assets (for transitive NuGet packages pulled in via ProjectReference!)
                    foreach (var (_, projLib) in tfmAssets.Projects)
                    {
                        string viaId = projLib.ProjectRelativePath is not null && projectByRelPath.TryGetValue(projLib.ProjectRelativePath, out var viaProj)
                            ? viaProj.ProjectId
                            : projLib.Name;

                        foreach (var dep in projLib.Dependencies)
                        {
                            if (!tfmAssets.Packages.ContainsKey(dep.Id))
                                continue;

                            if (!parentsByChildPkg.TryGetValue(dep.Id, out var parentSet))
                            {
                                parentSet = new SortedSet<string>(StringComparer.Ordinal);
                                parentsByChildPkg[dep.Id] = parentSet;
                            }
                            parentSet.Add(viaId);
                        }
                    }

                    // Every package in tfmAssets.Packages that is NOT a direct PackageReference of this project is a verified transitive dependency!
                    foreach (var (pkgId, pkgInfo) in tfmAssets.Packages.OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase))
                    {
                        if (directDeclaredPkgIds.Contains(pkgId) || tfmAssets.DirectSpecPackageIds.Contains(pkgId))
                            continue;

                        var (targetNodeId, isInternal, isAmbiguous) = ResolvePackageTarget(pkgId, pkgInfo.ResolvedVersion, isImplicit: false);

                        // Skip self-dependency if a project somehow resolves its own package transitively
                        if (string.Equals(targetNodeId, rp.ProjectId, StringComparison.Ordinal))
                            continue;

                        var kind = isInternal
                            ? DependencyKind.TransitiveInternalPackageReference
                            : DependencyKind.TransitiveExternalPackageReference;

                        if (isInternal)
                            TrackInternalConsumer(pkgId, rp.ProjectId, isDirect: false);

                        var edge = GetOrAddEdge(rp.ProjectId, kind, targetNodeId);
                        edge.IsDirect = false;
                        edge.IsInternal = isInternal;
                        edge.PackageId = pkgId;
                        edge.ResolvedVersion ??= pkgInfo.ResolvedVersion;
                        edge.TargetFrameworks.Add(tfm);
                        edge.UpgradeStatus(isAmbiguous ? ResolutionStatus.Ambiguous : ResolutionStatus.Resolved);

                        if (parentsByChildPkg.TryGetValue(pkgId, out var viaParents))
                        {
                            foreach (var vp in viaParents)
                                edge.ViaNodeIds.Add(vp);
                        }

                        if (assets.AssetsRelativePath is not null && edge.Evidence.Count < 4)
                        {
                            edge.Evidence.Add(new EvidenceRecord
                            {
                                Source = "NuGetAssetsFile",
                                FilePath = assets.AssetsRelativePath,
                                TargetFramework = tfm,
                                Detail = $"Transitive package {pkgId}/{pkgInfo.ResolvedVersion} resolved in project.assets.json"
                            });
                        }
                    }
                }
            }
        }

        // Build Project GraphNodes
        var allNodes = new List<GraphNode>(rawProjects.Count + externalPackages.Count + ambiguousInternalNodes.Count + unresolvedProjects.Count);

        foreach (var rp in rawProjects)
        {
            var groupSegments = ComputeGroupPath(rp.RelativePath);
            var topGroup = groupSegments.Count > 0 ? groupSegments[0] : "root";
            var assets = assetsByProjectId[rp.ProjectId];
            var slns = solutionsByProjectId.TryGetValue(rp.ProjectId, out var s) ? s.ToList() : [];

            var projectEvidence = new List<EvidenceRecord>
            {
                new()
                {
                    Source = rp.EvaluationMethod == EvaluationMethod.MsBuild ? "MsBuildEvaluation" : "XmlFallback",
                    FilePath = rp.RelativePath,
                    Detail = $"Discovered {rp.Language} project ({ClassifyProjectKind(rp)})"
                }
            };

            if (rp.IsPackable && !string.IsNullOrWhiteSpace(rp.PackageId))
            {
                projectEvidence.Add(new EvidenceRecord
                {
                    Source = "PackageIdentity",
                    FilePath = rp.RelativePath,
                    Detail = $"IsPackable=true, PackageId='{rp.PackageId}' ({rp.PackageIdSource}), Version='{rp.PackageVersion ?? "unspecified"}'"
                });
            }

            if (assets.AssetsRelativePath is not null)
            {
                projectEvidence.Add(new EvidenceRecord
                {
                    Source = "NuGetAssetsFile",
                    FilePath = assets.AssetsRelativePath,
                    Detail = $"Restore metadata status: {assets.Status} ({assets.TargetsByTfm.Count} target(s))"
                });
            }

            allNodes.Add(new GraphNode
            {
                Id = rp.ProjectId,
                Name = rp.Name,
                Kind = NodeKind.Project,
                ProjectKind = ClassifyProjectKind(rp),
                Language = rp.Language,
                RelativePath = rp.RelativePath,
                DirectoryGroup = topGroup,
                GroupPath = groupSegments,
                Submodule = rp.Submodule,
                Sdk = rp.Sdk,
                OutputType = rp.OutputType,
                AssemblyName = rp.AssemblyName,
                RootNamespace = rp.RootNamespace,
                PackageId = rp.PackageId,
                PackageIdSource = rp.PackageIdSource,
                PackageVersion = rp.PackageVersion,
                IsPackable = rp.IsPackable,
                IsTestProject = rp.IsTestProject,
                UsesCentralPackageManagement = rp.UsesCentralPackageManagement,
                CentralPackageManagementFile = rp.CentralPackageManagementFile,
                TargetFrameworks = rp.TargetFrameworks,
                Solutions = slns,
                RestoreMetadataStatus = assets.Status,
                AssetsFilePath = assets.AssetsRelativePath,
                EvaluationMethod = rp.EvaluationMethod,
                ImportedBuildFiles = rp.ImportedRepoFiles,
                Evidence = projectEvidence
            });
        }

        // Add External Package nodes
        foreach (var ext in externalPackages.Values)
        {
            allNodes.Add(new GraphNode
            {
                Id = PathUtilities.MakeExternalPackageNodeId(ext.PackageId),
                Name = ext.PackageId,
                Kind = NodeKind.ExternalPackage,
                PackageId = ext.PackageId,
                IsImplicitlyDefined = ext.AllImplicit,
                ObservedVersions = ext.ObservedVersions.OrderBy(v => v, StringComparer.Ordinal).ToList()
            });
        }

        // Add Ambiguous Internal Package nodes and Unresolved Project nodes
        allNodes.AddRange(ambiguousInternalNodes.Values);
        allNodes.AddRange(unresolvedProjects.Values);

        // Sort nodes & edges deterministically
        var sortedNodes = allNodes.OrderBy(n => n.Id, StringComparer.Ordinal).ToList();
        var sortedEdges = edgesByKey.Values
            .Select(e => e.ToImmutable())
            .OrderBy(e => e.SourceId, StringComparer.Ordinal)
            .ThenBy(e => e.TargetId, StringComparer.Ordinal)
            .ThenBy(e => e.Kind.ToString(), StringComparer.Ordinal)
            .ToList();

        // Build hierarchical directory groups and depth-1 overview aggregate edges
        var submodulePaths = discovered.Submodules.ToDictionary(s => s.RelativePath, s => s.Name, StringComparer.OrdinalIgnoreCase);
        var (groups, overviewEdges) = BuildDirectoryGroupsAndOverview(sortedNodes, sortedEdges, submodulePaths, groupDepth: 1);

        // Build InternalPackages catalog
        var internalPackagesCatalog = producersByPackageId
            .OrderBy(kv => kv.Key, StringComparer.OrdinalIgnoreCase)
            .Select(kv =>
            {
                var pkgId = kv.Key;
                var prods = kv.Value.OrderBy(p => p.RelativePath, StringComparer.Ordinal).ToList();
                var directConsumers = internalDirectConsumers.TryGetValue(pkgId, out var dc) ? dc.ToList() : [];
                var transitiveConsumers = internalTransitiveConsumers.TryGetValue(pkgId, out var tc) ? tc.ToList() : [];
                return new InternalPackageInfo
                {
                    PackageId = pkgId,
                    ProducingProjectIds = prods.Select(p => p.ProjectId).ToList(),
                    IsAmbiguous = prods.Count > 1,
                    PackageVersion = prods.Count == 1 ? prods[0].PackageVersion : null,
                    PackageIdSource = prods[0].PackageIdSource,
                    DirectConsumerCount = directConsumers.Count,
                    TransitiveConsumerCount = transitiveConsumers.Count,
                    DirectConsumerProjectIds = directConsumers
                };
            })
            .ToList();

        // Build BuildFiles catalog including imported .props/.targets discovered via MSBuild
        var buildFilesByPath = new Dictionary<string, (BuildFileKind Kind, string? Submodule, SortedSet<string> ImportedBy)>(StringComparer.OrdinalIgnoreCase);
        foreach (var bf in discovered.BuildFiles)
        {
            buildFilesByPath[bf.RelativePath] = (bf.Kind, bf.Submodule, new SortedSet<string>(StringComparer.Ordinal));
        }

        foreach (var rp in rawProjects)
        {
            foreach (var imp in rp.ImportedRepoFiles)
            {
                if (!buildFilesByPath.TryGetValue(imp, out var entry))
                {
                    var kind = imp.EndsWith(".targets", StringComparison.OrdinalIgnoreCase)
                        ? BuildFileKind.ImportedTargets
                        : BuildFileKind.ImportedProps;
                    entry = (kind, rp.Submodule, new SortedSet<string>(StringComparer.Ordinal));
                    buildFilesByPath[imp] = entry;
                }
                entry.ImportedBy.Add(rp.ProjectId);
            }
        }

        var cpmStatsByFile = rawProjects
            .Where(p => p.CentralPackageManagementFile is not null)
            .GroupBy(p => p.CentralPackageManagementFile!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                g => g.Key,
                g => (Manages: g.Any(p => p.UsesCentralPackageManagement), Count: g.Max(p => p.CentralPackageVersions.Count)),
                StringComparer.OrdinalIgnoreCase);

        var buildFileInfos = buildFilesByPath
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv =>
            {
                cpmStatsByFile.TryGetValue(kv.Key, out var cpmStat);
                return new BuildFileInfo
                {
                    RelativePath = kv.Key,
                    Kind = kv.Value.Kind,
                    Submodule = kv.Value.Submodule,
                    ManagesPackageVersionsCentrally = cpmStat.Manages,
                    CentralPackageVersionCount = cpmStat.Count,
                    ImportedByProjectIds = kv.Value.ImportedBy.ToList()
                };
            })
            .ToList();

        // Detect cycles in active direct internal dependencies (ProjectReference + InternalPackageReference)
        var projectNodeIds = sortedNodes.Where(n => n.Kind == NodeKind.Project).Select(n => n.Id).ToList();
        var activeProjectRefEdges = sortedEdges
            .Where(e => e.Kind == DependencyKind.ProjectReference && e.ResolutionStatus != ResolutionStatus.ConditionalInactive)
            .ToList();
        var activeInternalEdges = sortedEdges
            .Where(e => (e.Kind == DependencyKind.ProjectReference || e.Kind == DependencyKind.InternalPackageReference)
                        && e.ResolutionStatus != ResolutionStatus.ConditionalInactive)
            .ToList();

        var cycles = new List<DependencyCycle>();
        cycles.AddRange(CycleDetector.DetectCycles(projectNodeIds, activeProjectRefEdges, "project-references"));
        var combinedCycles = CycleDetector.DetectCycles(projectNodeIds, activeInternalEdges, "internal-dependencies");
        foreach (var c in combinedCycles)
        {
            // Avoid duplicating exact same node set already reported in project-references scope
            if (!cycles.Any(existing => existing.NodeIds.SequenceEqual(c.NodeIds, StringComparer.Ordinal)))
                cycles.Add(c);
        }

        foreach (var cycle in cycles)
        {
            var names = cycle.NodeIds
                .Select(id => projectById.TryGetValue(id, out var p) ? p.Name : id)
                .ToList();
            diagnostics.Add(new GraphDiagnostic
            {
                Code = "CYCLIC_DEPENDENCY",
                Severity = DiagnosticSeverity.Warning,
                Message = $"Dependency cycle detected ({cycle.Scope}) involving {cycle.NodeIds.Count} projects: {string.Join(" <-> ", names)}."
            });
        }

        // Deduplicate & deterministically sort diagnostics
        var sortedDiagnostics = diagnostics
            .DistinctBy(d => (d.Code, d.ProjectId, d.FilePath, d.Message))
            .OrderBy(d => d.Code, StringComparer.Ordinal)
            .ThenBy(d => d.ProjectId ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(d => d.FilePath ?? string.Empty, StringComparer.Ordinal)
            .ThenBy(d => d.Message, StringComparer.Ordinal)
            .ToList();

        var allTfms = sortedNodes
            .SelectMany(n => n.TargetFrameworks)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(t => t, StringComparer.Ordinal)
            .ToList();

        var summary = new GraphSummary
        {
            TotalNodes = sortedNodes.Count,
            ProjectCount = sortedNodes.Count(n => n.Kind == NodeKind.Project),
            ExternalPackageCount = sortedNodes.Count(n => n.Kind == NodeKind.ExternalPackage),
            AmbiguousInternalPackageCount = sortedNodes.Count(n => n.Kind == NodeKind.InternalPackage),
            UnresolvedProjectCount = sortedNodes.Count(n => n.Kind == NodeKind.UnresolvedProject),
            TotalEdges = sortedEdges.Count,
            ProjectReferenceEdges = sortedEdges.Count(e => e.Kind == DependencyKind.ProjectReference),
            InternalPackageReferenceEdges = sortedEdges.Count(e => e.Kind == DependencyKind.InternalPackageReference),
            ExternalPackageReferenceEdges = sortedEdges.Count(e => e.Kind == DependencyKind.ExternalPackageReference),
            TransitiveInternalPackageEdges = sortedEdges.Count(e => e.Kind == DependencyKind.TransitiveInternalPackageReference),
            TransitiveExternalPackageEdges = sortedEdges.Count(e => e.Kind == DependencyKind.TransitiveExternalPackageReference),
            PackageDependencyEdges = sortedEdges.Count(e => e.Kind == DependencyKind.PackageDependency),
            ConditionalInactiveEdges = sortedEdges.Count(e => e.ResolutionStatus == ResolutionStatus.ConditionalInactive),
            UnresolvedEdges = sortedEdges.Count(e => e.ResolutionStatus == ResolutionStatus.Unresolved),
            SolutionCount = solutionInfos.Count,
            ProjectsOutsideSolutions = sortedNodes.Count(n => n.Kind == NodeKind.Project && n.Solutions.Count == 0),
            SubmoduleCount = discovered.Submodules.Count,
            ProjectsWithRestoreMetadata = sortedNodes.Count(n => n.Kind == NodeKind.Project && n.RestoreMetadataStatus == RestoreMetadataStatus.Available),
            ProjectsMissingRestoreMetadata = sortedNodes.Count(n => n.Kind == NodeKind.Project && n.RestoreMetadataStatus != RestoreMetadataStatus.Available),
            ProjectsUsingXmlFallback = sortedNodes.Count(n => n.Kind == NodeKind.Project && n.EvaluationMethod == EvaluationMethod.XmlFallback),
            VerifiedInternalPackageCount = internalPackagesCatalog.Count,
            DuplicatePackageIdCount = internalPackagesCatalog.Count(p => p.IsAmbiguous),
            CycleCount = cycles.Count,
            DiagnosticCount = sortedDiagnostics.Count,
            AllTargetFrameworks = allTfms
        };

        return new DependencyGraphDocument
        {
            Metadata = new GraphMetadata
            {
                RepositoryName = discovered.RepositoryName,
                Configuration = options.Configuration,
                IncludeTransitive = options.IncludeTransitive,
                ExcludedPatterns = options.GetEffectiveExcludes(),
                MsBuildVersion = MsBuildEnvironment.MsBuildVersion,
                DotNetSdkVersion = Environment.Version.ToString()
            },
            Summary = summary,
            Nodes = sortedNodes,
            Edges = sortedEdges,
            Groups = groups,
            OverviewEdges = overviewEdges,
            InternalPackages = internalPackagesCatalog,
            Solutions = solutionInfos,
            Submodules = discovered.Submodules,
            BuildFiles = buildFileInfos,
            Cycles = cycles,
            Diagnostics = sortedDiagnostics
        };
    }

    public static (IReadOnlyList<DirectoryGroup> Groups, IReadOnlyList<GroupAggregateEdge> OverviewEdges)
        BuildDirectoryGroupsAndOverview(
            IReadOnlyList<GraphNode> nodes,
            IReadOnlyList<GraphEdge> edges,
            IReadOnlyDictionary<string, string>? submodulePaths = null,
            int groupDepth = 1)
    {
        var projects = nodes.Where(n => n.Kind == NodeKind.Project).ToList();
        var groupBuilders = new Dictionary<string, MutableGroup>(StringComparer.Ordinal);

        MutableGroup EnsureGroup(string relPath, int depth, string? parentId)
        {
            var id = PathUtilities.MakeGroupId(relPath);
            if (!groupBuilders.TryGetValue(id, out var g))
            {
                var name = string.IsNullOrEmpty(relPath) ? "(root)" : relPath.Split('/')[^1];
                string? smName = null;
                if (submodulePaths is not null)
                    submodulePaths.TryGetValue(relPath, out smName);

                g = new MutableGroup(id, name, relPath, parentId, depth, smName is not null, smName);
                groupBuilders[id] = g;
            }
            return g;
        }

        var projectToDepthGroup = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var proj in projects)
        {
            var segments = proj.GroupPath.Count > 0 ? proj.GroupPath : ComputeGroupPath(proj.RelativePath ?? proj.Name);
            if (segments.Count == 0)
            {
                var rootG = EnsureGroup(string.Empty, 1, null);
                rootG.ProjectIds.Add(proj.Id);
                rootG.DirectProjectIds.Add(proj.Id);
                projectToDepthGroup[proj.Id] = rootG.Id;
                continue;
            }

            string? parentId = null;
            string currentPath = string.Empty;
            for (int i = 0; i < segments.Count; i++)
            {
                currentPath = i == 0 ? segments[i] : $"{currentPath}/{segments[i]}";
                var g = EnsureGroup(currentPath, i + 1, parentId);
                g.ProjectIds.Add(proj.Id);

                if (parentId is not null && groupBuilders.TryGetValue(parentId, out var parentG))
                    parentG.ChildGroupIds.Add(g.Id);

                if (i == segments.Count - 1)
                    g.DirectProjectIds.Add(proj.Id);

                if (i + 1 == Math.Min(groupDepth, segments.Count))
                    projectToDepthGroup[proj.Id] = g.Id;

                parentId = g.Id;
            }
        }

        // Aggregate direct internal dependencies between groups at groupDepth
        var aggByPair = new Dictionary<(string Src, string Dst), MutableGroupEdge>();

        foreach (var edge in edges)
        {
            if (edge.Kind is not (DependencyKind.ProjectReference or DependencyKind.InternalPackageReference))
                continue;

            if (!projectToDepthGroup.TryGetValue(edge.SourceId, out var srcGroup) ||
                !projectToDepthGroup.TryGetValue(edge.TargetId, out var dstGroup))
            {
                continue;
            }

            if (string.Equals(srcGroup, dstGroup, StringComparison.Ordinal))
                continue;

            var key = (srcGroup, dstGroup);
            if (!aggByPair.TryGetValue(key, out var agg))
            {
                agg = new MutableGroupEdge(srcGroup, dstGroup);
                aggByPair[key] = agg;
            }

            agg.EdgeIds.Add(edge.Id);
            if (edge.ResolutionStatus == ResolutionStatus.ConditionalInactive)
                agg.ConditionalInactiveCount++;
            else if (edge.ResolutionStatus == ResolutionStatus.Unresolved)
                agg.UnresolvedCount++;

            if (edge.Kind == DependencyKind.ProjectReference)
                agg.ProjectReferenceCount++;
            else if (edge.Kind == DependencyKind.InternalPackageReference)
                agg.InternalPackageReferenceCount++;
        }

        var sortedGroups = groupBuilders.Values
            .Select(g => g.ToImmutable())
            .OrderBy(g => g.Depth)
            .ThenBy(g => g.Path, StringComparer.Ordinal)
            .ToList();

        var sortedOverviewEdges = aggByPair.Values
            .Select(a => a.ToImmutable())
            .OrderBy(a => a.SourceGroupId, StringComparer.Ordinal)
            .ThenBy(a => a.TargetGroupId, StringComparer.Ordinal)
            .ToList();

        return (sortedGroups, sortedOverviewEdges);
    }

    private static IReadOnlyList<string> ComputeGroupPath(string relativeProjectPath)
    {
        var posix = PathUtilities.NormalizeToPosix(relativeProjectPath);
        var parts = posix.Split('/', StringSplitOptions.RemoveEmptyEntries);
        // Strip the filename and the project's own leaf folder if it matches the project name
        if (parts.Length <= 1)
            return [];

        var dirParts = parts[..^1];
        var projectName = Path.GetFileNameWithoutExtension(parts[^1]);
        if (dirParts.Length > 1 && dirParts[^1].Equals(projectName, StringComparison.OrdinalIgnoreCase))
            dirParts = dirParts[..^1];

        return dirParts;
    }

    private static ProjectKind ClassifyProjectKind(RawProjectAnalysis rp)
    {
        if (rp.IsTestProject)
            return ProjectKind.Test;
        if (rp.IsRoslynComponent || rp.Name.Contains("Generator", StringComparison.OrdinalIgnoreCase))
            return ProjectKind.Generator;
        if (rp.Name.Contains("Benchmark", StringComparison.OrdinalIgnoreCase))
            return ProjectKind.Benchmark;
        if (rp.Sdk?.Contains("Web", StringComparison.OrdinalIgnoreCase) == true)
            return ProjectKind.Web;
        if (string.Equals(rp.OutputType, "Exe", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(rp.OutputType, "WinExe", StringComparison.OrdinalIgnoreCase))
            return ProjectKind.Executable;
        return ProjectKind.Library;
    }

    private sealed class MutableExternalPackage(string packageId)
    {
        public string PackageId { get; } = packageId;
        public bool AllImplicit { get; set; } = true;
        public HashSet<string> ObservedVersions { get; } = new(StringComparer.Ordinal);
    }

    private sealed class MutableEdge(string id, string sourceId, DependencyKind kind, string targetId)
    {
        public string Id { get; } = id;
        public string SourceId { get; } = sourceId;
        public DependencyKind Kind { get; } = kind;
        public string TargetId { get; } = targetId;
        public bool IsDirect { get; set; }
        public bool IsInternal { get; set; }
        public bool IsConditional { get; set; }
        public bool IsImplicit { get; set; } = true;
        public ResolutionStatus ResolutionStatus { get; set; } = ResolutionStatus.DeclaredOnly;
        public bool HasStatus { get; private set; }
        public string? PackageId { get; set; }
        public string? DeclaredVersion { get; set; }
        public string? ResolvedVersion { get; set; }
        public string? VersionSource { get; set; }
        public string? Condition { get; set; }
        public string? PrivateAssets { get; set; }
        public string? ReferenceOutputAssembly { get; set; }
        public SortedSet<string> TargetFrameworks { get; } = new(StringComparer.Ordinal);
        public SortedSet<string> ViaNodeIds { get; } = new(StringComparer.Ordinal);
        public List<EvidenceRecord> Evidence { get; } = [];

        public void UpgradeStatus(ResolutionStatus candidate)
        {
            if (!HasStatus)
            {
                ResolutionStatus = candidate;
                HasStatus = true;
                return;
            }

            // Precedence: Resolved > Ambiguous > DeclaredOnly > Unresolved > ConditionalInactive
            int Rank(ResolutionStatus s) => s switch
            {
                ResolutionStatus.Resolved => 5,
                ResolutionStatus.Ambiguous => 4,
                ResolutionStatus.DeclaredOnly => 3,
                ResolutionStatus.Unresolved => 2,
                ResolutionStatus.ConditionalInactive => 1,
                _ => 0
            };

            if (Rank(candidate) > Rank(ResolutionStatus))
                ResolutionStatus = candidate;
        }

        public GraphEdge ToImmutable() => new()
        {
            Id = Id,
            SourceId = SourceId,
            TargetId = TargetId,
            Kind = Kind,
            IsDirect = IsDirect,
            IsInternal = IsInternal,
            IsConditional = IsConditional,
            IsImplicit = IsImplicit && Kind is DependencyKind.ExternalPackageReference or DependencyKind.InternalPackageReference,
            ResolutionStatus = ResolutionStatus,
            PackageId = PackageId,
            DeclaredVersion = DeclaredVersion,
            ResolvedVersion = ResolvedVersion,
            VersionSource = VersionSource,
            Condition = Condition,
            PrivateAssets = PrivateAssets,
            ReferenceOutputAssembly = ReferenceOutputAssembly,
            TargetFrameworks = TargetFrameworks.ToList(),
            ViaNodeIds = ViaNodeIds.ToList(),
            Evidence = Evidence
                .DistinctBy(e => (e.Source, e.FilePath, e.LineNumber, e.TargetFramework, e.Detail))
                .OrderBy(e => e.Source, StringComparer.Ordinal)
                .ThenBy(e => e.FilePath ?? string.Empty, StringComparer.Ordinal)
                .ThenBy(e => e.LineNumber ?? 0)
                .ToList()
        };
    }

    private sealed class MutableGroup(
        string id,
        string name,
        string path,
        string? parentGroupId,
        int depth,
        bool isSubmodule,
        string? submoduleName)
    {
        public string Id { get; } = id;
        public string Name { get; } = name;
        public string Path { get; } = path;
        public string? ParentGroupId { get; } = parentGroupId;
        public int Depth { get; } = depth;
        public bool IsSubmodule { get; } = isSubmodule;
        public string? SubmoduleName { get; } = submoduleName;
        public SortedSet<string> ProjectIds { get; } = new(StringComparer.Ordinal);
        public SortedSet<string> DirectProjectIds { get; } = new(StringComparer.Ordinal);
        public SortedSet<string> ChildGroupIds { get; } = new(StringComparer.Ordinal);

        public DirectoryGroup ToImmutable() => new()
        {
            Id = Id,
            Name = Name,
            Path = Path,
            ParentGroupId = ParentGroupId,
            Depth = Depth,
            IsSubmodule = IsSubmodule,
            SubmoduleName = SubmoduleName,
            ProjectCount = ProjectIds.Count,
            DirectProjectCount = DirectProjectIds.Count,
            ProjectIds = ProjectIds.ToList(),
            ChildGroupIds = ChildGroupIds.ToList()
        };
    }

    private sealed class MutableGroupEdge(string src, string dst)
    {
        public string SourceGroupId { get; } = src;
        public string TargetGroupId { get; } = dst;
        public int ProjectReferenceCount { get; set; }
        public int InternalPackageReferenceCount { get; set; }
        public int ConditionalInactiveCount { get; set; }
        public int UnresolvedCount { get; set; }
        public SortedSet<string> EdgeIds { get; } = new(StringComparer.Ordinal);

        public GroupAggregateEdge ToImmutable() => new()
        {
            SourceGroupId = SourceGroupId,
            TargetGroupId = TargetGroupId,
            TotalCount = EdgeIds.Count,
            ProjectReferenceCount = ProjectReferenceCount,
            InternalPackageReferenceCount = InternalPackageReferenceCount,
            ConditionalInactiveCount = ConditionalInactiveCount,
            UnresolvedCount = UnresolvedCount,
            EdgeIds = EdgeIds.ToList()
        };
    }
}
