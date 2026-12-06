# Research repo only: run a built player with autoplay, keep its window in front, record total CPU use of the PC
# about every 10 s, then print the plan lines. Performance counters are broken on the research PC, so CPU use comes
# from GetSystemTimes. Do not touch mouse or keyboard while it runs (about 2.5 minutes for 6 rounds).
# Output: %TEMP%\ProjectL_ResearchRun\<Label>\{done.txt,lines.txt,player.log,cpu.txt,end.txt}
# The game is ended by closing its window (-End close, the default: the way a user quits) or by killing it (-End kill).
# end.txt records what was there before the game started, when the game process started, the planner host (if any: its
# parent process, peak memory, arguments), how the game ended, and what was left 5 s later (game, Unity crash handler,
# planner host processes). Crash handlers that were already there before the game started belong to other Unity programs
# and are not counted afterwards. On 2026-12-04 killing the game left processes that never went away, so killing is no
# longer the default.
# -KillHostOnce: kill the planner host the first time it is seen (failure drill: the game must carry on by itself).
# usage: run_player_cpu.ps1 -Build "$env:TEMP\ProjectL_ResearchBuild_MONO_P22" -Label mono_w2 -Extra "-researchPlannerWorkers 2"
param(
    [Parameter(Mandatory = $true)][string]$Build,     # folder that holds ProjectL_Research.exe
    [Parameter(Mandatory = $true)][string]$Label,
    [string]$Gc = "auto",
    [int]$Rounds = 6,
    [string]$Extra = "",
    [int]$TimeoutSeconds = 420,
    [string]$End = "close",       # close | kill
    [switch]$KillHostOnce
)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "win.ps1")
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class ResearchSystemTimes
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
$exe = Join-Path $Build "ProjectL_Research.exe"
$out = Join-Path $env:TEMP "ProjectL_ResearchRun\$Label"
if (Test-Path $out) { Remove-Item -Recurse -Force $out }
New-Item -ItemType Directory -Force $out | Out-Null
$arguments = "-researchAutoPlay -researchNoTutorial -researchOut `"$out`" -researchGc $Gc -researchRounds $Rounds $Extra -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile `"$out\player.log`""
[void][ResearchSystemTimes]::Next()
# Crash handlers of other Unity programs on this PC (another game may be running) are not this game's: remember them and
# leave them out of the count at the end.
$otherHandlers = @(Get-Process UnityCrashHandler64 -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })
$before = "before game $(@(Get-Process ProjectL_Research -ErrorAction SilentlyContinue).Count) crashHandlerOfOthers $($otherHandlers.Count) plannerHost $(@(Get-Process ProjectL.PlannerHost -ErrorAction SilentlyContinue).Count)"
$process = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru
$gameStart = "game start {0:HH:mm:ss.fff}" -f $process.StartTime
$done = Join-Path $out "done.txt"
$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
$samples = New-Object System.Collections.Generic.List[string]
$over = 0; $max = 0.0; $tick = 0; $hostKilled = ""; $hostSeen = ""; $gamePeak = 0
while (-not (Test-Path $done) -and (Get-Date) -lt $deadline -and -not $process.HasExited) {
    $p = Get-Process -Id $process.Id -ErrorAction SilentlyContinue
    if ($p -and $p.MainWindowHandle -ne 0) { [void][ResearchWindow]::Front($p.MainWindowHandle) }
    if ($p) { try { $gamePeak = [Math]::Max($gamePeak, [Math]::Round($p.PeakWorkingSet64 / 1MB)) } catch { } }
    Start-Sleep -Seconds 2
    $tick++
    $seen = Get-CimInstance Win32_Process -Filter "Name='ProjectL.PlannerHost.exe'" | Select-Object -First 1
    if ($seen) {
        $seenProcess = Get-Process -Id $seen.ProcessId -ErrorAction SilentlyContinue
        $seenPeak = if ($seenProcess) { [Math]::Round($seenProcess.PeakWorkingSet64 / 1MB) } else { 0 }
        $seenArguments = ""
        if ($seen.CommandLine -match "(--\S.*)$") { $seenArguments = $Matches[1] }
        $hostSeen = "host seen while running: pid $($seen.ProcessId) parent $($seen.ParentProcessId) game $($process.Id) peakWorkingSetMB $seenPeak args $seenArguments"
    }
    if ($KillHostOnce -and $hostKilled -eq "") {
        $running = Get-Process ProjectL.PlannerHost -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($running) { Stop-Process -Id $running.Id -Force -ErrorAction SilentlyContinue; $hostKilled = "killed planner host $($running.Id) at {0:HH:mm:ss}" -f (Get-Date) }
    }
    if ($tick % 5 -eq 0) {
        $value = [Math]::Round([ResearchSystemTimes]::Next(), 1)
        $samples.Add(("{0:HH:mm:ss}`t{1}" -f (Get-Date), $value))
        if ($value -gt 90) { $over++ }
        if ($value -gt $max) { $max = $value }
    }
}
Start-Sleep -Seconds 3
$endLines = New-Object System.Collections.Generic.List[string]
$endLines.Add($before)
$endLines.Add($gameStart)
$endLines.Add("game peakWorkingSetMB $gamePeak")
if ($hostKilled -ne "") { $endLines.Add($hostKilled) }
if ($hostSeen -ne "") { $endLines.Add($hostSeen) }
$hostInfo = Get-CimInstance Win32_Process -Filter "Name='ProjectL.PlannerHost.exe'" | Select-Object -First 1
if ($hostInfo) {
    $hostProcess = Get-Process -Id $hostInfo.ProcessId -ErrorAction SilentlyContinue
    $peak = if ($hostProcess) { [Math]::Round($hostProcess.PeakWorkingSet64 / 1MB) } else { 0 }
    $hostArguments = ""
    if ($hostInfo.CommandLine -match "(--\S.*)$") { $hostArguments = $Matches[1] }
    $endLines.Add("host pid $($hostInfo.ProcessId) parent $($hostInfo.ParentProcessId) game $($process.Id) peakWorkingSetMB $peak args $hostArguments")
} else { $endLines.Add("host none") }
$endWatch = [System.Diagnostics.Stopwatch]::StartNew()
$closedByItself = $true
if (-not $process.HasExited) {
    if ($End -eq "close") {
        $p = Get-Process -Id $process.Id -ErrorAction SilentlyContinue
        if ($p) { [void]$p.CloseMainWindow() }
        if (-not $process.WaitForExit(15000)) { $closedByItself = $false; Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue }
    } else {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
        [void]$process.WaitForExit(5000)
    }
}
$endLines.Add("end $End exitedAfterMs $($endWatch.ElapsedMilliseconds) closedByItself $closedByItself")
Start-Sleep -Seconds 5
$endLines.Add("after5s game $(@(Get-Process ProjectL_Research -ErrorAction SilentlyContinue).Count) crashHandler $(@(Get-Process UnityCrashHandler64 -ErrorAction SilentlyContinue | Where-Object { $otherHandlers -notcontains $_.Id }).Count) plannerHost $(@(Get-Process ProjectL.PlannerHost -ErrorAction SilentlyContinue).Count)")
[System.IO.File]::WriteAllText((Join-Path $out "end.txt"), ($endLines -join "`n") + "`n", (New-Object System.Text.UTF8Encoding($false)))
$summary = "cpu samples`t$($samples.Count)`tover90`t$over`tmax`t$max"
[System.IO.File]::WriteAllText((Join-Path $out "cpu.txt"), (($samples + $summary) -join "`n") + "`n", (New-Object System.Text.UTF8Encoding($false)))
Write-Host "## $Label done=$(Test-Path $done) $summary"
$endLines | ForEach-Object { Write-Host "## $Label $_" }
if (Test-Path $done) {
    Get-Content $done -Encoding UTF8 | Where-Object { $_ -match "^status=|^player |jitNames|^round=|lastSubmitToDecision|^waitFrames|\[" } | ForEach-Object { if ($_.Length -gt 230) { $_.Substring(0, 230) } else { $_ } }
} else {
    Write-Host "no done.txt"
    if (Test-Path "$out\lines.txt") { Get-Content "$out\lines.txt" -Encoding UTF8 | Select-Object -Last 15 }
    if (Test-Path "$out\player.log") { Select-String -Path "$out\player.log" -Pattern "Exception|Error|error" | Select-Object -First 12 | ForEach-Object { $_.Line } }
}
