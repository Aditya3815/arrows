<#
.SYNOPSIS
  Runs the Unity EditMode tests in batch mode and prints the pass count. Exit code 0 only when every test passed.

.DESCRIPTION
  Unity refuses to open a project that another editor already has open (project lock), so:
    * Editor NOT open on this project  -> Unity runs directly on the project.
    * Editor open (or Temp\UnityLockfile held) -> the project is mirrored to -MirrorPath (default D:\ArrowBatch,
      its own Library, kept between runs so only the first run is slow), Unity runs there, and any .meta files
      Unity generated for NEW files are copied back. The open editor is never touched.
  Sources synced into the mirror: Assets, Packages, ProjectSettings (robocopy /MIR, so deletions follow).
  Always bounded by -TimeoutSeconds; on timeout Unity is killed, the tail of the log is shown, exit code 2. No retries.

.PARAMETER TimeoutSeconds  Hard limit for the Unity run (default 900).
.PARAMETER MirrorPath      Mirror location when the editor is open (default D:\ArrowBatch).
.PARAMETER ForceMirror     Use the mirror even if no editor is open.

.NOTES
  Exit codes: 0 all passed | 1 test failures or compile errors | 2 timeout | 3 setup problem (Unity.exe not found, ...)
  Unity.exe: $env:UNITY_EXE, else the version in ProjectSettings\ProjectVersion.txt under the Hub install folders.
#>
[CmdletBinding()]
param(
    [int]$TimeoutSeconds = 900,
    [string]$MirrorPath = 'D:\ArrowBatch',
    [switch]$ForceMirror
)

$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path

function Find-UnityExe([string]$version) {
    $candidates = @()
    if ($env:UNITY_EXE) { $candidates += $env:UNITY_EXE }
    $secondary = Join-Path $env:APPDATA 'UnityHub\secondaryInstallPath.json'
    if (Test-Path $secondary) {
        $root = (Get-Content $secondary -Raw).Trim().Trim('"') -replace '\\\\', '\'
        if ($root) { $candidates += (Join-Path $root "$version\Editor\Unity.exe") }
    }
    $candidates += "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe"
    $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}

function Test-EditorOpen([string]$projectPath) {
    $needle = $projectPath.TrimEnd('\').ToLowerInvariant()
    $proc = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" | Where-Object {
        $cl = $_.CommandLine
        $cl -and ($cl -notmatch '(?i)-batchmode') -and ($cl.ToLowerInvariant().Replace('/', '\').Contains($needle))
    } | Select-Object -First 1
    if ($proc) { return $true }
    $lock = Join-Path $projectPath 'Temp\UnityLockfile'
    if (Test-Path $lock) {
        try { $fs = [IO.File]::Open($lock, 'Open', 'ReadWrite', 'None'); $fs.Close() }
        catch [System.IO.IOException] { return $true }
    }
    return $false
}

function Sync-Mirror([string]$from, [string]$to) {
    foreach ($d in 'Assets', 'Packages', 'ProjectSettings') {
        & robocopy (Join-Path $from $d) (Join-Path $to $d) /MIR /NJH /NJS /NP /NDL /NFL /R:1 /W:1 | Out-Null
        if ($LASTEXITCODE -ge 8) { throw "robocopy failed for $d (exit $LASTEXITCODE)" }
    }
}

$versionLine = Select-String -Path (Join-Path $project 'ProjectSettings\ProjectVersion.txt') -Pattern '^m_EditorVersion:\s*(\S+)'
$version = $versionLine.Matches[0].Groups[1].Value
$unity = Find-UnityExe $version
if (-not $unity) { Write-Host "Unity $version not found. Set `$env:UNITY_EXE." -ForegroundColor Red; exit 3 }

$useMirror = $ForceMirror.IsPresent -or (Test-EditorOpen $project)
if ($useMirror) {
    New-Item -ItemType Directory -Force $MirrorPath | Out-Null
    Sync-Mirror $project $MirrorPath
    $work = $MirrorPath
    $mode = "mirror $MirrorPath (editor open on the project)"
} else {
    $work = $project
    $mode = 'direct (no editor open)'
}

$logDir = Join-Path $work 'Logs'
New-Item -ItemType Directory -Force $logDir | Out-Null
$results = Join-Path $logDir 'editmode.xml'
$log = Join-Path $logDir 'editmode.log'
Remove-Item $results, $log -ErrorAction SilentlyContinue

$unityArgs = @('-batchmode', '-nographics', '-projectPath', "`"$work`"", '-runTests', '-testPlatform', 'EditMode',
               '-testResults', "`"$results`"", '-logFile', "`"$log`"")
Write-Host "Unity $version | $mode | timeout ${TimeoutSeconds}s"
$sw = [Diagnostics.Stopwatch]::StartNew()
$p = Start-Process -FilePath $unity -ArgumentList $unityArgs -PassThru -WindowStyle Hidden
$null = $p.Handle   # keep the handle so ExitCode is readable
if (-not $p.WaitForExit($TimeoutSeconds * 1000)) {
    & taskkill /PID $p.Id /T /F | Out-Null
    Write-Host "TIMEOUT after ${TimeoutSeconds}s; Unity killed. Tail of $log :" -ForegroundColor Red
    if (Test-Path $log) { Get-Content $log -Tail 25 }
    exit 2
}
$sw.Stop()

if ($useMirror) {
    # new .meta files only (never overwrite what the editor may have written)
    & robocopy (Join-Path $work 'Assets') (Join-Path $project 'Assets') '*.meta' /E /XC /XN /XO /NJH /NJS /NP /NDL /NFL /R:1 /W:1 | Out-Null
}

if (-not (Test-Path $results)) {
    Write-Host "No result file (Unity exit $($p.ExitCode)). Compile errors / last log lines:" -ForegroundColor Red
    if (Test-Path $log) {
        $errs = Select-String -Path $log -Pattern 'error CS' | ForEach-Object { $_.Line } | Sort-Object -Unique | Select-Object -First 15
        if ($errs) { $errs } else { Get-Content $log -Tail 20 }
    }
    exit 1
}

[xml]$xml = Get-Content $results -Raw
$run = $xml.'test-run'
$total = [int]$run.total; $passed = [int]$run.passed; $failed = [int]$run.failed
Write-Host ("EditMode: {0} passed / {1} total ({2} failed, {3} skipped, {4} inconclusive) in {5:N0}s, Unity exit {6}" -f `
    $passed, $total, $failed, $run.skipped, $run.inconclusive, $sw.Elapsed.TotalSeconds, $p.ExitCode)

if ($failed -gt 0) {
    foreach ($tc in $xml.SelectNodes("//test-case[@result='Failed']")) {
        Write-Host ("  FAILED: " + $tc.fullname) -ForegroundColor Red
        if ($tc.failure.message.InnerText) { Write-Host ("    " + ($tc.failure.message.InnerText -split "`n")[0]) }
    }
}
if ($failed -eq 0 -and $total -gt 0 -and $passed -eq $total) { exit 0 }
exit 1
