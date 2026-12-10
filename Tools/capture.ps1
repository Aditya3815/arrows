<#
.SYNOPSIS
  Deterministic desktop capture (harness H1): renders board + HUD to PNG at fixed resolutions with a hand-driven clock.
.DESCRIPTION
  Syncs the project into the mirror (default D:\ArrowBatch), runs Unity WITH a GPU (no -nographics) on
  Arrows.GameEditor.CaptureTool.RunAll, and copies the PNGs to -OutDir (default Docs\img\capture).
  Two runs with the same input give byte-identical PNGs (verify with Tools\compare\determinism.py).
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File Tools\capture.ps1 -Levels showcase,dog -Sheet
#>
param(
    [string[]]$Levels = @('pack4', 'dog'),
    [string[]]$Res = @('780x1688', '1080x2340'),
    [string]$OutDir = '',
    [string]$MirrorPath = 'D:\ArrowBatch',
    [switch]$Sheet,
    [int]$TimeoutSeconds = 900
)
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
if (-not $OutDir) { $OutDir = Join-Path $project 'Docs\img\capture' }
$versionLine = Select-String -Path (Join-Path $project 'ProjectSettings\ProjectVersion.txt') -Pattern '^m_EditorVersion:\s*(\S+)'
$version = $versionLine.Matches[0].Groups[1].Value
$unity = $env:UNITY_EXE
if (-not $unity) { $unity = @("E:\Unity\Editor\$version\Editor\Unity.exe", "C:\Program Files\Unity\Hub\Editor\$version\Editor\Unity.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1 }
if (-not $unity) { Write-Host "Unity $version not found" -ForegroundColor Red; exit 3 }

New-Item -ItemType Directory -Force $MirrorPath | Out-Null
foreach ($d in 'Assets', 'Packages', 'ProjectSettings') {
    & robocopy (Join-Path $project $d) (Join-Path $MirrorPath $d) /MIR /NJH /NJS /NP /NDL /NFL /R:1 /W:1 | Out-Null
    if ($LASTEXITCODE -ge 8) { throw "robocopy failed for $d" }
}
$stage = Join-Path $MirrorPath 'Logs\capture-out'
if (Test-Path $stage) { [IO.Directory]::Delete($stage, $true) }
New-Item -ItemType Directory -Force $stage | Out-Null
$log = Join-Path $MirrorPath 'Logs\capture.log'

$env:ARROWS_CAPTURE_DIR = $stage
$env:ARROWS_CAPTURE_LEVELS = ($Levels -join ',')
$env:ARROWS_CAPTURE_RES = ($Res -join ',')
$env:ARROWS_CAPTURE_SHEET = $(if ($Sheet) { '1' } else { '0' })
$args = @('-batchmode', '-projectPath', "`"$MirrorPath`"", '-executeMethod', 'Arrows.GameEditor.CaptureTool.RunAll', '-logFile', "`"$log`"")
Write-Host "capture: $($Levels -join ',') @ $($Res -join ',') -> $OutDir"
$p = Start-Process -FilePath $unity -ArgumentList $args -PassThru -WindowStyle Hidden
$null = $p.Handle
if (-not $p.WaitForExit($TimeoutSeconds * 1000)) {
    & taskkill /PID $p.Id /T /F | Out-Null
    Write-Host "TIMEOUT after ${TimeoutSeconds}s" -ForegroundColor Red
    if (Test-Path $log) { Get-Content $log -Tail 25 }
    exit 2
}
# new .meta files only
& robocopy (Join-Path $MirrorPath 'Assets') (Join-Path $project 'Assets') '*.meta' /E /XC /XN /XO /NJH /NJS /NP /NDL /NFL /R:1 /W:1 | Out-Null
$errs = Select-String -Path $log -Pattern 'error CS' -ErrorAction SilentlyContinue | ForEach-Object { $_.Line } | Sort-Object -Unique | Select-Object -First 15
if ($errs) { Write-Host 'COMPILE ERRORS:' -ForegroundColor Red; $errs; exit 1 }
$n = (Get-ChildItem $stage -Recurse -Filter *.png -ErrorAction SilentlyContinue | Measure-Object).Count
if ($n -eq 0) { Write-Host "No PNGs written (Unity exit $($p.ExitCode)). Log tail:" -ForegroundColor Red; Get-Content $log -Tail 30; exit 1 }
New-Item -ItemType Directory -Force $OutDir | Out-Null
& robocopy $stage $OutDir /E /NJH /NJS /NP /NDL /NFL /R:1 /W:1 | Out-Null
Write-Host "capture: $n PNG files in $OutDir (Unity exit $($p.ExitCode))"
exit 0
