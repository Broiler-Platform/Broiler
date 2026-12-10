# Broiler Platform Suite — Bluebird Roadmap (Preview 0 & Preview 1)

- **Status:** Proposed roadmap (replaces "Broiler Office" product positioning)
- **Codename:** **Bluebird** (first release series of the **Broiler Platform Suite**)
- **Date:** 2026-12-07
- **Supersedes for suite branding/delivery:** [Broiler Office package roadmap](broiler-office-roadmap.md) (historical M0–M6 Office delivery records remain in `Broiler.Launcher/docs/` as baseline engineering evidence)

---

## 1. Vision, naming, and release milestones

`Broiler.Launcher` was previously branded and structured as **Broiler Office** (`Broiler.Office`, `office-v*`, `office-release.json`). That name no longer represents the platform: the suite covers all user-facing Broiler desktop/platform applications—including the web browser and email client—under one unified **Broiler Platform Suite** launcher.

**Bluebird** is the codename for the first release series of the Broiler Platform Suite, split into two explicit milestones:

| Release | Promotion status | Primary milestone | Product scope |
| :--- | :--- | :--- | :--- |
| **Bluebird — Preview 0** | Released, **unpromoted** (publicly verifiable release artifacts, no marketing/announcement push) | **Application readiness for a .NET Foundation project** | **Browser, Mail, Writer, Plate, Cells** (+ Launcher), in both **Offline** and **Online (Launcher-only)** packages |
| **Bluebird — Preview 1** | **Promoted** public preview | **More performant JavaScript engine** (plus Preview 0 feedback fixes & production signing) | All Bluebird products with upgraded JS runtime/profile |

### Explicit product scope & exclusions

| Product | Repository / ID | Included in Bluebird? | Notes |
| :--- | :--- | :--- | :--- |
| **Broiler Browser** | `Broiler.Browser` (`browser`) | **Yes** | Currently uses `Broiler.JS` (single-file/framework-dependent JIT; does not run under NativeAOT yet) |
| **Broiler Mail** | `Broiler.Mail` (`mail`) | **Yes** | Currently missing from `CreateDefaultSuite()`, `OfficeCatalog`, lockfiles, and standalone Linux GUI |
| **Broiler Writer** | `Broiler.Writer` (`writer`) | **Yes** | Windows & Linux NativeAOT/framework-dependent, Android, WebAssembly |
| **Broiler Plate** | `Broiler.Plate` (`plate`) | **Yes** | Windows & Linux NativeAOT/framework-dependent, WebAssembly. [Feature card](../Broiler.Plate/FEATURE_CARD.md) · [Product roadmap](../Broiler.Plate/docs/roadmap.md) |
| **Broiler Cells** | `Broiler.Cells` (`cell`) | **Yes** | Windows & Linux NativeAOT/framework-dependent, Android, WebAssembly |
| **Broiler Fond** ("Broiler Fonds") | `Broiler.Fond` | **Excluded** | Experimental homebanking/FinTS client; must not appear in Launcher, manifests, or bundles |
| **Broiler Code** | `Broiler.Code` | **Excluded** | Experimental C#/.NET IDE; must not appear in Launcher, manifests, or bundles |

> **BOSS (`Broiler.Office.Server`) disposition:** BOSS currently sits inside `OfficeCatalog.ProductIds` (`boss`) and `office.lock.json` to serve the Writer WebAssembly build. Decide in **B0.1** whether BOSS is renamed to a neutral optional suite web server (e.g., `Broiler.Suite.Server` / `suite-server`) or detached from the mandatory 5-product desktop release gate so it never blocks **Bluebird — Preview 0**.

---

## 2. Current-state findings from the repository

Inspection of `Broiler.Launcher`, product submodules, packaging scripts, and `.github/workflows/` shows the exact gaps between today's "Broiler Office" implementation and **Bluebird — Preview 0**:

