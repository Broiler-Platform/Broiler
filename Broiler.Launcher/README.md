# Broiler Platform Suite Launcher

Unified launcher application for the **Broiler Platform Suite** (codename **Bluebird**): **Broiler Browser**, **Broiler Mail**, **Broiler Writer**, **Broiler Cells**, and **Broiler Plate**. Experimental products (**Broiler Fond**, **Broiler Code**) are intentionally excluded.

## Standalone desktop downloads

To find a product preview, open **Settings → Updates**, choose **Preview**,
and select **Check now**. The product card menus show the latest Windows x64
and Linux x64 previews available from each product's GitHub repository. Each
link opens the release page for manual download. Managed updates use signed
Suite manifests.

In GitHub Actions, select [Build Launcher Desktop](../.github/workflows/broiler-launcher-desktop.yml),
choose **Run workflow**, and enter a version such as `0.1.0-preview.1`. Each run
builds the self-contained ReadyToRun Launcher on Windows and Ubuntu. It creates
downloadable Actions artifacts without running the WebAssembly build, tagging
the commit, or publishing a GitHub release.

| Target | Archive inside the Actions download | Run after extraction |
| --- | --- | --- |
| Windows x64 | `Broiler.Launcher-<version>-win-x64.zip` | `Broiler.Launcher.Windows.exe` |
| Linux x64 | `Broiler.Launcher-<version>-linux-x64.tar.gz` | `./Broiler.Launcher.Linux` |

Each download includes `SHA256SUMS.txt`. Extract the entire inner archive,
using `tar -xzf` on Linux to preserve executable permissions. The Launcher
discovers separately installed applications. The Linux GUI requires X11 and OpenGL.

Each job packs the pinned `Broiler.Documents.Model` into `artifacts/local-feed`
before restoring and testing the Launcher. It checks the CLI, build version,
and visible desktop window from the extracted archive before uploading.
For local development on a fresh checkout, prepare the same feed from the repository root.

```powershell
git submodule update --init -- Broiler.Documents
pwsh -File Broiler.Launcher/eng/pack-office-document-dependencies.ps1 -ModelOnly
```

## All-In-One Single NativeAOT

The `Office-Windows` and `Office-Linux` configurations build the all-in-one self-contained NativeAOT executable (`Broiler.Office.exe` on Windows, `Broiler.Office` on Linux) bundling **Mail**, **Writer**, **Cells**, and **Plate** via their `*.Core` / shared UI projects.

Before restoring an Office build in a fresh checkout, run the following command from the repository root.
It packs the required `Broiler.Documents` and `Broiler.Documents.Codecs` libraries into `artifacts/local-feed`.

```powershell
pwsh -File Broiler.Launcher/eng/pack-office-document-dependencies.ps1
```

```shell
# Publish single NativeAOT executable for Windows (win-x64)
dotnet publish Broiler.Launcher/src/Broiler.Launcher.Windows/Broiler.Launcher.Windows.csproj -c Office-Windows -o artifacts/broiler-office-win-x64
# Or using the Visual Studio Publish profile:
dotnet publish Broiler.Launcher/src/Broiler.Launcher.Windows/Broiler.Launcher.Windows.csproj -p:PublishProfile=Office-Windows-NativeAOT

# Publish single NativeAOT executable for Linux (linux-x64, run on Linux with clang + zlib1g-dev)
dotnet publish Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj -c Office-Linux -o artifacts/broiler-office-linux-x64
```

Browser is excluded by default (`BroilerIncludeBrowser=false`) until Browser NativeAOT stabilizes; pass `-p:BroilerIncludeBrowser=true` to opt in.

When launched with no arguments, `Broiler.Office` opens the Broiler Office dashboard. Individual applications can also be started directly from the single binary via `--app mail`, `--app writer`, `--app cell`, or `--app plate`.

Built entirely on Broiler platform components (`Broiler.UI`, `Broiler.Hosting`, `Broiler.Graphics`, and `Broiler.Input`) with a multi-target architecture supporting **Windows** and **Linux**.

The separate [WebAssembly launcher](docs/web-launcher.md) opens Writer, Cell, and Plate
at their browser origins and keeps Browser disabled. It uses browser-only
services and has no native installation or BOSS actions. See its build guide for
the W1 package publication prerequisite and local integration verification.

