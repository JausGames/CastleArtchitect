# Builds the 64-bit Windows player in batch mode, with the editor on a hidden desktop (tools/run-hidden.ps1),
# by calling CastleArchitect.EditorTools.BuildScript.BuildWindows (Assets/Editor/BuildScript.cs).
#
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools/ci/build-windows.ps1 [-Output <path>] [-Development]
#                                                     [-UnityPath <Unity.exe>] [-TimeoutSeconds <n>]
#
# -Output          Player .exe path, relative to the project folder or absolute. Default Builds/Windows/CastleArchitect.exe.
# -Development     Development build (profiler, debug console).
# -UnityPath       The editor. Default: $env:UNITY_EDITOR, then the editor matching ProjectSettings/ProjectVersion.txt
#                  under "C:\Program Files\Unity <version>" or the Unity Hub folder.
# -TimeoutSeconds  Stop the editor after this long. Default 7200: a first build in a fresh checkout imports everything.
#
# The editor's log goes to Logs/build-windows.log. The project must not be open in another editor.
# Exit code: 0 when the player was built; the editor's own code otherwise (1 = build failed, 124 = timed out, 2 = no editor).

param(
    [string]$Output = 'Builds/Windows/CastleArchitect.exe',
    [switch]$Development,
    [string]$UnityPath,
    [int]$TimeoutSeconds = 7200
)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).ProviderPath
$runHidden = Join-Path $project 'tools\run-hidden.ps1'

if (-not $UnityPath) {
    $version = (Select-String -Path (Join-Path $project 'ProjectSettings\ProjectVersion.txt') -Pattern '^m_EditorVersion:\s*(\S+)').Matches[0].Groups[1].Value
    $candidates = @(
        $env:UNITY_EDITOR,
        "C:\Program Files\Unity $version\Editor\Unity.exe",
        "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
    ) | Where-Object { $_ }
    $UnityPath = $candidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    if (-not $UnityPath) {
        [Console]::Error.WriteLine("build-windows: Unity $version not found. Looked in:`n  " + ($candidates -join "`n  ") + "`nPass -UnityPath or set UNITY_EDITOR.")
        exit 2
    }
}

$outputPath = if ([IO.Path]::IsPathRooted($Output)) { $Output } else { Join-Path $project $Output }
$logDir = Join-Path $project 'Logs'
New-Item -ItemType Directory -Force $logDir | Out-Null
$log = Join-Path $logDir 'build-windows.log'

$unityArgs = @(
    '-batchmode', '-quit',
    '-projectPath', $project,
    '-executeMethod', 'CastleArchitect.EditorTools.BuildScript.BuildWindows',
    '-buildOutput', $outputPath,
    '-logFile', $log
)
if ($Development) { $unityArgs += '-developmentBuild' }

Write-Host "build-windows: $UnityPath"
Write-Host "build-windows: building $outputPath (log: $log)"
$start = Get-Date
$env:RUN_HIDDEN_TIMEOUT = "$TimeoutSeconds"
& powershell -NoProfile -ExecutionPolicy Bypass -File $runHidden $UnityPath @unityArgs
$code = $LASTEXITCODE
$elapsed = '{0:N1} min' -f ((Get-Date) - $start).TotalMinutes

$summary = Select-String -Path $log -Pattern '\[BuildScript\]' -ErrorAction SilentlyContinue | Select-Object -Last 1
if ($summary) { Write-Host $summary.Line.Trim() }

if ($code -eq 0 -and (Test-Path -LiteralPath $outputPath -PathType Leaf)) {
    Write-Host "build-windows: OK in $elapsed -> $outputPath"
    exit 0
}
if ($code -eq 0) { $code = 1 } # the editor exited cleanly but wrote no player
[Console]::Error.WriteLine("build-windows: FAILED (exit $code) after $elapsed. See $log")
exit $code
