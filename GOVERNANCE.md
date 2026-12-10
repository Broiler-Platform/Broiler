# Project Governance

**Broiler Platform Suite** (**Bluebird** series) is an open-source, Apache-2.0
project maintained under the `Broiler-Platform` GitHub organization. This
document defines how the project is organized and governed in preparation for
**.NET Foundation** stewardship.

## Scope & Repository Topology

The suite combines an integration root with modular, independently built
product and library repositories:

| Layer | Repositories | Role |
| :--- | :--- | :--- |
| **Suite Integration & Launcher** | `Broiler-Platform/Broiler` (`Broiler.Launcher/`) | NativeAOT Launcher, release lockfiles, Offline & Online assemblers, cross-product integration tests |
| **Shipped Bluebird Products** | `Broiler.Browser`, `Broiler.Mail`, `Broiler.Writer`, `Broiler.Plate`, `Broiler.Cells` | Independent desktop/mobile/web applications publishing immutable versioned component releases |
| **Core Platform Libraries** | `Broiler.DOM`, `Broiler.CSS`, `Broiler.Layout`, `Broiler.Graphics`, `Broiler.HTML`, `Broiler.JS`, `Broiler.VM`, `Broiler.UI`, `Broiler.Documents`, `Broiler.Data`, `Broiler.Hosting`, `Broiler.Input`, `Broiler.Media`, `Broiler.Net`, `Broiler.Unicode` | Managed .NET libraries distributed via source/NuGet under Apache-2.0 |
| **Excluded Experimental Work** | `Broiler.Fond`, `Broiler.Code` | Excluded from Bluebird suite releases and Launcher scope until independently matured |

## Community Roles

- **Users & Testers:** Anyone running Preview builds, reporting issues, or
  validating compatibility across Windows, Linux, Android, and WebAssembly.
- **Contributors:** Community members submitting documentation improvements,
  bug fixes, conformance tests, or feature pull requests under
  [CONTRIBUTING.md](CONTRIBUTING.md) and [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md).
- **Maintainers:** Contributors with merge and release-review permissions on one
  or more `Broiler-Platform` repositories, responsible for code review, CI
  integrity, security response, and adherence to attribution and review rules.

## Decision-Making Process

1. **Routine engineering & bug fixes:** Decided by maintainer review on pull
   requests in the relevant product or library repository, gated by CI and
   regression suites.
2. **Cross-cutting architectural changes, security boundaries, or release locks:**
   Proposed as tracked design/roadmap documents in `docs/` (`docs/decisions/` or
   roadmap PRs) and reviewed before updating suite lockfiles or shipping
   breaking changes.
3. **Suite integration releases (`suite-v*`):** Use an artifact-first model. Product
   maintainers publish immutable product releases (`component-release.json` +
   SHA-256); suite maintainers review and pin exact asset digests rather than
   rebuilding unreviewed product source during suite assembly.

## AI-Assisted Code & Human Review Governance

- Per [HUMAN_REVIEW.md](HUMAN_REVIEW.md) and [CONTRIBUTING.md](CONTRIBUTING.md),
  human sign-off records (`HUMAN_REVIEW.md` / HAIRS annotations) may only be
  attested by a human reviewer.
- Neither automated CI workflows nor AI assistants may claim completed human
  review status.

## Release Milestones & .NET Foundation Onboarding

- **Bluebird — Preview 0 (Unpromoted):** Establishes clean governance files,
  verified OSI-compatible licensing (`SBOM.cdx.json`), reproducible Offline &
  Online packaging, and honest Preview 0 security documentation as prerequisites
  for submitting the project application to the **.NET Foundation**.
- **Bluebird — Preview 1 (Promoted):** Follows Preview 0 with measured
  JavaScript engine performance improvements (`Broiler.JS` / `Broiler.VM`),
  addressed preview feedback, and production code signing.
- **Foundation Transition:** Upon acceptance by the .NET Foundation, copyright,
  CLA/DCO tooling, trademark/domain stewardship (`broiler-platform`), and security
  contacts will transition according to `.NET Foundation` onboarding policies.