The default **Office-owned component release** workflow (`component: launcher`)
publishes both the native Launcher and WebAssembly ZIP at the same component
version under `launcher-v<version>`. Supply the published W1 `hosting_version`
and `graphics_version` for the selected Launcher browser cohort. Its web
producer must pass archive verification and the three-engine browser checks
before the component draft can be created. The draft includes the original web
ZIP, `.web-artifact.json` descriptor and `.SHA256SUMS.txt`; the website discovers
them after the release is published. The standalone web-only workflow remains
available for independent browser releases.

---

## Supported Applications

| Application | Role | Component / Executable |
| :--- | :--- | :--- |
| **Broiler Browser** | Fast web browser powered by the native HTML, CSS, DOM, and JS engine | `Broiler.Browser.Windows.exe` / `Broiler.Browser.Linux` |
| **Broiler Mail** | Desktop IMAP/SMTP email client with offline search and multi-account profiles | `Broiler.Mail.Windows.exe` / `Broiler.Mail.Linux` |
| **Broiler Writer** | Distraction-free word processor with pagination and multi-format export | `Broiler.Writer.Windows.exe` / `Broiler.Writer.Linux` |
| **Broiler Cells** | Grid-based spreadsheet editor for tabular data, calculations, and CSV/XLSX/ODS files | `Broiler.Cells.Windows.exe` / `Broiler.Cells.Linux` |
| **Broiler Plate** | Hardware-accelerated document and graphics viewer (PDF, Markdown, Images) | `Broiler.Plate.Windows.exe` / `Broiler.Plate.Linux` |

For an in-depth reference on how and where the launcher discovers binaries, see the [Application Discovery Guide](docs/application-discovery.md).

---

## Architecture & Multi-Target Design

The project is structured into modular layers following Broiler platform conventions:

```
Broiler.Launcher/
├── Directory.Build.props          # Compiler, target frameworks, and configuration settings
├── Directory.Packages.props       # Central Package Management (Broiler.UI, Broiler.Hosting, etc.)
├── NuGet.config                   # NuGet package sources configuration
├── Broiler.Launcher.slnx          # Combined solution
├── Broiler.Windows.Launcher.slnx  # Windows desktop head solution
├── Broiler.Linux.Launcher.slnx    # Linux desktop head solution
├── src/
│   ├── Broiler.Launcher.Core/     # Shared models, discovery service, Broiler.UI dashboard, CLI parser
│   ├── Broiler.Launcher.Windows/  # Windows Win32 + Direct2D host using Broiler.Hosting.Windows
│   └── Broiler.Launcher.Linux/    # Linux X11/OpenGL host using Broiler.Hosting.Linux & evdev input
└── tests/
    └── Broiler.Launcher.Tests/    # Unit tests for discovery, metadata, and CLI commands
```

### Components Used

- **`Broiler.UI` / `Broiler.UI.Standard`**: Retained-mode UI toolkit providing `UiSession`, `StandardWindow`, `StandardMenu`, `StandardButton`, `StandardLabel`, `StandardAboutDialog`, and `StandardThemeController`.
- **`Broiler.Hosting.Windows`**: Win32 window hosting, `WindowsInputBridge`, `WindowsAutomationBridge`, DPI awareness (`PER_MONITOR_AWARE_V2`), and sizing.
- **`Broiler.Hosting.Linux`**: Linux desktop hosting, `LinuxUiHost`, `LinuxX11Clipboard`, and `LinuxInputCoordinator`.
- **`Broiler.Graphics.Windows`**: `Direct2DWindow` hardware-accelerated Direct2D rendering.
- **`Broiler.Graphics.Linux.OpenGL`**: `LinuxOpenGlRenderer` and `LinuxOpenGlX11WindowSurface` for hardware-accelerated OpenGL desktop rendering.

---

## Build & Run

### Prerequisites

- .NET 10.0 SDK

### Building

```shell
# Build all launcher projects
dotnet build Broiler.Launcher/Broiler.Launcher.slnx

# Or build platform-specific solutions
dotnet build Broiler.Launcher/Broiler.Windows.Launcher.slnx
dotnet build Broiler.Launcher/Broiler.Linux.Launcher.slnx
```

### Running on Windows

```shell
# Run graphical launcher window
dotnet run --project Broiler.Launcher/src/Broiler.Launcher.Windows

# Or launch directly from command line
dotnet run --project Broiler.Launcher/src/Broiler.Launcher.Windows -- --app browser
dotnet run --project Broiler.Launcher/src/Broiler.Launcher.Windows -- --list
```

### Running on Linux

