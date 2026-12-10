# Feature Card: `<Component or App Name>`

> **Template usage:** Copy this file as `FEATURE_CARD.md` into the root directory of a
> Broiler component or application and replace the `<...>` placeholders. Keep facts
> grounded in the component/app checkout (avoid claiming unverified conformance,
> production readiness, or human-review approval). Remove this note block in filled-in cards.

## Identity

| Field | Value |
|---|---|
| **Name** | `<Broiler.Example>` |
| **Kind** | `<Component \| Application \| Host / Tooling>` |
| **Status** | `<Planned \| Experimental \| First Preview \| Legacy>` |
| **Location** | `<Repo-relative path or submodule URL>` |
| **Targets / Platforms** | `<e.g., net10.0; Windows (Direct2D), Linux (X11), Android (API 24–36), WebAssembly>` |
| **Entry Points / Assemblies** | `<Primary assemblies, executables, or platform heads>` |
| **Key References** | `<README.md, HUMAN_REVIEW.md, docs/roadmap.md>` |

---

## Short Brief

> *Use for catalog listings, overview tables, and quick orientation (1–3 sentences).*

`<One-line tagline: what it is in a single sentence.>`

`<1–2 additional sentences stating its core responsibility, primary users or consumers, and place in the Broiler stack.>`

---

## Medium Brief

> *Use for architecture summaries, onboarding, and release/product cards (~150–250 words).*

`<Paragraph 1: Purpose, scope, and how it fits into Broiler (what it owns vs. what it delegates to other components).>`

`<Paragraph 2: Key capabilities, supported platforms/formats/standards, and current maturity or preview caveats.>`

### Highlights

- **Primary capabilities:** `<3–5 concise bullet items or comma-separated highlights>`
- **Consumers / Audience:** `<End users, host apps, or downstream Broiler components>`
- **Key boundaries:** `<Notable non-goals, platform limits, or security/preview notes>`

---

## Full Brief

> *Use as the complete reference summary for the component or application.*

### 1. Overview & Architecture

`<Detailed description of the internal structure: core libraries vs. platform heads, main subsystems/namespaces, and ownership boundaries with neighboring Broiler repositories.>`

### 2. Feature Inventory

| Area / Feature | Status | Details & Notes |
|---|---|---|
| `<Feature or subsystem A>` | `<Implemented \| Partial \| Planned \| Out of Scope>` | `<What works, constraints, or tracking reference>` |
| `<Feature or subsystem B>` | `<Implemented \| Partial \| Planned \| Out of Scope>` | `<What works, constraints, or tracking reference>` |

### 3. Surfaces, Formats & Integrations

- **Public API / Entry points:** `<Key types/interfaces for components, or UI workflows / CLI commands / endpoints for apps>`
- **Supported formats / standards:** `<e.g., HTML, CSS, DOCX/RTF/ODT/PDF, PNG/JPEG/BMP, ECMA-262, or N/A>`
- **Platform integration:** `<OS hosts, rendering backends, clipboard/file pickers, native interop, or N/A>`

### 4. Dependencies & Ecosystem

- **Depends on:** `<Upstream Broiler components/packages and notable third-party/system dependencies (or "Dependency-free")>`
- **Consumed by:** `<Downstream Broiler applications, tools, or libraries>`

### 5. Security, Quality & Review Posture

- **Trust & safety boundary:** `<Untrusted-input handling, sandboxing/isolation assumptions, resource limits>`
- **Verification & test suites:** `<Unit tests, WPT, test262, Playwright/smoke tests, or visual comparison harnesses>`
- **Human review & licensing:** `<Current HUMAN_REVIEW.md status (e.g., PENDING / Approved with conditions) and license (e.g., Apache-2.0 / BSD-3-Clause)>`

### 6. Build, Run & Test

```bash
# Build
<dotnet build ...>

# Run (applications/tools, or omit for libraries)
<dotnet run ...>

# Test
<dotnet test ...>
```
