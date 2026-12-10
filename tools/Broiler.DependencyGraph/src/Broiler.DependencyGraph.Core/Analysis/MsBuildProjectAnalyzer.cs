using System.Xml.Linq;
using Broiler.DependencyGraph.Core.Discovery;
using Broiler.DependencyGraph.Core.Model;
using Microsoft.Build.Construction;
using Microsoft.Build.Evaluation;

namespace Broiler.DependencyGraph.Core.Analysis;

public sealed class MsBuildProjectAnalyzer
{
    private readonly string _repoRoot;
    private readonly string _configuration;
    private readonly Action<string>? _log;

    public MsBuildProjectAnalyzer(string repoRoot, string configuration = "Debug", Action<string>? log = null)
    {
        _repoRoot = Path.GetFullPath(repoRoot);
        _configuration = string.IsNullOrWhiteSpace(configuration) ? "Debug" : configuration;
        _log = log;
    }

    public IReadOnlyList<RawProjectAnalysis> AnalyzeProjects(
        IReadOnlyList<DiscoveredProjectFile> projects,
        CancellationToken cancellationToken = default)
    {
        MsBuildEnvironment.EnsureRegistered();

        var results = new List<RawProjectAnalysis>(projects.Count);

        // Use a dedicated ProjectCollection and unload after each project to keep memory bounded
        using var collection = new ProjectCollection(
            globalProperties: new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Configuration"] = _configuration,
                ["DesignTimeBuild"] = "true",
                ["BuildingProject"] = "false",
                ["SkipInvalidConfigurations"] = "true",
                ["EnableWindowsTargeting"] = "true"
            });

        int index = 0;
        foreach (var projFile in projects)
        {
            cancellationToken.ThrowIfCancellationRequested();
            index++;
            if (index == 1 || index % 50 == 0 || index == projects.Count)
                _log?.Invoke($"Analyzing projects: {index}/{projects.Count} ({projFile.RelativePath})");

            results.Add(AnalyzeSingleProject(collection, projFile));
        }

