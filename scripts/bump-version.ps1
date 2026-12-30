# 递增 SigxorVoice 版本号，并同步 VERSION / SigxorVoice/SigxorVoice.csproj / CHANGELOG.md。
# 用法:
#   .\scripts\bump-version.ps1                  # 递增补丁版本 (0.1.0 -> 0.1.1)
#   .\scripts\bump-version.ps1 -Part minor      # 递增次版本
#   .\scripts\bump-version.ps1 -Part major      # 递增主版本
#   .\scripts\bump-version.ps1 -Note "说明文字" # CHANGELOG「未发布」为空时写入的条目
#   .\scripts\bump-version.ps1 -DryRun          # 只打印新版本号

param(
    [ValidateSet('patch', 'minor', 'major')]
    [string]$Part = 'patch',

    [string]$Note = '',

    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

$versionPath = Join-Path $root 'VERSION'
$csprojPath = Join-Path $root 'SigxorVoice\SigxorVoice.csproj'
$changelogPath = Join-Path $root 'CHANGELOG.md'

$current = ([System.IO.File]::ReadAllText($versionPath, [System.Text.Encoding]::UTF8)).Trim()
if ($current -notmatch '^(\d+)\.(\d+)\.(\d+)$') {
    Write-Error "VERSION '$current' is not semver"
    exit 1
}

$major = [int]$Matches[1]
$minor = [int]$Matches[2]
$patch = [int]$Matches[3]

switch ($Part) {
    'major' { $major++; $minor = 0; $patch = 0 }
    'minor' { $minor++; $patch = 0 }
    default { $patch++ }
}

$new = "$major.$minor.$patch"
$asm = "$major.$minor.$patch.0"

if ($DryRun) {
    Write-Output "[dry-run] version would change: $current -> $new"
    exit 0
}

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$date = Get-Date -Format 'yyyy-MM-dd'

# 1) CHANGELOG.md：先把「未发布」段落成新版本，失败则不写任何文件。
$changelog = [System.IO.File]::ReadAllText($changelogPath, [System.Text.Encoding]::UTF8)
$unreleased = [regex]::Match($changelog, '(?m)^## \[(未发布|Unreleased)\][ \t]*\r?\n?')
if ($unreleased.Success) {
    $after = $changelog.Substring($unreleased.Index + $unreleased.Length)
    $next = [regex]::Match($after, '(?m)^## \[')
    if ($next.Success) {
        $body = $after.Substring(0, $next.Index)
        $rest = $after.Substring($next.Index)
    } else {
        $body = $after
        $rest = ''
    }
    if ([regex]::IsMatch($body, '(?m)^\s*-\s+\S')) {
        $section = "## [$new] - $date`n$body"
    } else {
        if ([string]::IsNullOrWhiteSpace($Note)) {
            Write-Error "CHANGELOG.md 的「未发布」为空：请先填写变更，或用 -Note 传入本次说明"
            exit 1
        }
        $section = "## [$new] - $date`n`n### Changed`n`n- $Note`n`n"
    }
    $changelog = $changelog.Substring(0, $unreleased.Index) + $section + $rest
} else {
    if ([string]::IsNullOrWhiteSpace($Note)) {
        Write-Error "CHANGELOG.md 没有「## [未发布]」段：请先填写变更，或用 -Note 传入本次说明"
        exit 1
    }
    $section = "## [$new] - $date`n`n### Changed`n`n- $Note`n`n"
    $firstVersion = [regex]::Match($changelog, '(?m)^## \[')
    if ($firstVersion.Success) {
        $changelog = $changelog.Substring(0, $firstVersion.Index) + $section + $changelog.Substring($firstVersion.Index)
    } else {
        $changelog = $changelog.TrimEnd() + "`n`n" + $section
    }
}

# 2) csproj
$csproj = [System.IO.File]::ReadAllText($csprojPath, [System.Text.Encoding]::UTF8)
$csproj = [regex]::Replace($csproj, '<Version>[^<]+</Version>', "<Version>$new</Version>")
$csproj = [regex]::Replace($csproj, '<AssemblyVersion>[^<]+</AssemblyVersion>', "<AssemblyVersion>$asm</AssemblyVersion>")
$csproj = [regex]::Replace($csproj, '<FileVersion>[^<]+</FileVersion>', "<FileVersion>$asm</FileVersion>")
$csproj = [regex]::Replace($csproj, '<InformationalVersion>[^<]+</InformationalVersion>', "<InformationalVersion>$new</InformationalVersion>")

[System.IO.File]::WriteAllText($versionPath, "$new`n", $utf8NoBom)
[System.IO.File]::WriteAllText($csprojPath, $csproj, $utf8NoBom)
[System.IO.File]::WriteAllText($changelogPath, $changelog, $utf8NoBom)

Write-Output "[ok] version bumped: $current -> $new"
