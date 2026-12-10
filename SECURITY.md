# Security Policy

## Supported Versions

**Broiler Platform Suite** is currently in early preview development:

| Version / Series | Support Status | Notes |
| :--- | :--- | :--- |
| **Bluebird — Preview 0** (`0.1.0-bluebird.0`, prerelease) | Best-effort preview security fixes | Unpromoted evaluation release aligned with .NET Foundation application readiness |
| `main` (root & shipped product repos) | Active development | Security fixes land on `main` and coordinate into the next suite tag |
| `office-v*-demo.*` & experimental `Broiler.Fond` / `Broiler.Code` | Unsupported | Superseded / excluded experimental prototypes |

## Preview 0 Security Boundaries (Important)

Preview 0 is **not** security-hardened for hostile/untrusted inputs. Please
review these documented boundaries (also detailed in
[docs/bluebird-preview-0-security-boundaries.md](docs/bluebird-preview-0-security-boundaries.md)
and [HUMAN_REVIEW.md](HUMAN_REVIEW.md)):

1. **`Broiler.JS` is not a security sandbox:** Script execution can reach host
   and CLR bindings exposed by the embedding runtime. Only run controlled/trusted
   web pages unless stronger OS/process isolation is added externally.
2. **`Broiler.Mail` HTML preview isolation is pending:** As documented in
   [`Broiler.Mail/docs/html-renderer-security.md`](Broiler.Mail/docs/html-renderer-security.md),
   inline message HTML preview runs in-process in the current preview without OS
   process containment.
3. **Complex native/managed parsers:** `Broiler.HTML`, `Broiler.CSS`,
   `Broiler.DOM`, `Broiler.Documents`, `Broiler.Graphics` (image codecs), and
   `Broiler.Unicode` parse complex untrusted formats; test untrusted inputs in an
   isolated VM or sandbox.
4. **Pending Human Reviews:** Several `HUMAN_REVIEW.md` and HAIRS per-unit
   records remain `PENDING`. Preview 0 passing automated test suites does not
   constitute a completed human security audit.
5. **Code Signing Status (Preview 0 vs Preview 1):** Preview 0 release binaries
   are unsigned (Authenticode / PGP release signing is scheduled for Preview 1).
   Verify downloaded packages using `SHA256SUMS.txt`, pinned digests in
   `suite-release.json` / `component-release.json`, CycloneDX `SBOM.cdx.json`,
   and GitHub Actions OIDC build provenance attestations (`gh attestation verify`).

## Reporting a Vulnerability

**Please do not report security vulnerabilities through public GitHub issues,
pull requests, or discussions.**

Report suspected vulnerabilities privately using **GitHub Security Advisories**
("Report a vulnerability" under the **Security** tab of
`Broiler-Platform/Broiler` or the affected `Broiler-Platform/Broiler.*`
repository).

Please include:

- Affected repository, component, version/commit SHA, and platform (`win-x64`,
  `linux-x64`, Android, or WebAssembly)
- Clear reproduction steps or minimal proof-of-concept fixture
- Expected vs actual security impact

Maintainers aim to acknowledge private reports within **5 business days**, assess
reproducibility and severity, and coordinate fixes and release notes across any
affected `Broiler-Platform` repositories before public disclosure.
