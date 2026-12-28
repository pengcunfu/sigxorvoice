# Stop running SigXorVoice instances before `make build` / `make run`.
# The WPF host keeps its output directory open, so the next `dotnet build`
# fails with MSB3027 / MSB3021 until the old instance is gone.
#
# With -Configuration only instances started from that configuration's output
# (bin\<Configuration>\) are closed.
# Usage: .\scripts\stop-app.ps1 [-Configuration Debug]

param(
    [string]$Project = '',
    [string]$Configuration = ''
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

if (-not $Project) {
    $Project = Join-Path $root 'SigXorVoice\SigXorVoice.csproj'
}

if (-not (Test-Path $Project)) {
    Write-Error "Project not found: $Project"
    exit 1
}

[xml]$projectXml = [System.IO.File]::ReadAllText($Project, [System.Text.Encoding]::UTF8)
$assemblyName = $projectXml.Project.PropertyGroup.AssemblyName
if (-not $assemblyName) {
    Write-Error "AssemblyName not found in $Project"
    exit 1
}

$running = @(Get-Process -Name $assemblyName -ErrorAction SilentlyContinue |
    Where-Object { $_.Id -ne $PID })

if ($Configuration) {
    $marker = "\bin\$Configuration\"
    $matched = @()
    foreach ($proc in $running) {
        $exePath = ''
        try {
            $exePath = [string]$proc.Path
        }
        catch {
            Write-Output "[skip] pid $($proc.Id) path unreadable"
            continue
        }
        if (-not $exePath) { continue }
        if ($exePath.Replace('/', '\').IndexOf(
                $marker, [System.StringComparison]::OrdinalIgnoreCase) -lt 0) {
            Write-Output "[skip] pid $($proc.Id) is not a $Configuration build"
            continue
        }
        $matched += $proc
    }
    $running = $matched
}

if ($running.Count -eq 0) {
    Write-Output "[ok] no running $assemblyName"
    exit 0
}

$failed = @()
foreach ($proc in $running) {
    $pidValue = $proc.Id

    try { $null = $proc.CloseMainWindow() } catch { }
    try { $null = $proc.WaitForExit(3000) } catch { }

    if (-not $proc.HasExited) {
        Write-Output "[info] pid $pidValue ignored WM_CLOSE, terminating"
        try {
            $proc.Kill()
            $null = $proc.WaitForExit(5000)
        }
        catch {
            $failed += "pid $pidValue ($($_.Exception.Message))"
            continue
        }
    }

    if ($proc.HasExited) {
        Write-Output "[ok] stopped $assemblyName (pid $pidValue)"
    }
    else {
        $failed += "pid $pidValue"
    }
}

if ($failed.Count -gt 0) {
    Write-Error "Unable to stop $assemblyName ($($failed -join ', ')); close it manually and retry."
    exit 1
}

exit 0
