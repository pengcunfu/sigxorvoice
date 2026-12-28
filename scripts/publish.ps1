# Framework-dependent single-file publish (does not bundle .NET runtime).
# Native libraries of sherpa-onnx / NAudio are bundled and extracted at runtime.
# Usage: .\scripts\publish.ps1
#        .\scripts\publish.ps1 -Runtime win-x64 -Configuration Release

param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    [string]$Runtime = 'win-x64',

    [string]$OutputDir = ''
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$project = Join-Path $root 'SigXorVoice\SigXorVoice.csproj'
$versionPath = Join-Path $root 'VERSION'

if (-not (Test-Path $project)) {
    Write-Error "Project not found: $project"
    exit 1
}

[xml]$projectXml = [System.IO.File]::ReadAllText($project, [System.Text.Encoding]::UTF8)
$assemblyName = $projectXml.Project.PropertyGroup.AssemblyName
if (-not $assemblyName) {
    Write-Error "AssemblyName not found in $project"
    exit 1
}

$semver = '0.0.0'
if (Test-Path $versionPath) {
    $semver = (Get-Content $versionPath -Raw).Trim()
}

if (-not $OutputDir) {
    $OutputDir = Join-Path $root "publish\$Runtime"
}

if (Test-Path $OutputDir) {
    try {
        Remove-Item -Path $OutputDir -Recurse -Force -ErrorAction Stop
    }
    catch {
        Write-Error @"
Unable to clean output directory (files may be in use): $OutputDir
Close any running $assemblyName.exe, then retry.
$($_.Exception.Message)
"@
        exit 1
    }
}
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$publishArgs = @(
    'publish', $project,
    '-c', $Configuration,
    '-r', $Runtime,
    # Must be --no-self-contained, not --self-contained false: from .NET 8 on,
    # PublishSingleFile=true makes the SDK infer SelfContained=true.
    '--no-self-contained',
    '-o', $OutputDir,
    "-p:Version=$semver",
    "-p:InformationalVersion=$semver",
    '-p:PublishSingleFile=true',
    '-p:IncludeNativeLibrariesForSelfExtract=true'
)

Write-Host "Publishing $assemblyName $semver ($Configuration, $Runtime, framework-dependent)..."
Write-Host "dotnet $($publishArgs -join ' ')"
& dotnet @publishArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "dotnet publish failed with exit code $LASTEXITCODE"
    exit $LASTEXITCODE
}

$exe = Join-Path $OutputDir "$assemblyName.exe"
if (-not (Test-Path $exe)) {
    Write-Error "$assemblyName.exe not found at $exe"
    exit 1
}

Get-ChildItem -Path $OutputDir -Filter '*.pdb' -Recurse -ErrorAction SilentlyContinue |
    Remove-Item -Force
Get-ChildItem -Path $OutputDir -Filter '*.xml' -File -ErrorAction SilentlyContinue |
    Remove-Item -Force

Write-Host "[ok] published $assemblyName.exe -> $OutputDir"
