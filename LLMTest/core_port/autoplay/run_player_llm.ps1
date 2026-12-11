# Research repo only: start a built player once with the per-unit LLM layer and record what is needed to compare it with the
# editor replays (docs\2026-12-11-tac-llm-build-measure.md T3). One call = one launch.
# Order: HID probe (no launch when a device does not answer) -> wait until the PC's CPU use is below 50 % -> start the GPU log
# -> start the game -> CPU use every 10 s -> wait until the game ends -> what is left 5 s later.
# The game process is not bound to cores and keeps its normal priority (the editor replays were not bound either).
# Output folder -Out (must not exist yet):
#   llm\           meta.json, load.json, requests.jsonl, decisions.jsonl (written by the game)
#   gpu.tsv        GPU share of the game and of other processes (gpu_process_log.ps1)
#   cpu.txt        total CPU use of the PC, every 10 s, last line = count / over 90 / max
#   end.txt        arguments, start time, how the game ended, processes left
#   hid_probe.txt  the HID probe    player.log  the game's log    lines.txt, done.txt  autoplay (-Mode auto)
# -Mode auto   the built-in autoplay places the main unit, enters combat and ends turns; it quits the game by itself after
#              300 s. Do not touch mouse or keyboard while it runs.
# -Mode play   a person plays; the script waits until the game is closed.
# -CloseAfterSeconds N   close the window after N seconds (the way a user quits) instead of waiting.
# -Model bundled  do not name a model: the game uses the one in the build (build_player.ps1 -ShipModel) and preloads it.
# -Bare        start the exe without any argument, like a double click (needs -Mode play). The game then writes its records
#              to its own folder (AppData\LocalLow\<company>\<product>): they are copied to -Out when it has ended.
# usage: run_player_llm.ps1 -Build "$env:TEMP\ProjectL_ResearchBuild_MONO_LLM_P30" -Out <new folder> -Mode auto
param(
    [Parameter(Mandatory = $true)][string]$Build,     # folder that holds ProjectL_Research.exe
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Mode = "auto",       # auto | play
    [string]$Llm = "auto",        # -researchLlm: auto | off | fake:rule[:ms]
    [string]$Model = "",          # default: the model of LLMTest\config\llm_runner.json (the measured one)
    [string]$Preload = "on",
    [string]$Extra = "",
    [switch]$Bare,
    [int]$CloseAfterSeconds = 0,
    [int]$TimeoutSeconds = 480
)
$ErrorActionPreference = "Stop"
. (Join-Path $PSScriptRoot "win.ps1")
$utf8 = New-Object System.Text.UTF8Encoding($false)
$culture = [System.Globalization.CultureInfo]::InvariantCulture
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
if (@("auto", "play") -notcontains $Mode) { throw "unknown mode $Mode" }
$exe = Join-Path $Build "ProjectL_Research.exe"
if (-not (Test-Path $exe)) { throw "no player at $exe" }
if (Test-Path $Out) { throw "the output folder already exists: $Out" }
if ($Model -eq "") {
    $config = Join-Path $PSScriptRoot "..\..\config\llm_runner.json"
    $Model = ([System.IO.File]::ReadAllText((Resolve-Path $config).Path, $utf8) | ConvertFrom-Json).model
}
if ($Model -ne "bundled" -and -not (Test-Path $Model)) { throw "model file not found: $Model" }
if ($Bare -and $Mode -ne "play") { throw "-Bare needs -Mode play" }
if (@(Get-Process ProjectL_Research -ErrorAction SilentlyContinue).Count -gt 0) { throw "a game process is already there" }
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path