```shell
# Run interactive X11 window
dotnet run --project Broiler.Launcher/src/Broiler.Launcher.Linux -- --window

# Run offscreen / headless (Linux defaults to an interactive window)
dotnet run --project Broiler.Launcher/src/Broiler.Launcher.Linux -- --offscreen

# Direct CLI launch
dotnet run --project Broiler.Launcher/src/Broiler.Launcher.Linux -- --app writer
```

### Running Unit Tests

```shell
dotnet test Broiler.Launcher/tests/Broiler.Launcher.Tests
```

---

## Customization & Settings Page

The launcher provides a dedicated Settings page to configure executable paths and command-line arguments:
- **Auto-Detect**: Automatically probes local directories, the workspace repository tree, and the system `PATH`.
- **Custom Executable Paths**: Set explicit paths manually or pick files via a native Broiler file dialog (`StandardFileDialog`).
- **Custom Launch Arguments**: Configure application-specific startup arguments (e.g. `--profile dev`, `--url ...`).
- **Persistent Storage**: Settings are persisted to JSON (`launcher.settings.json` in user `%APPDATA%\Broiler` or portable root directory).

To open Settings:
- Click the `"⚙ Settings"` button on the dashboard header.
- Choose `Tools` → `Settings...` in the menu.
- Press <kbd>Ctrl</kbd> + <kbd>,</kbd>.

---

## Keyboard Shortcuts

- <kbd>Ctrl</kbd> + <kbd>1</kbd>: Launch Broiler Browser
- <kbd>Ctrl</kbd> + <kbd>2</kbd>: Launch Broiler Mail
- <kbd>Ctrl</kbd> + <kbd>3</kbd>: Launch Broiler Writer
- <kbd>Ctrl</kbd> + <kbd>4</kbd>: Launch Broiler Cells
- <kbd>Ctrl</kbd> + <kbd>5</kbd>: Launch Broiler Plate
- <kbd>Ctrl</kbd> + <kbd>,</kbd>: Open Settings
- <kbd>F5</kbd>: Refresh status of installed applications
- <kbd>Escape</kbd>: Return from Settings to Dashboard
- <kbd>Alt</kbd> + <kbd>F4</kbd>: Exit launcher

## Platform and argument contracts

Product launch buttons have a separate down-arrow menu. Launch is disabled when
the product cannot be found; the menu remains available. Settings opens the
existing settings page. Install for user/all are enabled by a compatible signed
Office package (or a complete local demo bundle in an explicit demo build) and update inventory without restarting the launcher. Installation
shows phase/progress and cancellation in the selected product's menu. Start BOSS
starts or reuses the shared web server; Open BOSS and lifecycle controls are
available in Tools → BOSS. Card background clicks no longer launch products.
See [M1 delivery](docs/m1-status.md) and [M2 installation/signing/recovery](docs/m2-status.md).

The [M3 demo package and workflow](docs/m3-status.md) can be built without signing
keys. Its launcher is visibly marked as an unsigned demo. Production signing is
deferred to the final release gate, allowing M4–M6 to continue for demonstration.
Regular Office publishing now uses [artifact-first integration](../docs/broiler-office-artifact-first.md):
`office.lock.json` selects independently released product archives; Office never
rebuilds them. The original source build is explicitly development-only.

See [M4 BOSS lifecycle and demo](docs/m4-status.md) for server start, readiness,
ownership, shutdown, logs and current JSON/CLI options.
See [M5 release checks and updates](docs/m5-status.md) for cached GitHub release
discovery, user/machine update actions, local demo bundle upgrades and BOSS
restart/rollback. No additional NuGet publication is required for M5.
The [M6 settings delivery](docs/m6-status.md) adds explicit product modes,
installation preferences, BOSS and update controls, schema migration and draft
Save/Cancel behavior. It consumes existing Broiler.UI preview.24 controls.

Linux supports Browser and Writer. Cell and Plate currently have Windows heads only,
including when a custom executable is configured. Discovery uses custom override,
local directory, ordered workspace ancestors (base folder first, then current
folder), then PATH. Managed Office user/machine installations are discovered before
portable/workspace copies, after an explicit custom override.

CLI argument tokens are preserved verbatim. Settings arguments use whitespace
separators and double quotes for grouping, including empty arguments. Backslashes
are literal except before double quotes, where pairs encode a backslash and an odd
final backslash escapes the quote. Single quotes are literal; shell expansion is
never performed. Unclosed double quotes are rejected on save and launch.

Settings writes atomically replace the file, keeping its previous bytes in `.bak`.
Load errors appear on refresh; the original file remains available for recovery.
See [P0 status and P1 contracts](docs/p0-status.md).
