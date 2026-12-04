# 스레드 수별 처리량 측정(연구용, 여러 코어 계산 설계 §12.3). Unity를 배치 모드로 띄워 시험 하나를 돌린다.
# 에디터가 이 프로젝트를 열고 있으면 돌지 않는다(먼저 닫을 것). 계획 AI 코드는 부르지 않는다.
#   powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/decision_dump/run_thread_scaling.ps1 -Out <폴더>
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.73f1\Editor\Unity.exe"
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..")).Path
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$env:RESEARCH_SCALING_OUT = Join-Path $Out "thread_scaling.txt"
$env:RESEARCH_DUMP_OUT = ""
$arguments = @(
    "-batchmode", "-nographics", "-projectPath", "`"$root`"",
    "-runTests", "-testPlatform", "EditMode",
    "-testFilter", "ProjectL.Tests.CoreIntegration.ResearchThreadScaling.ResearchMeasureThreadScaling",
    "-testResults", "`"$(Join-Path $Out 'results.xml')`"",
    "-logFile", "`"$(Join-Path $Out 'unity.log')`""
)
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -PassThru
try { $process.PriorityClass = "BelowNormal" } catch { Write-Host "우선순위를 낮추지 못했습니다: $_" }
$process.WaitForExit()
Write-Host "Unity 종료 값 $($process.ExitCode), 결과 $($env:RESEARCH_SCALING_OUT)"
if (Test-Path $env:RESEARCH_SCALING_OUT) { Get-Content $env:RESEARCH_SCALING_OUT -Encoding UTF8 }
exit $process.ExitCode
