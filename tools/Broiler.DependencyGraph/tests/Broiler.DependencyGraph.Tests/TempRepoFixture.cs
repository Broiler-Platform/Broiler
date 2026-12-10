using System.Text;

namespace Broiler.DependencyGraph.Tests;

internal sealed class TempRepoFixture : IDisposable
{
    public string Root { get; }

    public TempRepoFixture()
    {
        Root = Path.Combine(Path.GetTempPath(), "depgraph-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string WriteFile(string relativePath, string content)
    {
        var full = Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));
        var dir = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(full, content, new UTF8Encoding(false));
        return full;
    }

    public void WriteAssetsJson(
        string projectRelativeDir,
        string projectName,
        string tfm,
        IEnumerable<(string Id, string Version, (string DepId, string DepVer)[] Deps)> packages,
        IEnumerable<string>? directPackageIds = null)
    {
        var pkgList = packages.ToList();
        var directSet = (directPackageIds ?? pkgList.Select(p => p.Id)).ToList();

        var targetsPkgs = string.Join(",\n", pkgList.Select(p =>
        {
            var depsJson = p.Deps.Length > 0
                ? $",\n        \"dependencies\": {{\n{string.Join(",\n", p.Deps.Select(d => $"          \"{d.DepId}\": \"{d.DepVer}\""))}\n        }}"
                : "";
            return $$"""
                  "{{p.Id}}/{{p.Version}}": {
                    "type": "package"{{depsJson}}
                  }
            """;
        }));

        var librariesJson = string.Join(",\n", pkgList.Select(p => $$"""
              "{{p.Id}}/{{p.Version}}": {
                "type": "package",
                "path": "{{p.Id.ToLowerInvariant()}}/{{p.Version}}",
                "files": []
              }
        """));

        var specDepsJson = string.Join(",\n", directSet.Select(d => $$"""
                  "{{d}}": {
                    "target": "Package",
                    "version": "[1.0.0, )"
                  }
        """));

        var json = $$"""
        {
          "version": 3,
          "targets": {
            "{{tfm}}": {
        {{targetsPkgs}}
            }
          },
          "libraries": {
        {{librariesJson}}
          },
          "projectFileDependencyGroups": {
            "{{tfm}}": []
          },
          "packageFolders": {},
          "project": {
            "version": "1.0.0",
            "restore": {
              "projectName": "{{projectName}}",
              "projectStyle": "PackageReference",
              "originalTargetFrameworks": ["{{tfm}}"]
            },
            "frameworks": {
              "{{tfm}}": {
                "targetAlias": "{{tfm}}",
                "dependencies": {
        {{specDepsJson}}
                }
              }
            }
          }
        }
        """;

        WriteFile($"{projectRelativeDir}/obj/project.assets.json", json);
    }

    public void Dispose()
    {
        try
        {
            if (Directory.Exists(Root))
                Directory.Delete(Root, recursive: true);
        }
        catch
        {
            // Best-effort temp cleanup
        }
    }
}
