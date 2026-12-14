# .NET Foundation Project Application Dossier — Broiler Platform Suite

> **Prepared for manual maintainer review & submission.** No external
> application has been submitted automatically; maintainers review, fill the
> contact/release URL fields marked `[USER INPUT]`, and submit directly to the
> `.NET Foundation`.

---

## 1. Project Summary

- **Project Name:** Broiler Platform Suite (**Bluebird — Preview 0**)
- **Primary Organization / Repository:** `https://github.com/Broiler-Platform/Broiler`
- **Website:** `https://broiler-platform.github.io/`
- **License:** [Apache License 2.0](file:///D:/Broiler/LICENSE)
- **Primary Language / Runtime:** C# 14 / .NET 10 (including NativeAOT desktop heads, Android/ARM64, and WebAssembly)
- **Maintainer Contact (Primary Applicant):** `[USER INPUT: Name, GitHub handle, contact email]`

### Elevator Pitch & Mission

**Broiler Platform Suite** is a pure-managed .NET desktop, mobile, and
WebAssembly application suite and web rendering/scripting engine stack
comprising:

1. **Broiler Browser** (`Broiler-Platform/Broiler.Browser`) — Managed HTML/CSS/DOM/JS browser (`Win-x64`, `Linux-x64`, `Android`).
2. **Broiler Mail** (`Broiler-Platform/Broiler.Mail`) — IMAP/SMTP desktop & Android email client (`Win-x64`, `Win-arm64`, `Android`; standalone `Linux-x64` deferred to Preview 1).
3. **Broiler Writer** (`Broiler-Platform/Broiler.Writer`) — Word processor with rich text, pagination, and DOCX/ODT/RTF/Markdown/PDF codecs (`Win-x64`, `Linux-x64`, `Android`, `WebAssembly`).
4. **Broiler Plate** (`Broiler-Platform/Broiler.Plate`) — Hardware-accelerated document & image viewer (`Win-x64`, `Linux-x64`, `WebAssembly`).
5. **Broiler Cells** (`Broiler-Platform/Broiler.Cells`) — Grid-based spreadsheet editor with CSV/XLSX/ODS support (`Win-x64`, `Linux-x64`, `Android`, `WebAssembly`).
6. **Broiler Launcher** (`Broiler-Platform/Broiler` / `Broiler.Launcher/`) — Unified NativeAOT Launcher supporting both self-contained **Offline** bundles and lightweight **Online** on-demand installers.

Experimental repositories (`Broiler.Fond` and `Broiler.Code`) are **explicitly
excluded** from Bluebird releases, catalogs, and `.NET Foundation` Preview 0 scope.

---

## 2. Repository & Product Topology

- **Integration Root:** `Broiler-Platform/Broiler`
- **Shipped Application Repositories:**
  - `Broiler-Platform/Broiler.Browser`
  - `Broiler-Platform/Broiler.Mail`
  - `Broiler-Platform/Broiler.Writer`
  - `Broiler-Platform/Broiler.Plate`
  - `Broiler-Platform/Broiler.Cells`
- **Bluebird — Preview 0 Release Tag (Unpromoted):** `[USER INPUT: URL to published suite-v0.1.0-bluebird.0 prerelease after running CI dispatch]`
- **Artifact Distribution Architecture:**
  - **Offline Package (`Broiler-Platform-Suite-0.1.0-bluebird.0-<rid>.zip` / `.tar.gz`):** Launcher, portable `products/`, verbatim installer `packages/`, `suite-release.json`, `suite.lock.json`, `SBOM.cdx.json`, and `licenses/`.
  - **Online Package (`Broiler-Platform-Suite-0.1.0-bluebird.0-<rid>-online.zip` / `.tar.gz`):** Small NativeAOT Launcher + pinned `suite-release.json` verifying and downloading per-product GitHub release assets via SHA-256 + metadata checks.

---

## 3. .NET Foundation Prerequisites Checklist

All core governance, licensing, attribution, and security files are committed at
the repository root:

| Requirement | Repository Artifact | Verification |
| :--- | :--- | :--- |
| **OSI-Approved License** | [`LICENSE`](../LICENSE) (Apache-2.0) + per-repo `LICENSE` files (`Browser`, `Mail`, `Writer`, `Plate`, `Cells`, `Launcher`) | Verified by `scripts/audit_licensing.py` |
| **Third-Party Attribution** | [`THIRD_PARTY_NOTICES.md`](../THIRD_PARTY_NOTICES.md) + [`LICENSES/HTML-Renderer-BSD-3-Clause.txt`](../LICENSES/HTML-Renderer-BSD-3-Clause.txt) | Retains HTML Renderer (BSD-3), Yantra JS (Apache-2.0), Unicode Terms of Use, Jint (BSD-2), ECMA-262, Microsoft MIT packages |
| **CycloneDX SBOM Audit** | [`SBOM.cdx.json`](../SBOM.cdx.json) (CycloneDX 1.6, 112 audited components; zero unapproved or copyleft runtime deps) | Automated `audit_licensing.py` & `test_office_artifacts.py` |
| **Code of Conduct** | [`CODE_OF_CONDUCT.md`](../CODE_OF_CONDUCT.md) | Adapted from Contributor Covenant v2.1 / .NET Foundation CoC standards |
| **Contributing Guide** | [`CONTRIBUTING.md`](../CONTRIBUTING.md) | Covers Apache-2.0 inbound=outbound, submodule topology, AI transparency, local verification |
| **Security & Disclosure Policy** | [`SECURITY.md`](../SECURITY.md) & [`docs/bluebird-preview-0-security-boundaries.md`](bluebird-preview-0-security-boundaries.md) | Private GitHub Security Advisory workflow + Preview 0 boundaries |
| **Project Governance** | [`GOVERNANCE.md`](../GOVERNANCE.md) | Maintainer decision model, artifact-first release process, .NET Foundation onboarding plan |
| **Build Provenance & Checksums** | [Preview 0 integrity policy](bluebird-preview-0-security-boundaries.md#3-artifact-integrity--unsigned-preview-0-policy) | The former Bluebird workflow defined suite checksums and GitHub Actions provenance. Production Authenticode was deferred to Preview 1. |

---

## 4. Security & AI-Assistance Transparency Summary

- Substantive portions of the codebase were written with AI assistance.
- All human review ledgers ([`HUMAN_REVIEW.md`](../HUMAN_REVIEW.md) and per-product
  `HUMAN_REVIEW.md` / HAIRS records) remain **transparently `PENDING` / scoped**
  where a human reviewer has not yet completed unit-by-unit manual review.
  Maintainers have intentionally prevented automated/AI tooling from marking
  human reviews complete.
- Known runtime trust boundaries for **Bluebird — Preview 0** are explicitly
  disclosed in [SECURITY.md](../SECURITY.md) and
  [`docs/bluebird-preview-0-security-boundaries.md`](bluebird-preview-0-security-boundaries.md):
  - `Broiler.JS` is **not a security sandbox**.
  - `Broiler.Mail` Windows HTML preview is not yet OS-process isolated.
  - Complex native/managed parsers require controlled inputs or external isolation.

---

## 5. Multi-Milestone Roadmap (Preview 0 → Preview 1)

1. **Bluebird — Preview 0 (Current Unpromoted Milestone):**
   - Deliverables: Unpromoted GitHub release artifacts for Browser, Mail, Writer, Plate, and Cells (Offline + Online), `.NET Foundation` governance & SBOM packet.
2. **Bluebird — Preview 1 (First Promoted Public Release):**
   - Engineering Milestone: **More performant JavaScript engine** ([`docs/broiler-platform-suite-roadmap.md`](broiler-platform-suite-roadmap.md#5-phase-b4--roadmap-to-bluebird--preview-1-more-performant-javascript-engine--promotion)):
     - **Track A (`Broiler.JS`):** `MOD-M1` benchmark suite, lazy inner-function deferral (`MOD-M8-1`), call-envelope / RegExp / inline-cache optimization, and `MOD-M5`/`M6`/`M7A` Worker isolation.
     - **Track B (`Broiler.VM`):** Close JSEAL `IJsRealm` / `IDomBridgeRuntime.Attach` seam for NativeAOT-compatible interactive browser execution on `Broiler.VM`.
   - Polish & Security Gates: Windows/Linux production signing, Browser/Mail isolation hardening, Linux standalone `Broiler.Mail`, and public launch on `broiler-platform.github.io`.

---

## 6. Manual Next Steps Before Submitting

1. Complete any desired maintainer human reviews in `HUMAN_REVIEW.md` / product HAIRS records (`[USER ACTION]`).
2. Push product & root commits and run GitHub release workflows to publish the unpromoted **Bluebird — Preview 0** (`suite-v0.1.0-bluebird.0`) release (`[USER ACTION]`).
3. Fill in `[USER INPUT]` maintainer contact and release URLs above, then submit the application directly to the **.NET Foundation** (`[USER ACTION]`).
