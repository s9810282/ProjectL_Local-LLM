# Research repo only: GPU share of one program (by process name) and of all other programs, about every second.
# Same reading as results\core_port\20261211_f23_unity\gpu_engine_log.ps1 (the editor replays), which only knew "Unity":
# the Windows counter "GPU Engine" per process and engine type (3d = drawing, cuda/compute = the LLM). The first six columns
# are the same, so one tool can read both. Added: GPU memory and core clock from nvidia-smi.
# It ends by itself when the program was there and has gone, or after -Seconds.
# usage: powershell -NoProfile -ExecutionPolicy Bypass -File gpu_process_log.ps1 -Out <file> -ProcessName ProjectL_Research [-Seconds 600]
param([Parameter(Mandatory = $true)][string]$Out, [string]$ProcessName = "ProjectL_Research", [int]$Seconds = 600)

$culture = [System.Globalization.CultureInfo]::InvariantCulture
$utf8 = New-Object System.Text.UTF8Encoding($false)
$writer = New-Object System.IO.StreamWriter($Out, $false, $utf8)
$writer.NewLine = "`n"
$writer.AutoFlush = $true
$writer.WriteLine("time`tgame_3d`tgame_compute`tgame_other`tothers_3d`tothers_rest`tgame_pids`tgpu_mem_mb`tgpu_clock_mhz")
$until = (Get-Date).AddSeconds($Seconds)
$seen = $false
while ((Get-Date) -lt $until) {
    # One query lists the counters once and then reads them every second, 8 times (listing costs about 1.5 s).
    # Processes that start or end make some samples invalid: those samples are skipped, not the whole reading (2026-12-11:
    # the first build run lost more than half of its readings that way).
    $memory = "-"; $clock = "-"
    try {
        $card = (& nvidia-smi --query-gpu=memory.used,clocks.sm --format=csv,noheader,nounits) -split ","
        $memory = $card[0].Trim(); $clock = $card[1].Trim()
    }
    catch { }
    $gone = $false
    Get-Counter '\GPU Engine(*)\Utilization Percentage' -SampleInterval 1 -MaxSamples 8 -ErrorAction SilentlyContinue | ForEach-Object {
        $ids = @(Get-Process -Name $ProcessName -ErrorAction SilentlyContinue | ForEach-Object { $_.Id })
        if ($ids.Count -gt 0) { $seen = $true } elseif ($seen) { $gone = $true }
        $g3d = 0.0; $gcompute = 0.0; $gother = 0.0; $o3d = 0.0; $orest = 0.0; $own = 0
        foreach ($sample in $_.CounterSamples) {
            if ($sample.InstanceName -notmatch '^pid_(\d+)_.*engtype_(.+)$') { continue }
            $id = [int]$Matches[1]; $kind = $Matches[2]
            if ($sample.Status -ne 0) { continue }
            $value = $sample.CookedValue
            $mine = $ids -contains $id
            if ($mine -and $kind -eq '3d') { $own++ }
            if ($value -le 0) { continue }
            if ($mine) {
                if ($kind -eq '3d') { $g3d += $value }
                elseif ($kind -match 'cuda|compute') { $gcompute += $value }
                else { $gother += $value }
            }
            elseif ($kind -eq '3d') { $o3d += $value }
            else { $orest += $value }
        }
        $stamp = $_.Timestamp.ToString("HH:mm:ss.fff", $culture)
        # No valid drawing counter of the program in this reading: not a reading of zero.
        $cells = if ($own -eq 0) { @("-", "-", "-") } else { @($g3d, $gcompute, $gother) | ForEach-Object { $_.ToString("0.0", $culture) } }
        $cells = @($cells) + @($o3d.ToString("0.0", $culture), $orest.ToString("0.0", $culture))
        $writer.WriteLine("$stamp`t$($cells -join "`t")`t$($ids -join ',')`t$memory`t$clock")
    }
    if ($gone) { break }
}
$writer.Dispose()
