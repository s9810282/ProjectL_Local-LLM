# 게임 Core 적 결정 내보내기(연구용). Unity를 배치 모드로 띄워 시험 하나를 돌린다.
# 에디터가 이 프로젝트를 열고 있으면 돌지 않는다(먼저 닫을 것).
#   powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/decision_dump/run_dump.ps1 -Out <폴더>
param(
    [Parameter(Mandatory = $true)][string]$Out,
    [string]$Stages = "",          # 비우면 1120~1134(측정 15판). 쉼표로 나눈 스테이지 키
    [string]$Scripts = "",         # 비우면 Hold,Advance,Fight
    [int]$Rounds = 6,
    [switch]$NoGimmicks,           # 전투 정의에서 스테이지 기믹을 뺀다(시뮬레이터 측정 조건)
    [string]$Model = "Utility",    # 적 AI 종류: Utility(게임 기본) 또는 TurnPlanner(연구용 턴 계획 AI)
    [string]$Style = "",           # 계획 AI 성향 값 덧씌우기(예: "g0,l0"). 비우면 조정 에셋의 프리셋 값
    [switch]$Jobs,                 # 계획마다 일 크기를 잰다(여러 코어 설계 MC-0). 계획을 한 번 더 세우므로 시간이 약 두 배
    [int]$Workers = 0,             # 계획 AI 일꾼 수(여러 코어 설계 MC5). 0이면 게임 기본값(논리 코어 6개 이상이면 2명)
    [string]$PlannerHost = "",     # 계획을 게임 밖 계획 프로그램에 맡긴다(다른 프로세스 설계 C-1b). 프로그램 경로. 비우면 게임 안에서 계산한다
    [string]$PlannerNative = "",   # 계획을 네이티브 DLL에 맡긴다(IL2CPP·배포 설계 §16 UN1). DLL 경로. 비우면 쓰지 않는다
    [string]$Unity = "C:\Program Files\Unity\Hub\Editor\6000.0.73f1\Editor\Unity.exe",
    [int64]$Affinity = 0x3FF       # 쓸 논리 코어(기본 10개). 0이면 제한 없음
)
$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..")).Path
New-Item -ItemType Directory -Force $Out | Out-Null
$Out = (Resolve-Path $Out).Path
$env:PYTHONIOENCODING = "utf-8"
python (Join-Path $root "LLMTest\tools\core_compare.py") placements (Join-Path $Out "placements.tsv")
if ($LASTEXITCODE -ne 0) { throw "배치 칸 표를 만들지 못했습니다." }

$env:RESEARCH_DUMP_OUT = $Out
$env:RESEARCH_DUMP_PLACEMENTS = Join-Path $Out "placements.tsv"
$env:RESEARCH_DUMP_STAGES = $Stages
$env:RESEARCH_DUMP_SCRIPTS = $Scripts
$env:RESEARCH_DUMP_ROUNDS = "$Rounds"
$env:RESEARCH_DUMP_GIMMICKS = $(if ($NoGimmicks) { "off" } else { "on" })
$env:RESEARCH_DUMP_MODEL = $Model
$env:RESEARCH_DUMP_STYLE = $Style
$env:RESEARCH_DUMP_JOBS = $(if ($Jobs) { "on" } else { "" })
$arguments = @(
    "-batchmode", "-nographics", "-projectPath", "`"$root`"",
    "-runTests", "-testPlatform", "EditMode",
    "-testFilter", "ProjectL.Tests.CoreIntegration.EnemyStageBehaviorCorpus.ResearchDumpEnemyDecisions",
    "-testResults", "`"$(Join-Path $Out 'results.xml')`"",
    "-logFile", "`"$(Join-Path $Out 'unity.log')`""
)
if ($Workers -gt 0) { $arguments += @("-researchPlannerWorkers", "$Workers") }
if ($PlannerHost -ne "") { $arguments += @("-researchPlannerHost", "`"$PlannerHost`"", "-researchPlannerHostLog", "`"$(Join-Path $Out 'planner_host.log')`"") }
if ($PlannerNative -ne "") { $arguments += @("-researchPlannerNative", "`"$PlannerNative`"", "-researchPlannerNativeLog", "`"$(Join-Path $Out 'planner_native.log')`"") }
$started = Get-Date
$process = Start-Process -FilePath $Unity -ArgumentList $arguments -PassThru
try {
    $process.PriorityClass = "BelowNormal"
    if ($Affinity -ne 0) { $process.ProcessorAffinity = [IntPtr]$Affinity }
} catch { Write-Host "우선순위·코어 제한을 걸지 못했습니다: $_" }
$process.WaitForExit()
$seconds = [int]((Get-Date) - $started).TotalSeconds
Write-Host "Unity 종료 값 $($process.ExitCode), ${seconds}초, 결과 $Out"
exit $process.ExitCode
