[CmdletBinding()]
param(
    [switch] $Verify
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$manifestPath = Join-Path $repositoryRoot 'eng/solutions.json'
$manifest = Get-Content -Raw -LiteralPath $manifestPath | ConvertFrom-Json

# Every component repository carries nested checkouts of the components it depends on so that
# it still builds standalone. Composed here, those nested copies duplicate a top-level
# checkout, so a solution generated straight from the reference graph would list the same
# assembly under several paths. Each entry folds one <parent>/<nested> spelling onto the
# checkout it duplicates.
#
# The table is applied REPEATEDLY rather than once, so a path nested more than one level deep
# (Broiler.Writer/Broiler.UI/Broiler.Graphics/... is three) collapses through the same
# single-hop entries instead of needing an entry per deep path. Every value is shorter than
# its key, so the rewrite strictly shortens the path and the loop always terminates.
#
# A prefix match is used rather than "the last segment that names a component" because
# component repositories contain directories that repeat their own name and are NOT separate
# checkouts - Broiler.JS/Broiler.JS/ and Broiler.Graphics/src/Broiler.Graphics/ among them.
$duplicateCheckoutMappings = [ordered]@{
    'Broiler.JS/Broiler.Regex/Broiler.Unicode/' = 'Broiler.JS/Broiler.Unicode/'
    'Broiler.Browser/Broiler.CSS/' = 'Broiler.CSS/'
    'Broiler.Browser/Broiler.DOM/' = 'Broiler.DOM/'
    'Broiler.Browser/Broiler.Graphics/' = 'Broiler.Graphics/'
    'Broiler.Browser/Broiler.HTML/' = 'Broiler.HTML/'
    'Broiler.Browser/Broiler.Input/' = 'Broiler.Input/'
    'Broiler.Browser/Broiler.JS/' = 'Broiler.JS/'
    'Broiler.Browser/Broiler.Media/' = 'Broiler.Media/'
    'Broiler.Browser/Broiler.UI/' = 'Broiler.UI/'
    'Broiler.CSS/Broiler.DOM/' = 'Broiler.DOM/'
    'Broiler.Documents/Broiler.DOM/' = 'Broiler.DOM/'
    'Broiler.Documents/Broiler.Graphics/' = 'Broiler.Graphics/'
    'Broiler.Graphics/Broiler.Input/' = 'Broiler.Input/'
    'Broiler.Graphics/Broiler.Media/' = 'Broiler.Media/'
    'Broiler.HTML/Broiler.Graphics/' = 'Broiler.Graphics/'
    'Broiler.Media/Broiler.Graphics/' = 'Broiler.Graphics/'
    'Broiler.UI/Broiler.Documents/' = 'Broiler.Documents/'
    'Broiler.UI/Broiler.Graphics/' = 'Broiler.Graphics/'
    'Broiler.UI/Broiler.Input/' = 'Broiler.Input/'
    'Broiler.Writer/Broiler.DOM/' = 'Broiler.DOM/'
    'Broiler.Writer/Broiler.Documents/' = 'Broiler.Documents/'
    'Broiler.Writer/Broiler.Graphics/' = 'Broiler.Graphics/'
    'Broiler.Writer/Broiler.Input/' = 'Broiler.Input/'
    'Broiler.Writer/Broiler.Media/' = 'Broiler.Media/'
    'Broiler.Writer/Broiler.UI/' = 'Broiler.UI/'
}

# Conditions that are false in a default build. A reference behind one of them is not part of
# the closure, so it does not belong in a solution.
#
# Broiler.Writer takes Broiler.UI.RichEdit.Standard as a package. Only a build that sets
# UseBroilerUiSource takes it from the checkout that $(BroilerUiSourceRoot) names instead.
$inactiveReferenceConditions = @(
    "'`$(UseBroilerUiSource)' == 'true'"
)

$referenceCache = @{}

function Convert-ToRepositoryPath {
    param(
        [Parameter(Mandatory)]
        [string] $FullPath
    )

    $normalizedFullPath = [IO.Path]::GetFullPath($FullPath)
    $rootPrefix = $repositoryRoot.TrimEnd('\', '/') + [IO.Path]::DirectorySeparatorChar
    if (-not $normalizedFullPath.StartsWith($rootPrefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Project path escapes the repository: $normalizedFullPath"
    }
    $relativePath = $normalizedFullPath.Substring($rootPrefix.Length).Replace('\', '/')

    # Fold to a fixed point: one pass only strips the outermost nesting level.
    for ($pass = 0; $pass -lt 16; $pass++) {
        $foldedThisPass = $false
        foreach ($mapping in $duplicateCheckoutMappings.GetEnumerator()) {
            if ($relativePath.StartsWith($mapping.Key, [StringComparison]::OrdinalIgnoreCase)) {
                $relativePath = $mapping.Value + $relativePath.Substring($mapping.Key.Length)
                $foldedThisPass = $true
                break
            }
        }
        if (-not $foldedThisPass) {
            break
        }
    }

    $canonicalFullPath = Join-Path $repositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $canonicalFullPath -PathType Leaf)) {
        throw "Project does not exist: $relativePath"
    }

    return $relativePath
}

function Resolve-ProjectReference {
    param(
        [Parameter(Mandatory)]
        [string] $ProjectPath,

        [Parameter(Mandatory)]
        [string] $Include
    )

    $projectFullPath = Join-Path $repositoryRoot $ProjectPath
    $projectDirectory = Split-Path -Parent $projectFullPath

    $resolvedInclude = $Include
    $resolvedInclude = $resolvedInclude.Replace(
        '$(MSBuildThisFileDirectory)',
        $projectDirectory + [IO.Path]::DirectorySeparatorChar)

    # Broiler.Regex prefers a Broiler.Unicode checkout nested beside it and falls back to the
    # one Broiler.JS owns. Both gitlinks point at the same commit, and the mapping table folds
    # the nested spelling onto Broiler.JS/Broiler.Unicode anyway, so resolve to the fallback.
    $resolvedInclude = $resolvedInclude.Replace(
        '$(BroilerUnicodeRoot)',
        (Join-Path $repositoryRoot 'Broiler.JS/Broiler.Unicode/'))

    if ($resolvedInclude.Contains('$(')) {
        throw "Unsupported property in ProjectReference '$Include' from '$ProjectPath'."
    }

    if (-not [IO.Path]::IsPathRooted($resolvedInclude)) {
        $resolvedInclude = Join-Path $projectDirectory $resolvedInclude
    }

    return Convert-ToRepositoryPath -FullPath $resolvedInclude
}

function Get-ProjectReferences {
    param(
        [Parameter(Mandatory)]
        [string] $ProjectPath
    )

    if ($referenceCache.ContainsKey($ProjectPath)) {
        return @($referenceCache[$ProjectPath])
    }

    $projectFullPath = Join-Path $repositoryRoot $ProjectPath
    [xml] $project = Get-Content -Raw -LiteralPath $projectFullPath
    $references = @(
        $project.SelectNodes('//ProjectReference[@Include]') |
            Where-Object { $_.GetAttribute('Condition') -notin $inactiveReferenceConditions } |
            ForEach-Object {
                foreach ($include in ([string] $_.Include).Split(';', [StringSplitOptions]::RemoveEmptyEntries)) {
                    Resolve-ProjectReference -ProjectPath $ProjectPath -Include $include
                }
            } |
            Sort-Object -Unique
    )

    $referenceCache[$ProjectPath] = $references
    return @($references)
}

function Get-ProjectClosure {
    param(
        [Parameter(Mandatory)]
        [string[]] $Roots
    )

    $pending = [Collections.Generic.Queue[string]]::new()
    $visited = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)

    foreach ($root in $Roots) {
        $pending.Enqueue((Convert-ToRepositoryPath -FullPath (Join-Path $repositoryRoot $root)))
    }

    while ($pending.Count -gt 0) {
        $projectPath = $pending.Dequeue()
        if (-not $visited.Add($projectPath)) {
            continue
        }

        foreach ($reference in Get-ProjectReferences -ProjectPath $projectPath) {
            $pending.Enqueue($reference)
        }
    }

    return @($visited | Sort-Object)
}

function Convert-ToXmlAttribute {
    param(
        [Parameter(Mandatory)]
        [string] $Value
    )

    return [Security.SecurityElement]::Escape($Value)
}

function New-SolutionText {
    param(
        [Parameter(Mandatory)]
        [pscustomobject] $Definition,

        [Parameter(Mandatory)]
        [string[]] $Projects
    )

    $rootSet = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($root in $Definition.roots) {
        [void] $rootSet.Add((Convert-ToRepositoryPath -FullPath (Join-Path $repositoryRoot $root)))
    }

    # Build types beside Debug and Release. The projects an entry names build with it, all
    # others as the type in otherProjects. They live in the manifest for the same reason as
    # the deploy flags below.
    $buildTypes = @($Definition.buildTypes | Where-Object { $null -ne $_ })
    foreach ($buildType in $buildTypes) {
        foreach ($project in $buildType.projects) {
            if ($project -notin $Projects) {
                throw (
                    "$($Definition.path) declares the build type '$($buildType.name)' for " +
                    "'$project', which is not in its project closure.")
            }
        }
    }

    # Solution-level deploy flags. Visual Studio's F5 and `msbuild /t:Deploy` on
    # the solution use these to install an application head; `dotnet build` does
    # not, which is why nothing in CI depends on them. They live in the manifest
    # rather than in the .slnx because a hand-edit to a generated file is silently
    # reverted by the next generator run.
    $deployByProject = @{}
    foreach ($entry in @($Definition.deploy)) {
        if ($null -eq $entry) {
            continue
        }

        $deployProject = Convert-ToRepositoryPath -FullPath (Join-Path $repositoryRoot $entry.project)
        if ($deployProject -notin $Projects) {
            throw (
                "$($Definition.path) declares a deploy entry for '$($entry.project)', " +
                'which is not in its project closure.')
        }

        $solutionExpression = [string] $entry.solution
        if ([string]::IsNullOrWhiteSpace($solutionExpression)) {
            throw "$($Definition.path) declares a deploy entry for '$($entry.project)' with no solution expression."
        }

        $deployByProject[$deployProject] = $solutionExpression
    }

    $groups = [ordered]@{}
    $groups['Entry points'] = @($Projects | Where-Object { $rootSet.Contains($_) })
    foreach ($project in $Projects | Where-Object { -not $rootSet.Contains($_) }) {
        $topLevelDirectory = $project.Split('/')[0]
        $groupName = "Dependencies/$topLevelDirectory"
        if (-not $groups.Contains($groupName)) {
            $groups[$groupName] = @()
        }
        $groups[$groupName] += $project
    }

    $lines = [Collections.Generic.List[string]]::new()
    $lines.Add('<Solution>')
    $lines.Add('  <!-- Generated from eng/solutions.json by scripts/update-solutions.ps1. -->')
    $lines.Add('  <Configurations>')
    $lines.Add('    <BuildType Name="Debug" />')
    $lines.Add('    <BuildType Name="Release" />')
    foreach ($buildType in $buildTypes) {
        $buildTypeName = Convert-ToXmlAttribute -Value $buildType.name
        $lines.Add("    <BuildType Name=`"$buildTypeName`" />")
    }
    $lines.Add('  </Configurations>')

    foreach ($group in $groups.GetEnumerator()) {
        if ($group.Value.Count -eq 0) {
            continue
        }

        $folderName = Convert-ToXmlAttribute -Value "/$($group.Key)/"
        $lines.Add("  <Folder Name=`"$folderName`">")
        foreach ($project in $group.Value | Sort-Object) {
            $projectPath = Convert-ToXmlAttribute -Value $project
            $settings = @(
                foreach ($buildType in $buildTypes | Where-Object { $project -notin $_.projects }) {
                    $solutionType = Convert-ToXmlAttribute -Value "$($buildType.name)|*"
                    $projectType = Convert-ToXmlAttribute -Value $buildType.otherProjects
                    "      <BuildType Solution=`"$solutionType`" Project=`"$projectType`" />"
                }
                if ($deployByProject.ContainsKey($project)) {
                    $deploySolution = Convert-ToXmlAttribute -Value $deployByProject[$project]
                    "      <Deploy Solution=`"$deploySolution`" />"
                }
            )
            if ($settings.Count -gt 0) {
                $lines.Add("    <Project Path=`"$projectPath`">")
                foreach ($setting in $settings) {
                    $lines.Add($setting)
                }
                $lines.Add('    </Project>')
            }
            else {
                $lines.Add("    <Project Path=`"$projectPath`" />")
            }
        }
        $lines.Add('  </Folder>')
    }

    $lines.Add('</Solution>')
    return ($lines -join "`n") + "`n"
}

$manifestSolutionPaths = @($manifest.solutions | ForEach-Object { [string] $_.path })
$duplicateManifestPaths = @(
    $manifestSolutionPaths |
        Group-Object |
        Where-Object Count -gt 1 |
        ForEach-Object Name
)
if ($duplicateManifestPaths.Count -gt 0) {
    throw "Duplicate solution paths in eng/solutions.json:`n  $($duplicateManifestPaths -join "`n  ")"
}

$testRootOwners = @{}
foreach ($definition in $manifest.solutions | Where-Object path -Like '*.Tests.slnx') {
    foreach ($root in $definition.roots) {
        $canonicalRoot = Convert-ToRepositoryPath -FullPath (Join-Path $repositoryRoot $root)
        if ($testRootOwners.ContainsKey($canonicalRoot)) {
            throw (
                "Test root '$canonicalRoot' belongs to both " +
                "'$($testRootOwners[$canonicalRoot])' and '$($definition.path)'.")
        }
        $testRootOwners[$canonicalRoot] = $definition.path
    }
}

$topLevelSolutions = @(
    Get-ChildItem -LiteralPath $repositoryRoot -Filter '*.slnx' -File |
        ForEach-Object { $_.Name } |
        Sort-Object
)
$unexpectedSolutions = @(
    $topLevelSolutions |
        Where-Object { $_ -notin $manifestSolutionPaths }
)
if ($unexpectedSolutions.Count -gt 0) {
    throw "Top-level solution files are not declared in eng/solutions.json:`n  $($unexpectedSolutions -join "`n  ")"
}

$errors = [Collections.Generic.List[string]]::new()
$utf8WithoutBom = [Text.UTF8Encoding]::new($false)

foreach ($definition in $manifest.solutions) {
    $solutionPath = Join-Path $repositoryRoot $definition.path
    $projects = Get-ProjectClosure -Roots @($definition.roots)

    if ($definition.path -notlike '*.Tests.slnx' -and
        $definition.path -ne 'Broiler.Benchmarks.slnx') {
        $qualityProjects = @(
            $projects |
                Where-Object { $_ -match '(?i)\.(Tests|Benchmarks)\.csproj$' }
        )
        if ($qualityProjects.Count -gt 0) {
            $errors.Add(
                "$($definition.path) includes test or benchmark projects: " +
                ($qualityProjects -join ', '))
        }
    }

    foreach ($pattern in @(
        $definition.forbiddenProjectPatterns |
            Where-Object { -not [string]::IsNullOrWhiteSpace([string] $_) }
    )) {
        $violations = @($projects | Where-Object { $_ -match $pattern })
        if ($violations.Count -gt 0) {
            $errors.Add(
                "$($definition.path) crosses a declared platform boundary for '$pattern': " +
                ($violations -join ', '))
        }
    }

    $expectedText = New-SolutionText -Definition $definition -Projects $projects
    if ($Verify) {
        if (-not (Test-Path -LiteralPath $solutionPath -PathType Leaf)) {
            $errors.Add("$($definition.path) is missing. Run scripts/update-solutions.ps1.")
            continue
        }

        $actualText = [IO.File]::ReadAllText($solutionPath).Replace("`r`n", "`n")
        if ($actualText -ne $expectedText) {
            $errors.Add("$($definition.path) is stale. Run scripts/update-solutions.ps1.")
        }
    }
    else {
        [IO.File]::WriteAllText($solutionPath, $expectedText, $utf8WithoutBom)
        Write-Host ("Updated {0} ({1} roots, {2} projects)." -f
            $definition.path,
            @($definition.roots).Count,
            $projects.Count)
    }
}

if ($errors.Count -gt 0) {
    throw "Solution verification failed:`n  $($errors -join "`n  ")"
}

if ($Verify) {
    Write-Host "Verified $($manifest.solutions.Count) focused solutions against eng/solutions.json."
}
