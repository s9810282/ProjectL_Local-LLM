# Research repo only (deploy design section 19, DP2): start a built player with the planner DLL self check and wait for its
# result. A release-condition build has no development entry, so autoplay cannot reach a battle there: instead the game
# runs PlannerNative.SelfCheck at start (stored boards -> the game's own board codec -> the DLL -> the plan, compared with
# the stored plan). This script starts the game, records total CPU use about every 10 s, waits for the result file,
# closes the window and records what was left.
# Output: %TEMP%\ProjectL_ResearchRun\<Label>\{selfcheck.txt,planner_native.log,player.log,cpu.txt,end.txt}
# -Library on      the game finds the DLL by name in <build>\ProjectL_Research_Data\Plugins\x86_64 (default)
# -Library <path>  the game loads that file
# usage: run_selfcheck.ps1 -Build "$env:TEMP\ProjectL_ResearchBuild_IL2CPP_REL_PROJECT_P22" -Label rel_check
param(
    [Parameter(Mandatory = $true)][string]$Build,     # folder that holds ProjectL_Research.exe
    [Parameter(Mandatory = $true)][string]$Label,
    [string]$Boards = "",                              # folder with p22\board_NN.bin ... (default: the 12-03 boards in the repo)
    [string]$Library = "on",
    [int]$TimeoutSeconds = 240
)
$ErrorActionPreference = "Stop"
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class ResearchSystemTimes2
{
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    static long _idle, _total;
    public static double Next()
    {
        long idle, kernel, user;
        GetSystemTimes(out idle, out kernel, out user);
        long total = kernel + user;
        double busy = _total == 0 || total == _total ? 0.0 : 100.0 * (1.0 - (double)(idle - _idle) / (total - _total));
        _idle = idle; _total = total;
        return busy;
    }
}
"@
if ($Boards -eq "") { $Boards = (Resolve-Path (Join-Path $PSScriptRoot "..\..\results\core_port\20261203_c0b_boards")).Path }
$exe = Join-Path $Build "ProjectL_Research.exe"
if (-not (Test-Path $exe)) { throw "no player: $exe" }
$out = Join-Path $env:TEMP "ProjectL_ResearchRun\$Label"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force $out | Out-Null
$result = Join-Path $out "selfcheck.txt"
$arguments = "-researchPlannerNative `"$Library`" -researchPlannerNativeLog `"$out\planner_native.log`" -researchPlannerSelfCheck `"$Boards`" -researchPlannerSelfCheckOut `"$result`" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile `"$out\player.log`""
[void][ResearchSystemTimes2]::Next()
$otherHandlers = @(Get-Process UnityCrashHandler64 -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })
$before = "before game $(@(Get-Process ProjectL_Research -ErrorAction SilentlyContinue).Count) crashHandlerOfOthers $($otherHandlers.Count)"
$process = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru
$gameStart = "game start {0:HH:mm:ss.fff}" -f $process.StartTime
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$samples = New-Object System.Collections.Generic.List[string]
$over = 0; $max = 0.0; $tick = 0; $gamePeak = 0
$watch = [System.Diagnostics.Stopwatch]::StartNew()
while (-not (Test-Path $result) -and (Get-Date) -lt $deadline -and -not $process.HasExited) {
    $p = Get-Process -Id $process.Id -ErrorAction SilentlyContinue
    if ($p) { try { $gamePeak = [Math]::Max($gamePeak, [Math]::Round($p.PeakWorkingSet64 / 1MB)) } catch { } }
    Start-Sleep -Seconds 2
    $tick++
    if ($tick % 5 -eq 0) {
        $value = [Math]::Round([ResearchSystemTimes2]::Next(), 1)
        $samples.Add(("{0:HH:mm:ss}`t{1}" -f (Get-Date), $value))
        if ($value -gt 90) { $over++ }
        if ($value -gt $max) { $max = $value }
    }
}
$waited = [Math]::Round($watch.Elapsed.TotalSeconds, 1)
if ($samples.Count -eq 0) {
    $value = [Math]::Round([ResearchSystemTimes2]::Next(), 1)
    $samples.Add(("{0:HH:mm:ss}`t{1}" -f (Get-Date), $value))
    if ($value -gt 90) { $over++ }
    if ($value -gt $max) { $max = $value }
}
$p = Get-Process -Id $process.Id -ErrorAction SilentlyContinue
if ($p) { try { $gamePeak = [Math]::Max($gamePeak, [Math]::Round($p.PeakWorkingSet64 / 1MB)) } catch { } }
Start-Sleep -Seconds 2
$endLines = New-Object System.Collections.Generic.List[string]
$endLines.Add($before)
$endLines.Add($gameStart)
$endLines.Add("result file $(Test-Path $result) after $waited s, game exited by itself before that $($process.HasExited)")
$endLines.Add("game peakWorkingSetMB $gamePeak")
$endWatch = [System.Diagnostics.Stopwatch]::StartNew()
$closedByItself = $true
if (-not $process.HasExited) {
    $p = Get-Process -Id $process.Id -ErrorAction SilentlyContinue
    if ($p) { [void]$p.CloseMainWindow() }
    if (-not $process.WaitForExit(15000)) { $closedByItself = $false; Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
}
$endLines.Add("end close exitedAfterMs $($endWatch.ElapsedMilliseconds) closedByItself $closedByItself")
Start-Sleep -Seconds 5
$endLines.Add("after5s game $(@(Get-Process ProjectL_Research -ErrorAction SilentlyContinue).Count) crashHandler $(@(Get-Process UnityCrashHandler64 -ErrorAction SilentlyContinue | Where-Object { $otherHandlers -notcontains $_.Id }).Count)")
[System.IO.File]::WriteAllText((Join-Path $out "end.txt"), ($endLines -join "`n") + "`n", (New-Object System.Text.UTF8Encoding($false)))
$summary = "cpu samples`t$($samples.Count)`tover90`t$over`tmax`t$max"
[System.IO.File]::WriteAllText((Join-Path $out "cpu.txt"), (($samples + $summary) -join "`n") + "`n", (New-Object System.Text.UTF8Encoding($false)))
Write-Host "## $Label $summary"
$endLines | ForEach-Object { Write-Host "## $Label $_" }
if (Test-Path $result) {
    Get-Content $result -Encoding UTF8 | ForEach-Object { if ($_.Length -gt 260) { $_.Substring(0, 260) } else { $_ } }
} else {
    Write-Host "no selfcheck.txt"
    if (Test-Path "$out\planner_native.log") { Get-Content "$out\planner_native.log" -Encoding UTF8 | Select-Object -Last 10 | ForEach-Object { if ($_.Length -gt 300) { $_.Substring(0, 300) } else { $_ } } }
    if (Test-Path "$out\player.log") { Select-String -Path "$out\player.log" -Pattern "ResearchPlannerSelfCheck|Exception|DllNotFound" | Select-Object -First 12 | ForEach-Object { $_.Line } }
}
if (Test-Path "$out\planner_native.log") { Get-Content "$out\planner_native.log" -Encoding UTF8 | Where-Object { $_ -match "hello|disabled|exception|selfcheck" } | ForEach-Object { $t = $_; if ($t.Length -gt 300) { $t = $t.Substring(0, 300) }; Write-Host "## $Label log: $t" } }
if (Test-Path "$out\player.log") { Select-String -Path "$out\player.log" -Pattern "\[ResearchPlannerSelfCheck\]" | Select-Object -First 2 | ForEach-Object { Write-Host "## $Label player: $($_.Line)" } }
