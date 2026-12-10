# Contributing to Broiler Platform Suite

Thank you for your interest in contributing to **Broiler Platform Suite**
(**Bluebird** series and underlying managed .NET browser, document, UI, graphics,
and runtime libraries).

## Licensing & Contribution Terms

- All first-party contributions to **Broiler** and its product repositories are
  licensed under the [Apache License 2.0](LICENSE) unless otherwise noted.
- By submitting a pull request, you agree that your contribution is offered
  under the repository's Apache-2.0 license (inbound = outbound), including the
  attribution rules in [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
- Inherited third-party files keep their original license headers and notices
  (see [`LICENSES/`](LICENSES/) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md)).

## Repository Topology

Changes target either an independent product/library repository or the suite
integration root:

- **Suite integration & Launcher:** `Broiler` root (`Broiler.Launcher/`,
  `scripts/`, `eng/`, `docs/`)
- **Shipped Bluebird Preview 0 products:**
  - `Broiler-Platform/Broiler.Browser` (`browser`)
  - `Broiler-Platform/Broiler.Mail` (`mail`)
  - `Broiler-Platform/Broiler.Writer` (`writer`)
  - `Broiler-Platform/Broiler.Plate` (`plate`)
  - `Broiler-Platform/Broiler.Cells` (`cell`)
- **Excluded experimental repositories (out of Bluebird scope):** `Broiler.Fond`
  and `Broiler.Code` must not be added to suite catalogs, manifests, or
  distribution archives.

## AI-Assisted Development & Human Review Policy

Substantial parts of this codebase were authored with AI assistance. To keep
engineering assurance transparent:

1. AI coding tools **must not** mark any `HUMAN_REVIEW.md` entry, `Hairs-Human`,
   or `Broiler-Human` annotation as reviewed or approved.
2. Changes to security-sensitive code or behavior should clearly describe test
   evidence and security boundaries in the PR description.
3. See [HUMAN_REVIEW.md](HUMAN_REVIEW.md) and
   [docs/bluebird-preview-0-security-boundaries.md](docs/bluebird-preview-0-security-boundaries.md)
   for component review status and trust boundaries.

## Local Build & Verification

Requires `.NET 10 SDK` and `Python 3.11+` (`Node.js 24+` for version resolver
tests in product repos):

```powershell
# Build and test Broiler Platform Suite Launcher
dotnet build Broiler.Launcher/Broiler.Launcher.slnx -c Release
dotnet test Broiler.Launcher/tests/Broiler.Launcher.Tests/Broiler.Launcher.Tests.csproj -c Release-Windows
dotnet test Broiler.Launcher/tests/Broiler.Launcher.Tests/Broiler.Launcher.Tests.csproj -c Release-Linux

# Verify suite packaging, licensing, and SBOM contracts
python -m unittest discover -s scripts/tests -p "test_office*.py" -v
python scripts/audit_licensing.py
powershell -ExecutionPolicy Bypass -File scripts/tests/office-package.tests.ps1
```

Before opening a pull request:

- Preserve existing unrelated comments and docstrings.
- Do not bypass checksum, signature, or `EXCLUDED_PRODUCTS` (`fond`, `code`) checks.
- Run the relevant product tests as well as the Launcher/packaging checks above.
