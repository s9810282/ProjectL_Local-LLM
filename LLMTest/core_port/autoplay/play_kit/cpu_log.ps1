# Research repo play kit (deploy design section 22): record how much CPU the game process uses while a person plays.
# Started by the run_*.bat files next to it. It waits for ProjectL_Research.exe from this folder, then writes one line per
# second into logs\cpu_<mode>_<time>.txt until the game ends:
#   time, game CPU as percent of the whole PC, game CPU in cores, whole-PC CPU percent, game memory (MB), game threads
# and a summary at the end. It only reads process counters (no injection, nothing sent anywhere). ASCII only.
# The run_*.bat files start it without a window. If its process is killed, the lines written so far stay in the file
# but there is no summary line.
param(
    [string]$Mode = "dll",
    [int]$WaitSeconds = 120,
    [int]$MaxMinutes = 180
)
$ErrorActionPreference = "Continue"
$here = Split-Path $PSCommandPath
$logs = Join-Path $here "logs"
New-Item -ItemType Directory -Force $logs | Out-Null
$out = Join-Path $logs ("cpu_{0}_{1:yyyyMMdd_HHmmss}.txt" -f $Mode, (Get-Date))
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class PlayKitSystemTimes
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
$exe = Join-Path $here "ProjectL_Research.exe"
$writer = New-Object System.IO.StreamWriter($out, $false, (New-Object System.Text.UTF8Encoding($false)))
$writer.AutoFlush = $true
$cores = [Environment]::ProcessorCount
$writer.WriteLine("# play kit cpu log, mode $Mode, logical cores $cores, started $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')")
$deadline = (Get-Date).AddSeconds($WaitSeconds)
$game = $null
while (-not $game -and (Get-Date) -lt $deadline) {
    $game = Get-Process ProjectL_Research -ErrorAction SilentlyContinue | Where-Object { try { $_.Path -eq $exe } catch { $false } } | Sort-Object StartTime -Descending | Select-Object -First 1
    if (-not $game) { Start-Sleep -Milliseconds 300 }
}
if (-not $game) { $writer.WriteLine("# no game process from this folder appeared within $WaitSeconds s"); $writer.Close(); exit 1 }
$writer.WriteLine("# game pid $($game.Id) started $($game.StartTime.ToString('HH:mm:ss.fff'))")
$writer.WriteLine("time`tgamePercentOfPc`tgameCores`tpcPercent`tgameMemoryMB`tgameThreads")
[void][PlayKitSystemTimes]::Next()
$watch = [System.Diagnostics.Stopwatch]::StartNew()
$lastCpu = $game.TotalProcessorTime.TotalSeconds
$lastAt = $watch.Elapsed.TotalSeconds
$values = New-Object System.Collections.Generic.List[double]
$pcValues = New-Object System.Collections.Generic.List[double]
$noWindow = 0
$stop = (Get-Date).AddMinutes($MaxMinutes)
$why = "the game ended"
try {
while ($true) {
    Start-Sleep -Milliseconds 1000
    $game.Refresh()
    if ($game.HasExited) { break }
    $now = $watch.Elapsed.TotalSeconds
    try { $cpu = $game.TotalProcessorTime.TotalSeconds } catch { break }
    $coresUsed = ($cpu - $lastCpu) / ($now - $lastAt)
    $percent = 100.0 * $coresUsed / $cores
    $pc = [PlayKitSystemTimes]::Next()
    $lastCpu = $cpu; $lastAt = $now
    $values.Add($percent); $pcValues.Add($pc)
    $writer.WriteLine(("{0:HH:mm:ss}`t{1:F1}`t{2:F2}`t{3:F1}`t{4:F0}`t{5}" -f (Get-Date), $percent, $coresUsed, $pc, ($game.WorkingSet64 / 1MB), $game.Threads.Count))
    # A game that hangs while quitting keeps its process but loses its window: stop after 30 s without a window.
    if ($game.MainWindowHandle -eq [IntPtr]::Zero) { $noWindow++ } else { $noWindow = 0 }
    if ($noWindow -ge 30 -and $values.Count -gt 60) { $why = "the game had no window for 30 s (it may be stuck while quitting)"; break }
    if ((Get-Date) -gt $stop) { $why = "the $MaxMinutes minute limit"; break }
}
} catch {
    # Whatever stops the loop is written into the log, so that a short record explains itself.
    $why = "an error in the logger: $($_.Exception.GetType().Name): $($_.Exception.Message)"
}
function Percentile($list, $p) { if ($list.Count -eq 0) { return 0 }; $sorted = $list | Sort-Object; return $sorted[[Math]::Min($sorted.Count - 1, [int][Math]::Floor($p * $sorted.Count))] }
$writer.WriteLine("# stopped because $why, $(Get-Date -Format 'HH:mm:ss'); samples $($values.Count)")
if ($values.Count -gt 0) {
    $writer.WriteLine(("# game percent of PC: median {0:F1}, p90 {1:F1}, max {2:F1}; seconds at 30 or more: {3}" -f (Percentile $values 0.5), (Percentile $values 0.9), ($values | Measure-Object -Maximum).Maximum, @($values | Where-Object { $_ -ge 30 }).Count))
    $writer.WriteLine(("# whole PC percent: median {0:F1}, p90 {1:F1}, max {2:F1}" -f (Percentile $pcValues 0.5), (Percentile $pcValues 0.9), ($pcValues | Measure-Object -Maximum).Maximum))
}
$writer.Close()
