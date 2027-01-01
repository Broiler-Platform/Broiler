# xUnit suite status

What `dotnet test` reports across the main repo's xUnit projects, why the failures
are there, and what it takes to run the suites at all. Measured on 1 January 2027 at
`main` 3842604, on Linux with 4 cores, 16 GB and the .NET SDK 10.0.405, submodules at
the pinned pointers. The two big suites ran twice and failed on the same tests both
times.

Keep it current when a project's result changes — the point of the file is that
"is this failure mine?" is answerable without a bisect.

## Nothing in CI runs the suites under `src/`

`.github/workflows/` holds 18 workflows. Three of them run `dotnet test`, for
`Broiler.Launcher` and `Broiler.DependencyGraph`, and somebody has to start those by
hand. No workflow runs the five suites under `src/`, or even builds them.

So a change can turn an xUnit test red and land. In December 2026 `Broiler.Cli.Tests`
did not compile on `main`, and nothing showed it
([#1872](https://github.com/Broiler-Platform/Broiler/pull/1872)). That is the
mechanism behind most of what is listed below, and it is worth fixing before the list
is.

## Where it stands

Seven xUnit projects are owned by this repository:

| Project | Tests | Result |
| --- | --- | --- |
| `src/Broiler.Wpt.Tests` | 1 200 | **61 failing** |
| `src/Broiler.Cli.Tests` | 4 205 | **25 failing** (24 distinct tests) |
| `src/Broiler.App.Tests` | 11 | green |
| `src/Broiler.DevConsole.Tests` | 33 | green |
| `src/Broiler.Playback.Tests` | 17 | green |
| `Broiler.Launcher/tests/Broiler.Launcher.Tests` | 229 | green |
| `tools/Broiler.DependencyGraph/tests/Broiler.DependencyGraph.Tests` | 13 | green |

`Broiler.Wpt.Tests` is the hand-written coverage *of* the WPT runner, `src/Broiler.Wpt`.
It is not a run of the WPT.

All other suites moved out with their components and run from the component's own
solution, such as `Broiler.Layout/Broiler.Layout.slnx` or
`Broiler.Browser/Broiler.Browser.Tests.slnx`. This file does not answer "is this
failure mine?" for any of them — ask the owning repository instead. Some of them are
not xUnit: the test projects of `Broiler.Fond`, `Broiler.Graphics`, `Broiler.Input`,
`Broiler.Media` and `Broiler.Native` are `Exe` projects with their own `Main`.

These tables state what is failing **now**. A failure that has been fixed is
removed rather than annotated — its root cause and evidence live with the fix,
in `docs/broiler-js-gaps-closed.md` and the changelog — so this stays a list of
work rather than a changelog of it.

**Diff a failure list against a baseline from the same machine before attributing any
of it to a change.** The pixel comparisons depend on the fonts, and five tests race an
answer from `example.com`. For comparison, two runs of 29 December 2026: 69 failures in
the WPT suite, on Windows
([#1873](https://github.com/Broiler-Platform/Broiler/pull/1873)), and 20 in the CLI suite
([#1872](https://github.com/Broiler-Platform/Broiler/pull/1872)).

## These failures are not new

When both suites were repaired on 29 December, they were compared with 98132725, the
last state from before they broke. In the CLI suite, no test failed that had passed
there. In the WPT suite, two did: `Wpt_CssValues_LhUnit_MatchesReference` and
`Wpt_AbsposInBlockInInlineInRelposInline_MatchesReference`. Line heights come from the
font since 27 December, and both expect outdated values.

That is the shape most fixable failures have here: a deliberate behaviour change landed
with its own reasoning, and the test that pinned the old behaviour was left behind.
Look twice before editing such an assertion, because it can be stale **and** cover a
real gap.
`ScriptEngineExecuteTests.DomBridge_SerializeToHtml_Preserves_Mutated_Iframe_Scroll_State_In_SrcDoc`
did both: editing the assertion alone would have made it pass while the capture still
showed every frame unscrolled.

## `src/Broiler.Wpt.Tests` — 61

| Kind | Count | What it means |
| --- | --- | --- |
| No layout view in the test | 15 | Not a defect in Broiler. A bridge takes its layout view from its session options, and `new DomBridge()` without them answers every geometry query empty. `WptTestRunnerTests` and `AnimationInnerHtmlStyleTests` still do that in 43 places. With `HeadlessLayoutViewRegistration.SessionOptions` in all of them, these 15 pass and no other test breaks. |
| The same, and an outdated expectation | 4 | `Wpt_CssomView_ElementFromPoint_Keeps_Inline_Svg_Roots_In_Normal_Flow`, `…_Uses_Image_Map_Areas_Before_Associated_Images`, `…_Uses_Svg_Groups_Images_ForeignObject_And_Translate` and `Wpt_CssomView_ScrollIntoView_Maps_WritingMode_Block_And_Inline_Axes`. Their twins in `Broiler.Cli.Tests` were corrected to Chromium's answers in [#1871](https://github.com/Broiler-Platform/Broiler/pull/1871) and pass. With the options and the twin's expectation, the last three pass here too. The first asks at a point that only fits the old layout. |
| Pixel comparison below 99% | 24 | The render differs from the checked-in reference, by 1.1% to 25% of the pixels. Five of them show the red that marks a failed test: both `Wpt_Selectors4_Lang*`, both `Wpt_Harness_*` and `Wpt_CssomView_OffsetTopLeft_BorderBoxPaddingEdge_MatchReference`. `Wpt_AlignContentBlock004`, `006`, `008` and `010` differ in the same number of pixels, so they probably have one cause. |
| Fails in `Broiler.Cli.Tests` too | 4 | Hit testing of table cells in `rtl` and vertical writing modes, `scrollIntoView` into an assigned slot, `scrollParent()` across shadow roots, and interrupting a smooth scroll. A fix on the bridge side closes two failures at once. Only the smooth scroll needs a new expectation here as well: the test wants the end of the animation in the call itself, and Chromium has not moved by then. |
| Other scripted or geometry assertion | 14 | Anchor positioning (6), frames and the visual viewport (4), animations collected from a `<style>` element (2), rendered fieldset legends (2). |

## `src/Broiler.Cli.Tests` — 24 distinct tests (25 cases)

| Kind | Count | Examples |
| --- | --- | --- |
| `fetch` from `example.com` | 5 | Four of `FetchPromiseConformanceTests` and `NetworkAndHttpTests.Fetch_Accepts_Request_Instance_And_Headers_Object`. `CaptureService` does not wait for a request in flight, so these pass only if the answer arrives in time. Against a local server that answered at once, only the first test to connect failed. At 100 ms per answer all five did, as they do without the network. |
| `Request` and `Response` | 3 | `Request.clone()` doubles `Content-Type`, and a second read of a body throws instead of returning a rejected promise (two tests). |
| Scrolling, hit testing and geometry | 6 | The four that fail in `Broiler.Wpt.Tests` too, pinch zoom applied twice, and the client rectangles of a range over `display: contents`. |
| Layout and painting | 6 | `<meter>` paints nothing in `vertical-rl` (two cases), `content: url()` on a pseudo-element, a dialog's backdrop in a frame, margins that collapse through a block, and two sizes in a grid. |
| CSSOM and DOM interfaces | 4 | `@layer`, `@namespace` and `@page` rules in `cssRules`, and `new Document()`, `new Text()` and `new Comment()`, which throw. |

[#1871](https://github.com/Broiler-Platform/Broiler/pull/1871) describes the defects
behind these. The tests state Chromium's answer, except the one for `scrollParent()`,
which Chromium does not have.

## Running it

* **The engine needs a recent SDK and its nested submodule.** Both big suites build
  `Broiler.JS` from source. With an SDK older than 10.0.400 that stops with `MSB4062`;
  `.claude/hooks/session-start.sh` installs a newer one. Without
  `git submodule update --init --recursive` it stops with `CS1566`.
* **The two big suites take about three and a half minutes, plus the build.**
  `Broiler.Cli.Tests` ran for almost two minutes and peaked at 1.9 GB,
  `Broiler.Wpt.Tests` for about a minute and a half and 1.3 GB. Run one after the
  other, because a few tests go by the clock.
* **A synchronous test that hangs is never cancelled.** xUnit 2.5.3 ignores `Timeout`
  on one, and no test scheduled after it runs.
  `SubDocumentEngineModuleTests.Iframe_Module_Runs_Through_Engine_Path_When_Parent_Is_ModuleContext`
  once stopped the whole project that way: the bridge waited for a frame's module
  while the parent's script was still on the stack. It passes now. What is left of that
  gap is that the frame's load event does not wait for the module.
* Some `Wpt_*_MatchesReference` tests compare with pictures that were made with other
  fonts. Baseline before attributing a failure to your change.
