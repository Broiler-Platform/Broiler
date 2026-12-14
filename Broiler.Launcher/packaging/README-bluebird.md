# Broiler Platform Suite — Bluebird (Preview 0)

**Broiler Platform Suite** unifies the user-facing Broiler applications behind one NativeAOT Launcher:

| Product | Windows x64 | Linux x64 |
| :--- | :--- | :--- |
| **Broiler Browser** | Included | Included |
| **Broiler Mail** | Included | Included |
| **Broiler Writer** | Included | Included |
| **Broiler Plate** | Included | Included |
| **Broiler Cells** | Included | Included |

Experimental repositories (**Broiler Fond** and **Broiler Code**) are intentionally excluded.

## Packages

- **Offline Suite (`Broiler-Platform-Suite-<version>-<rid>.zip` / `.tar.gz`):**
  Contains the Launcher, extracted portable application folders (`products/`), `suite-release.json`, `suite.lock.json`, `SBOM.cdx.json`, and `licenses/`. For a managed offline install, download the five product ZIPs listed in `suite-release.json` before going offline. Keep those ZIPs next to the extracted Suite folder or in the folder containing its start script. Run `Start-Broiler-Suite.cmd` (Windows) or `./start-broiler-suite.sh` (Linux). Launcher checks each installer against the original producer SHA-256.
- **Online Suite (`Broiler-Platform-Suite-<version>-<rid>-online.zip` / `.tar.gz`):**
  Contains only the NativeAOT Launcher executable, pinned `suite-release.json`, `README.txt`, and `LICENSE`. Launch any application to download, SHA-256 verify, install, and run it from its immutable GitHub release asset; once installed, applications run offline.

## Security & Preview Notice

- **Preview 0** is an unpromoted preview milestone aligned with .NET Foundation project application readiness.
- Binaries are unsigned in Preview 0; verify SHA-256 checksums (`SHA256SUMS.txt`) and `suite-release.json` digests before running.
- `Broiler.JS` is not a security sandbox; open trusted/controlled web content only.