1. **Pervasive "Broiler Office" branding & legacy identifiers:**
   - UI strings in [`LauncherView.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/UI/LauncherView.cs) (`"Broiler Office"`, `"Broiler Office Demo"`, `"Included in Broiler Office"`, `"Check for Office updates"`, `"Use local update bundle..."`), [`SettingsView.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/UI/SettingsView.cs) (`"Office settings"`, `"Office release channel"`), and `About` dialog metadata.
   - Packaging/install contracts in [`OfficePackage.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/OfficePackage.cs), [`InstallationInventory.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/InstallationInventory.cs) (`%LOCALAPPDATA%\Broiler\Office` and `%ProgramData%\Broiler\Office`), [`OfficeReleaseCatalog.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/OfficeReleaseCatalog.cs) (`office-v*` tags, `office-release.json`), [`OfficeInstallCli.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/OfficeInstallCli.cs) (`--office-install`, `--office-package-info`, etc.), `eng/office-products*.json`, `office.lock.json`, `scripts/office_artifacts.py`, `scripts/office_desktop_demo.py`, and `.github/workflows/broiler-office-*.yml`.
2. **Product catalog skew (`Mail` missing from modular installer; Linux flags stale):**
   - [`BroilerAppInfo.CreateDefaultSuite()`](../Broiler.Launcher/src/Broiler.Launcher.Core/Models/BroilerAppInfo.cs) registers only 4 apps (`Browser`, `Writer`, `Cell`, `Plate`) and **omits `Mail`**, whereas `CreateOfficeSuite()` includes `Mail`, `Writer`, `Cell`, `Plate` and excludes `Browser` by default (`BroilerIncludeBrowser=false`).
   - [`OfficeCatalog.ProductIds`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/OfficePackage.cs) lists `["browser", "writer", "cell", "plate", "boss"]`—**`mail` is absent** from `OfficeCatalog.ProductIds`, `OfficeCatalog.EntryPoint`, `OfficeCatalog.ProductSource`, `scripts/office_artifacts.py`, `scripts/office_desktop_demo.py`, and `eng/office-products*.json`.
   - `BroilerAppInfo.CreateDefaultSuite()` marks `Cell` with `SupportsLinux = false`, and [`eng/office-products-linux.json`](../eng/office-products-linux.json) omits `cell` and `plate`—even though both [`Broiler.Cells`](../Broiler.Cells/eng/publish-targets.mjs) and [`Broiler.Plate`](../Broiler.Plate/eng/publish-targets.mjs) now build and publish `linux-x64` targets.
3. **Standalone Linux Mail gap vs All-In-One:**
   - [`Broiler.Mail.Linux/Program.cs`](../Broiler.Mail/src/Broiler.Mail.Linux/Program.cs) is currently a no-op stub returning `0`, and [`Broiler.Mail/.github/workflows/publish.yml`](../Broiler.Mail/.github/workflows/publish.yml) publishes `win-x64`, `win-arm64`, and Android only.
   - However, [`OfficeLinuxHostRunner.cs`](../Broiler.Launcher/src/Broiler.Launcher.Linux/Office/OfficeLinuxHostRunner.cs) already implements `LinuxMailUiHost`, `RunMail`, and `OpenMail` on Linux X11/OpenGL.
4. **NativeAOT incompatibility for Browser (All-In-One vs Isolated Suite):**
   - [`Broiler.Browser/.github/workflows/release.yml`](../Broiler.Browser/.github/workflows/release.yml) documents that `Broiler.Browser` cannot start under NativeAOT because `Broiler.JS` relies on reflection (`JSObjectBuilder` throws `MethodAccessException`, `IL3053` warnings), so Browser ships as self-contained single-file (JIT + ReadyToRun) or framework-dependent.
   - Consequently, the NativeAOT All-In-One binary (`Broiler.Office.exe`) cannot bundle `Browser` in Preview 0, whereas the **isolated per-product suite layout** (`launcher/` + `products/<id>/` + `packages/*.zip`) can bundle and install all 5 products cleanly.
