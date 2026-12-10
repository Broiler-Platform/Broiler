using Broiler.DependencyGraph.Core.Analysis;
using Broiler.DependencyGraph.Core.Discovery;
using Broiler.DependencyGraph.Core.Model;

namespace Broiler.DependencyGraph.Tests;

public sealed class ScannerAccuracyTests
{
    public ScannerAccuracyTests()
    {
        MsBuildEnvironment.EnsureRegistered();
    }

    [Fact]
    public async Task DirectProjectReference_IsResolvedWithEvidence()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile("src/Core/Core.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
              </PropertyGroup>
            </Project>
            """);
        repo.WriteFile("src/App/App.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <OutputType>Exe</OutputType>
                <TargetFramework>net10.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\Core\Core.csproj" />
              </ItemGroup>
            </Project>
            """);

        var doc = await ScanAsync(repo.Root);

        Assert.Equal(2, doc.Summary.ProjectCount);
        var edge = Assert.Single(doc.Edges, e => e.Kind == DependencyKind.ProjectReference);
        Assert.Equal("proj:src/App/App.csproj", edge.SourceId);
        Assert.Equal("proj:src/Core/Core.csproj", edge.TargetId);
        Assert.Equal(ResolutionStatus.Resolved, edge.ResolutionStatus);
        Assert.True(edge.IsDirect);
        Assert.True(edge.IsInternal);
        Assert.NotEmpty(edge.Evidence);
        Assert.Contains(edge.Evidence, ev => ev.FilePath == "src/App/App.csproj" && ev.LineNumber > 0);
    }

    [Fact]
    public async Task InternalNuGetPackage_CorrelatesByVerifiedPackageId_NotProjectName()
    {
        using var repo = new TempRepoFixture();
        // Producer project name is "LibImpl", but explicit verified PackageId is "Acme.Core.Package"
        repo.WriteFile("packages/LibImpl/LibImpl.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <IsPackable>true</IsPackable>
                <PackageId>Acme.Core.Package</PackageId>
                <Version>2.1.0</Version>
              </PropertyGroup>
            </Project>
            """);
        // Non-packable project with same name as an external package must NOT be correlated as internal!
        repo.WriteFile("tools/Newtonsoft.Json/Newtonsoft.Json.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <IsPackable>false</IsPackable>
              </PropertyGroup>
            </Project>
            """);
        repo.WriteFile("apps/Consumer/Consumer.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Acme.Core.Package" Version="2.0.0" />
                <PackageReference Include="Newtonsoft.Json" Version="13.0.3" />
              </ItemGroup>
            </Project>
            """);
        repo.WriteAssetsJson("apps/Consumer", "Consumer", "net10.0",
            packages:
            [
                ("Acme.Core.Package", "2.0.0", []),
                ("Newtonsoft.Json", "13.0.3", [])
            ]);

        var doc = await ScanAsync(repo.Root);

        // Acme.Core.Package correlates to packages/LibImpl/LibImpl.csproj
        var internalEdge = Assert.Single(doc.Edges, e => e.Kind == DependencyKind.InternalPackageReference);
        Assert.Equal("proj:apps/Consumer/Consumer.csproj", internalEdge.SourceId);
        Assert.Equal("proj:packages/LibImpl/LibImpl.csproj", internalEdge.TargetId);
        Assert.Equal("Acme.Core.Package", internalEdge.PackageId);
        Assert.Equal("2.0.0", internalEdge.ResolvedVersion);
        Assert.Equal(ResolutionStatus.Resolved, internalEdge.ResolutionStatus);

        // Newtonsoft.Json stays ExternalPackageReference because the local project is IsPackable=false
        var extEdge = Assert.Single(doc.Edges, e => e.Kind == DependencyKind.ExternalPackageReference);
        Assert.Equal("pkg:newtonsoft.json", extEdge.TargetId);
        Assert.False(extEdge.IsInternal);
    }

    [Fact]
    public async Task TransitiveDependencies_ExtractedFromProjectAssetsJson()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile("src/InternalDep/InternalDep.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <IsPackable>true</IsPackable>
                <PackageId>MyOrg.Base</PackageId>
              </PropertyGroup>
            </Project>
            """);
        repo.WriteFile("src/App/App.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
              </PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Outer.Lib" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """);
        repo.WriteAssetsJson("src/App", "App", "net10.0",
            packages:
            [
                ("Outer.Lib", "1.0.0", [("Deep.External", "3.2.1"), ("MyOrg.Base", "0.5.0")]),
                ("Deep.External", "3.2.1", []),
                ("MyOrg.Base", "0.5.0", [])
            ],
            directPackageIds: ["Outer.Lib"]);

        var doc = await ScanAsync(repo.Root);

        var transExt = Assert.Single(doc.Edges, e => e.Kind == DependencyKind.TransitiveExternalPackageReference);
        Assert.Equal("pkg:deep.external", transExt.TargetId);
        Assert.Equal("3.2.1", transExt.ResolvedVersion);
        Assert.False(transExt.IsDirect);
        Assert.Contains("pkg:outer.lib", transExt.ViaNodeIds);

        var transInt = Assert.Single(doc.Edges, e => e.Kind == DependencyKind.TransitiveInternalPackageReference);
        Assert.Equal("proj:src/InternalDep/InternalDep.csproj", transInt.TargetId);
        Assert.True(transInt.IsInternal);
        Assert.False(transInt.IsDirect);
    }

    [Fact]
    public async Task MultiTargetedAndConditionalReferences_CapturedAccurately()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile("src/WinOnly/WinOnly.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            </Project>
            """);
        repo.WriteFile("src/OptionalFeature/OptionalFeature.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            </Project>
            """);
        repo.WriteFile("src/Multi/Multi.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFrameworks>net10.0;netstandard2.0</TargetFrameworks>
              </PropertyGroup>
              <ItemGroup Condition="'$(TargetFramework)' == 'net10.0'">
                <ProjectReference Include="..\WinOnly\WinOnly.csproj" />
                <PackageReference Include="Net10.Only.Pkg" Version="1.2.3" />
              </ItemGroup>
              <ItemGroup Condition="'$(TargetFramework)' == 'netstandard2.0'">
                <PackageReference Include="NetStd.Only.Pkg" Version="4.5.6" />
              </ItemGroup>
              <ItemGroup Condition="'$(EnableExperimental)' == 'true'">
                <ProjectReference Include="..\OptionalFeature\OptionalFeature.csproj" />
                <PackageReference Include="Experimental.Pkg" Version="0.1.0" />
              </ItemGroup>
            </Project>
            """);

        var doc = await ScanAsync(repo.Root);

        var multiNode = Assert.Single(doc.Nodes, n => n.Id == "proj:src/Multi/Multi.csproj");
        Assert.Equal(["net10.0", "netstandard2.0"], multiNode.TargetFrameworks);

        // TFM-specific active edges
        var net10Pkg = Assert.Single(doc.Edges, e => e.TargetId == "pkg:net10.only.pkg");
        Assert.Equal(["net10.0"], net10Pkg.TargetFrameworks);
        Assert.True(net10Pkg.IsConditional);
        Assert.NotEqual(ResolutionStatus.ConditionalInactive, net10Pkg.ResolutionStatus);

        var netStdPkg = Assert.Single(doc.Edges, e => e.TargetId == "pkg:netstd.only.pkg");
        Assert.Equal(["netstandard2.0"], netStdPkg.TargetFrameworks);
        Assert.True(netStdPkg.IsConditional);

        // Inactive conditional references are explicitly surfaced, not silently dropped
        var inactiveProj = Assert.Single(doc.Edges, e => e.TargetId == "proj:src/OptionalFeature/OptionalFeature.csproj");
        Assert.Equal(ResolutionStatus.ConditionalInactive, inactiveProj.ResolutionStatus);
        Assert.Contains("EnableExperimental", inactiveProj.Condition ?? "");

        var inactivePkg = Assert.Single(doc.Edges, e => e.TargetId == "pkg:experimental.pkg");
        Assert.Equal(ResolutionStatus.ConditionalInactive, inactivePkg.ResolutionStatus);
    }

    [Fact]
    public async Task CentralPackageManagement_ResolvesVersionsAndOverrides()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile("Directory.Packages.props", """
            <Project>
              <PropertyGroup>
                <ManagePackageVersionsCentrally>true</ManagePackageVersionsCentrally>
              </PropertyGroup>
              <ItemGroup>
                <PackageVersion Include="Serilog" Version="4.2.0" />
                <PackageVersion Include="Dapper" Version="2.1.35" />
              </ItemGroup>
            </Project>
            """);
        repo.WriteFile("src/Api/Api.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Serilog" />
                <PackageReference Include="Dapper" VersionOverride="2.1.66" />
                <PackageReference Include="MissingFromCpm" />
              </ItemGroup>
            </Project>
            """);

        var doc = await ScanAsync(repo.Root);

        var apiNode = Assert.Single(doc.Nodes, n => n.Id == "proj:src/Api/Api.csproj");
        Assert.True(apiNode.UsesCentralPackageManagement);
        Assert.Equal("Directory.Packages.props", apiNode.CentralPackageManagementFile);

        var serilog = Assert.Single(doc.Edges, e => e.TargetId == "pkg:serilog");
        Assert.Equal("4.2.0", serilog.DeclaredVersion);
        Assert.Contains("Directory.Packages.props", serilog.VersionSource ?? "");

        var dapper = Assert.Single(doc.Edges, e => e.TargetId == "pkg:dapper");
        Assert.Equal("2.1.66", dapper.DeclaredVersion);
        Assert.Equal("VersionOverride", dapper.VersionSource);

        var missing = Assert.Single(doc.Edges, e => e.TargetId == "pkg:missingfromcpm");
        Assert.Equal(ResolutionStatus.Unresolved, missing.ResolutionStatus);
        Assert.Contains(doc.Diagnostics, d => d.Code == "UNRESOLVED_PACKAGE_VERSION");
    }

    [Fact]
    public async Task CyclicDependencies_DetectedViaTarjanScc()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile("src/A/A.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup><ProjectReference Include="..\B\B.csproj" /></ItemGroup>
            </Project>
            """);
        repo.WriteFile("src/B/B.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup><ProjectReference Include="..\A\A.csproj" /></ItemGroup>
            </Project>
            """);

        var doc = await ScanAsync(repo.Root);

        Assert.NotEmpty(doc.Cycles);
        Assert.Contains(doc.Cycles, c =>
            c.NodeIds.Contains("proj:src/A/A.csproj") &&
            c.NodeIds.Contains("proj:src/B/B.csproj"));
        Assert.Contains(doc.Diagnostics, d => d.Code == "CYCLIC_DEPENDENCY");
    }

    [Fact]
    public async Task DuplicatePackageIdentifiers_ReportedAsAmbiguous()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile("a/Lib1/Lib1.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <IsPackable>true</IsPackable>
                <PackageId>Shared.Duplicate</PackageId>
              </PropertyGroup>
            </Project>
            """);
        repo.WriteFile("b/Lib2/Lib2.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>
                <TargetFramework>net10.0</TargetFramework>
                <IsPackable>true</IsPackable>
                <PackageId>Shared.Duplicate</PackageId>
              </PropertyGroup>
            </Project>
            """);
        repo.WriteFile("app/Consumer/Consumer.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup>
                <PackageReference Include="Shared.Duplicate" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """);

        var doc = await ScanAsync(repo.Root);

        Assert.Equal(1, doc.Summary.DuplicatePackageIdCount);
        Assert.Contains(doc.Diagnostics, d => d.Code == "DUPLICATE_PACKAGE_ID");
        var ambNode = Assert.Single(doc.Nodes, n => n.Kind == NodeKind.InternalPackage);
        Assert.Equal(2, ambNode.ProducingProjectIds.Count);

        var consumerEdge = Assert.Single(doc.Edges, e => e.SourceId == "proj:app/Consumer/Consumer.csproj" && e.Kind == DependencyKind.InternalPackageReference);
        Assert.Equal(ambNode.Id, consumerEdge.TargetId);
        Assert.Equal(ResolutionStatus.Ambiguous, consumerEdge.ResolutionStatus);
    }

    [Fact]
    public async Task MissingRestoreMetadataAndUnresolvedReferences_ReportedExplicitlyWithoutModifyingRepo()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile("src/Broken/Broken.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\DoesNotExist\DoesNotExist.csproj" />
                <PackageReference Include="Some.Package" Version="1.0.0" />
              </ItemGroup>
            </Project>
            """);

        var doc = await ScanAsync(repo.Root);

        // Verify read-only: obj/ must NOT have been created
        Assert.False(Directory.Exists(Path.Combine(repo.Root, "src", "Broken", "obj")));

        var projNode = Assert.Single(doc.Nodes, n => n.Kind == NodeKind.Project);
        Assert.Equal(RestoreMetadataStatus.Missing, projNode.RestoreMetadataStatus);
        Assert.Contains(doc.Diagnostics, d => d.Code == "MISSING_RESTORE_METADATA");

        var unresolvedNode = Assert.Single(doc.Nodes, n => n.Kind == NodeKind.UnresolvedProject);
        var unresolvedEdge = Assert.Single(doc.Edges, e => e.TargetId == unresolvedNode.Id);
        Assert.Equal(ResolutionStatus.Unresolved, unresolvedEdge.ResolutionStatus);
        Assert.Contains(doc.Diagnostics, d => d.Code == "UNRESOLVED_PROJECT_REFERENCE");

        var pkgEdge = Assert.Single(doc.Edges, e => e.TargetId == "pkg:some.package");
        Assert.Equal(ResolutionStatus.DeclaredOnly, pkgEdge.ResolutionStatus);
    }

    [Fact]
    public async Task GitSubmodulesAndSolutionsAndOrphanProjects_DiscoveredAccurately()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile(".gitmodules", """
            [submodule "SubA"]
                path = SubA
                url = https://example.com/SubA.git
                branch = main
            """);
        repo.WriteFile("SubA/src/SubLib/SubLib.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            </Project>
            """);
        repo.WriteFile("src/Orphan/Orphan.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            </Project>
            """);
        repo.WriteFile("Main.slnx", """
            <Solution>
              <Project Path="SubA/src/SubLib/SubLib.csproj" />
            </Solution>
            """);
        repo.WriteFile("Legacy.sln", """
            Microsoft Visual Studio Solution File, Format Version 12.00
            Project("{FAE04EC0-301F-11D3-BF4B-00C04F79EFBC}") = "SubLib", "SubA\src\SubLib\SubLib.csproj", "{11111111-1111-1111-1111-111111111111}"
            EndProject
            """);

        var doc = await ScanAsync(repo.Root);

        var sm = Assert.Single(doc.Submodules);
        Assert.Equal("SubA", sm.Name);
        Assert.Equal(1, sm.ProjectCount);

        var subProj = Assert.Single(doc.Nodes, n => n.Id == "proj:SubA/src/SubLib/SubLib.csproj");
        Assert.Equal("SubA", subProj.Submodule);
        Assert.Equal(2, subProj.Solutions.Count);

        var orphanProj = Assert.Single(doc.Nodes, n => n.Id == "proj:src/Orphan/Orphan.csproj");
        Assert.Empty(orphanProj.Solutions);
        Assert.Equal(1, doc.Summary.ProjectsOutsideSolutions);
        Assert.Contains(doc.Diagnostics, d => d.Code == "PROJECT_OUTSIDE_SOLUTION" && d.ProjectId == orphanProj.Id);
    }

    [Fact]
    public async Task DeterministicOutput_IdenticalAcrossRepeatedScans()
    {
        using var repo = new TempRepoFixture();
        repo.WriteFile("src/B/B.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
            </Project>
            """);
        repo.WriteFile("src/A/A.csproj", """
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup><TargetFramework>net10.0</TargetFramework></PropertyGroup>
              <ItemGroup>
                <ProjectReference Include="..\B\B.csproj" />
                <PackageReference Include="YamlDotNet" Version="16.0.0" />
              </ItemGroup>
            </Project>
            """);

        var doc1 = await ScanAsync(repo.Root);
        var doc2 = await ScanAsync(repo.Root);

        var json1 = GraphSerializer.Serialize(doc1);
        var json2 = GraphSerializer.Serialize(doc2);
        Assert.Equal(json1, json2);
    }

    private static Task<DependencyGraphDocument> ScanAsync(string root)
    {
        var scanner = new DependencyGraphScanner();
        return scanner.ScanAsync(new ScanOptions { RepositoryPath = root });
    }
}
