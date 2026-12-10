# Broiler.DependencyGraph

A standalone, cross-platform .NET CLI tool and library that discovers, analyzes, and visualizes the complete dependency structure of a .NET monorepository.

## Capabilities

- **Read-only discovery** of `.csproj`, `.fsproj`, `.vbproj`, `.sln`, `.slnx`, `Directory.Build.props`, `Directory.Build.targets`, `Directory.Packages.props`, imported MSBuild files, nested directories, and Git submodules (`.gitmodules`).
- **Accurate MSBuild evaluation** via `Microsoft.Build` + `Microsoft.Build.Locator`, including multi-targeted projects (`<TargetFrameworks>`), conditional references (both active TFM conditions and inactive property conditions), and Central Package Management (`Directory.Packages.props` and `VersionOverride`).
- **NuGet restore metadata inspection** via `NuGet.ProjectModel` (`obj/project.assets.json`) without running `dotnet restore` or modifying any repository files. Clearly distinguishes declared vs. resolved dependencies and reports missing or stale restore metadata.
- **Verified internal NuGet package correlation** using MSBuild-evaluated `PackageId` and `IsPackable` metadata rather than project names, with explicit detection of duplicate `PackageId` collisions.
- **Deterministic graph JSON schema** independent of any visualization engine, including hierarchical directory groups, aggregated overview links, Tarjan SCC cycle detection, and per-edge verifiable evidence records.
- **Multiple visualization outputs**:
  - **Interactive self-contained HTML** (offline, zero CDN, HiDPI canvas renderer with zoom/pan, expand/collapse groups, search, direct/transitive/reverse dependency highlighting, dependency type & TFM filtering, external package toggle, inspector & evidence viewer, and client-side SVG/PNG/DOT/JSON export).
  - **Graphviz DOT** (`--mode complete` with hierarchical nested clusters and `--mode overview` with aggregated group edges and counts).
  - **SVG** (uses Graphviz `dot -Tsvg` automatically when installed, with a pure-.NET deterministic layered SVG fallback `--svg-engine builtin`).
  - **Markdown summary** documenting discovered counts, internal packages, and every unresolved or limited scenario.

## Quick Start

### Build and Test

```bash
dotnet build tools/Broiler.DependencyGraph/Broiler.DependencyGraph.slnx -c Release
dotnet test  tools/Broiler.DependencyGraph/Broiler.DependencyGraph.slnx -c Release
```

### Scan a Repository

```bash
dotnet run --project tools/Broiler.DependencyGraph/src/Broiler.DependencyGraph.Cli -- \
  scan . \
  --output docs/dependencies/graph.json \
  --exclude scratch --exclude hairs --exclude run-205-artifacts \
  --verbose
```

### Render Visualizations

```bash
# Interactive self-contained HTML explorer
dotnet run --project tools/Broiler.DependencyGraph/src/Broiler.DependencyGraph.Cli -- \
  render docs/dependencies/graph.json --format html --output docs/dependencies/dependencies.html

# Complete Graphviz DOT (hierarchical directory clusters + external packages)
dotnet run --project tools/Broiler.DependencyGraph/src/Broiler.DependencyGraph.Cli -- \
  render docs/dependencies/graph.json --format dot --mode complete --output docs/dependencies/dependencies.dot

# Simplified Overview Graphviz DOT (grouped by top-level directory / submodule)
dotnet run --project tools/Broiler.DependencyGraph/src/Broiler.DependencyGraph.Cli -- \
  render docs/dependencies/graph.json --format dot --mode overview --output docs/dependencies/overview.dot

# SVG export (uses Graphviz 'dot' if installed, otherwise built-in layered SVG engine)
dotnet run --project tools/Broiler.DependencyGraph/src/Broiler.DependencyGraph.Cli -- \
  render docs/dependencies/graph.json --format svg --mode overview --output docs/dependencies/overview.svg

# Markdown summary & diagnostics report
dotnet run --project tools/Broiler.DependencyGraph/src/Broiler.DependencyGraph.Cli -- \
  summary docs/dependencies/graph.json --output docs/dependencies/SUMMARY.md
```

## CLI Reference

### `scan <repository-path> --output <graph.json> [options]`