5. **Online package currently trapped behind Demo-only flags:**
   - The lightweight launcher-only online bootstrapper (`scripts/office_desktop_demo.py` + `BROILER_OFFICE_BOOTSTRAP_DEMO`) downloads products on demand, but only for 4 products (no `Mail`), only in unsigned `demo.N` builds, and only in user scope.
6. **.NET Foundation readiness gaps at root:**
   - `LICENSE` (Apache-2.0), `THIRD_PARTY_NOTICES.md`, `LICENSES/`, and CycloneDX SBOM generation (`SBOM.cdx.json`) exist, and `HUMAN_REVIEW.md` documents preview boundaries.
   - Standard foundation governance/community health files (`SECURITY.md`, `CONTRIBUTING.md`, `CODE_OF_CONDUCT.md`, `GOVERNANCE.md`) are **absent** at the repository root (`d:\Broiler`).

---

## 3. Target delivery architecture for Bluebird — Preview 0

Every **Bluebird — Preview 0** release must produce **two complementary distribution packages** from the exact same pinned, independently published product releases (zero source rebuild during suite assembly, preserving producer hashes):

### A. Offline Suite Package (`Broiler-Platform-Suite-Bluebird-Preview.0-<rid>.zip` / `.tar.gz`)
- **Contents:**
  - `suite-release.json` (+ detached signature / attestation) and `suite.lock.json`
  - `launcher/` — NativeAOT `Broiler.Launcher` executable + manifest
  - `products/` — extracted isolated closures for all 5 products (`browser`, `mail`, `writer`, `cell`, `plate`) so every product runs portably offline immediately
  - `packages/` — verbatim per-product archives (`Broiler.Browser-*`, `Broiler.Mail-*`, `Broiler.Writer-*`, `Broiler.Plate-*`, `Broiler.Cells-*`) for offline user/all-user installation via the Launcher
  - `licenses/`, `SBOM.cdx.json`, `BUILD-INFO.json`, `README.md`, and platform entry script (`Start-Broiler-Suite.cmd` / `start-broiler-suite.sh`)
- **Offline requirement:** Zero network access required to launch, install (user or machine scope), repair, or roll back any of the 5 products.

### B. Online Suite Package (`Broiler-Platform-Suite-Bluebird-Preview.0-<rid>-online.zip` / `.tar.gz`)
- **Contents:**
  - NativeAOT `Broiler.Launcher` executable (small footprint)
  - `suite-release.json` (+ signature/checksums) pinning the exact 5 Bluebird Preview 0 product releases, asset URLs, byte sizes, and SHA-256 digests
  - `README.txt` and `LICENSE`
- **Online requirement:** On first launch, all 5 products appear in the Launcher with **Download & install** / **Download & launch** actions (user scope by default, plus optional machine scope via UAC/polkit). Downloads stream with progress/cancellation, verify SHA-256 + manifest trust against the pinned Bluebird release assets, extract safely into managed install roots, and then transition seamlessly to **Launch** offline thereafter.

### C. Coordinated Product Releases (`Bluebird - Preview 0`)
Each of the 5 included product repositories must publish a coordinated release tagged/titled for **Bluebird — Preview 0** (with `component-release.json` and SHA-256 digests) before suite assembly:
1. `Broiler-Platform/Broiler.Browser` — `win-x64`, `linux-x64` (+ optional Android)
2. `Broiler-Platform/Broiler.Mail` — `win-x64` (+ `win-arm64`, Android; and `linux-x64` once `LinuxMailUiHost` is hosted in `Broiler.Mail.Linux`, or explicitly documented if Linux Mail is Preview 1)
3. `Broiler-Platform/Broiler.Writer` — `win-x64`, `linux-x64` (+ Android, WebAssembly)
4. `Broiler-Platform/Broiler.Plate` — `win-x64`, `linux-x64` (+ WebAssembly)
5. `Broiler-Platform/Broiler.Cells` — `win-x64`, `linux-x64` (+ Android, WebAssembly)
6. `Broiler-Platform/Broiler` (`Broiler.Launcher`) — NativeAOT `win-x64`, `linux-x64` (+ optional WebAssembly launcher updated to reflect Bluebird)

