# Broiler — Claude Code project instructions

These notes persist across sessions. Keep them accurate; update when the
workflow changes.

## Start of task: reconcile with the latest `origin/main` first

This container's repo baseline is snapshotted when the environment is
provisioned, and `main` here is **force-rewritten** as each change lands (its
history churns rather than growing linearly). So a freshly-designated task
branch can be based on a commit `main` no longer contains — files it added
(including current roadmap or component documentation) are then **missing
locally**, and a doc the task references will look like it "doesn't exist."
The `SessionStart` hook warns
when it detects this (a `war:` line: HEAD has *diverged* from `origin/main`).

Before starting work, reconcile — and let what the branch carries decide how:

1. `git fetch origin main`.
2. **Branch has no commits of its own** beyond a commit already in `origin/main`
   (a fresh task branch, or one carrying only already-merged history): recreate
   it from the latest main, keeping the name —
   `git fetch origin main && git checkout -B <branch> origin/main`. A
   force-with-lease push is fine (it held only merged history).
3. **Branch carries unmerged commits of its own:** **rebase** them onto the
   refreshed main (`git rebase origin/main`). Never reset or force-restart a
   branch with unpushed work — you would lose it.

Skip only when a fetch shows the branch is already contained in / ahead of
`origin/main`. When unsure, check `git merge-base --is-ancestor HEAD
origin/main` before touching files.

## Submodules: modify them; push if allowed, otherwise deliver as a PATCH