        return results;
    }

    private RawProjectAnalysis AnalyzeSingleProject(ProjectCollection collection, DiscoveredProjectFile projFile)
    {
        var projectId = PathUtilities.MakeProjectNodeId(projFile.RelativePath);
        var diagnostics = new List<GraphDiagnostic>();

        try
        {
            var outerProps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["Configuration"] = _configuration,
                ["DesignTimeBuild"] = "true",
                ["BuildingProject"] = "false",
                ["SkipInvalidConfigurations"] = "true",
                ["EnableWindowsTargeting"] = "true"
            };

            var loadSettings = ProjectLoadSettings.IgnoreMissingImports
                | ProjectLoadSettings.IgnoreInvalidImports
                | ProjectLoadSettings.IgnoreEmptyImports
                | ProjectLoadSettings.RecordDuplicateButNotCircularImports;

            var outerProject = Project.FromFile(
                projFile.FullPath,
                new Microsoft.Build.Definition.ProjectOptions
                {
                    GlobalProperties = outerProps,
                    ProjectCollection = collection,
                    LoadSettings = loadSettings
                });

            try
            {
                var rawTfms = ExtractTargetFrameworks(outerProject);
                var evaluatedPerTfm = new List<(string Tfm, Project Project, bool NeedsUnload)>();

                if (rawTfms.Count <= 1)
                {
                    var singleTfm = rawTfms.Count == 1 ? rawTfms[0] : string.Empty;
                    evaluatedPerTfm.Add((singleTfm, outerProject, false));
                }
                else
                {
                    foreach (var tfm in rawTfms)
                    {
                        var tfmProps = new Dictionary<string, string>(outerProps, StringComparer.OrdinalIgnoreCase)
                        {
                            ["TargetFramework"] = tfm
                        };

                        try
                        {
                            var tfmProject = Project.FromFile(
                                projFile.FullPath,
                                new Microsoft.Build.Definition.ProjectOptions
                                {
                                    GlobalProperties = tfmProps,
                                    ProjectCollection = collection,
                                    LoadSettings = loadSettings
                                });
                            evaluatedPerTfm.Add((tfm, tfmProject, true));
                        }
                        catch (Exception ex)
                        {
                            diagnostics.Add(new GraphDiagnostic
                            {
                                Code = "TFM_EVALUATION_FAILED",
                                Severity = DiagnosticSeverity.Warning,
                                ProjectId = projectId,
                                FilePath = projFile.RelativePath,
                                Message = $"MSBuild evaluation failed for target framework '{tfm}': {ex.Message}"
                            });
                        }
                    }

                    if (evaluatedPerTfm.Count == 0)
                        evaluatedPerTfm.Add((string.Empty, outerProject, false));
                }

                try
                {
                    return ExtractFromEvaluatedProjects(projFile, projectId, outerProject, rawTfms, evaluatedPerTfm, diagnostics);
                }
                finally
                {
                    foreach (var (_, p, needsUnload) in evaluatedPerTfm)
                    {
                        if (needsUnload)
                            collection.UnloadProject(p);
                    }
                }
            }
            finally
            {
                collection.UnloadProject(outerProject);
            }
        }
        catch (Exception ex)
        {
            diagnostics.Add(new GraphDiagnostic
            {
                Code = "EVALUATION_FALLBACK",
                Severity = DiagnosticSeverity.Warning,
                ProjectId = projectId,
                FilePath = projFile.RelativePath,
                Message = $"MSBuild evaluation failed; using XML fallback inspection: {ex.Message}"
            });

            return AnalyzeWithXmlFallback(projFile, projectId, ex.Message, diagnostics);
        }
    }

    private RawProjectAnalysis ExtractFromEvaluatedProjects(
        DiscoveredProjectFile projFile,
        string projectId,
        Project outerProject,
        IReadOnlyList<string> targetFrameworks,
        IReadOnlyList<(string Tfm, Project Project, bool NeedsUnload)> evaluatedPerTfm,
        List<GraphDiagnostic> diagnostics)
    {
        var primary = evaluatedPerTfm[0].Project;
        var projectDir = Path.GetDirectoryName(projFile.FullPath) ?? _repoRoot;

        // Collect all repo-local imported files (and track explicit imports + conditional imports)
        var importedRepoFiles = new SortedSet<string>(StringComparer.Ordinal);
        var repoRootElements = new Dictionary<string, ProjectRootElement>(StringComparer.OrdinalIgnoreCase)
        {
            [projFile.FullPath] = outerProject.Xml
        };

        void CollectImports(Project proj)
        {
            foreach (var imp in proj.Imports)
            {
                var importedPath = imp.ImportedProject?.FullPath;
                if (string.IsNullOrWhiteSpace(importedPath))
                    continue;

                if (PathUtilities.IsInsideDirectory(_repoRoot, importedPath))
                {
                    var rel = PathUtilities.ToRepoRelativePosix(_repoRoot, importedPath);
                    if (!rel.Equals(projFile.RelativePath, StringComparison.OrdinalIgnoreCase) &&
                        !IsGeneratedIntermediateFile(rel))
                    {
                        importedRepoFiles.Add(rel);
                        repoRootElements.TryAdd(importedPath, imp.ImportedProject!);
                    }
                }
            }
        }

        CollectImports(outerProject);
        foreach (var (_, tfmProj, _) in evaluatedPerTfm)
            CollectImports(tfmProj);

        // Also inspect unevaluated conditional <Import> elements in the project file
        InspectConditionalImports(outerProject.Xml, projectDir, projFile.RelativePath, projectId, importedRepoFiles, diagnostics);

        // Central Package Management metadata
        var usesCpm = string.Equals(
            GetProperty(primary, "ManagePackageVersionsCentrally"),
            "true",
            StringComparison.OrdinalIgnoreCase);

        string? cpmFileRel = null;
        var cpmFileFull = GetProperty(primary, "DirectoryPackagesPropsPath");
        if (!string.IsNullOrWhiteSpace(cpmFileFull) && File.Exists(cpmFileFull) && PathUtilities.IsInsideDirectory(_repoRoot, cpmFileFull))
        {
            cpmFileRel = PathUtilities.ToRepoRelativePosix(_repoRoot, cpmFileFull);
            importedRepoFiles.Add(cpmFileRel);
        }
        else
        {
            // Check imported files for Directory.Packages.props
            cpmFileRel = importedRepoFiles.FirstOrDefault(f =>
                Path.GetFileName(f).Equals("Directory.Packages.props", StringComparison.OrdinalIgnoreCase));
        }

        // Collect PackageVersion items (CPM)
        var cpmVersions = new Dictionary<string, CentralPackageVersionEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var (_, tfmProj, _) in evaluatedPerTfm)
        {
            foreach (var pv in tfmProj.GetItems("PackageVersion"))
            {
                var pkgId = pv.EvaluatedInclude?.Trim();
                var ver = pv.GetMetadataValue("Version")?.Trim();
                if (string.IsNullOrEmpty(pkgId) || string.IsNullOrEmpty(ver))
                    continue;

                var srcFull = pv.Xml?.ContainingProject?.FullPath;
                var srcRel = !string.IsNullOrEmpty(srcFull) && PathUtilities.IsInsideDirectory(_repoRoot, srcFull)
                    ? PathUtilities.ToRepoRelativePosix(_repoRoot, srcFull)
                    : cpmFileRel ?? projFile.RelativePath;

                cpmVersions[pkgId] = new CentralPackageVersionEntry
                {
                    PackageId = pkgId,
                    Version = ver,
                    SourceFile = srcRel,
                    LineNumber = pv.Xml?.Location.Line > 0 ? pv.Xml.Location.Line : null
                };
            }
        }

        // Packaging identity & verified PackageId
        var isTestProject = string.Equals(GetProperty(primary, "IsTestProject"), "true", StringComparison.OrdinalIgnoreCase)
            || projFile.Name.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase);
        var isRoslynComponent = string.Equals(GetProperty(primary, "IsRoslynComponent"), "true", StringComparison.OrdinalIgnoreCase)
            || string.Equals(GetProperty(primary, "EnforceExtendedAnalyzerRules"), "true", StringComparison.OrdinalIgnoreCase);

        var isPackableProp = GetProperty(primary, "IsPackable");
        bool isPackable = !string.Equals(isPackableProp, "false", StringComparison.OrdinalIgnoreCase) && !isTestProject;
        if (string.Equals(isPackableProp, "true", StringComparison.OrdinalIgnoreCase))
            isPackable = true;

        var evaluatedPackageId = GetProperty(primary, "PackageId");
        var assemblyName = GetProperty(primary, "AssemblyName") ?? projFile.Name;
        var packageVersion = GetProperty(primary, "PackageVersion") ?? GetProperty(primary, "Version");
        var outputType = GetProperty(primary, "OutputType");
        var rootNamespace = GetProperty(primary, "RootNamespace");
        var sdk = !string.IsNullOrWhiteSpace(outerProject.Xml.Sdk)
            ? outerProject.Xml.Sdk
            : GetProperty(primary, "UsingMicrosoftNETSdkWeb") == "true"
                ? "Microsoft.NET.Sdk.Web"
                : null;

        // Determine if <PackageId> was explicitly authored in repo XML vs defaulted by MSBuild
        bool hasExplicitPackageId = repoRootElements.Values.Any(root =>
            root.Properties.Any(p =>
                p.Name.Equals("PackageId", StringComparison.OrdinalIgnoreCase) &&
                !string.IsNullOrWhiteSpace(p.Value) &&
                !p.Value.Trim().Equals("$(AssemblyName)", StringComparison.OrdinalIgnoreCase) &&
                !p.Value.Trim().Equals("$(MSBuildProjectName)", StringComparison.OrdinalIgnoreCase)));

        PackageIdSource packageIdSource = PackageIdSource.None;
        string? finalPackageId = null;
        if (!string.IsNullOrWhiteSpace(evaluatedPackageId))
        {
            finalPackageId = evaluatedPackageId.Trim();
            packageIdSource = hasExplicitPackageId
                ? PackageIdSource.ExplicitPackageId
                : PackageIdSource.MsBuildEvaluatedDefault;
        }
        else if (isPackable && !string.IsNullOrWhiteSpace(assemblyName))
        {
            finalPackageId = assemblyName.Trim();
            packageIdSource = PackageIdSource.MsBuildEvaluatedDefault;
        }

        // Assets file path (read-only lookup)
        var assetsFileFullPath = ResolveAssetsFilePath(primary, outerProject, projectDir);

        // Extract active ProjectReferences across all TFMs
        var projRefsByKey = new Dictionary<string, MutableProjectRef>(StringComparer.OrdinalIgnoreCase);
        var activeXmlElements = new HashSet<ProjectItemElement>();

        foreach (var (tfm, tfmProj, _) in evaluatedPerTfm)
        {
            foreach (var item in tfmProj.GetItems("ProjectReference"))
            {
                var rawInclude = item.EvaluatedInclude?.Trim();
                if (string.IsNullOrEmpty(rawInclude))
                    continue;

                if (item.Xml is not null)
                    activeXmlElements.Add(item.Xml);

                var itemBaseDir = GetElementBaseDir(item.Xml, projectDir);
                var resolvedFull = NormalizeProjectReferencePath(itemBaseDir, rawInclude);
                var exists = File.Exists(resolvedFull);
                string? targetRel = PathUtilities.IsInsideDirectory(_repoRoot, resolvedFull)
                    ? PathUtilities.ToRepoRelativePosix(_repoRoot, resolvedFull)
                    : null;

                var condition = CombineConditions(item.Xml);
                var srcFile = GetElementRelativeSource(item.Xml, projFile.RelativePath);
                var srcLine = item.Xml?.Location.Line > 0 ? item.Xml.Location.Line : (int?)null;

                var key = resolvedFull;
                if (!projRefsByKey.TryGetValue(key, out var entry))
                {
                    entry = new MutableProjectRef
                    {
                        RawInclude = rawInclude,
                        ResolvedFullPath = resolvedFull,
                        TargetRelativePath = targetRel,
                        TargetExistsOnDisk = exists,
                        IsActive = true,
                        IsConditional = !string.IsNullOrEmpty(condition),
                        Condition = condition,
                        ReferenceOutputAssembly = NullIfEmpty(item.GetMetadataValue("ReferenceOutputAssembly")),
                        PrivateAssets = NullIfEmpty(item.GetMetadataValue("PrivateAssets")),
                        OutputItemType = NullIfEmpty(item.GetMetadataValue("OutputItemType")),
                        SourceFile = srcFile,
                        SourceLine = srcLine
                    };
                    projRefsByKey[key] = entry;
                }

                if (!string.IsNullOrEmpty(tfm))
                    entry.TargetFrameworks.Add(tfm);
            }
        }

        // Extract active PackageReferences across all TFMs
        var pkgRefsByKey = new Dictionary<string, MutablePackageRef>(StringComparer.OrdinalIgnoreCase);
        foreach (var (tfm, tfmProj, _) in evaluatedPerTfm)
        {
            foreach (var item in tfmProj.GetItems("PackageReference"))
            {
                var pkgId = item.EvaluatedInclude?.Trim();
                if (string.IsNullOrEmpty(pkgId))
                    continue;

                var isImplicit = string.Equals(item.GetMetadataValue("IsImplicitlyDefined"), "true", StringComparison.OrdinalIgnoreCase);
                if (item.Xml is not null)
                    activeXmlElements.Add(item.Xml);

                // Skip purely SDK-implicit targeting pack / framework references unless authored in repo XML
                var xmlPath = item.Xml?.ContainingProject?.FullPath;
                bool authoredInRepo = !string.IsNullOrEmpty(xmlPath) && PathUtilities.IsInsideDirectory(_repoRoot, xmlPath);
                if (isImplicit && !authoredInRepo)
                    continue;

                var inlineVersion = NullIfEmpty(item.GetMetadataValue("Version"));
                var versionOverride = NullIfEmpty(item.GetMetadataValue("VersionOverride"));
                string? declaredVersion = versionOverride ?? inlineVersion;
                string? versionSource = versionOverride is not null
                    ? "VersionOverride"
                    : inlineVersion is not null
                        ? "Inline"
                        : null;

                if (declaredVersion is null && cpmVersions.TryGetValue(pkgId, out var cpmEntry))
                {
                    declaredVersion = cpmEntry.Version;
                    versionSource = $"Directory.Packages.props ({cpmEntry.SourceFile}{(cpmEntry.LineNumber.HasValue ? $":{cpmEntry.LineNumber}" : "")})";
                }
                else if (inlineVersion is not null && usesCpm && cpmVersions.TryGetValue(pkgId, out var cpmEntry2) &&
                         string.Equals(inlineVersion, cpmEntry2.Version, StringComparison.Ordinal))
                {
                    // Check if XML element itself had Version attribute or if MSBuild populated it from CPM
                    bool hasInlineAttr = item.Xml?.Metadata.Any(m =>
                        m.Name.Equals("Version", StringComparison.OrdinalIgnoreCase)) == true;
                    if (!hasInlineAttr)
                    {
                        versionSource = $"Directory.Packages.props ({cpmEntry2.SourceFile}{(cpmEntry2.LineNumber.HasValue ? $":{cpmEntry2.LineNumber}" : "")})";
                    }
                }

                var condition = CombineConditions(item.Xml);
                var srcFile = GetElementRelativeSource(item.Xml, projFile.RelativePath);
                var srcLine = item.Xml?.Location.Line > 0 ? item.Xml.Location.Line : (int?)null;

                if (!pkgRefsByKey.TryGetValue(pkgId, out var entry))
                {
                    entry = new MutablePackageRef
                    {
                        PackageId = pkgId,
                        DeclaredVersion = declaredVersion,
                        VersionOverride = versionOverride,
                        VersionSource = versionSource,
                        IsActive = true,
                        IsConditional = !string.IsNullOrEmpty(condition),
                        IsImplicit = isImplicit,
                        Condition = condition,
                        PrivateAssets = NullIfEmpty(item.GetMetadataValue("PrivateAssets")),
                        IncludeAssets = NullIfEmpty(item.GetMetadataValue("IncludeAssets")),
                        ExcludeAssets = NullIfEmpty(item.GetMetadataValue("ExcludeAssets")),
                        SourceFile = srcFile,
                        SourceLine = srcLine
                    };
                    pkgRefsByKey[pkgId] = entry;
                }
                else if (entry.DeclaredVersion is null && declaredVersion is not null)
                {
                    entry.DeclaredVersion = declaredVersion;
                    entry.VersionSource = versionSource;
                }

                if (!string.IsNullOrEmpty(tfm))
                    entry.TargetFrameworks.Add(tfm);
            }
        }

        // Inspect XML construction elements for INACTIVE conditional references (branches where Condition evaluated to false!)
        foreach (var rootEl in repoRootElements.Values)
        {
            var rootRel = PathUtilities.ToRepoRelativePosix(_repoRoot, rootEl.FullPath);
            if (IsGeneratedIntermediateFile(rootRel))
                continue;

            var baseDir = Path.GetDirectoryName(rootEl.FullPath) ?? projectDir;
            foreach (var itemEl in rootEl.Items)
            {
                if (activeXmlElements.Contains(itemEl))
                    continue;

                if (string.IsNullOrWhiteSpace(itemEl.Include))
                    continue;

                var condition = CombineConditions(itemEl);
                if (string.IsNullOrEmpty(condition))
                    continue; // Unconditional item not active (e.g., Remove'd elsewhere) — skip unless conditional

                // In shared Directory.Build.props/targets, skip inactive items scoped to a DIFFERENT project by name/path
                bool isSharedImport = !rootRel.Equals(projFile.RelativePath, StringComparison.OrdinalIgnoreCase);
                if (isSharedImport &&
                    (condition.Contains("MSBuildProjectFullPath", StringComparison.OrdinalIgnoreCase) ||
                     condition.Contains("MSBuildProjectName", StringComparison.OrdinalIgnoreCase) ||
                     condition.Contains("MSBuildProjectFile", StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                if (itemEl.ItemType.Equals("ProjectReference", StringComparison.OrdinalIgnoreCase))
                {
                    var expandedInclude = ExpandSimpleProperties(itemEl.Include, primary, baseDir);
                    var resolvedFull = NormalizeProjectReferencePath(baseDir, expandedInclude);
                    if (projRefsByKey.ContainsKey(resolvedFull))
                        continue;

                    var exists = File.Exists(resolvedFull);
                    var targetRel = PathUtilities.IsInsideDirectory(_repoRoot, resolvedFull)
                        ? PathUtilities.ToRepoRelativePosix(_repoRoot, resolvedFull)
                        : null;

                    projRefsByKey[$"inactive:{resolvedFull}:{itemEl.Location.Line}"] = new MutableProjectRef
                    {
                        RawInclude = itemEl.Include.Trim(),
                        ResolvedFullPath = resolvedFull,
                        TargetRelativePath = targetRel,
                        TargetExistsOnDisk = exists,
                        IsActive = false,
                        IsConditional = true,
                        Condition = condition,
                        ReferenceOutputAssembly = GetXmlMetadata(itemEl, "ReferenceOutputAssembly"),
                        PrivateAssets = GetXmlMetadata(itemEl, "PrivateAssets"),
                        OutputItemType = GetXmlMetadata(itemEl, "OutputItemType"),
                        SourceFile = rootRel,
                        SourceLine = itemEl.Location.Line > 0 ? itemEl.Location.Line : null
                    };
                }
                else if (itemEl.ItemType.Equals("PackageReference", StringComparison.OrdinalIgnoreCase))
                {
                    var pkgId = ExpandSimpleProperties(itemEl.Include, primary, baseDir).Trim();
                    if (string.IsNullOrEmpty(pkgId) || pkgId.Contains("$(") || pkgRefsByKey.ContainsKey(pkgId))
                        continue;

                    var ver = GetXmlMetadata(itemEl, "VersionOverride") ?? GetXmlMetadata(itemEl, "Version");
                    string? verSource = ver is not null ? "Inline" : null;
                    if (ver is null && cpmVersions.TryGetValue(pkgId, out var cpmEntry))
                    {
                        ver = cpmEntry.Version;
                        verSource = $"Directory.Packages.props ({cpmEntry.SourceFile})";
                    }

                    pkgRefsByKey[$"inactive:{pkgId}:{itemEl.Location.Line}"] = new MutablePackageRef
                    {
                        PackageId = pkgId,
                        DeclaredVersion = ver,
                        VersionSource = verSource,
                        IsActive = false,
                        IsConditional = true,
                        Condition = condition,
                        PrivateAssets = GetXmlMetadata(itemEl, "PrivateAssets"),
                        IncludeAssets = GetXmlMetadata(itemEl, "IncludeAssets"),
                        ExcludeAssets = GetXmlMetadata(itemEl, "ExcludeAssets"),
                        SourceFile = rootRel,
                        SourceLine = itemEl.Location.Line > 0 ? itemEl.Location.Line : null
                    };
                }
            }
        }

        // Check for active PackageReferences that have no resolved version (e.g., missing CPM entry)
        foreach (var pkg in pkgRefsByKey.Values.Where(p => p.IsActive && !p.IsImplicit && string.IsNullOrWhiteSpace(p.DeclaredVersion)))
        {
            diagnostics.Add(new GraphDiagnostic
            {
                Code = "UNRESOLVED_PACKAGE_VERSION",
                Severity = DiagnosticSeverity.Warning,
                ProjectId = projectId,
                FilePath = pkg.SourceFile ?? projFile.RelativePath,
                Message = $"PackageReference '{pkg.PackageId}' has no inline Version and no matching PackageVersion in Directory.Packages.props."
            });
        }

        return new RawProjectAnalysis
        {
            FullPath = projFile.FullPath,
            RelativePath = projFile.RelativePath,
            ProjectId = projectId,
            Name = projFile.Name,
            Language = projFile.Language,
            Submodule = projFile.Submodule,
            EvaluationMethod = EvaluationMethod.MsBuild,
            Sdk = sdk,
            OutputType = outputType,
            AssemblyName = assemblyName,
            RootNamespace = rootNamespace,
            PackageId = finalPackageId,
            PackageIdSource = packageIdSource,
            PackageVersion = packageVersion,
            IsPackable = isPackable,
            IsTestProject = isTestProject,
            IsRoslynComponent = isRoslynComponent,
            UsesCentralPackageManagement = usesCpm,
            CentralPackageManagementFile = cpmFileRel,
            AssetsFileFullPath = assetsFileFullPath,
            TargetFrameworks = targetFrameworks,
            ImportedRepoFiles = importedRepoFiles.ToList(),
            ProjectReferences = projRefsByKey.Values
                .Select(r => r.ToImmutable())
                .OrderBy(r => r.TargetRelativePath ?? r.ResolvedFullPath, StringComparer.Ordinal)
                .ThenBy(r => r.IsActive ? 0 : 1)
                .ToList(),
            PackageReferences = pkgRefsByKey.Values
                .Select(r => r.ToImmutable())
                .OrderBy(r => r.PackageId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(r => r.IsActive ? 0 : 1)
                .ToList(),
            CentralPackageVersions = cpmVersions,
            Diagnostics = diagnostics
        };
    }

    private RawProjectAnalysis AnalyzeWithXmlFallback(
        DiscoveredProjectFile projFile,
        string projectId,
        string evaluationError,
        List<GraphDiagnostic> diagnostics)
    {
        var projectDir = Path.GetDirectoryName(projFile.FullPath) ?? _repoRoot;
        var importedRepoFiles = new SortedSet<string>(StringComparer.Ordinal);
        var projRefs = new List<RawProjectReference>();
        var pkgRefs = new List<RawPackageReference>();
        var cpmVersions = new Dictionary<string, CentralPackageVersionEntry>(StringComparer.OrdinalIgnoreCase);

        string? sdk = null;
        string? outputType = null;
        string? assemblyName = projFile.Name;
        string? rootNamespace = null;
        string? explicitPackageId = null;
        string? packageVersion = null;
        bool? isPackableExplicit = null;
        bool isTestProject = projFile.Name.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase);
        bool usesCpm = false;
        string? cpmFileRel = null;
        var tfms = new SortedSet<string>(StringComparer.Ordinal);

        // Walk up for nearest Directory.Packages.props and Directory.Build.props/targets inside repo
        var ancestorFiles = FindAncestorBuildFiles(projectDir);
        foreach (var ancestor in ancestorFiles)
        {
            var rel = PathUtilities.ToRepoRelativePosix(_repoRoot, ancestor);
            importedRepoFiles.Add(rel);
            if (Path.GetFileName(ancestor).Equals("Directory.Packages.props", StringComparison.OrdinalIgnoreCase))
            {
                cpmFileRel = rel;
                ParseCpmXmlFallback(ancestor, rel, cpmVersions, ref usesCpm);
            }
        }

        try
        {
            var doc = XDocument.Load(projFile.FullPath, LoadOptions.SetLineInfo);
            var root = doc.Root;
            if (root is not null)
            {
                sdk = root.Attribute("Sdk")?.Value;

                foreach (var prop in root.Descendants().Where(e => e.Parent?.Name.LocalName == "PropertyGroup"))
                {
                    var name = prop.Name.LocalName;
                    var val = prop.Value.Trim();
                    if (string.IsNullOrEmpty(val))
                        continue;

                    switch (name)
                    {
                        case "TargetFramework":
                            tfms.Add(val);
                            break;
                        case "TargetFrameworks":
                            foreach (var t in val.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                                tfms.Add(t);
                            break;
                        case "OutputType":
                            outputType = val;
                            break;
                        case "AssemblyName":
                            assemblyName = val;
                            break;
                        case "RootNamespace":
                            rootNamespace = val;
                            break;
                        case "PackageId":
                            explicitPackageId = val;
                            break;
                        case "PackageVersion":
                        case "Version":
                            packageVersion ??= val;
                            break;
                        case "IsPackable":
                            if (bool.TryParse(val, out var b)) isPackableExplicit = b;
                            break;
                        case "IsTestProject":
                            if (bool.TryParse(val, out var tb)) isTestProject = tb;
                            break;
                        case "ManagePackageVersionsCentrally":
                            if (bool.TryParse(val, out var cpm)) usesCpm = cpm;
                            break;
                    }
                }

                foreach (var item in root.Descendants().Where(e => e.Parent?.Name.LocalName == "ItemGroup"))
                {
                    var include = item.Attribute("Include")?.Value?.Trim();
                    if (string.IsNullOrEmpty(include))
                        continue;

                    var lineInfo = (System.Xml.IXmlLineInfo)item;
                    int? line = lineInfo.HasLineInfo() ? lineInfo.LineNumber : null;
                    var cond = CombineXElementConditions(item);

                    if (item.Name.LocalName.Equals("ProjectReference", StringComparison.OrdinalIgnoreCase))
                    {
                        var resolved = NormalizeProjectReferencePath(projectDir, include);
                        projRefs.Add(new RawProjectReference
                        {
                            RawInclude = include,
                            ResolvedFullPath = resolved,
                            TargetRelativePath = PathUtilities.IsInsideDirectory(_repoRoot, resolved)
                                ? PathUtilities.ToRepoRelativePosix(_repoRoot, resolved)
                                : null,
                            TargetExistsOnDisk = File.Exists(resolved),
                            IsActive = true,
                            IsConditional = !string.IsNullOrEmpty(cond),
                            Condition = cond,
                            TargetFrameworks = tfms.ToList(),
                            SourceFile = projFile.RelativePath,
                            SourceLine = line
                        });
                    }
                    else if (item.Name.LocalName.Equals("PackageReference", StringComparison.OrdinalIgnoreCase))
                    {
                        var ver = item.Attribute("VersionOverride")?.Value
                            ?? item.Attribute("Version")?.Value
                            ?? item.Element("Version")?.Value;
                        string? verSource = ver is not null ? "Inline" : null;
                        if (ver is null && cpmVersions.TryGetValue(include, out var cpmEntry))
                        {
                            ver = cpmEntry.Version;
                            verSource = $"Directory.Packages.props ({cpmEntry.SourceFile})";
                        }

                        pkgRefs.Add(new RawPackageReference
                        {
                            PackageId = include,
                            DeclaredVersion = ver,
                            VersionSource = verSource,
                            IsActive = true,
                            IsConditional = !string.IsNullOrEmpty(cond),
                            Condition = cond,
                            PrivateAssets = item.Attribute("PrivateAssets")?.Value ?? item.Element("PrivateAssets")?.Value,
                            TargetFrameworks = tfms.ToList(),
                            SourceFile = projFile.RelativePath,
                            SourceLine = line
                        });
                    }
                }
            }
        }
        catch (Exception ex)
        {
            diagnostics.Add(new GraphDiagnostic
            {
                Code = "XML_FALLBACK_PARSE_ERROR",
                Severity = DiagnosticSeverity.Error,
                ProjectId = projectId,
                FilePath = projFile.RelativePath,
                Message = $"XML fallback parsing also failed: {ex.Message}"
            });
        }

        bool isPackable = isPackableExplicit ?? !isTestProject;
        var finalPackageId = explicitPackageId ?? (isPackable ? assemblyName : null);
        var packageIdSource = explicitPackageId is not null
            ? PackageIdSource.ExplicitPackageId
            : finalPackageId is not null
                ? PackageIdSource.XmlFallbackDefault
                : PackageIdSource.None;

        var defaultAssetsPath = Path.Combine(projectDir, "obj", "project.assets.json");

        return new RawProjectAnalysis
        {
            FullPath = projFile.FullPath,
            RelativePath = projFile.RelativePath,
            ProjectId = projectId,
            Name = projFile.Name,
            Language = projFile.Language,
            Submodule = projFile.Submodule,
            EvaluationMethod = EvaluationMethod.XmlFallback,
            EvaluationError = evaluationError,
            Sdk = sdk,
            OutputType = outputType,
            AssemblyName = assemblyName,
            RootNamespace = rootNamespace,
            PackageId = finalPackageId,
            PackageIdSource = packageIdSource,
            PackageVersion = packageVersion,
            IsPackable = isPackable,
            IsTestProject = isTestProject,
            UsesCentralPackageManagement = usesCpm,
            CentralPackageManagementFile = cpmFileRel,
            AssetsFileFullPath = File.Exists(defaultAssetsPath) ? defaultAssetsPath : null,
            TargetFrameworks = tfms.ToList(),
            ImportedRepoFiles = importedRepoFiles.ToList(),
            ProjectReferences = projRefs,
            PackageReferences = pkgRefs,
            CentralPackageVersions = cpmVersions,
            Diagnostics = diagnostics
        };
    }

    private void InspectConditionalImports(
        ProjectRootElement rootEl,
        string projectDir,
        string projectRelPath,
        string projectId,
        SortedSet<string> importedRepoFiles,
        List<GraphDiagnostic> diagnostics)
    {
        foreach (var imp in rootEl.Imports)
        {
            if (string.IsNullOrWhiteSpace(imp.Project) || imp.Project.Contains("$("))
                continue;

            var candidate = Path.GetFullPath(Path.Combine(projectDir, imp.Project.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar)));
            if (File.Exists(candidate))
            {
                if (PathUtilities.IsInsideDirectory(_repoRoot, candidate))
                {
                    var rel = PathUtilities.ToRepoRelativePosix(_repoRoot, candidate);
                    if (!IsGeneratedIntermediateFile(rel))
                        importedRepoFiles.Add(rel);
                }
            }
            else if (string.IsNullOrWhiteSpace(imp.Condition))
            {
                diagnostics.Add(new GraphDiagnostic
                {
                    Code = "UNRESOLVED_IMPORT",
                    Severity = DiagnosticSeverity.Warning,
                    ProjectId = projectId,
                    FilePath = projectRelPath,
                    Message = $"Unconditional <Import Project=\"{imp.Project}\" /> target does not exist on disk."
                });
            }
        }
    }

    private List<string> FindAncestorBuildFiles(string startDir)
    {
        var files = new List<string>();
        bool foundProps = false, foundTargets = false, foundPackages = false;
        var dir = new DirectoryInfo(startDir);

        while (dir is not null && PathUtilities.IsInsideDirectory(_repoRoot, dir.FullName))
        {
            if (!foundProps)
            {
                var f = Path.Combine(dir.FullName, "Directory.Build.props");
                if (File.Exists(f)) { files.Add(f); foundProps = true; }
            }
            if (!foundTargets)
            {
                var f = Path.Combine(dir.FullName, "Directory.Build.targets");
                if (File.Exists(f)) { files.Add(f); foundTargets = true; }
            }
            if (!foundPackages)
            {
                var f = Path.Combine(dir.FullName, "Directory.Packages.props");
                if (File.Exists(f)) { files.Add(f); foundPackages = true; }
            }

            if (foundProps && foundTargets && foundPackages)
                break;

            if (string.Equals(dir.FullName.TrimEnd(Path.DirectorySeparatorChar), _repoRoot.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                break;

            dir = dir.Parent;
        }

        return files;
    }

    private static void ParseCpmXmlFallback(
        string fullPath,
        string relPath,
        Dictionary<string, CentralPackageVersionEntry> cpmVersions,
        ref bool usesCpm)
    {
        try
        {
            var doc = XDocument.Load(fullPath, LoadOptions.SetLineInfo);
            var root = doc.Root;
            if (root is null) return;

            var manageEl = root.Descendants("ManagePackageVersionsCentrally").FirstOrDefault();
            if (manageEl is not null && bool.TryParse(manageEl.Value.Trim(), out var b))
                usesCpm = b;

            foreach (var pv in root.Descendants("PackageVersion"))
            {
                var id = pv.Attribute("Include")?.Value?.Trim();
                var ver = pv.Attribute("Version")?.Value?.Trim();
                if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(ver))
                    continue;
                var li = (System.Xml.IXmlLineInfo)pv;
                cpmVersions[id] = new CentralPackageVersionEntry
                {
                    PackageId = id,
                    Version = ver,
                    SourceFile = relPath,
                    LineNumber = li.HasLineInfo() ? li.LineNumber : null
                };
            }
        }
        catch
        {
            // Ignore malformed fallback file
        }
    }

    private static IReadOnlyList<string> ExtractTargetFrameworks(Project project)
    {
        var tfms = new List<string>();
        var multi = project.GetPropertyValue("TargetFrameworks");
        if (!string.IsNullOrWhiteSpace(multi))
        {
            foreach (var t in multi.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (!tfms.Contains(t, StringComparer.OrdinalIgnoreCase))
                    tfms.Add(t);
            }
        }

        if (tfms.Count == 0)
        {
            var single = project.GetPropertyValue("TargetFramework");
            if (!string.IsNullOrWhiteSpace(single))
                tfms.Add(single.Trim());
        }

        return tfms.OrderBy(t => t, StringComparer.Ordinal).ToList();
    }

    private static string? ResolveAssetsFilePath(Project primary, Project outer, string projectDir)
    {
        var prop = GetProperty(primary, "ProjectAssetsFile") ?? GetProperty(outer, "ProjectAssetsFile");
        if (!string.IsNullOrWhiteSpace(prop))
        {
            var candidate = Path.IsPathRooted(prop)
                ? Path.GetFullPath(prop)
                : Path.GetFullPath(Path.Combine(projectDir, prop));
            if (File.Exists(candidate))
                return candidate;
        }

        var baseInt = GetProperty(primary, "BaseIntermediateOutputPath") ?? GetProperty(outer, "BaseIntermediateOutputPath");
        if (!string.IsNullOrWhiteSpace(baseInt))
        {
            var candidate = Path.IsPathRooted(baseInt)
                ? Path.GetFullPath(Path.Combine(baseInt, "project.assets.json"))
                : Path.GetFullPath(Path.Combine(projectDir, baseInt, "project.assets.json"));
            if (File.Exists(candidate))
                return candidate;
        }

        var fallback = Path.GetFullPath(Path.Combine(projectDir, "obj", "project.assets.json"));
        return File.Exists(fallback) ? fallback : null;
    }

    private static string? GetProperty(Project project, string name)
    {
        var val = project.GetPropertyValue(name)?.Trim();
        return string.IsNullOrEmpty(val) ? null : val;
    }

    private static string? NullIfEmpty(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string GetElementBaseDir(ProjectItemElement? xml, string fallbackDir)
    {
        var path = xml?.ContainingProject?.FullPath;
        if (!string.IsNullOrWhiteSpace(path))
            return Path.GetDirectoryName(path) ?? fallbackDir;
        return fallbackDir;
    }

    private string? GetElementRelativeSource(ProjectItemElement? xml, string fallbackRel)
    {
        var full = xml?.ContainingProject?.FullPath;
        if (!string.IsNullOrWhiteSpace(full) && PathUtilities.IsInsideDirectory(_repoRoot, full))
            return PathUtilities.ToRepoRelativePosix(_repoRoot, full);
        return fallbackRel;
    }

    private static string NormalizeProjectReferencePath(string baseDir, string include)
    {
        var osInclude = include.Trim().Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);
        return Path.IsPathRooted(osInclude)
            ? Path.GetFullPath(osInclude)
            : Path.GetFullPath(Path.Combine(baseDir, osInclude));
    }

    private static string? CombineConditions(ProjectItemElement? itemEl)
    {
        if (itemEl is null)
            return null;

        var parts = new List<string>();
        var parentCond = itemEl.Parent?.Condition?.Trim();
        if (!string.IsNullOrEmpty(parentCond))
            parts.Add(parentCond);
        var itemCond = itemEl.Condition?.Trim();
        if (!string.IsNullOrEmpty(itemCond))
            parts.Add(itemCond);

        return parts.Count == 0 ? null : string.Join(" And ", parts);
    }

    private static string? CombineXElementConditions(XElement itemEl)
    {
        var parts = new List<string>();
        var parentCond = itemEl.Parent?.Attribute("Condition")?.Value?.Trim();
        if (!string.IsNullOrEmpty(parentCond))
            parts.Add(parentCond);
        var itemCond = itemEl.Attribute("Condition")?.Value?.Trim();
        if (!string.IsNullOrEmpty(itemCond))
            parts.Add(itemCond);
        return parts.Count == 0 ? null : string.Join(" And ", parts);
    }

    private static string? GetXmlMetadata(ProjectItemElement itemEl, string name)
    {
        var meta = itemEl.Metadata.FirstOrDefault(m => m.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
        return NullIfEmpty(meta?.Value);
    }

    private static string ExpandSimpleProperties(string text, Project project, string thisFileDir)
    {
        var expanded = text.Replace("$(MSBuildThisFileDirectory)", thisFileDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            .Replace("$(MSBuildProjectDirectory)", project.DirectoryPath, StringComparison.OrdinalIgnoreCase);

        if (expanded.Contains("$("))
        {
            try
            {
                expanded = project.ExpandString(expanded);
            }
            catch
            {
                // Leave partially expanded
            }
        }

        return expanded;
    }

    private static bool IsGeneratedIntermediateFile(string repoRelPosixPath)
    {
        var parts = repoRelPosixPath.Split('/');
        return parts.Any(p => p.Equals("obj", StringComparison.OrdinalIgnoreCase) || p.Equals("bin", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class MutableProjectRef
    {
        public required string RawInclude { get; init; }
        public required string ResolvedFullPath { get; init; }
        public string? TargetRelativePath { get; init; }
        public bool TargetExistsOnDisk { get; init; }
        public bool IsActive { get; init; }
        public bool IsConditional { get; init; }
        public string? Condition { get; init; }
        public string? ReferenceOutputAssembly { get; init; }
        public string? PrivateAssets { get; init; }
        public string? OutputItemType { get; init; }
        public string? SourceFile { get; init; }
        public int? SourceLine { get; init; }
        public SortedSet<string> TargetFrameworks { get; } = new(StringComparer.Ordinal);

        public RawProjectReference ToImmutable() => new()
        {
            RawInclude = RawInclude,
            ResolvedFullPath = ResolvedFullPath,
            TargetRelativePath = TargetRelativePath,
            TargetExistsOnDisk = TargetExistsOnDisk,
            IsActive = IsActive,
            IsConditional = IsConditional,
            Condition = Condition,
            ReferenceOutputAssembly = ReferenceOutputAssembly,
            PrivateAssets = PrivateAssets,
            OutputItemType = OutputItemType,
            SourceFile = SourceFile,
            SourceLine = SourceLine,
            TargetFrameworks = TargetFrameworks.ToList()
        };
    }

    private sealed class MutablePackageRef
    {
        public required string PackageId { get; init; }
        public string? DeclaredVersion { get; set; }
        public string? VersionOverride { get; init; }
        public string? VersionSource { get; set; }
        public bool IsActive { get; init; }
        public bool IsConditional { get; init; }
        public bool IsImplicit { get; init; }
        public string? Condition { get; init; }
        public string? PrivateAssets { get; init; }
        public string? IncludeAssets { get; init; }
        public string? ExcludeAssets { get; init; }
        public string? SourceFile { get; init; }
        public int? SourceLine { get; init; }
        public SortedSet<string> TargetFrameworks { get; } = new(StringComparer.Ordinal);

        public RawPackageReference ToImmutable() => new()
        {
            PackageId = PackageId,
            DeclaredVersion = DeclaredVersion,
            VersionOverride = VersionOverride,
            VersionSource = VersionSource,
            IsActive = IsActive,
            IsConditional = IsConditional,
            IsImplicit = IsImplicit,
            Condition = Condition,
            PrivateAssets = PrivateAssets,
            IncludeAssets = IncludeAssets,
            ExcludeAssets = ExcludeAssets,
            SourceFile = SourceFile,
            SourceLine = SourceLine,
            TargetFrameworks = TargetFrameworks.ToList()
        };
    }
}