---

## 4. Phased roadmap to Bluebird — Preview 0

### Phase B0 — Rebrand, Contracts, and Exclusion Guards *(Implemented — 2026-12-07)*
**Owner:** Launcher & Release Engineering  
**Objective:** Replace "Broiler Office" identity with **Broiler Platform Suite** across code, manifests, storage paths, CLI, and docs, while locking down the 5-product scope.

| ID | Work item | Status & details |
| :--- | :--- | :--- |
| **B0.1** | Freeze Bluebird naming, version & tag scheme | **Done.** Codename `Bluebird`, preview version `0.1.0-bluebird.0`, suite tag prefix `suite-v` (with legacy `office-v` compatibility), manifest `suite-release.json` (with `office-release.json` fallback), and `boss` separated into `OptionalProductIds` in [`OfficePackage.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/OfficePackage.cs). |
| **B0.2** | Rebrand Launcher UI, CLI, and storage paths | **Done.** Updated [`LauncherView.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/UI/LauncherView.cs), [`SettingsView.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/UI/SettingsView.cs), [`LauncherCliHandler.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/Cli/LauncherCliHandler.cs), [`LauncherWindow.cs`](../Broiler.Launcher/src/Broiler.Launcher.Windows/LauncherWindow.cs), [`LinuxLauncherRunner.cs`](../Broiler.Launcher/src/Broiler.Launcher.Linux/LinuxLauncherRunner.cs), [`WebLauncherView.cs`](../Broiler.Launcher/src/Broiler.Launcher.WebAssembly/WebLauncherView.cs), and [`InstallationInventory.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/InstallationInventory.cs) (`Broiler\Suite` install roots with legacy `Broiler\Office` discovery fallback; `--suite-*` CLI options alongside `--office-*` aliases). |
| **B0.3** | Unify 5-product catalog & enforce exclusions | **Done.** Added `BroilerAppId.Mail` (`mail`) to [`BroilerAppInfo.CreateDefaultSuite()`](../Broiler.Launcher/src/Broiler.Launcher.Core/Models/BroilerAppInfo.cs), `OfficeCatalog`, [`eng/suite-products.json`](../eng/suite-products.json), [`eng/suite-products-linux.json`](../eng/suite-products-linux.json), [`office_artifacts.py`](../scripts/office_artifacts.py), and [`office_desktop_demo.py`](../scripts/office_desktop_demo.py). Added automated C# and Python tests rejecting `fond`, `fonds`, and `code`. |
| **B0.4** | Reconcile `cell` vs `Broiler.Cells` and Linux platform support | **Done.** Reconciled title to `"Broiler Cells"` (preserving `cell` ID/settings compatibility), enabled `SupportsLinux = true` with `Broiler.Cells.Linux` and `Broiler.Plate.Linux` descriptors, and updated Linux product catalogs. |

**B0 exit gate:** `Broiler.Launcher.Tests` passes with all 5 products in the default suite, zero "Broiler Office" user-facing strings remain, and automated guard tests prove `Broiler.Fond` and `Broiler.Code` cannot be listed, packaged, or installed.

---

### Phase B1 — Product Readiness & Coordinated `Bluebird - Preview 0` Releases *(Local readiness implemented — 2026-12-07; remote tags/Linux CI pending dispatch)*
**Owner:** Each product repository maintainer (`Browser`, `Mail`, `Writer`, `Plate`, `Cells`)  
**Objective:** Ensure every included product publishes a reproducible, clean-runner **Bluebird — Preview 0** release with consistent metadata.

| ID | Work item | Details & exit criteria |
| :--- | :--- | :--- |
| **B1.1** | Standardize `component-release.json` across all 5 products | **Done (tooling & workflows).** Added `mail` and `win-arm64` support to [`eng/write-component-manifest.py`](../eng/write-component-manifest.py) and synced identically across all 5 product repos; updated `release-draft.sh` and `publish.yml`/`release.yml` in `Browser`, `Mail`, `Writer`, `Plate`, and `Cells` for deterministic ZIP timestamps, `component-release.json` + `SHA256SUMS.txt` emission, `create_draft`, and optional `release_label`; aligned `test_release_packaging.py` across all 5 repos. |
| **B1.2** | Resolve `Broiler.Mail` Linux standalone parity (or explicit platform policy) | **Done (explicit Preview 0 policy).** Standalone `Broiler.Mail.Linux` GUI hosting is explicitly deferred to Preview 1: [`BroilerAppInfo.CreateMailAppInfo()`](../Broiler.Launcher/src/Broiler.Launcher.Core/Models/BroilerAppInfo.cs) sets `SupportsLinux = false` (retaining Linux Mail inside All-In-One `CreateOfficeSuite()`), [`eng/suite-products-linux.json`](../eng/suite-products-linux.json) records `mail` under `unsupportedProducts`, [`LauncherView.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/UI/LauncherView.cs) disables install/launch on Linux with `"Windows only (Preview 0)"`, and [`office_artifacts.py`](../scripts/office_artifacts.py) / [`office_desktop_demo.py`](../scripts/office_desktop_demo.py) assemble Linux suites cleanly without `mail`. |
| **B1.3** | Verify `Broiler.Cells` & `Broiler.Plate` Linux x64 smoke tests | **Workflows wired; awaiting `ubuntu-24.04` runner.** Added headless (`--offscreen --duration-ms=300`) and `xvfb-run` (`--window --no-input --duration-ms=300`) startup smoke checks to `ci.yml` and `publish.yml` in `Broiler.Cells` and `Broiler.Plate`; local cross-platform build + `--offscreen` checks verified where run on Windows, while Linux NativeAOT + Xvfb execution requires `ubuntu-24.04` CI runners. |
| **B1.4** | Cut coordinated `Bluebird - Preview 0` product releases | **Pending remote dispatch.** Workflows now accept `release_label` (e.g., `"Bluebird - Preview 0"`) and emit standardized `component-release.json` manifests; pushing submodule changes, dispatching the 5 repo publish workflows, publishing non-draft prereleases, and pinning their assets into `suite.lock.json` remain remote GitHub steps. |

