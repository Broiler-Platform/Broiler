[CmdletBinding()]
param([switch] $ModelOnly)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
$feed = Join-Path $repositoryRoot 'artifacts/local-feed'
$pins = [xml](Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot '../Directory.Packages.props'))

$projects = @(
    'Broiler.Documents/src/Broiler.Documents.Model/Broiler.Documents.Model.csproj'
    'Broiler.Documents/src/Broiler.Documents/Broiler.Documents.csproj'
    'Broiler.Documents/src/Broiler.Documents.Pagination/Broiler.Documents.Pagination.csproj'
    'Broiler.Documents.Codecs/src/Broiler.Documents.Csv/Broiler.Documents.Csv.csproj'
    'Broiler.Documents.Codecs/src/Broiler.Documents.Html/Broiler.Documents.Html.csproj'
    'Broiler.Documents.Codecs/src/Broiler.Documents.Ods/Broiler.Documents.Ods.csproj'
    'Broiler.Documents.Codecs/src/Broiler.Documents.Pdf/Broiler.Documents.Pdf.csproj'
    'Broiler.Documents.Codecs/src/Broiler.Documents.Xlsx/Broiler.Documents.Xlsx.csproj'
)

foreach ($project in $projects) {
    $package = [IO.Path]::GetFileNameWithoutExtension($project)
    if ($ModelOnly -and $package -ne 'Broiler.Documents.Model') { continue }
    $version = $pins.SelectSingleNode("/Project/ItemGroup/PackageVersion[@Include='$package']").Version
    if (!$version) { throw "Missing Launcher package pin for $package." }
    dotnet pack (Join-Path $repositoryRoot $project) -c Release -o $feed "-p:Version=$version"
    if ($LASTEXITCODE -ne 0) {
        throw "Packing $project failed (exit code $LASTEXITCODE)."
    }
}
