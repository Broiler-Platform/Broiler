[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Offline', 'Online')][string] $Mode,
    [Parameter(Mandatory)][string] $Archive,
    [string] $AssetsDirectory,
    [string] $WorkingRoot = (Join-Path ([IO.Path]::GetTempPath()) ("broiler-suite-smoke-" + [guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Add-Type -AssemblyName System.IO.Compression.FileSystem -ErrorAction SilentlyContinue

$isWindows = [System.OperatingSystem]::IsWindows()
$exeName = if ($isWindows) { 'Broiler.Launcher.Windows.exe' } else { 'Broiler.Launcher.Linux' }
$root = [IO.Path]::GetFullPath($WorkingRoot)
New-Item -ItemType Directory -Force -Path $root | Out-Null

function Invoke-CheckedProcess {
    param(
        [Parameter(Mandatory)][string] $FilePath,
        [string[]] $ArgumentList = @(),
        [string] $WorkingDirectory,
        [hashtable] $EnvironmentOverrides
    )
    $psi = [System.Diagnostics.ProcessStartInfo]::new($FilePath)
    $psi.WorkingDirectory = if ($WorkingDirectory) { $WorkingDirectory } else { Split-Path -Parent $FilePath }
    $psi.UseShellExecute = $false
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    foreach ($arg in $ArgumentList) { $psi.ArgumentList.Add($arg) }
    if ($EnvironmentOverrides) {
        foreach ($entry in $EnvironmentOverrides.GetEnumerator()) {
            $psi.Environment[$entry.Key] = [string]$entry.Value
        }
    }
    $proc = [System.Diagnostics.Process]::Start($psi)
    if ($null -eq $proc) { throw "Failed to start $FilePath" }
    $stdout = $proc.StandardOutput.ReadToEnd()
    $stderr = $proc.StandardError.ReadToEnd()
    $proc.WaitForExit()
    if ($proc.ExitCode -ne 0) {
        throw "Process '$FilePath $($ArgumentList -join ' ')' exited with $($proc.ExitCode): $stderr $stdout"
    }
    return $stdout
}

try {
    $extractDir = Join-Path $root 'extract'
    [IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path -LiteralPath $Archive).Path, $extractDir)

    $launcher = Get-ChildItem -LiteralPath $extractDir -Recurse -File -Filter $exeName | Select-Object -First 1
    if ($null -eq $launcher) { throw "Suite launcher executable '$exeName' not found in extracted archive." }
    $bundleRoot = if ($Mode -eq 'Offline') { Split-Path -Parent (Split-Path -Parent $launcher.FullName) } else { Split-Path -Parent $launcher.FullName }
    if (!$isWindows) { & chmod +x $launcher.FullName 2>$null }

    $manifestPath = Join-Path $bundleRoot 'suite-release.json'
    if (!(Test-Path -LiteralPath $manifestPath)) { throw "suite-release.json missing from $bundleRoot" }
    $manifest = Get-Content -Raw -LiteralPath $manifestPath | ConvertFrom-Json
    if ($manifest.codename -ne 'Bluebird') { throw "Unexpected suite codename '$($manifest.codename)'." }
    foreach ($component in $manifest.components) {
        if ($component.id -in @('fond', 'fonds', 'code')) {
            throw "Forbidden excluded product found in suite-release.json: $($component.id)"
        }
    }

    # Isolate user install roots cleanly from host profile data.
    $isolatedLocal = Join-Path $root 'localappdata'
    $isolatedCommon = Join-Path $root 'commonappdata'
    New-Item -ItemType Directory -Force -Path $isolatedLocal, $isolatedCommon | Out-Null
    $envMap = @{
        LOCALAPPDATA = $isolatedLocal
        ProgramData  = $isolatedCommon
        XDG_DATA_HOME = $isolatedLocal
    }

    $pkgInfoJson = Invoke-CheckedProcess -FilePath $launcher.FullName -ArgumentList @('--suite-package-info') -EnvironmentOverrides $envMap
    $pkgInfo = $pkgInfoJson | ConvertFrom-Json
    if ($pkgInfo.codename -ne 'Bluebird' -or !$pkgInfo.nativeAot) {
        throw "Unexpected --suite-package-info payload: $pkgInfoJson"
    }
    if ($Mode -eq 'Online' -and !$pkgInfo.onlineSuite) {
        throw "Expected onlineSuite=true for Online launcher package."
    }

    [void](Invoke-CheckedProcess -FilePath $launcher.FullName -ArgumentList @('--suite-self-test') -EnvironmentOverrides $envMap)

    $products = @($manifest.components | Where-Object { $_.id -ne 'launcher' -and $_.id -ne 'boss' })
    if ($Mode -eq 'Offline') {
        $sidecars = if ($AssetsDirectory) { (Resolve-Path -LiteralPath $AssetsDirectory).Path } else { Split-Path -Parent $Archive }
        foreach ($component in $products) {
            $portableExe = Join-Path $bundleRoot "products/$($component.id)/$($component.entryPoint)"
            if (!(Test-Path -LiteralPath $portableExe)) { throw "Offline portable product missing: $portableExe" }
            Copy-Item -LiteralPath (Join-Path $sidecars $component.asset) -Destination (Split-Path -Parent $bundleRoot)
            [void](Invoke-CheckedProcess -FilePath $launcher.FullName -ArgumentList @('--suite-install', $component.id, '--package-directory', $bundleRoot) -EnvironmentOverrides $envMap)
        }
        # Verify repair + graphical launcher startup cleanly.
        $firstProduct = $products[0].id
        [void](Invoke-CheckedProcess -FilePath $launcher.FullName -ArgumentList @('--suite-repair', $firstProduct, '--package-directory', $bundleRoot) -EnvironmentOverrides $envMap)
    }
    else {
        $testDir = if ($AssetsDirectory) { (Resolve-Path -LiteralPath $AssetsDirectory).Path } else { $bundleRoot }
        [void](Invoke-CheckedProcess -FilePath $launcher.FullName -ArgumentList @('--suite-test-bundle', $testDir) -EnvironmentOverrides $envMap)
        $localCache = Join-Path $isolatedLocal 'Broiler/Suite/cache/downloads'
        New-Item -ItemType Directory -Force -Path $localCache | Out-Null
        foreach ($component in $products) {
            $assetSource = Join-Path $testDir $component.asset
            if (Test-Path -LiteralPath $assetSource) {
                Copy-Item -LiteralPath $assetSource -Destination (Join-Path $localCache "$($component.sha256).zip") -Force
            }
            [void](Invoke-CheckedProcess -FilePath $launcher.FullName -ArgumentList @('--suite-install', $component.id, '--package-directory', $bundleRoot) -EnvironmentOverrides $envMap)
            [void](Invoke-CheckedProcess -FilePath $launcher.FullName -ArgumentList @('--suite-repair', $component.id, '--package-directory', $bundleRoot) -EnvironmentOverrides $envMap)
            [void](Invoke-CheckedProcess -FilePath $launcher.FullName -ArgumentList @('--suite-rollback', $component.id) -EnvironmentOverrides $envMap)
        }
    }

    # Verify the native launcher starts headless/GUI briefly without crashing.
    $gui = Start-Process -FilePath $launcher.FullName -WorkingDirectory $bundleRoot -PassThru
    try {
        Start-Sleep -Seconds 3
        if ($gui.HasExited) { throw "Native suite launcher exited early: $($gui.ExitCode)" }
    } finally {
        if (!$gui.HasExited) { $null = $gui.CloseMainWindow(); if (!$gui.WaitForExit(3000)) { $gui.Kill(); $gui.WaitForExit() } }
    }

    Write-Output "Bluebird $Mode clean-runner verification passed ($($products.Count) products)."
}
finally {
    if (Test-Path -LiteralPath $root) {
        Remove-Item -LiteralPath $root -Recurse -Force -ErrorAction SilentlyContinue
    }
}