`Broiler.HTML`, `Broiler.CSS`, `Broiler.DOM`, `Broiler.JS`, `Broiler.Graphics`,
`Broiler.Input`, `Broiler.Media`, `Broiler.Documents`, `Broiler.UI`,
`Broiler.Writer`, `Broiler.Browser` and `Broiler.Code` are git submodules (see
`.gitmodules`), each with its own remote under the `Broiler-Platform/` org. The
renderer, CSS engine, DOM, JS engine, graphics core, input and media stacks,
document codecs, UI toolkit, and all three applications live there — **a fix
often belongs in a submodule, not the main repo.** `Broiler.Layout` and
`Broiler.HtmlBridge` are submodules too; what is left in this repository is the
tools and tests under `src/` and `tests/`. They build only some of those
components from source and take the others as NuGet packages
([which ones](#what-a-build-takes-from-source)). One of the tools,
`src/Broiler.Headless`, is the hosts' `ILayoutView`: the bridge takes it per
session (`DomBridgeSessionOptions.LayoutViewFactory`), so a `new DomBridge()`
built without those options answers geometry queries empty.

`Broiler.Code` owns the editor *and* the human review workspace, so the review
tool the root `human-review.yml` runs is built out of that submodule
(`Broiler.Code/src/Broiler.Code.Review.Cli`); the `.broiler-review/` records it
evaluates still live in each repository beside the source they describe.

Most component repositories keep their projects under `src/`. `Broiler.HTML` has
them under `Source/`, `Broiler.JS` and `Broiler.ECMAScript` under a folder with the
repository's own name, and `Broiler.CSS`, `Broiler.DOM`, `Broiler.JSeal`,
`Broiler.Layout` and `Broiler.RegEx` at the top level. The tests are in
`src/tests/`, in `tests/` or beside the projects.

The components consume each other only as NuGet packages, pinned in each component's
`Directory.Packages.props`. Only `Broiler.JS` still carries a nested checkout: the
engine embeds generated data files from its own `Broiler.ECMAScript` submodule and
does not build without it (`git submodule update --init --recursive`). So a
component builds the same inside this checkout as standalone, and the root no
longer rewrites any component's references: there is no root
`Directory.Build.targets`. A change spanning components is verified by packing
the upstream one locally and building the downstream one against that pack. The
tools and tests here are downstream too, of every component that they take
[as a package](#checking-a-component-that-comes-as-a-package).

Do not contort a change into the main repo just to avoid touching a submodule;
write the fix at its correct layer.

**Rule: try to push the submodule change to its remote and bump the pointer; if
the push is denied, fall back to a patch file.** First push the submodule commit
to its `Broiler-Platform/` remote and — *only if that push succeeds* — bump the submodule
pointer (gitlink) in the parent. If the push is **denied** (403 — the submodule
remote is outside the session's GitHub scope; see the caveat below), do NOT bump
the pointer: instead capture the change as a patch file under `patches/` and
attach it to the parent PR for a maintainer to apply. Never bump a pointer whose
commit you could not push — CI clones the submodule by pointer and would break.

### What a build takes from source

The projects in `src/` and `tests/` refer to components as projects, but the
components refer to each other as packages. So a component that only other
components ask for comes as a package. One that both ask for can come as either:
NuGet decides, and the project file does not show how. `src/Broiler.Wpt` refers to
the projects of `Broiler.Layout` and `Broiler.Graphics`, and gets the package of
the first but the source of the second. Nothing warns about this. The build even
compiles the project that it does not use and prints the path of its DLL.

On 1 January 2027 (`main` at 3842604), a restore took:

| Component | `Broiler.Wpt` | `Broiler.Cli` | `Broiler.Headless` |
|---|---|---|---|
| `Broiler.HTML` | source | source | source |
| `Broiler.HtmlBridge`, `Broiler.JS` | source | source | not used |
| `Broiler.Graphics` | source | package | package |
| `Broiler.Dom` in `Broiler.DOM` | package | source | package |
| `Broiler.Dom.Html` in `Broiler.DOM` | package | package | package |
| `Broiler.Documents.Model` in `Broiler.Documents` | not used | source | not used |
| `Broiler.Documents` in `Broiler.Documents` | not used | package | not used |
| `Broiler.Documents.Codecs` | not used | source | not used |
| `Broiler.CSS`, `Broiler.Layout`, `Broiler.Media`, `Broiler.Native`, `Broiler.Net` | package | package | package |
| `Broiler.ECMAScript`, `Broiler.JSeal`, `Broiler.RegEx`, `Broiler.Unicode` | package | package | not used |

`Broiler.JS` comes from source as a whole because `Broiler.Wpt` and `Broiler.Cli`
leave out the two packages of it that the bridge asks for
(`PrunePackageReference`).

The table can change whenever a component asks for another version, and a test
project can differ from its tool: `Broiler.Cli.Tests` takes `Broiler.Graphics` from
source and `Broiler.Documents.Model` as a package. So look at what your build took.
It is in `obj/project.assets.json` beside the project file, where `project` means
source and `package` means the package:

```sh
jq -r '.libraries | to_entries[] | .value.type + " " + .key' \
  src/Broiler.Wpt/obj/project.assets.json | grep Broiler
```

### Checking a component that comes as a package

An edit in the submodule directory does not reach a build that takes the package.
Pack the edited component locally and make the build take that pack, as here for
`Broiler.Layout`:

1. Put the edit on the commit that the package in use was built from, so that pack
   and package differ only by the edit. The package names that commit in
   `~/.nuget/packages/broiler.layout/<version>/broiler.layout.nuspec`. The pinned
   commit can be a different one: when the table above was made, `Broiler.Layout`
   was pinned at `preview.38`, and the WPT runner took `preview.39`.
2. Pack it under a version that will never be published, such as the newest one on
   nuget.org with `.local.1` after it; the components publish only `preview.N`.
   Raise the last number for every further pack, because NuGet keeps the first
   package it saw under a version and goes on using that. The components'
   `eng/pack.ps1` refuses such a version, so call `dotnet pack` yourself:
   ```sh
   dotnet pack Broiler.Layout/Broiler.Layout.slnx -c Release \
     -p:Version=0.1.0-preview.41.local.1 -o /tmp/local-packs
   ```
3. For the check only, allow that folder in `NuGet.config`: in the root's and in
   that of each component you edit in step 4, because each of these files shuts out
   the sources of the others. Where the file has a `packageSourceMapping`, it also
   needs a pattern there for every package in the folder:
   ```xml
   <add key="local" value="/tmp/local-packs" /> <!-- in packageSources -->
   <packageSource key="local"><package pattern="Broiler.Layout" /></packageSource>
   ```
4. For the check only, raise the version in `Broiler.HTML/Directory.Packages.props`
   and in the same file of every other component that the build takes from source
   and that lists the package. For `Broiler.Layout` that is `Broiler.HtmlBridge`:
   raised only in `Broiler.HTML`, it also makes the WPT runner take
   `Broiler.Graphics` as a package.
5. Build, and compare the list from `obj/project.assets.json` with the one from
   before: only the version of the packed component may have changed. Then run the
   check.
6. Undo steps 3 and 4. The tools here get the change once the component is
   published and the versions in step 4 are raised to the published one; raising
   the submodule pointer does not bring it to them.

### Submodule change workflow

1. Edit files inside the submodule directory and verify the fix by building the
   parent. That only tests the edit if the build takes the component
   [from source](#what-a-build-takes-from-source); if it takes the package, build
   against a [local pack](#checking-a-component-that-comes-as-a-package).
2. Commit inside the submodule and **attempt the push**:
   ```sh
   cd <Submodule>
   git checkout -b <branch>            # or the designated submodule branch
   git add -A && git commit -m "<message>"
   git push origin HEAD                # attempt the push
   ```
   - **Push succeeds:** bump the submodule pointer in the parent
     (`git add <Submodule>` from the parent root) and push the parent branch.
     Done — no patch needed.
   - **Push denied (403):** do NOT retry or route around it (per
     `/root/.ccr/README.md`). Fall back to the patch step below.
3. Patch fallback — generate a patch and leave the pointer unchanged:
   ```sh
   cd <Submodule>
   git format-patch -1 --stdout > ../patches/NNNN-<slug>.patch
   git checkout <pinned-sha>           # revert working tree so `git submodule
   git branch -D <branch>              #   status` shows the original SHA, no `+`
   ```
4. Add the patch (and an entry in `patches/README.md`) plus any main-repo
   changes, commit, and push the **parent** branch only.
5. In the PR, note which submodule the patch targets so it can be applied and
   the pointer bumped separately.

If the same bug also needs to work on CI *now* (before a patch is applied), add
an equivalent fallback fix at a main-repo layer and say so in the patch index —
e.g. issue #1119's `Broiler.HTML` `HtmlParser.AppendCanonicalNode` text-node
coalescing shipped as a patch with the active fallback
`DomBridge.RemoveRenderCommentNodes` in the main repo until it landed.

**Never identify a patch by number in prose that outlives it.** `patches/` is a
backlog, not an archive: a file is deleted once its fix is upstream, and numbering
restarts from `0001` against whatever is left. So the same number names different
changes at different times, and a `patches/NNNN` reference in an older commit
message, comment or document is almost always dangling — `docs/wpt-rendering-gaps.md`
accumulated 25 such references before they were called out. Name the **commit
subject** instead, and check whether a submodule fix is live with
`git -C <Submodule> log --oneline --grep '<subject>'` followed by
`git merge-base --is-ancestor <sha> HEAD`.

### Keep the main repo buildable without the patch

Main-repo tools, tests and benchmarks that name a new type of a submodule stop
compiling the moment the submodule tree is reverted (step 3 of the workflow). Guard
such code with an `#if` file-existence probe, as `Broiler.Cli.csproj` does for
`JSPromiseRejectionTracker`. The probe looks at the submodule's source, so it only
helps where the build takes the component
[from source](#what-a-build-takes-from-source). For one that comes as a package, it
turns the code on before the package has the type, and the build fails. That code
has to wait until the component is published and its version is raised.

Defining the type in the main repo, so that the submodule patch is only the call,
is no longer possible. It worked while `Broiler.Layout` was part of this
repository; now no component refers to a project here.

### Watch the line endings when editing submodule sources

Several `Broiler.HTML` and `Broiler.CSS` files are CRLF, and some are *mixed* CRLF
and LF within one file. An editor that rewrites the whole file normalizes them, and
the patch then shows every line as changed and is far more likely to conflict.
Check with `git show --stat` after committing: a two-line change that reports two
thousand is a line-ending rewrite, not a diff. Restore the original bytes and
re-apply the edit rather than shipping it.

### Egress-scope caveat

Pushes go through the session's git proxy, which only authorizes repos in the
session's GitHub scope. If a submodule remote (e.g. `Broiler-Platform/Broiler.HTML`) is
outside that scope the push returns **403**; that 403 is the signal to fall back
to the patch workflow above — not to retry or route around it (per
`/root/.ccr/README.md`). Granting push access means adding `Broiler-Platform/Broiler.*` to
the environment's GitHub access scope — an environment-config change, not
something to attempt from inside the container.

## Build & test

- .NET SDK 10.0.400 or later; build with `dotnet build <project> -c Release`.
- The `SessionStart` hook (`.claude/hooks/session-start.sh`) provisions the SDK,
  initializes submodules, and warns if the branch has diverged from
  `origin/main` (see "Start of task" above).
- **Android needs one setup step.** `net10.0-android` projects require the .NET
  `android` workload plus the Android SDK, neither of which is in the base image.
  Run `scripts/install-android-sdk.sh` (idempotent, ~4.5 GB, a few minutes), then
  `export ANDROID_HOME=/root/android-sdk ANDROID_SDK_ROOT=/root/android-sdk`.
  It is deliberately not in the `SessionStart` hook — most work never touches
  Android and the download is large.
  - This requires the session's egress policy to allow `dl.google.com`. When it
    does not, the download returns 403 and every `net10.0-android` project fails
    with `XA5300: The Android SDK directory could not be found` — including a
    resource-free class library; setting `AndroidSdkDirectory` to a stub does not
    help. That is an environment-config change (the allowlist applies to running
    sessions immediately, no restart needed), not something to route around with a
    third-party SDK mirror.
  - `dotnet build -t:InstallAndroidDependencies` does **not** work here: it fails
    TLS verification against the proxy CA and then on a missing manifest of its
    own. Use the script, which drives Google's `sdkmanager` — a Java tool, so it
    picks up the container's JVM truststore automatically.
  - The `Broiler.Input.*.Android` backends still target plain `net10.0` and take
    primitive event data. That is an architecture decision, not a workaround, and
    it keeps them testable with no Android setup at all; keep new Android
    translation work on that side of the line. Details:
    [Android development environment](docs/architecture/android.md#development-environment).
- **Diagnosing a page whose JavaScript misbehaves:** add `--diagnostic-dir <DIR>`
  to a `Broiler.Cli` capture. It writes every JS failure to a streamed log (so a
  hang or timeout still leaves one), archives every page, script, stylesheet,
  `fetch`/XHR response and sub-document the run touched, and produces a
  `summary.md` ranking the distinct failures and the platform features the page
  asked for and did not get. See
  [Capture diagnostics](docs/cli-capture-diagnostics.md).
- WPT runner: `dotnet run --project src/Broiler.Wpt -- --wpt-dir tests/wpt
  --reference-dir tests/wpt/references [--subset <path>] [--failure-images <dir>]`.
  Pixel pass threshold defaults to 99% match (≤1% differing pixels) and is
  configurable through `--pass-threshold <percent>` or
  `BROILER_WPT_PASS_THRESHOLD`.
- **Judging a `check-layout` test needs no reference image.** A WPT test carrying
  `data-expected-*` / `data-offset-*` states its own expected geometry, so
  `--render --check-layout` reports it from one render:
  `dotnet run --project src/Broiler.Wpt -- --wpt-dir tests/wpt/checkout --check-layout
  --render <FILE>` prints `check-layout: N/M passed (±1px)` and lists each failure.
  Use it instead of reading a CI artifact — the pixel suite can only *skip* these
  tests, so a CI mismatch percentage says much less about them than their own
  assertions do.
- WPT **reftest** runner — a second, independent suite that uses no other engine:
  `./scripts/run-wpt-reftests.sh --wpt-dir tests/wpt/checkout [--subset <path>]`,
  or `dotnet run --project src/Broiler.Wpt -- --wpt-dir <dir> --reftests-only`.
  It runs only the tests declaring `<link rel="match">` / `<link rel="mismatch">`
  (or a reference image) and renders **both** the test and its reference with
  Broiler. Its pass rate measures agreement with the declared references. See
  `docs/wpt-reftests.md`.
- Real-world website render runner: install the pinned Playwright dependencies
  under `tests/wpt`, install `tests/real-world-sites/requirements.txt`, set
  `NODE_PATH=tests/wpt/node_modules`, then run
  `python scripts/run-real-world-render-tests.py [--sites <id,...>]`. This is an
  observational weekly/manual suite, not a standards-conformance rate; it
  writes JSON, Markdown, HTML, screenshots, and diffs under
  `artifacts/real-world-render-tests`. See `docs/real-world-render-tests.md`.
- Privacy test page runner: `python scripts/run-privacy-test-pages.py
  [--pages <id,...>] [--skip-build] [--fail-on-regression]`. No third-party
  Python packages; the Chromium half needs the pinned Playwright under
  `tests/wpt` (`npm ci`, then `npx playwright install chromium`) and is skipped
  with `--no-reference`. It runs every page **twice** — Chromium through
  `scripts/capture-privacy-reference.js` and Broiler through
  `Broiler.Cli --evaluate-page` — reads each page's own `results` global from
  both, diffs Broiler's per-probe outcomes against
  `tests/privacy-test-pages/baseline.json`, and reports every probe Chromium
  answered that Broiler did not as a gap (`gaps.md`, with the expected value
  beside it). Reports land in `artifacts/privacy-test-pages`. It measures
  **coverage** — which probes Broiler carries out at all — not a privacy score,
  and only a probe that stops producing a value is a regression (the corpus is
  live, so additions, upstream removals and gaps never fail a run). Regenerate
  the baseline deliberately with `--update-baseline`, never to clear a red run.
  A CI run also files its findings as GitHub issues — regressions, pages it could
  not measure, gaps behind Chromium — refreshing the issue already open for each
  kind rather than filing a duplicate every week. See
  `docs/privacy-test-pages.md`.
- WPT per-test limits: 30s timeout (`--timeout`, `BROILER_WPT_TIMEOUT_SECONDS`)
  and a 1024 MiB RAM cap (`--memory-limit-mb`, `BROILER_WPT_MEMORY_LIMIT_MB`,
  0 disables). The cap is on the *growth* of the rendering process's resident
  set during one test — a test that passes it is aborted and reported as
  `MemoryLimitExceeded`, and a worker whose own resident set reaches the cap is
  recycled between tests. See `src/Broiler.Wpt/WptMemoryGuard.cs`.
- Current cross-component WPT work:
  `docs/ROADMAP.md#standards-and-test-infrastructure`. Generated results are
  written to the ignored `tests/wpt-results`; durable expected failures live in
  the tracked `tests/wpt-baseline`. Nothing generated belongs in the index — the
  old `tests/html/wpt-results` and `tests/css/wpt-results` snapshots were
  retired for that reason.
- Some `Wpt_*_MatchesReference` tests can fail in a bare container because of
  font differences — baseline before attributing a failure to your change.

## Conventions

- Model identifiers must never appear in commits, PR text, or code — chat only.
- Develop on the task's designated branch; never push to a different branch
  without explicit permission.
