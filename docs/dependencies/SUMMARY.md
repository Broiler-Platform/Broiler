# Dependency Graph Summary — Broiler

This report documents the discovered projects, packages, dependency edges, and unresolved or limited scenarios exactly as observed from repository metadata, MSBuild evaluation, and NuGet restore assets.

## 1. Repository Metrics

| Metric | Count |
| --- | ---: |
| Projects discovered | 509 |
| Solutions discovered (.sln / .slnx) | 72 |
| Projects outside any solution | 40 |
| Git submodules discovered | 55 |
| Shared MSBuild & build files | 223 |
| External NuGet packages | 103 |
| Verified internal NuGet packages (packable projects) | 248 |
| Duplicate PackageId collisions | 1 |
| Projects with `project.assets.json` | 462 |
| Projects missing `project.assets.json` | 47 |
| Projects using XML fallback evaluation | 2 |
| Detected internal dependency cycles | 0 |

## 2. Dependency Edges Breakdown

| Dependency Kind / Status | Count |
| --- | ---: |
| Total edges | 10286 |
| Direct `ProjectReference` | 1252 |
| Direct `InternalPackageReference` (repo-produced NuGet) | 830 |
| Direct `ExternalPackageReference` | 472 |
| Transitive `TransitiveInternalPackageReference` | 4948 |
| Transitive `TransitiveExternalPackageReference` | 2138 |
| Package-to-package `PackageDependency` | 644 |
| Conditional inactive references | 70 |
| Unresolved references | 49 |

## 3. Target Frameworks & Project Breakdown

- **Target frameworks observed (4):** `net10.0`, `net10.0-android36.0`, `net10.0-windows`, `netstandard2.0`
- **Projects by language:** C#: 509
- **Projects by kind:** Benchmark: 6, Executable: 91, Generator: 3, Library: 270, Test: 129, Web: 10
- **Multi-targeted projects:** 3
- **Projects using Central Package Management (`Directory.Packages.props`):** 504

## 4. Top-Level Directory Groups

| Group | Submodule | Projects | Outgoing Internal Deps | Incoming Internal Deps |
| --- | --- | ---: | ---: | ---: |
| `Broiler.Broadplay` | Yes | 5 | 46 | 0 |
| `Broiler.Browser` | Yes | 10 | 40 | 2 |
| `Broiler.CSS` | Yes | 4 | 1 | 7 |
| `Broiler.Cells` | Yes | 8 | 44 | 6 |
| `Broiler.Code` | Yes | 13 | 55 | 0 |
| `Broiler.DOM` | Yes | 4 | 0 | 11 |
| `Broiler.DateTime` | Yes | 2 | 0 | 0 |
| `Broiler.Documents` | Yes | 8 | 2 | 79 |
| `Broiler.Documents.Codecs` | Yes | 36 | 61 | 40 |
| `Broiler.Fond` | Yes | 5 | 29 | 0 |
| `Broiler.Graphics` | Yes | 14 | 12 | 165 |
| `Broiler.HTML` | Yes | 9 | 10 | 28 |
| `Broiler.Hosting` | Yes | 9 | 64 | 33 |
| `Broiler.HtmlBridge` | Yes | 6 | 10 | 15 |
| `Broiler.Input` | Yes | 32 | 7 | 63 |
| `Broiler.JS` | Yes | 72 | 17 | 19 |
| `Broiler.JSeal` | Yes | 9 | 7 | 4 |
| `Broiler.Launcher` | No | 6 | 72 | 1 |
| `Broiler.Layout` | Yes | 2 | 5 | 5 |
| `Broiler.Mail` | Yes | 16 | 48 | 6 |
| `Broiler.Media` | Yes | 17 | 2 | 49 |
| `Broiler.Native` | Yes | 6 | 0 | 30 |
| `Broiler.Net` | Yes | 2 | 0 | 9 |
| `Broiler.Office.Server` | No | 1 | 0 | 0 |
| `Broiler.Plate` | Yes | 5 | 43 | 2 |
| `Broiler.RegEx` | Yes | 9 | 14 | 4 |
| `Broiler.UI` | Yes | 87 | 87 | 233 |
| `Broiler.UI.Extended` | Yes | 14 | 21 | 16 |
| `Broiler.UI.Shell` | Yes | 16 | 54 | 31 |
| `Broiler.Unicode` | Yes | 20 | 1 | 33 |
| `Broiler.VM` | Yes | 37 | 12 | 3 |
| `Broiler.Writer` | Yes | 7 | 73 | 4 |
| `src` | No | 12 | 45 | 0 |
| `tests` | No | 6 | 16 | 0 |

## 5. Consumed Internal NuGet Packages (201 of 248 packable)