| Option | Description |
| --- | --- |
| `-o, --output <path>` | Output JSON file path (required). |
| `-c, --configuration <cfg>` | MSBuild `Configuration` global property (default: `Debug`). |
| `--exclude <dir-or-path>` | Exclude a directory name or repo-relative path (repeatable). |
| `--no-default-excludes` | Disable default directory exclusions (`.git`, `.vs`, `.vscode`, `.idea`, `.claude`, `bin`, `obj`, `node_modules`, `artifacts`, `TestResults`, `BenchmarkDotNet.Artifacts`). |
| `--no-transitive` | Omit transitive NuGet dependencies from `project.assets.json`. |
| `--compact` | Emit compact (non-indented) JSON. |
| `-v, --verbose` | Log scan progress to `stderr`. |

### `render <graph.json> --format <fmt> --output <path> [options]`

| Option | Description |
| --- | --- |
| `-f, --format <fmt>` | Output format: `html`, `dot`, `svg`, or `summary` (required). |
| `-o, --output <path>` | Output file path (required). |
| `--mode <complete\|overview>` | Detail mode for `dot`/`svg` (default: `complete`). |
| `--group-depth <n>` | Directory grouping depth in `overview` mode (default: `1`). |
| `--include-external` / `--no-external` | Include or exclude external NuGet package nodes. |
| `--include-transitive` | Include transitive NuGet edges in static `dot`/`svg` exports. |
| `--exclude-tests` | Omit test projects from the rendered output. |
| `--no-conditional` | Omit inactive conditional references from the rendered output. |
| `--tfm <framework>` | Filter output to a specific target framework (e.g., `net10.0`). |
| `--rankdir <LR\|TB>` | Graphviz layout direction (default: `LR`). |
| `--svg-engine <auto\|graphviz\|builtin>` | SVG renderer: `auto` uses Graphviz `dot` when installed and falls back to `builtin`. |
| `--graphviz-path <path>` | Explicit path to the Graphviz `dot` executable. |
| `--title <text>` | Custom diagram title. |

### `summary <graph.json> [--output <summary.md>]`

Generates a factual Markdown summary covering discovered metrics, directory groups, consumed internal NuGet packages, and every recorded diagnostic or unresolved dependency scenario.

## Graph Data Model (`graph.json`)

- `schemaVersion`: Schema version (`1.0.0`).
- `metadata`: Repository name, configuration, excludes, MSBuild/.NET versions.
- `summary`: Aggregate node, edge, restore metadata, cycle, and diagnostic counts.
- `nodes`: Deterministic list of `Project`, `ExternalPackage`, `InternalPackage` (ambiguous duplicates), and `UnresolvedProject` nodes.
- `edges`: Deterministic list of edges classified into `ProjectReference`, `InternalPackageReference`, `ExternalPackageReference`, `TransitiveInternalPackageReference`, `TransitiveExternalPackageReference`, `PackageDependency`, and `ProducesPackage`, with `resolutionStatus` (`Resolved`, `DeclaredOnly`, `ConditionalInactive`, `Unresolved`, `Ambiguous`) and `evidence` records.
- `groups` & `overviewEdges`: Hierarchical directory groups and aggregated inter-group links preserving underlying `edgeIds`.
- `internalPackages`, `solutions`, `submodules`, `buildFiles`, `cycles`, `diagnostics`.

## Known Limitations

- **Read-only scanning**: The tool never executes `dotnet restore`. Projects without an existing `obj/project.assets.json` have their direct dependencies reported as `DeclaredOnly`, and transitive NuGet dependencies cannot be verified for those projects.
- **Unevaluated conditional branches**: Non-TFM MSBuild conditions (e.g., custom properties or OS-specific conditions evaluating to `false` on the host) are inspected via MSBuild XML construction models and recorded as `ConditionalInactive`; dynamic MSBuild target-generated references that only execute during build targets are not executed.
- **Missing workloads/SDKs**: If a project targets an uninstalled workload SDK (e.g., `net10.0-android` on a host without the Android SDK), MSBuild evaluation falls back to XML inspection and emits an `EVALUATION_FALLBACK` or `TFM_EVALUATION_FAILED` diagnostic.