**B1 exit gate:** All 5 products have immutable, non-draft GitHub releases with verified SHA-256 digests and `component-release.json` provenance pinned in the root suite lockfile *(blocked locally on pushing remote repos & dispatching CI; all local contracts, workflows, and packaging tests pass)*.

---

### Phase B2 — Unified Offline & Online Packaging Pipeline *(Implemented — 2026-12-07; clean-runner GitHub CI awaiting dispatch)*
**Owner:** Suite Packaging & Launcher Engineering  
**Objective:** Deliver both the full **Offline Suite Package** and the lightweight **Online Launcher Package** for all 5 products from one reviewed lockfile.

| ID | Work item | Details & exit criteria |
| :--- | :--- | :--- |
| **B2.1** | Promote Online Downloader out of Demo-only gating | **Done.** Added `BroilerSuiteOnline` (`BROILER_SUITE_ONLINE`), `OfficeRelease.Online`, and `InstallAvailability.RequiresDownload`; decoupled [`OfficePackageDownloader.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/OfficePackageDownloader.cs), [`BundledOfficePackageSource`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/InstallationInventory.cs), [`ProductInstallationService.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/ProductInstallationService.cs), [`LauncherView.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/UI/LauncherView.cs), and [`OfficeInstallCli.cs`](../Broiler.Launcher/src/Broiler.Launcher.Core/Installation/OfficeInstallCli.cs) so signed Online manifests download & install in both user and machine scopes without demo gating. |
| **B2.2** | Build Offline 5-Product Suite Assembler (`win-x64` & `linux-x64`) | **Done.** Added [`scripts/build-suite.ps1`](../scripts/build-suite.ps1) and [`README-bluebird.md`](../Broiler.Launcher/packaging/README-bluebird.md), and updated [`scripts/office_artifacts.py`](../scripts/office_artifacts.py) to emit `Broiler-Platform-Suite-<version>-<rid>.zip` + `.tar.gz` with Linux `0o755` executable permissions, `suite-release.json`, `suite.lock.json`, `SBOM.cdx.json`, `BUILD-INFO.json`, and `licenses/`. |
| **B2.3** | Build Online Launcher-Only Packager (`win-x64` & `linux-x64`) | **Done.** Generalized [`scripts/office_desktop_demo.py`](../scripts/office_desktop_demo.py) (`--mode suite`) to emit `Broiler-Platform-Suite-<version>-<rid>-online.zip` + `.tar.gz`, `suite-release.json` (`online: true`, `demo: false`, `codename: "Bluebird"`), `README.txt`, `LICENSE`, and `SHA256SUMS.txt`. |
| **B2.4** | Clean-runner end-to-end verification (Offline & Online) | **Harness & workflow ready; awaiting clean CI runner.** Added [`scripts/smoke-test-suite.ps1`](../scripts/smoke-test-suite.ps1) and [`.github/workflows/broiler-suite-release.yml`](../.github/workflows/broiler-suite-release.yml) covering `windows-latest` and `ubuntu-24.04` Offline & Online verification; live clean-runner execution awaits Phase B1 remote component releases & workflow dispatch. |
| **B2.5** | Update Launcher UI layout for 5+ cards & WebAssembly picker | **Done.** Added explicit unit coverage in [`LauncherViewTests.cs`](../Broiler.Launcher/tests/Broiler.Launcher.Tests/LauncherViewTests.cs) verifying non-overlapping 2-column 5-card grid geometry at `640×480` and `1280×960`, and updated [`WebLauncherView.cs`](../Broiler.Launcher/src/Broiler.Launcher.WebAssembly/WebLauncherView.cs) to display `"Available in Desktop Suite"` state accurately for Browser and Mail. |

**B2 exit gate:** All Offline and Online packaging contracts, Launcher 5-card layout checks, and production Online downloader suites pass locally; live clean-runner `windows-latest` + `ubuntu-24.04` end-to-end download/launch verification runs once Phase B1 product releases are published.

---

### Phase B3 — .NET Foundation Project Application Readiness (Preview 0 Milestone Gate) *(Local prerequisites & packet prepared — 2026-12-07; manual human review, release publish & submission owned by maintainer)*
**Owner:** Project Maintainers & Governance  
**Objective:** Satisfy every legal, governance, security, provenance, and transparency prerequisite required to submit the **Broiler Platform Suite** application to the **.NET Foundation** upon releasing **Bluebird — Preview 0**.

| ID | Work item | Details & exit criteria |
| :--- | :--- | :--- |
| **B3.1** | Standardize licensing & third-party attribution across all 5 products | **Done.** Added missing Apache-2.0 [`LICENSE`](../Broiler.Cells/LICENSE) / [`LICENSE`](../Broiler.Launcher/LICENSE) files (`Browser`, `Mail`, `Writer`, `Plate`, `Cells`, `Launcher`, and root all carry Apache-2.0), updated [`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md), added [`scripts/audit_licensing.py`](../scripts/audit_licensing.py), and generated CycloneDX 1.6 [`SBOM.cdx.json`](../SBOM.cdx.json) covering 112 audited components with zero copyleft/unclassified runtime dependencies. |
| **B3.2** | Add root community & governance documents | **Done.** Committed [`CODE_OF_CONDUCT.md`](../CODE_OF_CONDUCT.md), [`CONTRIBUTING.md`](../CONTRIBUTING.md), [`SECURITY.md`](../SECURITY.md), and [`GOVERNANCE.md`](../GOVERNANCE.md) at the repository root. |
| **B3.3** | Reconcile `HUMAN_REVIEW.md` and AI-assistance / security disclosures | **Done (summary & disclosure only; manual review intentionally left to maintainers).** Published [`docs/bluebird-preview-0-security-boundaries.md`](bluebird-preview-0-security-boundaries.md) documenting `Broiler.JS` non-sandbox boundary, `Broiler.Mail` HTML isolation status, excluded `Broiler.Fond` / `Broiler.Code`, and exact verbatim `PENDING` / conditional human-review ledger state without altering or signing off any `HUMAN_REVIEW.md` or HAIRS annotations. |
| **B3.4** | Production release signing & GitHub provenance attestations | **Done (Preview 0 provenance/attestations; production Authenticode deferred to Preview 1).** Added `actions/attest-build-provenance@v2` (`id-token: write`, `attestations: write`), `SHA256SUMS.txt`, and CycloneDX SBOM checks to [`.github/workflows/broiler-suite-release.yml`](../.github/workflows/broiler-suite-release.yml), with unsigned Preview 0 verification rules documented in [`SECURITY.md`](../SECURITY.md). |
| **B3.5** | Publish unpromoted **Bluebird — Preview 0** release & .NET Foundation dossier | **Local packet prepared (`docs/dotnet-foundation-application.md`); release publish & submission left to maintainer.** Authored copy-ready [`docs/dotnet-foundation-application.md`](dotnet-foundation-application.md) with `[USER INPUT]` placeholders; maintainer handles publishing the unpromoted GitHub release (`suite-v0.1.0-bluebird.0`), any desired manual `HUMAN_REVIEW.md` reviews, and submitting the `.NET Foundation` application. |