| Package ID | Producing Project(s) | Direct Consumers | Transitive Consumers | Status |
| --- | --- | ---: | ---: | --- |
| `Broiler.Graphics` | `Broiler.Graphics/src/Broiler.Graphics/Broiler.Graphics.csproj` | 119 | 120 | MsBuildEvaluatedDefault |
| `Broiler.Media.Image.Managed` | `Broiler.Media/src/Broiler.Media.Image.Managed/Broiler.Media.Image.Managed.csproj` | 28 | 31 | MsBuildEvaluatedDefault |
| `Broiler.Documents.Model` | `Broiler.Documents/src/Broiler.Documents.Model/Broiler.Documents.Model.csproj` | 27 | 42 | ExplicitPackageId |
| `Broiler.Documents` | `Broiler.Documents/src/Broiler.Documents/Broiler.Documents.csproj` | 26 | 29 | ExplicitPackageId |
| `Broiler.Native.Windows` | `Broiler.Native/src/Broiler.Native.Windows/Broiler.Native.Windows.csproj` | 23 | 62 | MsBuildEvaluatedDefault |
| `Broiler.UI.Button.Standard` | `Broiler.UI/src/Implementations/Standard/Commands/Broiler.UI.Button.Standard/Broiler.UI.Button.Standard.csproj` | 18 | 42 | ExplicitPackageId |
| `Broiler.UI.Label.Standard` | `Broiler.UI/src/Implementations/Standard/Content/Broiler.UI.Label.Standard/Broiler.UI.Label.Standard.csproj` | 16 | 40 | ExplicitPackageId |
| `Broiler.Graphics.Windows` | `Broiler.Graphics/src/Broiler.Graphics.Windows/Broiler.Graphics.Direct2D.csproj` | 16 | 6 | ExplicitPackageId |
| `Broiler.UI` | `Broiler.UI/src/Foundation/Broiler.UI/Broiler.UI.csproj` | 14 | 66 | ExplicitPackageId |
| `Broiler.UI.Standard` | `Broiler.UI/src/Foundation/Broiler.UI.Standard/Broiler.UI.Standard.csproj` | 13 | 54 | ExplicitPackageId |
| `Broiler.UI.Edit.Standard` | `Broiler.UI/src/Implementations/Standard/Text/Broiler.UI.Edit.Standard/Broiler.UI.Edit.Standard.csproj` | 13 | 45 | ExplicitPackageId |
| `Broiler.UI.Window.Standard` | `Broiler.UI/src/Implementations/Standard/Shell/Broiler.UI.Window.Standard/Broiler.UI.Window.Standard.csproj` | 13 | 39 | ExplicitPackageId |
| `Broiler.UI.Menu.Standard` | `Broiler.UI/src/Implementations/Standard/Commands/Broiler.UI.Menu.Standard/Broiler.UI.Menu.Standard.csproj` | 12 | 46 | ExplicitPackageId |
| `Broiler.UI.ComboBox.Standard` | `Broiler.UI/src/Implementations/Standard/ValueAndSelection/Broiler.UI.ComboBox.Standard/Broiler.UI.ComboBox.Standard.csproj` | 12 | 44 | ExplicitPackageId |
| `Broiler.Unicode.Algorithms` | `Broiler.Unicode/src/Unicode.Algorithms/Unicode.Algorithms.csproj` | 11 | 68 | ExplicitPackageId |
| `Broiler.Graphics.Linux.OpenGL` | `Broiler.Graphics/src/Broiler.Graphics.Linux.OpenGL/Broiler.Graphics.Linux.OpenGL.csproj` | 11 | 5 | MsBuildEvaluatedDefault |
| `Broiler.Hosting.Windows` | `Broiler.Hosting/src/Broiler.Hosting.Windows/Broiler.Hosting.Windows.csproj` | 11 | 3 | MsBuildEvaluatedDefault |
| `Broiler.Hosting.Linux` | `Broiler.Hosting/src/Broiler.Hosting.Linux/Broiler.Hosting.Linux.csproj` | 11 | 2 | MsBuildEvaluatedDefault |
| `Broiler.UI.Toolbar.Standard` | `Broiler.UI/src/Implementations/Standard/Commands/Broiler.UI.Toolbar.Standard/Broiler.UI.Toolbar.Standard.csproj` | 10 | 32 | ExplicitPackageId |
| `Broiler.UI.Panel.Standard` | `Broiler.UI/src/Implementations/Standard/Layout/Broiler.UI.Panel.Standard/Broiler.UI.Panel.Standard.csproj` | 10 | 13 | ExplicitPackageId |
| `Broiler.Input.Keyboard.Linux` | `Broiler.Input/src/Broiler.Input.Keyboard.Linux/Broiler.Input.Keyboard.Linux.csproj` | 10 | 7 | ExplicitPackageId |
| `Broiler.Input.Mouse.Linux` | `Broiler.Input/src/Broiler.Input.Mouse.Linux/Broiler.Input.Mouse.Linux.csproj` | 10 | 7 | ExplicitPackageId |
| `Broiler.UI.Dialog.Standard` | `Broiler.UI/src/Implementations/Standard/Shell/Broiler.UI.Dialog.Standard/Broiler.UI.Dialog.Standard.csproj` | 9 | 36 | ExplicitPackageId |
| `Broiler.Documents.Pdf` | `Broiler.Documents.Codecs/src/Broiler.Documents.Pdf/Broiler.Documents.Pdf.csproj` | 9 | 8 | ExplicitPackageId |
| `Broiler.Documents.FormatCodes` | `Broiler.Documents/src/Broiler.Documents.FormatCodes/Broiler.Documents.FormatCodes.csproj` | 9 | 6 | ExplicitPackageId |
| `Broiler.Unicode.Generation` | `Broiler.Unicode/src/Unicode.Generation/Unicode.Generation.csproj` | 9 | 0 | ExplicitPackageId |
| `Broiler.UI.TabView.Standard` | `Broiler.UI/src/Implementations/Standard/Layout/Broiler.UI.TabView.Standard/Broiler.UI.TabView.Standard.csproj` | 8 | 23 | ExplicitPackageId |
| `Broiler.Graphics.Linux` | `Broiler.Graphics/src/Broiler.Graphics.Linux/Broiler.Graphics.Linux.csproj` | 8 | 8 | MsBuildEvaluatedDefault |
| `Broiler.Unicode.Tables` | `Broiler.Unicode/src/Unicode.Tables/Unicode.Tables.csproj` | 8 | 0 | ExplicitPackageId |
| `Broiler.Input.Keyboard` | `Broiler.Input/src/Broiler.Input.Keyboard/Broiler.Input.Keyboard.csproj` | 7 | 159 | ExplicitPackageId |
| `Broiler.UI.ListView.Standard` | `Broiler.UI/src/Implementations/Standard/ValueAndSelection/Broiler.UI.ListView.Standard/Broiler.UI.ListView.Standard.csproj` | 7 | 47 | ExplicitPackageId |
| `Broiler.UI.FileDialog.Standard` | `Broiler.UI.Shell/src/Implementations/Standard/Shell/Broiler.UI.FileDialog.Standard/Broiler.UI.FileDialog.Standard.csproj` | 7 | 34 | ExplicitPackageId |
| `Broiler.UI.AboutDialog.Standard` | `Broiler.UI.Shell/src/Implementations/Standard/Shell/Broiler.UI.AboutDialog.Standard/Broiler.UI.AboutDialog.Standard.csproj` | 7 | 33 | ExplicitPackageId |
| `Broiler.Net` | `Broiler.Net/src/Broiler.Net/Broiler.Net.csproj` | 7 | 30 | ExplicitPackageId |
| `Broiler.Input.Linux` | `Broiler.Input/src/Broiler.Input.Linux/Broiler.Input.Linux.csproj` | 7 | 10 | ExplicitPackageId |
| `Broiler.Documents.Pdf.Images` | `Broiler.Documents.Codecs/src/Broiler.Documents.Pdf.Images/Broiler.Documents.Pdf.Images.csproj` | 7 | 1 | ExplicitPackageId |
| `Broiler.UI.Dialog` | `Broiler.UI/src/Abstractions/Shell/Broiler.UI.Dialog/Broiler.UI.Dialog.csproj` | 6 | 60 | ExplicitPackageId |
| `Broiler.UI.Tooltip.Standard` | `Broiler.UI/src/Implementations/Standard/Shell/Broiler.UI.Tooltip.Standard/Broiler.UI.Tooltip.Standard.csproj` | 6 | 23 | ExplicitPackageId |
| `Broiler.UI.Splitter.Standard` | `Broiler.UI/src/Implementations/Standard/Layout/Broiler.UI.Splitter.Standard/Broiler.UI.Splitter.Standard.csproj` | 6 | 19 | ExplicitPackageId |
| `Broiler.Input` | `Broiler.Input/src/Broiler.Input/Broiler.Input.csproj` | 5 | 161 | ExplicitPackageId |
| `Broiler.Regex` | `Broiler.RegEx/Broiler.Regex/Broiler.Regex.csproj` | 5 | 53 | MsBuildEvaluatedDefault |
| `Broiler.UI.SpinBox.Standard` | `Broiler.UI/src/Implementations/Standard/ValueAndSelection/Broiler.UI.SpinBox.Standard/Broiler.UI.SpinBox.Standard.csproj` | 5 | 29 | ExplicitPackageId |
| `Broiler.Documents.Pagination` | `Broiler.Documents/src/Broiler.Documents.Pagination/Broiler.Documents.Pagination.csproj` | 5 | 22 | ExplicitPackageId |
| `Broiler.UI.RichEdit.Standard` | `Broiler.UI.Extended/src/Implementations/Standard/Text/Broiler.UI.RichEdit.Standard/Broiler.UI.RichEdit.Standard.csproj` | 5 | 20 | ExplicitPackageId |
| `Broiler.UI.ScrollView.Standard` | `Broiler.UI/src/Implementations/Standard/Layout/Broiler.UI.ScrollView.Standard/Broiler.UI.ScrollView.Standard.csproj` | 5 | 19 | ExplicitPackageId |
| `Broiler.UI.TreeView.Standard` | `Broiler.UI/src/Implementations/Standard/ValueAndSelection/Broiler.UI.TreeView.Standard/Broiler.UI.TreeView.Standard.csproj` | 5 | 13 | ExplicitPackageId |
| `Broiler.Graphics.WebAssembly` | `Broiler.Graphics/src/Broiler.Graphics.WebAssembly/Broiler.Graphics.WebAssembly.csproj` | 5 | 0 | MsBuildEvaluatedDefault |
| `Broiler.Hosting.Android` | `Broiler.Hosting/src/Broiler.Hosting.Android/Broiler.Hosting.Android.csproj` | 5 | 0 | MsBuildEvaluatedDefault |
| `Broiler.Media.Image` | `Broiler.Media/src/Broiler.Media.Image/Broiler.Media.Image.csproj` | 4 | 246 | MsBuildEvaluatedDefault |
| `Broiler.Input.Mouse` | `Broiler.Input/src/Broiler.Input.Mouse/Broiler.Input.Mouse.csproj` | 4 | 162 | ExplicitPackageId |
| `Broiler.Dom.Html` | `Broiler.DOM/Broiler.Dom.Html/Broiler.Dom.Html.csproj` | 4 | 58 | MsBuildEvaluatedDefault |
| `Broiler.UI.AboutDialog` | `Broiler.UI.Shell/src/Abstractions/Shell/Broiler.UI.AboutDialog/Broiler.UI.AboutDialog.csproj` | 4 | 36 | ExplicitPackageId |
| `Broiler.CSS.Dom` | `Broiler.CSS/Broiler.CSS.Dom/Broiler.CSS.Dom.csproj` | 4 | 34 | MsBuildEvaluatedDefault |
| `Broiler.UI.PrintDialog.Standard` | `Broiler.UI.Shell/src/Implementations/Standard/Shell/Broiler.UI.PrintDialog.Standard/Broiler.UI.PrintDialog.Standard.csproj` | 4 | 24 | ExplicitPackageId |
| `Broiler.Native.Linux` | `Broiler.Native/src/Broiler.Native.Linux/Broiler.Native.Linux.csproj` | 4 | 23 | MsBuildEvaluatedDefault |
| `Broiler.Documents.Pdf.Fonts` | `Broiler.Documents.Codecs/src/Broiler.Documents.Pdf.Fonts/Broiler.Documents.Pdf.Fonts.csproj` | 4 | 0 | ExplicitPackageId |
| `Broiler.Hosting.WebAssembly` | `Broiler.Hosting/src/Broiler.Hosting.WebAssembly/Broiler.Hosting.WebAssembly.csproj` | 4 | 0 | MsBuildEvaluatedDefault |
| `Broiler.Dom` | `Broiler.DOM/Broiler.Dom/Broiler.Dom.csproj` | 3 | 61 | MsBuildEvaluatedDefault |
| `Broiler.UI.PrintDialog` | `Broiler.UI.Shell/src/Abstractions/Shell/Broiler.UI.PrintDialog/Broiler.UI.PrintDialog.csproj` | 3 | 42 | ExplicitPackageId |
| `Broiler.Unicode.Segmentation` | `Broiler.Unicode/src/Unicode.Segmentation/Unicode.Segmentation.csproj` | 3 | 35 | ExplicitPackageId |
| `Broiler.Layout` | `Broiler.Layout/Broiler.Layout/Broiler.Layout.csproj` | 3 | 33 | MsBuildEvaluatedDefault |
| `Broiler.Documents.Html` | `Broiler.Documents.Codecs/src/Broiler.Documents.Html/Broiler.Documents.Html.csproj` | 3 | 20 | ExplicitPackageId |
| `Broiler.ECMAScript.Algorithms` | `Broiler.JS/Broiler.ECMAScript/Broiler.ECMAScript.Algorithms/Broiler.ECMAScript.Algorithms.csproj` | 3 | 16 | ExplicitPackageId |
| `Broiler.Documents.Rtf` | `Broiler.Documents.Codecs/src/Broiler.Documents.Rtf/Broiler.Documents.Rtf.csproj` | 3 | 13 | ExplicitPackageId |
| `Broiler.UI.CheckBox.Standard` | `Broiler.UI/src/Implementations/Standard/ValueAndSelection/Broiler.UI.CheckBox.Standard/Broiler.UI.CheckBox.Standard.csproj` | 3 | 11 | ExplicitPackageId |
| `Broiler.UI.CodeEditor` | `Broiler.UI.Extended/src/Abstractions/Text/Broiler.UI.CodeEditor/Broiler.UI.CodeEditor.csproj` | 3 | 4 | ExplicitPackageId |
| `Broiler.VM.Runtime` | `Broiler.VM/src/Broiler.VM.Runtime/Broiler.VM.Runtime.csproj` | 3 | 2 | ExplicitPackageId |
| `Broiler.UI.CodeEditor.Standard` | `Broiler.UI.Extended/src/Implementations/Standard/Text/Broiler.UI.CodeEditor.Standard/Broiler.UI.CodeEditor.Standard.csproj` | 3 | 0 | ExplicitPackageId |
| `Broiler.Input.Touch` | `Broiler.Input/src/Broiler.Input.Touch/Broiler.Input.Touch.csproj` | 2 | 163 | ExplicitPackageId |
| `Broiler.UI.Button` | `Broiler.UI/src/Abstractions/Commands/Broiler.UI.Button/Broiler.UI.Button.csproj` | 2 | 61 | ExplicitPackageId |
| `Broiler.UI.Edit` | `Broiler.UI/src/Abstractions/Text/Broiler.UI.Edit/Broiler.UI.Edit.csproj` | 2 | 59 | ExplicitPackageId |
| `Broiler.UI.ComboBox` | `Broiler.UI/src/Abstractions/ValueAndSelection/Broiler.UI.ComboBox/Broiler.UI.ComboBox.csproj` | 2 | 57 | ExplicitPackageId |
| `Broiler.CSS` | `Broiler.CSS/Broiler.CSS/Broiler.CSS.csproj` | 2 | 36 | MsBuildEvaluatedDefault |
| `Broiler.UI.RichEdit` | `Broiler.UI.Extended/src/Abstractions/Text/Broiler.UI.RichEdit/Broiler.UI.RichEdit.csproj` | 2 | 31 | ExplicitPackageId |
| `Broiler.UI.TabView` | `Broiler.UI/src/Abstractions/Layout/Broiler.UI.TabView/Broiler.UI.TabView.csproj` | 2 | 31 | ExplicitPackageId |
| `Broiler.UI.PrintPreview.Standard` | `Broiler.UI/src/Implementations/Standard/Content/Broiler.UI.PrintPreview.Standard/Broiler.UI.PrintPreview.Standard.csproj` | 2 | 29 | ExplicitPackageId |
| `Broiler.Media.Video` | `Broiler.Media/src/Broiler.Media.Video/Broiler.Media.Video.csproj` | 2 | 27 | MsBuildEvaluatedDefault |
| `Broiler.Media.Video.Windows` | `Broiler.Media/src/Broiler.Media.Video.Windows/Broiler.Media.Video.Windows.csproj` | 2 | 24 | MsBuildEvaluatedDefault |
| `Broiler.UI.ScanDialog` | `Broiler.UI.Shell/src/Abstractions/Shell/Broiler.UI.ScanDialog/Broiler.UI.ScanDialog.csproj` | 2 | 22 | ExplicitPackageId |
| `Broiler.Input.Scanner` | `Broiler.Input/src/Broiler.Input.Scanner/Broiler.Input.Scanner.csproj` | 2 | 20 | ExplicitPackageId |
| `Broiler.UI.TreeView` | `Broiler.UI/src/Abstractions/ValueAndSelection/Broiler.UI.TreeView/Broiler.UI.TreeView.csproj` | 2 | 18 | ExplicitPackageId |
| `Broiler.JavaScript.Modules` | `Broiler.JS/Broiler.JS/Broiler.JavaScript.Modules/Broiler.JavaScript.Modules.csproj` | 2 | 16 | MsBuildEvaluatedDefault |
| `Broiler.UI.Slider.Standard` | `Broiler.UI/src/Implementations/Standard/ValueAndSelection/Broiler.UI.Slider.Standard/Broiler.UI.Slider.Standard.csproj` | 2 | 16 | ExplicitPackageId |
| `Broiler.JSeal` | `Broiler.JSeal/Broiler.JSeal/Broiler.JSeal.csproj` | 2 | 15 | MsBuildEvaluatedDefault |
| `Broiler.Documents.Docx` | `Broiler.Documents.Codecs/src/Broiler.Documents.Docx/Broiler.Documents.Docx.csproj` | 2 | 13 | ExplicitPackageId |
| `Broiler.Documents.Markdown` | `Broiler.Documents.Codecs/src/Broiler.Documents.Markdown/Broiler.Documents.Markdown.csproj` | 2 | 13 | ExplicitPackageId |
| `Broiler.UI.ToggleButton.Standard` | `Broiler.UI/src/Implementations/Standard/Commands/Broiler.UI.ToggleButton.Standard/Broiler.UI.ToggleButton.Standard.csproj` | 2 | 11 | ExplicitPackageId |
| `Broiler.UI.Forms.Standard` | `Broiler.UI/src/Implementations/Standard/Layout/Broiler.UI.Forms.Standard/Broiler.UI.Forms.Standard.csproj` | 2 | 10 | ExplicitPackageId |
| `Broiler.UI.ProgressBar.Standard` | `Broiler.UI/src/Implementations/Standard/Content/Broiler.UI.ProgressBar.Standard/Broiler.UI.ProgressBar.Standard.csproj` | 2 | 10 | ExplicitPackageId |
| `Broiler.UI.ColorDialog.Standard` | `Broiler.UI.Shell/src/Implementations/Standard/Shell/Broiler.UI.ColorDialog.Standard/Broiler.UI.ColorDialog.Standard.csproj` | 2 | 9 | ExplicitPackageId |
| `Broiler.UI.FormatCodeView.Standard` | `Broiler.UI.Extended/src/Implementations/Standard/Text/Broiler.UI.FormatCodeView.Standard/Broiler.UI.FormatCodeView.Standard.csproj` | 2 | 9 | ExplicitPackageId |
| `Broiler.UI.RadioButton.Standard` | `Broiler.UI/src/Implementations/Standard/ValueAndSelection/Broiler.UI.RadioButton.Standard/Broiler.UI.RadioButton.Standard.csproj` | 2 | 8 | ExplicitPackageId |
| `Broiler.HTML.Image` | `Broiler.HTML/Source/Broiler.HTML.Image/Broiler.HTML.Image.csproj` | 2 | 6 | MsBuildEvaluatedDefault |
| `Broiler.HtmlBridge.Scripting` | `Broiler.HtmlBridge/src/Broiler.HtmlBridge.Scripting/Broiler.HtmlBridge.Scripting.csproj` | 2 | 6 | MsBuildEvaluatedDefault |
| `Broiler.Input.Keyboard.Android` | `Broiler.Input/src/Broiler.Input.Keyboard.Android/Broiler.Input.Keyboard.Android.csproj` | 2 | 4 | ExplicitPackageId |
| `Broiler.Input.Text.Android` | `Broiler.Input/src/Broiler.Input.Text.Android/Broiler.Input.Text.Android.csproj` | 2 | 4 | ExplicitPackageId |
| `Broiler.Input.Touch.Android` | `Broiler.Input/src/Broiler.Input.Touch.Android/Broiler.Input.Touch.Android.csproj` | 2 | 4 | ExplicitPackageId |
| `Broiler.VM.Abstractions` | `Broiler.VM/src/Broiler.VM.Abstractions/Broiler.VM.Abstractions.csproj` | 2 | 3 | ExplicitPackageId |
| `Broiler.VM.Binary` | `Broiler.VM/src/Broiler.VM.Binary/Broiler.VM.Binary.csproj` | 2 | 3 | ExplicitPackageId |
| `Broiler.VM.Profile.JavaScript` | `Broiler.VM/src/Broiler.VM.Profile.JavaScript/Broiler.VM.Profile.JavaScript.csproj` | 2 | 2 | MsBuildEvaluatedDefault |
| _… 101 additional internal packages in JSON export_ | | | | |

