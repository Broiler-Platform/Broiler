namespace Broiler.DependencyGraph.Core.Discovery;

public sealed record ScanOptions
{
    public static readonly IReadOnlyList<string> DefaultExcludedDirectories =
    [
        ".git",
        ".vs",
        ".vscode",
        ".idea",
        ".claude",
        "bin",
        "obj",
        "node_modules",
        "artifacts",
        "TestResults",
        "BenchmarkDotNet.Artifacts"
    ];

    public required string RepositoryPath { get; init; }
    public string Configuration { get; init; } = "Debug";
    public bool IncludeTransitive { get; init; } = true;
    public bool UseDefaultExcludes { get; init; } = true;
    public IReadOnlyList<string> AdditionalExcludes { get; init; } = [];
    public bool Verbose { get; init; }
    public Action<string>? Log { get; init; }

    public IReadOnlyList<string> GetEffectiveExcludes()
    {
        var list = new List<string>();
        if (UseDefaultExcludes)
            list.AddRange(DefaultExcludedDirectories);
        foreach (var ex in AdditionalExcludes)
        {
            if (!string.IsNullOrWhiteSpace(ex))
                list.Add(ex.Trim().Replace('\\', '/').Trim('/'));
        }
        return list.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.Ordinal).ToList();
    }
}
