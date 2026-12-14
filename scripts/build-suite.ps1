[CmdletBinding()]
param(
    [string] $Version,
    [Parameter(Mandatory = $true)][string] $OutputRoot,
    [ValidateSet('win-x64', 'linux-x64')][string] $Rid = $(if ($IsWindows) { 'win-x64' } else { 'linux-x64' }),
    [switch] $RequireClean,
    [string] $LockFile,
    [string] $Launcher,
    [string] $CacheDirectory = (Join-Path ([IO.Path]::GetTempPath()) 'broiler-suite-artifacts'),
    [switch] $Offline,
    [switch] $TarGz
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$repoRoot = Split-Path $PSScriptRoot -Parent
if (!$LockFile) {
    $linuxLock = Join-Path $repoRoot 'suite.lock.linux.json'
    $suiteLock = Join-Path $repoRoot 'suite.lock.json'
    $LockFile = if ($Rid -eq 'linux-x64' -and (Test-Path -LiteralPath $linuxLock)) {
        $linuxLock
    } elseif (Test-Path -LiteralPath $suiteLock) {
        $suiteLock
    } elseif ($Rid -eq 'linux-x64' -and (Test-Path -LiteralPath (Join-Path $repoRoot 'office.lock.linux.json'))) {
        Join-Path $repoRoot 'office.lock.linux.json'
    } else {
        Join-Path $repoRoot 'office.lock.json'
    }
}
$output = [IO.Path]::GetFullPath($OutputRoot)
if (Test-Path -LiteralPath $output) { throw 'Suite build output must be a new directory.' }
$commit = (& git -C $repoRoot rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) { throw 'Cannot resolve source commit.' }
$dirty = @(& git -C $repoRoot status --porcelain).Count -ne 0
if ($RequireClean -and $dirty) { throw 'Release builds require a clean committed source tree.' }
$locked = Get-Content -Raw -LiteralPath $LockFile | ConvertFrom-Json
foreach ($component in @($locked.components)) {
    if ($component.id -in @('fond', 'fonds', 'code')) {
        throw "Excluded experimental product '$($component.id)' cannot appear in suite lockfile."
    }
}
if ($Version -and $Version -ne $locked.suite) { throw 'The Suite version must match the reviewed lockfile.' }
if ($RequireClean -and $Offline) { throw 'Release builds cannot use an offline rehearsal.' }
$arguments = @(
    (Join-Path $PSScriptRoot 'office_artifacts.py'),
    'assemble',
    (Resolve-Path -LiteralPath $LockFile).Path,
    '--output', (Join-Path $output 'package'),
    '--cache', [IO.Path]::GetFullPath($CacheDirectory),
    '--commit', $commit
)
if ($Offline) { $arguments += '--offline' }
if ($TarGz) { $arguments += '--tar-gz' }
if ($Launcher) { $arguments += @('--launcher', (Resolve-Path -LiteralPath $Launcher).Path) }
& python @arguments
if ($LASTEXITCODE -ne 0) { throw 'Artifact-first Suite assembly failed. No product is rebuilt as a fallback.' }
Write-Output "Suite assets: $(Join-Path $output 'package/assets')"
