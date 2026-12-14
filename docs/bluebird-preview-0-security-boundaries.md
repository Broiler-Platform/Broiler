# Bluebird — Preview 0: Security Boundaries & Human Review Reconciliation

> **Important notice:** This document summarizes existing security boundaries and
> current `HUMAN_REVIEW.md` ledger state for transparency during **Bluebird —
> Preview 0** evaluation and `.NET Foundation` review. **It is NOT a human
> code-review approval and does not replace or modify any `HUMAN_REVIEW.md` or
> HAIRS record.**

## 1. AI-Assisted Authoring Transparency

Substantial parts of the **Broiler Platform Suite** and its underlying browser,
document, mail, UI, graphics, and JavaScript engine libraries were developed
with AI assistance. Across every repository:

- Human-review attestation files (`HUMAN_REVIEW.md`) and inline HAIRS/Broiler
  assurance headers explicitly require a named human reviewer, reviewed commit
  or declaration fingerprint, and explicit decision.
- As of **Bluebird — Preview 0** preparation, these review ledgers remain
  **`PENDING`** or partially condition-scoped (`Broiler.Mail`: 0/3250 units
  human-reviewed; `Broiler.Plate`: 0/253 units human-reviewed; `Broiler.Browser`:
  `PENDING` at repository level; root `HUMAN_REVIEW.md`: no root-level human
  approval recorded; subcomponents carry first-preview conditions or `PENDING`
  markers).
- Automated CI checks, test suites, and SBOM/licensing audits establish
  functional regression behavior and dependency hygiene, **not** completed
  manual security sign-off.

## 2. Explicit Runtime Trust Boundaries

| Boundary | Preview 0 Status | Required User / Embedder Precaution |
| :--- | :--- | :--- |
| **`Broiler.JS` Execution** | **Not a security sandbox.** Embedded JavaScript execution can interact with registered host bindings/CLR surfaces. | Open trusted or controlled web pages only; isolate untrusted pages externally via OS VM/container boundaries. |
| **`Broiler.Mail` HTML Preview** | **No OS process containment yet** (`Broiler.Mail/docs/html-renderer-security.md`). Current inline HTML preview executes in-process with plain-text toggle & policy checks. | Treat HTML mail preview as an unisolated preview path; disable or isolate untrusted remote HTML payloads in sensitive environments. |
| **HTML / CSS / DOM / Codec Parsers** | `Broiler.HTML`, `Broiler.CSS`, `Broiler.DOM`, `Broiler.Documents`, and managed image decoders parse complex untrusted inputs (`Broiler.Graphics` uses Windows native Direct2D/DXGI interop). | Evaluate untrusted files and pages inside disposable/unprivileged environments; bounds and fuzz/review hardening continue ahead of Preview 1. |
| **Excluded Experimental Products** | **`Broiler.Fond` (FinTS banking)** and **`Broiler.Code` (C# IDE)** are explicitly **excluded** from Bluebird manifests, Launcher views, and Offline/Online bundles. | Automated guard tests reject `fond`, `fonds`, and `code` IDs across C#, Python, and PowerShell packaging tools. |
| **Standalone Linux Mail** | Deferred to **Preview 1** (`mail` marked unsupported on standalone `linux-x64` in Preview 0). | Linux Desktop Suite ships `Browser`, `Writer`, `Plate`, and `Cells`; Windows Desktop Suite ships all 5 products. |

## 3. Artifact Integrity & Unsigned Preview 0 Policy

- **Signing Status:** Preview 0 desktop binaries and suite archives are
  **unsigned** (production Windows Authenticode and PGP/key-rotated manifest
  signing are targeted for Preview 1).
- **Integrity Verification Provided in Preview 0:**
  - Immutable release tag/commit/asset pins in product `component-release.json`
    and suite `suite-release.json` / `suite.lock.json`
  - Whole-archive `SHA256SUMS.txt` verification inside Installer and Assembler
  - CycloneDX 1.6 `SBOM.cdx.json` dependency & license inventory
  - GitHub Actions OIDC build provenance attestations (`actions/attest-build-provenance`)
    wired in `.github/workflows/broiler-suite-release.yml`