# 1. HID probe in its own process: when a device does not answer, the probe itself cannot end.
$probeFile = Join-Path $Out "hid_probe.txt"
$probe = Start-Process powershell -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $PSScriptRoot 'hid_probe.ps1')`"" -PassThru -WindowStyle Hidden -RedirectStandardOutput $probeFile
$null = $probe.Handle
[void]$probe.WaitForExit(90000)
$probeText = if (Test-Path $probeFile) { [System.IO.File]::ReadAllText($probeFile) } else { "" }
$keyboard = @(Get-PnpDevice -PresentOnly | Where-Object { $_.InstanceId -match 'VID_1B1C&PID_1B3F' }).Count
if ($probeText -match "NO ANSWER" -or $probeText -notmatch "probe finished") { throw "HID probe: a device does not answer, the game is not started (see $probeFile)" }
Write-Host "HID probe ok, $(([regex]::Matches($probeText, 'VID ')).Count) devices answered, K68 interfaces present: $keyboard"

# 2. Start only when the PC is below 50 % CPU (mean of 3 s).
[void][ResearchSystemTimes]::Next()
$quiet = $false
for ($try = 0; $try -lt 40 -and -not $quiet; $try++) {
    Start-Sleep -Seconds 3
    $before = [Math]::Round([ResearchSystemTimes]::Next(), 1)
    $quiet = $before -lt 50
}
if (-not $quiet) { throw "CPU use stayed at 50 % or more for 2 minutes (last $before)" }

# 3. GPU log: ends by itself when the game has gone.
$gpuFile = Join-Path $Out "gpu.tsv"
$gpuLog = Start-Process powershell -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$(Join-Path $PSScriptRoot 'gpu_process_log.ps1')`" -Out `"$gpuFile`" -ProcessName ProjectL_Research -Seconds $($TimeoutSeconds + 120)" -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 4

# 4. The game.
$log = Join-Path $Out "player.log"
$modelArguments = if ($Model -eq "bundled") { "" } else { " -researchLlmModel `"$Model`" -researchLlmPreload $Preload" }
$arguments = "-researchNoTutorial -researchFrameInfo -researchLlm $Llm$modelArguments -researchLlmLog `"$(Join-Path $Out 'llm')`" $Extra"
if ($Mode -eq "auto") { $arguments = "-researchAutoPlay -researchOut `"$Out`" -researchGc auto " + $arguments }
$arguments = "$arguments -screen-fullscreen 1 -screen-width 1920 -screen-height 1080 -logFile `"$log`""
$otherHandlers = @(Get-Process UnityCrashHandler64 -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })
if ($Bare) { $arguments = "(none)"; $process = Start-Process -FilePath $exe -WorkingDirectory $Build -PassThru }
else { $process = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru }
$null = $process.Handle
$start = $process.StartTime
$end = New-Object System.Collections.Generic.List[string]
$end.Add("build $Build")
$end.Add("arguments $arguments")
$end.Add("K68 interfaces present $keyboard, cpu before start $($before.ToString($culture))")
$end.Add(("game start {0:yyyy-MM-dd HH:mm:ss.fff}" -f $start))
$samples = New-Object System.Collections.Generic.List[string]
$over = 0; $max = 0.0; $peak = 0; $tick = 0
$how = "by itself"
$asked = $null
[void][ResearchSystemTimes]::Next()
$deadline = $start.AddSeconds($TimeoutSeconds)
while (-not $process.HasExited) {
    if ($Mode -eq "auto") {
        $p = Get-Process -Id $process.Id -ErrorAction SilentlyContinue
        if ($p -and $p.MainWindowHandle -ne 0) { [void][ResearchWindow]::Front($p.MainWindowHandle) }
    }
    try { $process.Refresh(); $peak = [Math]::Max($peak, [Math]::Round($process.PeakWorkingSet64 / 1MB)) } catch { }
    [void]$process.WaitForExit(2000)
    $tick++
    if ($tick % 5 -eq 0) {
        $value = [Math]::Round([ResearchSystemTimes]::Next(), 1)
        $samples.Add(("{0:HH:mm:ss}`t{1}" -f (Get-Date), $value.ToString($culture)))
        if ($value -gt 90) { $over++ }
        if ($value -gt $max) { $max = $value }
    }
    $now = Get-Date
    $closeNow = ($CloseAfterSeconds -gt 0 -and $now -gt $start.AddSeconds($CloseAfterSeconds)) -or ($Mode -eq "auto" -and $now -gt $deadline)
    if ($closeNow -and -not $asked -and -not $process.HasExited) {
        $asked = $now
        $how = if ($now -gt $deadline) { "window closed at the time limit" } else { "window closed by this script" }
        [void]$process.CloseMainWindow()
    }
    if ($asked -and $now -gt $asked.AddSeconds(20) -and -not $process.HasExited) {
        # Not killed: when the K68 keyboard has stopped answering, a forced end leaves a process that nothing can end
        # (2026-12-04, again 2026-12-11). Unplug and replug the keyboard, then the game ends by itself.
        $how += ", did not end within 20 s: left alone (replug the K68 keyboard)"
        break
    }
}
$exit = if ($process.HasExited) { $process.ExitTime } else { Get-Date }
$end.Add(("game end {0:yyyy-MM-dd HH:mm:ss.fff} ({1:F0} s), {2}" -f $exit, ($exit - $start).TotalSeconds, $how))
if ($asked -and $process.HasExited) { $end.Add(("closing took {0:F0} ms" -f ($exit - $asked).TotalMilliseconds)) }
$done = Join-Path $Out "done.txt"
# Autoplay writes done.txt and then asks the game to quit: the gap is the time the game needed to end.
if (Test-Path $done) { $end.Add(("from autoplay's quit request to process end {0:F0} ms" -f ($exit - (Get-Item $done).LastWriteTime).TotalMilliseconds)) }
$end.Add("exit code $(if ($process.HasExited) { $process.ExitCode } else { 'none, still running' }), peakWorkingSetMB $peak")
Start-Sleep -Seconds 5
$handlers = @(Get-Process UnityCrashHandler64 -ErrorAction SilentlyContinue | Where-Object { $otherHandlers -notcontains $_.Id }).Count
$end.Add("after5s game $(@(Get-Process ProjectL_Research -ErrorAction SilentlyContinue).Count) crashHandler $handlers")
if ($Bare) {
    $info = [System.IO.File]::ReadAllLines((Join-Path $Build "ProjectL_Research_Data\app.info"))
    $own = Join-Path $env:USERPROFILE "AppData\LocalLow\$($info[0])\$($info[1])"
    if (Test-Path (Join-Path $own "Player.log")) { Copy-Item (Join-Path $own "Player.log") $log }
    $records = Get-ChildItem (Join-Path $own "research_llm") -Directory -ErrorAction SilentlyContinue | Where-Object { $_.CreationTime -ge $start } | Sort-Object CreationTime | Select-Object -Last 1
    if ($records) { Copy-Item $records.FullName (Join-Path $Out "llm") -Recurse; $end.Add("records copied from $($records.FullName)") } else { $end.Add("no LLM records in $own") }
}
[void]$gpuLog.WaitForExit(20000)
if (-not $gpuLog.HasExited) { Stop-Process -Id $gpuLog.Id -Force -ErrorAction SilentlyContinue; $end.Add("the GPU log was stopped by this script") }
$summary = "cpu samples`t$($samples.Count)`tover90`t$over`tmax`t$($max.ToString($culture))"
[System.IO.File]::WriteAllText((Join-Path $Out "cpu.txt"), (($samples + $summary) -join "`n") + "`n", $utf8)
[System.IO.File]::WriteAllText((Join-Path $Out "end.txt"), ($end -join "`n") + "`n", $utf8)
# Result files use LF.
foreach ($name in @("hid_probe.txt", "lines.txt", "done.txt", "player.log")) {
    $file = Join-Path $Out $name
    if (Test-Path $file) { [System.IO.File]::WriteAllText($file, [System.IO.File]::ReadAllText($file, $utf8).Replace("`r`n", "`n"), $utf8) }
}
Write-Host $summary
$end | ForEach-Object { Write-Host $_ }
if (Test-Path $log) { Select-String -Path $log -Pattern "\[.{1,3} .{1,3} LLM\]|LLM service created|Exception" -Encoding UTF8 | Select-Object -First 20 | ForEach-Object { Write-Host $_.Line } }