## 6. Unresolved, Limited, and Special Dependency Scenarios

### Diagnostic Counts by Code

| Code | Severity | Count |
| --- | --- | ---: |
| `CONDITIONAL_INACTIVE_REFERENCE` | Info | 70 |
| `DUPLICATE_PACKAGE_ID` | Warning | 1 |
| `EVALUATION_FALLBACK` | Warning | 2 |
| `MISSING_RESTORE_METADATA` | Warning | 47 |
| `PROJECT_OUTSIDE_SOLUTION` | Info | 40 |
| `UNRESOLVED_PACKAGE_VERSION` | Warning | 2 |
| `UNRESOLVED_PROJECT_REFERENCE` | Error | 47 |
| `XML_FALLBACK_PARSE_ERROR` | Error | 2 |

### Unresolved Project References (47)

- **SiteProbe** (`Broiler.JS/docs/evidence/sjl-12-001/catalogue/probes/js/SiteProbe.csproj`): ProjectReference '..\Broiler.JavaScript.All\Broiler.JavaScript.All.csproj' in 'SiteProbe' could not be resolved to an existing project in the repository.
- **SiteProbe** (`Broiler.JS/docs/evidence/sjl-12-001/catalogue/probes/js/SiteProbe.csproj`): ProjectReference '..\Broiler.JavaScript.ExpressionCompiler\Broiler.JavaScript.ExpressionCompiler.csproj' in 'SiteProbe' could not be resolved to an existing project in the repository.
- **SiteProbe** (`Broiler.JS/docs/evidence/sjl-12-001/catalogue/probes/js/SiteProbe.csproj`): ProjectReference '..\Broiler.JavaScript.Parser\Broiler.JavaScript.Parser.csproj' in 'SiteProbe' could not be resolved to an existing project in the repository.
- **SiteProbe** (`Broiler.JS/docs/evidence/sjl-12-001/catalogue/probes/js/SiteProbe.csproj`): ProjectReference '..\Broiler.JavaScript.Runtime\Broiler.JavaScript.Runtime.csproj' in 'SiteProbe' could not be resolved to an existing project in the repository.
- **SiteProbe** (`Broiler.JS/docs/evidence/sjl-12-001/catalogue/probes/vm/SiteProbe.csproj`): ProjectReference '..\..\Broiler.VM.Profile.JavaScript.Compiler\Broiler.VM.Profile.JavaScript.Compiler.csproj' in 'SiteProbe' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.ECMAScript/Broiler.ECMAScript.Algorithms/Broiler.ECMAScript.Algorithms.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.ECMAScript/Broiler.ECMAScript.Frontend/Broiler.ECMAScript.Frontend.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.ECMAScript/Broiler.ECMAScript.Generation/Broiler.ECMAScript.Generation.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.ECMAScript/Broiler.ECMAScript.Intl/Broiler.ECMAScript.Intl.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Ast/Broiler.JavaScript.Ast.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.BuiltIns/Broiler.JavaScript.BuiltIns.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Clr/Broiler.JavaScript.Clr.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Compiler/Broiler.JavaScript.Compiler.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Debugger/Broiler.JavaScript.Debugger.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Engine/Broiler.JavaScript.Engine.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.ExpressionCompiler/Broiler.JavaScript.ExpressionCompiler.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Expressions/Broiler.JavaScript.Expressions.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Extensions/Broiler.JavaScript.Extensions.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Globals/Broiler.JavaScript.Globals.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.LinqExpressions/Broiler.JavaScript.LinqExpressions.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.ModuleExtensions/Broiler.JavaScript.ModuleExtensions.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Modules/Broiler.JavaScript.Modules.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Parser/Broiler.JavaScript.Parser.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Portable.Compiler/Broiler.JavaScript.Portable.Compiler.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Portable/Broiler.JavaScript.Portable.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Runtime/Broiler.JavaScript.Runtime.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): ProjectReference '/home/user/js-w2base-build/69a8a13b/api/Broiler.JS/Broiler.JavaScript.Storage/Broiler.JavaScript.Storage.csproj' in 'api-lister.generated' could not be resolved to an existing project in the repository.
- **bridge-codes** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/scripts/bridge-codes/bridge-codes.csproj`): ProjectReference '/Broiler.ECMAScript/Broiler.ECMAScript.Frontend/Broiler.ECMAScript.Frontend.csproj' in 'bridge-codes' could not be resolved to an existing project in the repository.
- **bridge-codes** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/scripts/bridge-codes/bridge-codes.csproj`): ProjectReference '/Broiler.JS/Broiler.JavaScript.Ast/Broiler.JavaScript.Ast.csproj' in 'bridge-codes' could not be resolved to an existing project in the repository.
- **bridge-codes** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/scripts/bridge-codes/bridge-codes.csproj`): ProjectReference '/Broiler.JS/Broiler.JavaScript.Parser/Broiler.JavaScript.Parser.csproj' in 'bridge-codes' could not be resolved to an existing project in the repository.
- **bridge-codes** (`Broiler.JS/docs/evidence/sjl-14-001/base/part-c/scripts/bridge-codes/bridge-codes.csproj`): ProjectReference '/Broiler.ECMAScript/Broiler.ECMAScript.Frontend/Broiler.ECMAScript.Frontend.csproj' in 'bridge-codes' could not be resolved to an existing project in the repository.
- **bridge-codes** (`Broiler.JS/docs/evidence/sjl-14-001/base/part-c/scripts/bridge-codes/bridge-codes.csproj`): ProjectReference '/Broiler.JS/Broiler.JavaScript.Ast/Broiler.JavaScript.Ast.csproj' in 'bridge-codes' could not be resolved to an existing project in the repository.
- **bridge-codes** (`Broiler.JS/docs/evidence/sjl-14-001/base/part-c/scripts/bridge-codes/bridge-codes.csproj`): ProjectReference '/Broiler.JS/Broiler.JavaScript.Parser/Broiler.JavaScript.Parser.csproj' in 'bridge-codes' could not be resolved to an existing project in the repository.
- **parse-time** (`Broiler.JS/docs/evidence/sjl-14-001/base/part-c/scripts/parse-time/parse-time.csproj`): ProjectReference '/Broiler.ECMAScript/Broiler.ECMAScript.Frontend/Broiler.ECMAScript.Frontend.csproj' in 'parse-time' could not be resolved to an existing project in the repository.
- **parse-time** (`Broiler.JS/docs/evidence/sjl-14-001/base/part-c/scripts/parse-time/parse-time.csproj`): ProjectReference '/Broiler.JS/Broiler.JavaScript.Ast/Broiler.JavaScript.Ast.csproj' in 'parse-time' could not be resolved to an existing project in the repository.
- **parse-time** (`Broiler.JS/docs/evidence/sjl-14-001/base/part-c/scripts/parse-time/parse-time.csproj`): ProjectReference '/Broiler.JS/Broiler.JavaScript.Parser/Broiler.JavaScript.Parser.csproj' in 'parse-time' could not be resolved to an existing project in the repository.
- **Broiler.UI.WebAssembly.Demo** (`Broiler.UI/src/samples/WebAssembly/Broiler.UI.WebAssembly.Demo/Broiler.UI.WebAssembly.Demo.csproj`): ProjectReference 'd:\Broiler\Broiler.UI\src\samples\WebAssembly\Broiler.UI.WebAssembly.Demo\..\..\..\..\Broiler.Graphics\src\Broiler.Graphics.WebAssembly\Broiler.Graphics.WebAssembly.csproj' in 'Broiler.UI.WebAssembly.Demo' could not be resolved to an existing project in the repository.
- **Broiler.UI.WebAssembly.Demo** (`Broiler.UI/src/samples/WebAssembly/Broiler.UI.WebAssembly.Demo/Broiler.UI.WebAssembly.Demo.csproj`): ProjectReference 'd:\Broiler\Broiler.UI\src\samples\WebAssembly\Broiler.UI.WebAssembly.Demo\..\..\..\..\Broiler.Graphics\src\Broiler.Graphics\Broiler.Graphics.csproj' in 'Broiler.UI.WebAssembly.Demo' could not be resolved to an existing project in the repository.
- **Broiler.UI.WebAssembly.Demo** (`Broiler.UI/src/samples/WebAssembly/Broiler.UI.WebAssembly.Demo/Broiler.UI.WebAssembly.Demo.csproj`): ProjectReference 'd:\Broiler\Broiler.UI\src\samples\WebAssembly\Broiler.UI.WebAssembly.Demo\..\..\..\..\Broiler.Input\src\Broiler.Input.Keyboard\Broiler.Input.Keyboard.csproj' in 'Broiler.UI.WebAssembly.Demo' could not be resolved to an existing project in the repository.
- **Broiler.UI.WebAssembly.Demo** (`Broiler.UI/src/samples/WebAssembly/Broiler.UI.WebAssembly.Demo/Broiler.UI.WebAssembly.Demo.csproj`): ProjectReference 'd:\Broiler\Broiler.UI\src\samples\WebAssembly\Broiler.UI.WebAssembly.Demo\..\..\..\..\Broiler.Input\src\Broiler.Input.Mouse\Broiler.Input.Mouse.csproj' in 'Broiler.UI.WebAssembly.Demo' could not be resolved to an existing project in the repository.
- **Broiler.UI.WebAssembly.Demo** (`Broiler.UI/src/samples/WebAssembly/Broiler.UI.WebAssembly.Demo/Broiler.UI.WebAssembly.Demo.csproj`): ProjectReference 'd:\Broiler\Broiler.UI\src\samples\WebAssembly\Broiler.UI.WebAssembly.Demo\..\..\..\..\Broiler.Input\src\Broiler.Input.Text\Broiler.Input.Text.csproj' in 'Broiler.UI.WebAssembly.Demo' could not be resolved to an existing project in the repository.
- **Broiler.UI.WebAssembly.Demo** (`Broiler.UI/src/samples/WebAssembly/Broiler.UI.WebAssembly.Demo/Broiler.UI.WebAssembly.Demo.csproj`): ProjectReference 'd:\Broiler\Broiler.UI\src\samples\WebAssembly\Broiler.UI.WebAssembly.Demo\..\..\..\..\Broiler.Input\src\Broiler.Input\Broiler.Input.csproj' in 'Broiler.UI.WebAssembly.Demo' could not be resolved to an existing project in the repository.
- **Broiler.Cli.Tests** (`src/Broiler.Cli.Tests/Broiler.Cli.Tests.csproj`): ProjectReference '..\..\Broiler.Documents\src\Broiler.Documents.Docx\Broiler.Documents.Docx.csproj' in 'Broiler.Cli.Tests' could not be resolved to an existing project in the repository.
- **Broiler.Cli** (`src/Broiler.Cli/Broiler.Cli.csproj`): ProjectReference '..\..\Broiler.Documents\src\Broiler.Documents.Docx\Broiler.Documents.Docx.csproj' in 'Broiler.Cli' could not be resolved to an existing project in the repository.
- **Broiler.Cli** (`src/Broiler.Cli/Broiler.Cli.csproj`): ProjectReference '..\..\Broiler.Documents\src\Broiler.Documents.Html\Broiler.Documents.Html.csproj' in 'Broiler.Cli' could not be resolved to an existing project in the repository.
- **Broiler.Cli** (`src/Broiler.Cli/Broiler.Cli.csproj`): ProjectReference '..\..\Broiler.Documents\src\Broiler.Documents.Markdown\Broiler.Documents.Markdown.csproj' in 'Broiler.Cli' could not be resolved to an existing project in the repository.
- **Broiler.Cli** (`src/Broiler.Cli/Broiler.Cli.csproj`): ProjectReference '..\..\Broiler.Documents\src\Broiler.Documents.Rtf\Broiler.Documents.Rtf.csproj' in 'Broiler.Cli' could not be resolved to an existing project in the repository.

### Duplicate Package Identifiers (1)

- Duplicate PackageId 'api-lister' is produced by 2 packable projects: Broiler.JS/docs/evidence/sjl-0-001/api/api-lister.csproj, Broiler.JS/docs/evidence/sjl-14-001/api/api-lister.csproj.

### MSBuild Evaluation Fallbacks (XML Inspection) (2)

- **api-lister** (`Broiler.JS/docs/evidence/sjl-0-001/api/api-lister.csproj`): MSBuild evaluation failed; using XML fallback inspection: Die Projektdatei konnte nicht geladen werden. '<', hexadecimal value 0x3C, is an invalid attribute character. Line 11, position 32.  d:\Broiler\Broiler.JS\docs\evidence\sjl-0-001\api\api-lister.csproj
- **api-lister** (`Broiler.JS/docs/evidence/sjl-14-001/api/api-lister.csproj`): MSBuild evaluation failed; using XML fallback inspection: Die Projektdatei konnte nicht geladen werden. '<', hexadecimal value 0x3C, is an invalid attribute character. Line 11, position 32.  d:\Broiler\Broiler.JS\docs\evidence\sjl-14-001\api\api-lister.csproj

### Unresolved Package Versions (2)

- **parse-corpus-tests** (`Broiler.JS/docs/evidence/sjl-12-001/tools/parse-corpus-tests/parse-corpus-tests.csproj`): PackageReference 'xunit' has no inline Version and no matching PackageVersion in Directory.Packages.props.
- **LogParser.Tests** (`Broiler.JS/logs/LogParser.Tests/LogParser.Tests.csproj`): PackageReference 'xunit' has no inline Version and no matching PackageVersion in Directory.Packages.props.

### Conditional Inactive References (70)

- **Broiler.Browser.Core** (`Broiler.Browser/src/Broiler.Browser.Core/Broiler.Browser.Core.csproj`): Conditional PackageReference 'Broiler.HtmlBridge.Scripting.Vm' is inactive under current evaluation (Condition: '$(BroilerJavaScriptEngine)' == 'Vm').
- **Broiler.HtmlBridge.Tests** (`Broiler.HtmlBridge/tests/Broiler.HtmlBridge.Tests/Broiler.HtmlBridge.Tests.csproj`): Conditional ProjectReference '..\..\src\Broiler.HtmlBridge.Scripting.Vm\Broiler.HtmlBridge.Scripting.Vm.csproj' is inactive under current evaluation (Condition: '$(BroilerJavaScriptEngine)' == 'Vm').
- **Broiler.JavaScript.Architecture.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Ast.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.BuiltIns.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Clr.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Compiler.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Core.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Debugger.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Feature.Sample** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Integration.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.JSClassGenerator** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.ModuleExtensions.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Modules.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Parser.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Portable.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Runtime.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Storage.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Vectors.Tests** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.Engine.Benchmarks** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.NativeAotSample** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.StartupHost** (`Broiler.JS/Broiler.JS/Directory.Build.props`): Conditional PackageReference 'Microsoft.CodeAnalysis.BannedApiAnalyzers' is inactive under current evaluation (Condition: '$(BroilerHostCultureRules)' == 'true').
- **Broiler.JavaScript.StartupHost** (`Broiler.JS/Broiler.JS/samples/Broiler.JavaScript.StartupHost/Broiler.JavaScript.StartupHost.csproj`): Conditional ProjectReference '..\..\Broiler.JavaScript.Clr\Broiler.JavaScript.Clr.csproj' is inactive under current evaluation (Condition: '$(BroilerHostProfile)' == 'Full').
- **Broiler.JavaScript.StartupHost** (`Broiler.JS/Broiler.JS/samples/Broiler.JavaScript.StartupHost/Broiler.JavaScript.StartupHost.csproj`): Conditional ProjectReference '..\..\Broiler.JavaScript.Debugger\Broiler.JavaScript.Debugger.csproj' is inactive under current evaluation (Condition: '$(BroilerHostProfile)' == 'Full').
- **Broiler.JavaScript.StartupHost** (`Broiler.JS/Broiler.JS/samples/Broiler.JavaScript.StartupHost/Broiler.JavaScript.StartupHost.csproj`): Conditional ProjectReference '..\..\Broiler.JavaScript.Feature.Sample\Broiler.JavaScript.Feature.Sample.csproj' is inactive under current evaluation (Condition: '$(BroilerHostProfile)' == 'Full').
- **Broiler.JavaScript.StartupHost** (`Broiler.JS/Broiler.JS/samples/Broiler.JavaScript.StartupHost/Broiler.JavaScript.StartupHost.csproj`): Conditional ProjectReference '..\..\Broiler.JavaScript.ModuleExtensions\Broiler.JavaScript.ModuleExtensions.csproj' is inactive under current evaluation (Condition: '$(BroilerHostProfile)' == 'Full').
- **Broiler.JavaScript.StartupHost** (`Broiler.JS/Broiler.JS/samples/Broiler.JavaScript.StartupHost/Broiler.JavaScript.StartupHost.csproj`): Conditional ProjectReference '..\..\Broiler.JavaScript.Modules\Broiler.JavaScript.Modules.csproj' is inactive under current evaluation (Condition: '$(BroilerHostProfile)' == 'Full').
- **Broiler.JSeal.Tests** (`Broiler.JSeal/Broiler.JSeal.Tests/Broiler.JSeal.Tests.csproj`): Conditional ProjectReference '..\Broiler.JSeal.Vm\Broiler.JSeal.Vm.csproj' is inactive under current evaluation (Condition: '$(BroilerJavaScriptEngine)' == 'Vm').
- **Consumer** (`Broiler.JSeal/eng/package-consumer/Consumer.csproj`): Conditional PackageReference 'Broiler.JSeal.BroilerJs' is inactive under current evaluation (Condition: '$(Provider)' == 'Both').
- **Consumer** (`Broiler.JSeal/eng/package-consumer/Consumer.csproj`): Conditional PackageReference 'Broiler.JSeal.Vm' is inactive under current evaluation (Condition: '$(Provider)' == 'Both').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional PackageReference 'Broiler.Documents.Pdf' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional PackageReference 'Broiler.Documents.Pdf.Fonts' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional PackageReference 'Broiler.Documents.Pdf.Images' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional PackageReference 'Broiler.HTML.Core' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional PackageReference 'Broiler.HTML.Image' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional PackageReference 'Broiler.HTML.Image.Compat' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional PackageReference 'Broiler.Media.Image.Managed' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional PackageReference 'Broiler.Net' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional PackageReference 'Broiler.UI.Tooltip.Standard' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional ProjectReference '..\..\..\Broiler.Browser\src\Broiler.Browser.Core\Broiler.Browser.Core.csproj' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true' And '$(BroilerIncludeBrowser)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional ProjectReference '..\..\..\Broiler.Cells\src\Broiler.Cells.Controls\Broiler.Cells.Controls.csproj' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional ProjectReference '..\..\..\Broiler.Cells\src\Broiler.Cells.Core\Broiler.Cells.Core.csproj' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional ProjectReference '..\..\..\Broiler.Cells\src\Broiler.Cells.UI\Broiler.Cells.UI.csproj' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional ProjectReference '..\..\..\Broiler.Mail\src\Broiler.Mail.Application\Broiler.Mail.Application.csproj' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional ProjectReference '..\..\..\Broiler.Mail\src\Broiler.Mail.Core\Broiler.Mail.Core.csproj' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional ProjectReference '..\..\..\Broiler.Mail\src\Broiler.Mail.Infrastructure\Broiler.Mail.Infrastructure.csproj' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional ProjectReference '..\..\..\Broiler.Plate\src\Broiler.Plate\Broiler.Plate.Core.csproj' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Linux** (`Broiler.Launcher/src/Broiler.Launcher.Linux/Broiler.Launcher.Linux.csproj`): Conditional ProjectReference '..\..\..\Broiler.Writer\src\Broiler.Writer\Broiler.Writer.Core.csproj' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Windows** (`Broiler.Launcher/src/Broiler.Launcher.Windows/Broiler.Launcher.Windows.csproj`): Conditional PackageReference 'Broiler.Documents.Pdf' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- **Broiler.Launcher.Windows** (`Broiler.Launcher/src/Broiler.Launcher.Windows/Broiler.Launcher.Windows.csproj`): Conditional PackageReference 'Broiler.Documents.Pdf.Fonts' is inactive under current evaluation (Condition: '$(BroilerOfficeAllInOne)' == 'true').
- _… 20 additional entries (see `graph.json` `diagnostics` array for complete list)._

### Projects Missing Restore Metadata (`project.assets.json`) (47)

- **Http2AsyncProbe** (`Broiler.Browser/eng/Http2AsyncProbe/Http2AsyncProbe.csproj`): Restore metadata (obj/project.assets.json) not found for 'Http2AsyncProbe'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **SampleReports.Android** (`Broiler.Code/tests/broiler-code-phase0/fixture/targets/SampleReports.Android/SampleReports.Android.csproj`): Restore metadata (obj/project.assets.json) not found for 'SampleReports.Android'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **SampleReports.Web** (`Broiler.Code/tests/broiler-code-phase0/fixture/targets/SampleReports.Web/SampleReports.Web.csproj`): Restore metadata (obj/project.assets.json) not found for 'SampleReports.Web'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.JavaScript.Network** (`Broiler.JS/Broiler.JS/Broiler.JavaScript.Network/Broiler.JavaScript.Network.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.JavaScript.Network'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.JavaScript.NodePollyfill** (`Broiler.JS/Broiler.JS/Broiler.JavaScript.NodePollyfill/Broiler.JavaScript.NodePollyfill.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.JavaScript.NodePollyfill'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **api-lister** (`Broiler.JS/docs/evidence/sjl-0-001/api/api-lister.csproj`): Restore metadata (obj/project.assets.json) not found for 'api-lister'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **e2check** (`Broiler.JS/docs/evidence/sjl-11-001/after/part-e/e2check/e2check.csproj`): Restore metadata (obj/project.assets.json) not found for 'e2check'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **SiteProbe** (`Broiler.JS/docs/evidence/sjl-12-001/catalogue/probes/js/SiteProbe.csproj`): Restore metadata (obj/project.assets.json) not found for 'SiteProbe'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **SiteProbe** (`Broiler.JS/docs/evidence/sjl-12-001/catalogue/probes/vm/SiteProbe.csproj`): Restore metadata (obj/project.assets.json) not found for 'SiteProbe'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **parse-corpus-tests** (`Broiler.JS/docs/evidence/sjl-12-001/tools/parse-corpus-tests/parse-corpus-tests.csproj`): Restore metadata (obj/project.assets.json) not found for 'parse-corpus-tests'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **parse-corpus** (`Broiler.JS/docs/evidence/sjl-12-001/tools/parse-corpus/parse-corpus.csproj`): Restore metadata (obj/project.assets.json) not found for 'parse-corpus'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **frontend-corpus** (`Broiler.JS/docs/evidence/sjl-13-001/tools/frontend-corpus/frontend-corpus.csproj`): Restore metadata (obj/project.assets.json) not found for 'frontend-corpus'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **api-lister** (`Broiler.JS/docs/evidence/sjl-14-001/api/api-lister.csproj`): Restore metadata (obj/project.assets.json) not found for 'api-lister'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): Restore metadata (obj/project.assets.json) not found for 'api-lister.generated'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **bridge-codes** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/scripts/bridge-codes/bridge-codes.csproj`): Restore metadata (obj/project.assets.json) not found for 'bridge-codes'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **bridge-codes** (`Broiler.JS/docs/evidence/sjl-14-001/base/part-c/scripts/bridge-codes/bridge-codes.csproj`): Restore metadata (obj/project.assets.json) not found for 'bridge-codes'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **parse-time** (`Broiler.JS/docs/evidence/sjl-14-001/base/part-c/scripts/parse-time/parse-time.csproj`): Restore metadata (obj/project.assets.json) not found for 'parse-time'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **fuzz** (`Broiler.JS/docs/evidence/sjl-14-001/tools/fuzz/fuzz.csproj`): Restore metadata (obj/project.assets.json) not found for 'fuzz'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **obsolete-reader** (`Broiler.JS/docs/evidence/sjl-14-001/tools/obsolete-reader/obsolete-reader.csproj`): Restore metadata (obj/project.assets.json) not found for 'obsolete-reader'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **side-by-side** (`Broiler.JS/docs/evidence/sjl-14-001/tools/side-by-side/side-by-side.csproj`): Restore metadata (obj/project.assets.json) not found for 'side-by-side'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **LogParser.Tests** (`Broiler.JS/logs/LogParser.Tests/LogParser.Tests.csproj`): Restore metadata (obj/project.assets.json) not found for 'LogParser.Tests'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **LogParser** (`Broiler.JS/logs/LogParser/LogParser.csproj`): Restore metadata (obj/project.assets.json) not found for 'LogParser'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **BufferTransfer** (`Broiler.JSeal/diagnostics/I02-I04/BufferTransfer/BufferTransfer.csproj`): Restore metadata (obj/project.assets.json) not found for 'BufferTransfer'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **ProviderProbes** (`Broiler.JSeal/diagnostics/J00/ProviderProbes/ProviderProbes.csproj`): Restore metadata (obj/project.assets.json) not found for 'ProviderProbes'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **CallbackAllocations** (`Broiler.JSeal/diagnostics/J12/CallbackAllocations/CallbackAllocations.csproj`): Restore metadata (obj/project.assets.json) not found for 'CallbackAllocations'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **PublicApi** (`Broiler.JSeal/diagnostics/J15/PublicApi/PublicApi.csproj`): Restore metadata (obj/project.assets.json) not found for 'PublicApi'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Consumer** (`Broiler.JSeal/eng/package-consumer/Consumer.csproj`): Restore metadata (obj/project.assets.json) not found for 'Consumer'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Regex.ReferenceArms.FastPaths** (`Broiler.RegEx/tests/ReferenceArms/FastPaths/Regex.ReferenceArms.FastPaths.csproj`): Restore metadata (obj/project.assets.json) not found for 'Regex.ReferenceArms.FastPaths'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Regex.ReferenceArms.J** (`Broiler.RegEx/tests/ReferenceArms/J/Regex.ReferenceArms.J.csproj`): Restore metadata (obj/project.assets.json) not found for 'Regex.ReferenceArms.J'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Regex.ReferenceArms.S** (`Broiler.RegEx/tests/ReferenceArms/S/Regex.ReferenceArms.S.csproj`): Restore metadata (obj/project.assets.json) not found for 'Regex.ReferenceArms.S'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Regex.ReferenceArms.V** (`Broiler.RegEx/tests/ReferenceArms/V/Regex.ReferenceArms.V.csproj`): Restore metadata (obj/project.assets.json) not found for 'Regex.ReferenceArms.V'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.UI.CodeEditor** (`Broiler.UI.Extended/src/Abstractions/Text/Broiler.UI.CodeEditor/Broiler.UI.CodeEditor.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.UI.CodeEditor'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.UI.FormatCodeView** (`Broiler.UI.Extended/src/Abstractions/Text/Broiler.UI.FormatCodeView/Broiler.UI.FormatCodeView.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.UI.FormatCodeView'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.UI.CodeEditor.Standard** (`Broiler.UI.Extended/src/Implementations/Standard/Text/Broiler.UI.CodeEditor.Standard/Broiler.UI.CodeEditor.Standard.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.UI.CodeEditor.Standard'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.UI.FormatCodeView.Standard** (`Broiler.UI.Extended/src/Implementations/Standard/Text/Broiler.UI.FormatCodeView.Standard/Broiler.UI.FormatCodeView.Standard.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.UI.FormatCodeView.Standard'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.UI.RichEdit.Rtf** (`Broiler.UI.Extended/src/Integrations/RichEdit/Broiler.UI.RichEdit.Rtf/Broiler.UI.RichEdit.Rtf.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.UI.RichEdit.Rtf'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.UI.Extended.Standard.Tests** (`Broiler.UI.Extended/src/tests/Text/Broiler.UI.Extended.Standard.Tests/Broiler.UI.Extended.Standard.Tests.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.UI.Extended.Standard.Tests'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.UI.FormatCodeView.Standard.Tests** (`Broiler.UI.Extended/src/tests/Text/Broiler.UI.FormatCodeView.Standard.Tests/Broiler.UI.FormatCodeView.Standard.Tests.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.UI.FormatCodeView.Standard.Tests'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.UI.FormatCodeView.Tests** (`Broiler.UI.Extended/src/tests/Text/Broiler.UI.FormatCodeView.Tests/Broiler.UI.FormatCodeView.Tests.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.UI.FormatCodeView.Tests'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- **Broiler.UI.RichEdit.Rtf.Tests** (`Broiler.UI.Extended/src/tests/Text/Broiler.UI.RichEdit.Rtf.Tests/Broiler.UI.RichEdit.Rtf.Tests.csproj`): Restore metadata (obj/project.assets.json) not found for 'Broiler.UI.RichEdit.Rtf.Tests'. Dependencies are reported from MSBuild declarations only; transitive NuGet packages cannot be verified without restore.
- _… 7 additional entries (see `graph.json` `diagnostics` array for complete list)._

### Projects Outside Solution Files (40)

- **Http2AsyncProbe** (`Broiler.Browser/eng/Http2AsyncProbe/Http2AsyncProbe.csproj`): Project 'Http2AsyncProbe' is not included in any discovered .sln or .slnx file.
- **Calc** (`Broiler.Documents.Codecs/test-results/doc-m3-digests/Calc.csproj`): Project 'Calc' is not included in any discovered .sln or .slnx file.
- **Smoke** (`Broiler.Documents.Codecs/test-results/m4-writer-smoke/Smoke.csproj`): Project 'Smoke' is not included in any discovered .sln or .slnx file.
- **Broiler.JavaScript.Network** (`Broiler.JS/Broiler.JS/Broiler.JavaScript.Network/Broiler.JavaScript.Network.csproj`): Project 'Broiler.JavaScript.Network' is not included in any discovered .sln or .slnx file.
- **Broiler.JavaScript.NodePollyfill** (`Broiler.JS/Broiler.JS/Broiler.JavaScript.NodePollyfill/Broiler.JavaScript.NodePollyfill.csproj`): Project 'Broiler.JavaScript.NodePollyfill' is not included in any discovered .sln or .slnx file.
- **api-lister** (`Broiler.JS/docs/evidence/sjl-0-001/api/api-lister.csproj`): Project 'api-lister' is not included in any discovered .sln or .slnx file.
- **e2check** (`Broiler.JS/docs/evidence/sjl-11-001/after/part-e/e2check/e2check.csproj`): Project 'e2check' is not included in any discovered .sln or .slnx file.
- **SiteProbe** (`Broiler.JS/docs/evidence/sjl-12-001/catalogue/probes/js/SiteProbe.csproj`): Project 'SiteProbe' is not included in any discovered .sln or .slnx file.
- **SiteProbe** (`Broiler.JS/docs/evidence/sjl-12-001/catalogue/probes/vm/SiteProbe.csproj`): Project 'SiteProbe' is not included in any discovered .sln or .slnx file.
- **parse-corpus-tests** (`Broiler.JS/docs/evidence/sjl-12-001/tools/parse-corpus-tests/parse-corpus-tests.csproj`): Project 'parse-corpus-tests' is not included in any discovered .sln or .slnx file.
- **parse-corpus** (`Broiler.JS/docs/evidence/sjl-12-001/tools/parse-corpus/parse-corpus.csproj`): Project 'parse-corpus' is not included in any discovered .sln or .slnx file.
- **frontend-corpus** (`Broiler.JS/docs/evidence/sjl-13-001/tools/frontend-corpus/frontend-corpus.csproj`): Project 'frontend-corpus' is not included in any discovered .sln or .slnx file.
- **api-lister** (`Broiler.JS/docs/evidence/sjl-14-001/api/api-lister.csproj`): Project 'api-lister' is not included in any discovered .sln or .slnx file.
- **api-lister.generated** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/part-h/api-lister.generated.csproj`): Project 'api-lister.generated' is not included in any discovered .sln or .slnx file.
- **bridge-codes** (`Broiler.JS/docs/evidence/sjl-14-001/base/local/scripts/bridge-codes/bridge-codes.csproj`): Project 'bridge-codes' is not included in any discovered .sln or .slnx file.
- **bridge-codes** (`Broiler.JS/docs/evidence/sjl-14-001/base/part-c/scripts/bridge-codes/bridge-codes.csproj`): Project 'bridge-codes' is not included in any discovered .sln or .slnx file.
- **parse-time** (`Broiler.JS/docs/evidence/sjl-14-001/base/part-c/scripts/parse-time/parse-time.csproj`): Project 'parse-time' is not included in any discovered .sln or .slnx file.
- **fuzz** (`Broiler.JS/docs/evidence/sjl-14-001/tools/fuzz/fuzz.csproj`): Project 'fuzz' is not included in any discovered .sln or .slnx file.
- **obsolete-reader** (`Broiler.JS/docs/evidence/sjl-14-001/tools/obsolete-reader/obsolete-reader.csproj`): Project 'obsolete-reader' is not included in any discovered .sln or .slnx file.
- **side-by-side** (`Broiler.JS/docs/evidence/sjl-14-001/tools/side-by-side/side-by-side.csproj`): Project 'side-by-side' is not included in any discovered .sln or .slnx file.
- **BufferTransfer** (`Broiler.JSeal/diagnostics/I02-I04/BufferTransfer/BufferTransfer.csproj`): Project 'BufferTransfer' is not included in any discovered .sln or .slnx file.
- **ProviderProbes** (`Broiler.JSeal/diagnostics/J00/ProviderProbes/ProviderProbes.csproj`): Project 'ProviderProbes' is not included in any discovered .sln or .slnx file.
- **CallbackAllocations** (`Broiler.JSeal/diagnostics/J12/CallbackAllocations/CallbackAllocations.csproj`): Project 'CallbackAllocations' is not included in any discovered .sln or .slnx file.
- **PublicApi** (`Broiler.JSeal/diagnostics/J15/PublicApi/PublicApi.csproj`): Project 'PublicApi' is not included in any discovered .sln or .slnx file.
- **Consumer** (`Broiler.JSeal/eng/package-consumer/Consumer.csproj`): Project 'Consumer' is not included in any discovered .sln or .slnx file.
- **Broiler.Mail.ImageNetworkProbe** (`Broiler.Mail/eng/Broiler.Mail.ImageNetworkProbe/Broiler.Mail.ImageNetworkProbe.csproj`): Project 'Broiler.Mail.ImageNetworkProbe' is not included in any discovered .sln or .slnx file.
- **Broiler.Mail.NetSessionProbe** (`Broiler.Mail/eng/Broiler.Mail.NetSessionProbe/Broiler.Mail.NetSessionProbe.csproj`): Project 'Broiler.Mail.NetSessionProbe' is not included in any discovered .sln or .slnx file.
- **Broiler.Mail.ProtocolProbe** (`Broiler.Mail/eng/Broiler.Mail.ProtocolProbe/Broiler.Mail.ProtocolProbe.csproj`): Project 'Broiler.Mail.ProtocolProbe' is not included in any discovered .sln or .slnx file.
- **Broiler.Mail.ProviderProbe** (`Broiler.Mail/eng/Broiler.Mail.ProviderProbe/Broiler.Mail.ProviderProbe.csproj`): Project 'Broiler.Mail.ProviderProbe' is not included in any discovered .sln or .slnx file.
- **Broiler.Mail.StorageProbe** (`Broiler.Mail/eng/Broiler.Mail.StorageProbe/Broiler.Mail.StorageProbe.csproj`): Project 'Broiler.Mail.StorageProbe' is not included in any discovered .sln or .slnx file.
- **Regex.ReferenceArms.FastPaths** (`Broiler.RegEx/tests/ReferenceArms/FastPaths/Regex.ReferenceArms.FastPaths.csproj`): Project 'Regex.ReferenceArms.FastPaths' is not included in any discovered .sln or .slnx file.
- **Regex.ReferenceArms.J** (`Broiler.RegEx/tests/ReferenceArms/J/Regex.ReferenceArms.J.csproj`): Project 'Regex.ReferenceArms.J' is not included in any discovered .sln or .slnx file.
- **Regex.ReferenceArms.S** (`Broiler.RegEx/tests/ReferenceArms/S/Regex.ReferenceArms.S.csproj`): Project 'Regex.ReferenceArms.S' is not included in any discovered .sln or .slnx file.
- **Regex.ReferenceArms.V** (`Broiler.RegEx/tests/ReferenceArms/V/Regex.ReferenceArms.V.csproj`): Project 'Regex.ReferenceArms.V' is not included in any discovered .sln or .slnx file.
- **Unicode.ReferenceArms** (`Broiler.Unicode/tests/Unicode.ReferenceArms/Unicode.ReferenceArms.csproj`): Project 'Unicode.ReferenceArms' is not included in any discovered .sln or .slnx file.
- **Broiler.VM.Sample.FeedConsumer** (`Broiler.VM/samples/Broiler.VM.Sample.FeedConsumer/Broiler.VM.Sample.FeedConsumer.csproj`): Project 'Broiler.VM.Sample.FeedConsumer' is not included in any discovered .sln or .slnx file.
- **Broiler.VM.Sample.JavaScriptConsumer** (`Broiler.VM/samples/Broiler.VM.Sample.JavaScriptConsumer/Broiler.VM.Sample.JavaScriptConsumer.csproj`): Project 'Broiler.VM.Sample.JavaScriptConsumer' is not included in any discovered .sln or .slnx file.
- **Broiler.Octane.JintHost** (`tests/octane/jint-host/Broiler.Octane.JintHost.csproj`): Project 'Broiler.Octane.JintHost' is not included in any discovered .sln or .slnx file.
- **ContractSample** (`tests/office-web/contract-sample/ContractSample.csproj`): Project 'ContractSample' is not included in any discovered .sln or .slnx file.
- **WriterFixtures** (`tests/office-web/writer-fixtures/WriterFixtures.csproj`): Project 'WriterFixtures' is not included in any discovered .sln or .slnx file.

