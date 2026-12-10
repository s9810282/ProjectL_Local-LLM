# 재생 동안 GPU를 누가 얼마나 쓰는지 1초마다 적는다(RB-f2.3, 2026-12-11).
# Windows의 성능 카운터 "GPU Engine"은 프로세스마다, 엔진 종류(3d = 그리기, cuda/compute = 계산 등)마다 사용률을 준다.
# Unity 에디터 프로세스의 그리기 몫과 계산(LLM) 몫, 그리고 다른 프로세스의 합을 한 줄에 적는다.
# 사용: powershell -NoProfile -ExecutionPolicy Bypass -File gpu_engine_log.ps1 -Out <파일> [-Seconds 3600]
param([Parameter(Mandatory = $true)][string]$Out, [int]$Seconds = 3600)

$culture = [System.Globalization.CultureInfo]::InvariantCulture
$utf8 = New-Object System.Text.UTF8Encoding($false)
$writer = New-Object System.IO.StreamWriter($Out, $false, $utf8)
$writer.NewLine = "`n"
$writer.AutoFlush = $true
$writer.WriteLine("time`tunity_3d`tunity_compute`tunity_other`tothers_3d`tothers_rest`tunity_pids")
$until = (Get-Date).AddSeconds($Seconds)
while ((Get-Date) -lt $until) {
    $unity = @(Get-Process -Name Unity -ErrorAction SilentlyContinue | Where-Object { $_.WorkingSet64 -gt 200MB } | ForEach-Object { $_.Id })
    $u3d = 0.0; $ucompute = 0.0; $uother = 0.0; $o3d = 0.0; $orest = 0.0
    try {
        $samples = (Get-Counter '\GPU Engine(*)\Utilization Percentage' -ErrorAction Stop).CounterSamples
        foreach ($sample in $samples) {
            $value = $sample.CookedValue
            if ($value -le 0) { continue }
            $name = $sample.InstanceName
            if ($name -notmatch '^pid_(\d+)_.*engtype_(.+)$') { continue }
            $id = [int]$Matches[1]; $kind = $Matches[2]
            if ($unity -contains $id) {
                if ($kind -eq '3d') { $u3d += $value }
                elseif ($kind -match 'cuda|compute') { $ucompute += $value }
                else { $uother += $value }
            }
            elseif ($kind -eq '3d') { $o3d += $value }
            else { $orest += $value }
        }
    }
    catch { }
    $line = "{0}`t{1}`t{2}`t{3}`t{4}`t{5}`t{6}" -f (Get-Date).ToString("HH:mm:ss", $culture), $u3d.ToString("0.0", $culture),
        $ucompute.ToString("0.0", $culture), $uother.ToString("0.0", $culture), $o3d.ToString("0.0", $culture),
        $orest.ToString("0.0", $culture), ($unity -join ",")
    $writer.WriteLine($line)
}
$writer.Dispose()