**Preview 0 Exit Gate:**
- All .NET Foundation prerequisite files ([`LICENSE`](../LICENSE), [`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md), [`CODE_OF_CONDUCT.md`](../CODE_OF_CONDUCT.md), [`CONTRIBUTING.md`](../CONTRIBUTING.md), [`SECURITY.md`](../SECURITY.md), [`GOVERNANCE.md`](../GOVERNANCE.md), [`SBOM.cdx.json`](../SBOM.cdx.json)) and [`docs/dotnet-foundation-application.md`](dotnet-foundation-application.md) are committed on disk and pass automated auditing (`scripts/audit_licensing.py`).
- Remaining manual maintainer actions before submission: optional manual code reviews (`HUMAN_REVIEW.md`), dispatching remote **Bluebird — Preview 0** unpromoted releases (`suite-v0.1.0-bluebird.0`), and submitting the `.NET Foundation` application directly.

---

## 5. Phase B4 — Roadmap to Bluebird — Preview 1 (More Performant JavaScript Engine & Promotion)

**Preview 1** is the **first promoted public release** of the Broiler Platform Suite. Its defining engineering milestone is delivering **a demonstrably more performant JavaScript engine** for `Broiler.Browser` (and HTML/scripting consumers), building on the two complementary JavaScript tracks already underway in the repository.

### Track A — `Broiler.JS` Modernization & Throughput/Latency Gains
*(Authoritative plan: [`Broiler.JS/docs/roadmap/Modernization.md`](../Broiler.JS/docs/roadmap/Modernization.md); current measurements: [`Broiler.JS/docs/roadmap/Roadmap.status.md`](../Broiler.JS/docs/roadmap/Roadmap.status.md))*

Current baselines in `Roadmap.status.md` highlight where `Broiler.JS` loses most heavily against V8 and Jint: front-end/compile-latency workloads (`MandreelLatency` 54.3× slower than Jint, `CodeLoad` 37.8×, `zlib` 12.0×) and dynamic property/loop workloads (`DeltaBlue` ~400–460× vs V8).

1. **MOD-M1 Reproducible Benchmark Baseline:** Establish paired same-machine ABBA benchmarks covering both Octane and real-world/modern browser JS workloads (cold compile, warm execution, allocation, RSS, GC pause).
2. **MOD-M8-1 Complete Lazy Function-Body Deferral (Phase 1):** Suppress eager expression-tree build for deferred inner functions (building on the landed `0105`/`0106` re-entry verification) to cut script load/compile time and startup memory on large web pages.
3. **MOD-M8-2 / M8-3 / M8-6 Call-Envelope, RegExp & Polymorphic Cache Optimization:** Address fixed call-envelope overhead, RegExp match/result allocations, and inline-cache coverage without regressing test262 conformance.
4. **MOD-M5 / M6 / M7A Concurrency & Workers:** Complete optimizer-state isolation (`MOD-M6`) and validated isolated Worker agents (`MOD-M7A`) so multi-script pages and Workers scale safely without cross-realm feedback corruption.

### Track B — `Broiler.VM` JavaScript Profile Page Execution & NativeAOT Browser Path
*(Authoritative plans: [`Broiler.VM/docs/roadmap.md`](../Broiler.VM/docs/roadmap.md), [`Broiler.Browser/docs/vm-javascript-profile.md`](../Broiler.Browser/docs/vm-javascript-profile.md))*

Today, `Broiler.Browser` under `Release-VM` still delegates `ExecuteInteractive` (all real page loads) to `Broiler.JS` because `IDomBridgeRuntime.Attach` requires a concrete `Broiler.JS.JSContext` and `InteractiveSession` internals block `Broiler.HtmlBridge.Scripting.Vm`.

1. **Close JSEAL `IJsRealm` Attachment Seam:** Migrate `IDomBridgeRuntime.Attach` in `Broiler.HtmlBridge.Dom` off `JSContext` onto engine-neutral `IJsRealm` (`eng/jseal-budget.json`) and expose `InteractiveSession` creation to `Broiler.HtmlBridge.Scripting.Vm` so **real browser pages execute on `Broiler.VM`**.
2. **Profile-Led JS Execution Speed (`Broiler.VM` JavaScript Profile + `VM-7`):** Validate the `Broiler.VM` bytecode/native-code execution path on browser workloads and paired benchmarks against `Broiler.JS`.
3. **Unlock NativeAOT for `Broiler.Browser` (optional/stretch for Preview 1):** Once `Broiler.Browser` can ship without `Broiler.JS`'s `System.Reflection.Emit` / `JSObjectBuilder` reflection dependency, `Broiler.Browser` becomes NativeAOT-compatible—reducing Browser binary size and optionally allowing an All-In-One native suite binary that finally includes all 5 products.

### Promotion & Polish Gates for Preview 1
- **Measured JS Speedup Gate:** Paired `MOD-M1` benchmark bundle demonstrates statistically significant improvements on cold script load, real-world web-page render latency, and throughput without conformance regressions (pinned `test262`, `WPT`, `privacy-test-pages`, and `real-world-render-tests` baselines).
- **Production Code Signing & Key Rotation:** Windows Authenticode / manifest release signing enabled for Offline, Online, and per-product update feeds.
- **Public Promotion Readiness:** Update [`broiler-platform.github.io`](../broiler-platform.github.io/) landing pages, download links (`downloads.json`), release notes, and documentation from "Broiler Office" to **Broiler Platform Suite — Bluebird — Preview 1**, then publish and announce publicly.

---

## 6. High-level sequencing summary

```mermaid
flowchart LR
    B0["B0: Rebrand to Broiler Platform Suite\n& 5-product catalog + exclusions"]
    B1["B1: Coordinated Bluebird Preview 0\nproduct releases (Browser, Mail, Writer, Plate, Cells)"]
    B2["B2: Unified Offline & Online\nLauncher packaging + clean smoke tests"]
    B3["B3: .NET Foundation readiness\n(governance, SBOM, licensing, dossier)"]
    P0(["Release Bluebird Preview 0\n(unpromoted) + .NET Foundation submission"])
    B4A["B4 Track A: Broiler.JS MOD-M1/M8/M5-M7\nperformance & latency improvements"]
    B4B["B4 Track B: Broiler.VM JSEAL Attach\n& native page execution"]
    P1(["Release & Promote Bluebird Preview 1\n(faster JS engine + signed public suite)"])

    B0 --> B2
    B1 --> B2
    B2 --> B3
    B3 --> P0
    P0 --> B4A
    P0 --> B4B
    B4A --> P1
    B4B --> P1
```
