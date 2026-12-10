using System.Text;
using Broiler.DependencyGraph.Core.Analysis;
using Broiler.DependencyGraph.Core.Discovery;
using Broiler.DependencyGraph.Core.Model;
using Broiler.DependencyGraph.Core.Rendering;

namespace Broiler.DependencyGraph.Cli;

public static class CliRunner
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public static async Task<int> RunAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken cancellationToken = default)
    {
        if (args.Length == 0 || IsHelp(args[0]))
        {
            PrintUsage(stdout);
            return 0;
        }

        var command = args[0].ToLowerInvariant();
        var rest = args[1..];

        try
        {
            return command switch
            {
                "scan" => await RunScanAsync(rest, stdout, stderr, cancellationToken),
                "render" => await RunRenderAsync(rest, stdout, stderr, cancellationToken),
                "summary" => await RunSummaryAsync(rest, stdout, stderr, cancellationToken),
                _ => InvalidArgs($"Unknown command '{args[0]}'.", stderr)
            };
        }
        catch (ArgumentException ex)
        {
            return InvalidArgs(ex.Message, stderr);
        }
        catch (Exception ex)
        {
            await stderr.WriteLineAsync($"Error: {ex.Message}");
            return 1;
        }
    }

    private static async Task<int> RunScanAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken cancellationToken)
    {
        if (args.Length == 0 || IsHelp(args[0]))
        {
            PrintScanUsage(stdout);
            return 0;
        }

        string? repoPath = null;
        string? outputPath = null;
        string configuration = "Debug";
        bool includeTransitive = true;
        bool useDefaultExcludes = true;
        bool compact = false;
        bool verbose = false;
        var excludes = new List<string>();

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-o":
                case "--output":
                    outputPath = RequireValue(args, ref i, arg);
                    break;
                case "-c":
                case "--configuration":
                    configuration = RequireValue(args, ref i, arg);
                    break;
                case "--exclude":
                    excludes.Add(RequireValue(args, ref i, arg));
                    break;
                case "--no-default-excludes":
                    useDefaultExcludes = false;
                    break;
                case "--no-transitive":
                    includeTransitive = false;
                    break;
                case "--include-transitive":
                    includeTransitive = true;
                    break;
                case "--compact":
                    compact = true;
                    break;
                case "-v":
                case "--verbose":
                    verbose = true;
                    break;
                case "-h":
                case "--help":
                    PrintScanUsage(stdout);
                    return 0;
                default:
                    if (arg.StartsWith('-'))
                        throw new ArgumentException($"Unknown scan option '{arg}'.");
                    if (repoPath is not null)
                        throw new ArgumentException($"Unexpected extra positional argument '{arg}'.");
                    repoPath = arg;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(repoPath))
            throw new ArgumentException("Missing required <repository-path> argument.");
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("Missing required --output <path> option.");

        var options = new ScanOptions
        {
            RepositoryPath = repoPath,
            Configuration = configuration,
            IncludeTransitive = includeTransitive,
            UseDefaultExcludes = useDefaultExcludes,
            AdditionalExcludes = excludes,
            Verbose = verbose,
            Log = verbose ? msg => stderr.WriteLine($"[scan] {msg}") : null
        };

        var scanner = new DependencyGraphScanner();
        var doc = await scanner.ScanAsync(options, cancellationToken);
        GraphSerializer.WriteToFile(doc, outputPath, indented: !compact);

        var s = doc.Summary;
        await stdout.WriteLineAsync($"Scanned '{doc.Metadata.RepositoryName}' -> {outputPath}");
        await stdout.WriteLineAsync(
            $"  Projects: {s.ProjectCount} ({s.ProjectsOutsideSolutions} outside solutions) | " +
            $"Submodules: {s.SubmoduleCount} | Solutions: {s.SolutionCount}");
        await stdout.WriteLineAsync(
            $"  Edges: {s.TotalEdges} (ProjectRef: {s.ProjectReferenceEdges}, InternalNuGet: {s.InternalPackageReferenceEdges}, " +
            $"ExternalNuGet: {s.ExternalPackageReferenceEdges}, Transitive: {s.TransitiveInternalPackageEdges + s.TransitiveExternalPackageEdges})");
        await stdout.WriteLineAsync(
            $"  Restore assets: {s.ProjectsWithRestoreMetadata} available, {s.ProjectsMissingRestoreMetadata} missing | " +
            $"Cycles: {s.CycleCount} | Diagnostics: {s.DiagnosticCount}");
        return 0;
    }

    private static async Task<int> RunRenderAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken cancellationToken)
    {
        if (args.Length == 0 || IsHelp(args[0]))
        {
            PrintRenderUsage(stdout);
            return 0;
        }

        string? inputPath = null;
        string? format = null;
        string? outputPath = null;
        var mode = RenderMode.Complete;
        int groupDepth = 1;
        bool? includeExternal = null;
        bool includeTransitive = false;
        bool includeConditional = true;
        bool includeTests = true;
        string? tfmFilter = null;
        var rankDir = RankDirection.LR;
        var svgEngine = SvgEngine.Auto;
        string? graphvizPath = null;
        string? title = null;

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-f":
                case "--format":
                    format = RequireValue(args, ref i, arg).ToLowerInvariant();
                    break;
                case "-o":
                case "--output":
                    outputPath = RequireValue(args, ref i, arg);
                    break;
                case "--mode":
                    var m = RequireValue(args, ref i, arg).ToLowerInvariant();
                    mode = m switch
                    {
                        "complete" => RenderMode.Complete,
                        "overview" => RenderMode.Overview,
                        _ => throw new ArgumentException($"Invalid --mode '{m}'. Expected 'complete' or 'overview'.")
                    };
                    break;
                case "--group-depth":
                    if (!int.TryParse(RequireValue(args, ref i, arg), out groupDepth) || groupDepth < 1)
                        throw new ArgumentException("--group-depth must be an integer >= 1.");
                    break;
                case "--include-external":
                    includeExternal = true;
                    break;
                case "--no-external":
                    includeExternal = false;
                    break;
                case "--include-transitive":
                    includeTransitive = true;
                    break;
                case "--no-conditional":
                    includeConditional = false;
                    break;
                case "--exclude-tests":
                    includeTests = false;
                    break;
                case "--tfm":
                    tfmFilter = RequireValue(args, ref i, arg);
                    break;
                case "--rankdir":
                    var rd = RequireValue(args, ref i, arg).ToUpperInvariant();
                    rankDir = rd switch
                    {
                        "LR" => RankDirection.LR,
                        "TB" => RankDirection.TB,
                        _ => throw new ArgumentException($"Invalid --rankdir '{rd}'. Expected 'LR' or 'TB'.")
                    };
                    break;
                case "--svg-engine":
                    var se = RequireValue(args, ref i, arg).ToLowerInvariant();
                    svgEngine = se switch
                    {
                        "auto" => SvgEngine.Auto,
                        "graphviz" => SvgEngine.Graphviz,
                        "builtin" => SvgEngine.Builtin,
                        _ => throw new ArgumentException($"Invalid --svg-engine '{se}'. Expected 'auto', 'graphviz', or 'builtin'.")
                    };
                    break;
                case "--graphviz-path":
                    graphvizPath = RequireValue(args, ref i, arg);
                    break;
                case "--title":
                    title = RequireValue(args, ref i, arg);
                    break;
                case "-h":
                case "--help":
                    PrintRenderUsage(stdout);
                    return 0;
                default:
                    if (arg.StartsWith('-'))
                        throw new ArgumentException($"Unknown render option '{arg}'.");
                    if (inputPath is not null)
                        throw new ArgumentException($"Unexpected extra positional argument '{arg}'.");
                    inputPath = arg;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(inputPath))
            throw new ArgumentException("Missing required <graph.json> input path.");
        if (!File.Exists(inputPath))
            throw new FileNotFoundException($"Graph file not found: '{inputPath}'.");
        if (string.IsNullOrWhiteSpace(format))
            throw new ArgumentException("Missing required --format <html|dot|svg|summary> option.");
        if (string.IsNullOrWhiteSpace(outputPath))
            throw new ArgumentException("Missing required --output <path> option.");

        var doc = GraphSerializer.ReadFromFile(inputPath);
        var renderOptions = new RenderOptions
        {
            Mode = mode,
            GroupDepth = groupDepth,
            IncludeExternal = includeExternal,
            IncludeTransitive = includeTransitive,
            IncludeConditionalInactive = includeConditional,
            IncludeTests = includeTests,
            TargetFrameworkFilter = tfmFilter,
            RankDirection = rankDir,
            SvgEngine = svgEngine,
            GraphvizPath = graphvizPath,
            Title = title
        };

        EnsureParentDir(outputPath);

        switch (format)
        {
            case "html":
                var html = HtmlRenderer.Render(doc, renderOptions);
                await File.WriteAllTextAsync(outputPath, html, Utf8NoBom, cancellationToken);
                await stdout.WriteLineAsync($"Rendered interactive HTML -> {outputPath} ({html.Length:N0} chars)");
                return 0;

            case "dot":
                var dot = DotRenderer.Render(doc, renderOptions);
                await File.WriteAllTextAsync(outputPath, dot, Utf8NoBom, cancellationToken);
                await stdout.WriteLineAsync($"Rendered Graphviz DOT ({mode}) -> {outputPath} ({dot.Length:N0} chars)");
                return 0;

            case "svg":
                var svgResult = await SvgRenderer.RenderAsync(doc, renderOptions, cancellationToken);
                await File.WriteAllTextAsync(outputPath, svgResult.SvgContent, Utf8NoBom, cancellationToken);
                await stdout.WriteLineAsync($"Rendered SVG ({mode}, engine: {svgResult.EngineUsed}) -> {outputPath}");
                if (!string.IsNullOrEmpty(svgResult.Note))
                    await stderr.WriteLineAsync($"Note: {svgResult.Note}");
                return 0;

            case "summary":
            case "md":
            case "markdown":
                var md = SummaryRenderer.RenderMarkdown(doc);
                await File.WriteAllTextAsync(outputPath, md, Utf8NoBom, cancellationToken);
                await stdout.WriteLineAsync($"Rendered Markdown summary -> {outputPath}");
                return 0;

            default:
                throw new ArgumentException($"Unsupported format '{format}'. Expected 'html', 'dot', 'svg', or 'summary'.");
        }
    }

    private static async Task<int> RunSummaryAsync(
        string[] args,
        TextWriter stdout,
        TextWriter stderr,
        CancellationToken cancellationToken)
    {
        if (args.Length == 0 || IsHelp(args[0]))
        {
            await stdout.WriteLineAsync("Usage: depgraph summary <graph.json> [--output <summary.md>]");
            return 0;
        }

        string? inputPath = null;
        string? outputPath = null;

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            switch (arg)
            {
                case "-o":
                case "--output":
                    outputPath = RequireValue(args, ref i, arg);
                    break;
                case "-h":
                case "--help":
                    await stdout.WriteLineAsync("Usage: depgraph summary <graph.json> [--output <summary.md>]");
                    return 0;
                default:
                    if (arg.StartsWith('-'))
                        throw new ArgumentException($"Unknown summary option '{arg}'.");
                    if (inputPath is not null)
                        throw new ArgumentException($"Unexpected extra argument '{arg}'.");
                    inputPath = arg;
                    break;
            }
        }

        if (string.IsNullOrWhiteSpace(inputPath))
            throw new ArgumentException("Missing required <graph.json> path.");
        if (!File.Exists(inputPath))
            throw new FileNotFoundException($"Graph file not found: '{inputPath}'.");

        var doc = GraphSerializer.ReadFromFile(inputPath);
        var md = SummaryRenderer.RenderMarkdown(doc);

        if (!string.IsNullOrWhiteSpace(outputPath))
        {
            EnsureParentDir(outputPath);
            await File.WriteAllTextAsync(outputPath, md, Utf8NoBom, cancellationToken);
            await stdout.WriteLineAsync($"Wrote Markdown summary -> {outputPath}");
        }
        else
        {
            await stdout.WriteAsync(md);
        }

        return 0;
    }

    private static string RequireValue(string[] args, ref int index, string optionName)
    {
        if (index + 1 >= args.Length)
            throw new ArgumentException($"Option '{optionName}' requires a value.");
        index++;
        return args[index];
    }

    private static void EnsureParentDir(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
    }

    private static bool IsHelp(string arg)
        => arg is "-h" or "--help" or "help";

    private static int InvalidArgs(string message, TextWriter stderr)
    {
        stderr.WriteLine($"Argument error: {message}");
        stderr.WriteLine("Run with --help for usage information.");
        return 2;
    }

    private static void PrintUsage(TextWriter writer)
    {
        writer.WriteLine("""
            Broiler.DependencyGraph — Comprehensive .NET Monorepository Dependency Graph Tool

            Usage:
              depgraph scan <repository-path> --output <graph.json> [options]
              depgraph render <graph.json> --format <html|dot|svg|summary> --output <path> [options]
              depgraph summary <graph.json> [--output <summary.md>]

            Commands:
              scan      Read-only repository scan using MSBuild evaluation and NuGet assets metadata
              render    Generate HTML, Graphviz DOT, SVG, or Markdown summary from a graph JSON file
              summary   Output a factual Markdown summary and diagnostics list from a graph JSON file

            Run 'depgraph <command> --help' for detailed options.
            """);
    }

    private static void PrintScanUsage(TextWriter writer)
    {
        writer.WriteLine("""
            Usage: depgraph scan <repository-path> --output <graph.json> [options]

            Options:
              -o, --output <path>           Output path for deterministic JSON graph (required)
              -c, --configuration <cfg>     MSBuild Configuration property (default: Debug)
              --exclude <dir-or-path>       Exclude directory name or repo-relative path (repeatable)
              --no-default-excludes         Disable default excludes (.git, bin, obj, artifacts, etc.)
              --no-transitive               Do not include transitive NuGet edges from project.assets.json
              --compact                     Write minified JSON instead of indented JSON
              -v, --verbose                 Print progress details to stderr
            """);
    }

    private static void PrintRenderUsage(TextWriter writer)
    {
        writer.WriteLine("""
            Usage: depgraph render <graph.json> --format <html|dot|svg|summary> --output <path> [options]

            Options:
              -f, --format <fmt>            Output format: html, dot, svg, summary (required)
              -o, --output <path>           Output file path (required)
              --mode <complete|overview>    Graph detail level for dot/svg (default: complete)
              --group-depth <n>             Directory grouping depth for overview mode (default: 1)
              --include-external            Include external NuGet package nodes
              --no-external                 Exclude external NuGet package nodes
              --include-transitive          Include transitive NuGet edges in static DOT/SVG
              --exclude-tests               Exclude test projects
              --no-conditional              Exclude inactive conditional references
              --tfm <framework>             Filter to a specific target framework (e.g. net10.0)
              --rankdir <LR|TB>             Graphviz layout direction (default: LR)
              --svg-engine <mode>           SVG engine: auto (default), graphviz, builtin
              --graphviz-path <path>        Explicit path to Graphviz 'dot' executable
              --title <text>                Custom diagram title
            """);
    }
}
