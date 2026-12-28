# 用 NSIS 生成 SigXorVoice 安装包（按用户安装，无需管理员）。
# 前置：已执行 scripts/publish.ps1（make publish），发布目录里有 SigXorVoice.exe 与 NOTICE。
# 产物：publish\installer\SigXorVoice-Setup-<版本>-win-x64.exe 及同名 .sha256
# 用法: .\scripts\build-installer.ps1
#       .\scripts\build-installer.ps1 -PublishDir artifacts\publish -OutputDir artifacts\installer
#       .\scripts\build-installer.ps1 -NsisExe 'C:\Program Files (x86)\NSIS\makensis.exe'

param(
    [string]$PublishDir = '',
    [string]$OutputDir = '',
    [string]$NsisExe = ''
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$appId = 'SigXorVoice'
$runtime = 'win-x64'

if (-not $PublishDir) { $PublishDir = Join-Path $root "publish\$runtime" }
if (-not $OutputDir) { $OutputDir = Join-Path $root 'publish\installer' }
if (-not [System.IO.Path]::IsPathRooted($PublishDir)) { $PublishDir = Join-Path $root $PublishDir }
if (-not [System.IO.Path]::IsPathRooted($OutputDir)) { $OutputDir = Join-Path $root $OutputDir }

$versionPath = Join-Path $root 'VERSION'
$semver = (Get-Content $versionPath -Raw).Trim()
if ($semver -notmatch '^\d+\.\d+\.\d+$') {
    Write-Error "VERSION '$semver' is not semver"
    exit 1
}
$version4 = "$semver.0"

$exe = Join-Path $PublishDir "$appId.exe"
$notice = Join-Path $PublishDir 'NOTICE'
foreach ($f in @($exe, $notice)) {
    if (-not (Test-Path $f)) {
        Write-Error "Missing $f. Run scripts/publish.ps1 (make publish) first."
        exit 1
    }
}

$nsi = Join-Path $root 'installer\SigXorVoice.nsi'
$icon = Join-Path $root 'SigXorVoice\Resources\icon.ico'
if (-not (Test-Path $nsi)) { Write-Error "Missing $nsi"; exit 1 }
if (-not (Test-Path $icon)) { Write-Error "Missing $icon"; exit 1 }

if (-not $NsisExe) {
    $candidates = @()
    if ($env:NSIS_DIR) { $candidates += (Join-Path $env:NSIS_DIR 'makensis.exe') }
    $cmd = Get-Command makensis.exe -ErrorAction SilentlyContinue
    if ($cmd) { $candidates += $cmd.Source }
    $candidates += @(
        (Join-Path ${env:ProgramFiles(x86)} 'NSIS\makensis.exe'),
        (Join-Path $env:ProgramFiles 'NSIS\makensis.exe')
    )
    $NsisExe = $candidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
}
if (-not $NsisExe -or -not (Test-Path $NsisExe)) {
    Write-Error "NSIS not found. Install NSIS 3.x (e.g. 'winget install NSIS.NSIS') or pass -NsisExe."
    exit 1
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$setupName = "$appId-Setup-$semver-$runtime.exe"
$outFile = Join-Path $OutputDir $setupName
if (Test-Path $outFile) { Remove-Item -LiteralPath $outFile -Force }

$nsisArgs = @(
    "/DVERSION=$semver",
    "/DVERSION4=$version4",
    "/DSRC_EXE=$exe",
    "/DSRC_NOTICE=$notice",
    "/DICON_FILE=$icon",
    "/DOUTFILE=$outFile",
    '/V2',
    $nsi
)

Write-Host "Building installer $setupName ..."
& $NsisExe @nsisArgs
if ($LASTEXITCODE -ne 0) {
    Write-Error "makensis failed with exit code $LASTEXITCODE"
    exit $LASTEXITCODE
}
if (-not (Test-Path $outFile)) {
    Write-Error "Installer not generated: $outFile"
    exit 1
}

$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $outFile).Hash.ToLowerInvariant()
$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText("$outFile.sha256", "$hash  $setupName`n", $utf8NoBom)

$sizeMB = [math]::Round((Get-Item $outFile).Length / 1MB, 2)
Write-Host "[ok] installer -> $outFile ($sizeMB MB)"
