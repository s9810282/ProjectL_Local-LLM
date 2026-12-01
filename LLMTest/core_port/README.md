# 턴 계획 AI의 게임 Core 판 (연구 저장소 전용)

연구 시뮬레이터의 적 턴 계획 AI(`plan4:g1`)를 게임 Core에 옮긴 것이다. 설계·계획·구현 기록은 [Core 이식 설계](../docs/2026-11-18-core-turn-planner-port-design.md)에 있다. 2026-11-18부터 깊은 V는 한 턴 더 보기(`plan4:g1:l1`, [한 턴 더 보기 설계](../docs/2026-11-18-planner-two-turn-lookahead-design.md) §10)다.

- **이 저장소(Local LLM)에만 있다.** 팀 저장소(Project_L)·develop에는 올리지 않았다(2026-11-18 사용자 결정).
- 기본은 지금 게임 적 AI(Utility)다. 조정 에셋에서 고를 때만 계획 AI가 돈다.

## 1 파일

| 자리 | 내용 |
|---|---|
| `Assets/ResearchEnemyPlanner/` | 계획 AI 코드 전부(+ `.meta`). `ResearchEnemyPlanner.asmref`로 `ProjectL.Core.Application` 어셈블리에 붙는다 |
| `LLMTest/core_port/hooks.patch` | 기존 게임 파일에 넣은 연결 줄(아래 표) |
| `LLMTest/core_port/nolambda/make.py` | Core 계산기의 람다(LINQ·단계 함수 콜백)를 같은 결과의 반복문·단계 없는 판으로 바꿔 넣는 스크립트(2026-11-19부터 이 저장소의 Core에 적용, 아래 §3의 4번, [`nolambda/README.md`](nolambda/README.md)) |
| `LLMTest/core_port/autoplay/` + `Assets/ResearchEnemyPlanner/Editor/` | 열려 있는 에디터에서 재생·메인 배치·전투 진입·턴 종료를 스스로 돌려 계획 AI 콘솔 줄을 받는 자동 재생([`autoplay/README.md`](autoplay/README.md)) |
| `LLMTest/core_port/harness/` | Unity 밖에서 Core를 묶어 계획 AI를 돌려 보는 측정 도구(저장소 시험이 아니다) |
| `LLMTest/core_port/decision_dump/` + `Assets/ResearchEnemyPlanner/CoreDecisionDump/` | 게임 Core의 적 AI(Utility)를 운영 스테이지에서 돌려 결정 직전 판·고른 행동·후보 점수를 내보내는 시험과 실행 스크립트. 시뮬레이터의 게임 AI 복제·엔진을 게임과 맞대 본다(2026-11-30, [`decision_dump/README.md`](decision_dump/README.md)). 2026-12-01부터 이 폴더의 턴 계획 AI로도 돌릴 수 있다(`-Model TurnPlanner`): Core 안에서 계획 AI를 재고 시뮬레이터 계획 AI와 맞대 본 기록은 [`docs/2026-12-01-core-planner-in-core.md`](../docs/2026-12-01-core-planner-in-core.md) |
| `LLMTest/core_port/check_stage/` | 재생 확인용 스테이지 `Combat_Research_AiCheck`를 만드는 스크립트(`make_check_stage.py`, `--remove`로 지움)와 시뮬레이터 미리 보기(`preview.py`). 스테이지 에셋 셋과 표 등록 둘을 만든다. 무엇을 보는 판인지는 [판 값 고치기 이식 설계](../docs/2026-11-19-research-planner-value-fix-port-design.md) §8.6 |

계획 AI 코드(`Assets/ResearchEnemyPlanner/`):

| 파일 | 하는 일 | 시뮬레이터 원본 |
|---|---|---|
| `EnemyTurnPlanner.cs` | 세션이 부르는 입구. 보관 계획 확인, 계획, 2단 평가, 거절 처리, 예외가 나면 지금 AI로 | `planner.PlannerPolicy` |
| `EnemyTurnPlannerConfig.cs` | 고정 값 둘(끝난 판 값, 계산 스레드 우선순위 Lowest). 성향·계산 크기 값은 조정 에셋 프리셋으로 옮김(아래 §2) | `PlannerConfig` |
| `EnemyTurnPlan.cs` | 한 적 턴의 계획(행동마다 행동 전 판 서명)과 계획 수치(2026-12-01부터 기믹 예보의 사실 수·물음 수·시간도) | — |
| `PlannerBoard.cs` | 공정 입력(적이 모르는 칸 빼기 + 난수 씨앗), 판 서명, 입력 다시 만들기, 행동 돌리기(`PlannerSimulator`) | `planner.signature`, `prediction_seed` |
| `PlannerEvaluator.cs` | 빠른 V(자산·위험·기회·거리 벌점·G1), 도달 표, 예상 피해, 빠른 이동 점수. 걸음 벌점 대상 고정(`StepTargets`)·기회 모으기(`Opportunity`)는 프리셋 값이 켤 때만(2026-11-19). 2026-12-01부터 기믹 손실 항(판 값·빠른 이동 점수), 기믹으로 다음 차례에 칠 수 없는 우리 유닛의 기회 빼기, 하붑 구름이 다음 공격 전에 옮겨 가면 구름을 뺀 도달 표([기믹 경고 읽기 설계](../docs/2026-12-01-planner-gimmick-forecast-design.md)). 2026-12-01 평가식 맞추기([설계](../docs/2026-12-01-planner-evaluator-alignment-design.md)): 본부 가치는 처음 배치된 적만, 도달 표는 선 칸마다 조준별 지정 칸 + 벽 가림(`Cover`, 실제 공격 판정의 두 함수) | `evaluate.Evaluator`(기믹 항은 Core 판에만) |
| `PlannerHazards.cs` | 계획 하나 동안 게임 AI의 공통 위험 예보(`StageHazardForecast`)를 한 번 만들어, 판·칸마다 우리 유닛이 기믹으로 잃는 전력, 다음 차례에 칠 수 없는지, 전투가 기믹으로 끝나는지, 하붑 구름을 잊는지 답한다. 기믹 무게가 0이거나 예보가 비면 만들지 않는다(2026-12-01, [기믹 경고 읽기 설계](../docs/2026-12-01-planner-gimmick-forecast-design.md)) | — (Core 판에만) |
| `PlannerDamageMemo.cs` | 예상 피해 기억(계획 하나 동안, 대표 객체 열쇠). 같은 답이 확실한 질문만 다시 쓴다([기억 설계](../docs/2026-11-18-planner-damage-memo-design.md) §12) | — (Core 판에만) |
| `PlannerCandidates.cs` | 유닛 하나의 후보(제자리 공격·이동·이동 + 공격, 도발 규칙) | `analysis.unit_options` |
| `PlannerBeam.cs` | 빔 탐색, 다시 매김 후보 모음. 행동 규칙 벌점(`IdleCost`·`PlanValue`, 프리셋 값이 0이면 0) | `PlannerPolicy._make_plan`·`idle_cost` |
| `PlannerReply.cs` | 깊은 V: 한 턴 더 보기(위험 판에서 플레이어 유닛을 차례대로 둔 뒤 판의 빠른 V). 옛 깊은 V(위험 판·기회 판에서 따로 고른 응수)도 남김. 한 턴 더 본 끝 판에는 기믹 손실 항을 넣지 않는다(기믹이 이미 일어난 판) | `reply.py` |

기존 파일에 넣은 연결 줄(`hooks.patch`):

| 파일 | 넣은 것 |
|---|---|
| `…/Contracts/Combat/EnemyAi/EnemyDecisionSettings.cs` | 열거형 `EnemyDecisionModel { Utility, TurnPlanner }`, 속성 `DecisionModel`·`PlannerStyle`, 생성자 끝 선택 인자, 성향 값 묶음 `EnemyTurnPlannerStyle`(기본값의 원본). 2026-12-01 기믹 손실 무게 `HazardWeight`(기본 1, 생성자 끝 선택 인자) |
| `…/Application/Combat/EnemyAi/EnemyDecisionSession.cs` | 생성자 갈래: `TurnPlanner`면 `EnemyTurnPlanner.Steps`(설정의 성향 값을 넘김), 일 스레드를 기다리는 중 표시 `IsWaiting` |
| `…/Application/Combat/EnemyAi/EnemyDecisionSideCache.cs` | 턴 계획 보관 칸 `TurnPlan`, 범위가 바뀌면 비움 |
| `…/DataBaseSystem/Data/InGame/Table/EnemyAi/Item/EnemyAiTuningData.cs` | 값 `DecisionModel`·`PlannerStyle`, `ToSettings()`가 넘김 |
| `…/DataBaseSystem/Data/InGame/Table/EnemyAi/Item/EnemyAiTuningDataSO.cs` | 인스펙터 칸 "적 AI 종류 (연구용)", 성향 프리셋 칸과 그 위 판 점수 식 상자 |
| `…/DataBaseSystem/Data/InGame/Table/EnemyAi/Item/EnemyTurnPlannerPresetSO.cs`(새 파일) | 성향 프리셋 입력 SO, 판 점수 식 `Formula`, 설명 상자 속성·그리기. "자연스러움" 칸 셋(행동 규칙·걸음 벌점 대상 고정·기회 모으기, 새 프리셋은 끔). 2026-12-01 "기믹" 칸 `hazardWeight`(새 프리셋은 1), 판 점수 식에 기믹 손실 항 |
| `Assets/ProjectL/DataBaseSO/InGameGroup/EnemyAi/Item/EnemyTurnPlannerPreset_Default.asset`(새 파일) | 기본 프리셋. 성향·계산 크기는 코드 기본값, "자연스러움" 셋은 켬(행동 규칙 0.25·걸음 벌점 대상 고정·기회 모으기, 2026-11-19 [판 값 고치기 이식 설계](../docs/2026-11-19-research-planner-value-fix-port-design.md)), 기믹 손실 무게 1(2026-12-01) |
| `…/EnemyAi/Item/EnemyTurnPlannerPreset_Before1119.asset`(새 파일) | 옛 값 프리셋: 위와 같되 "자연스러움" 셋이 꺼져 있고 기믹 손실 무게가 0이다(2026-11-19 전의 적, 기믹 경고를 읽지 않음). 견줄 때 조정 에셋에 끼운다 |
| `Assets/ProjectL/DataBaseSO/InGameGroup/EnemyAi/Item/EnemyAiTuning_Default.asset` | `decisionModel: 1`(TurnPlanner), `plannerPreset` = 기본 프리셋 |
| `…/CoreSystem/CombatSystem/CombatAdvanceService.cs` | 계획 AI가 일 스레드를 기다리는 동안 그 프레임 준비를 멈춤, 새 계획이 나오면 콘솔에 시간·쓴 성향 값 한 줄(2026-11-18 BG-a. 그 전의 12ms 예산 줄은 걷음, 예산은 모두 1ms). 기다리는 동안 프레임마다 시간과 GC 수집 여부를 모아 계획이 끝날 때 한 줄로 냄(프레임 진단, 병렬 설계 §13.1. 그 전의 GC 조각 1ms 실험은 걷음) |
| `…/LifeCycleSystem/LifeCycles/Combat/Plans/CombatPlan.cs` | 판단 12행: 연출이 남아 있어도 자동 국면의 적 결정 준비(`PrepareAdvance`)는 등록한다(2026-11-19 속도 방향 A, 병렬 설계 §20). 준비된 결정의 실행·그 밖의 자동 진행은 그대로 연출 끝 뒤 |
| `…/ViewSystem/Boot/GameBootstrap.cs` | 개발 빌드를 실행 인자 `-researchNoTutorial`로 띄우면 튜토리얼 자동 시작을 끔(2026-11-20, 빌드 자동 재생용, 병렬 설계 §26). 에디터·출시 빌드에는 영향 없음 |

## 2 켜고 끄기

1. Unity에서 `Assets/ProjectL/DataBaseSO/InGameGroup/EnemyAi/Item/EnemyAiTuning_Default.asset`을 연다.
2. "적 AI 종류 (연구용)"의 **Decision Model**을 `TurnPlanner`로 바꾸고 재생한다. 값은 게임 시작 때 한 번 읽는다.
3. 끝나면 `Utility`로 되돌린다. 에셋에 칸이 없거나 `Utility`면 지금 게임과 똑같다.

성향 바꾸기(2026-11-18, [Core 이식 설계](../docs/2026-11-18-core-turn-planner-port-design.md) §11):

1. `EnemyTurnPlannerPreset_Default.asset`을 복제해(Ctrl+D) 이름을 붙인다. 새로 만들 때는 메뉴 `ProjectL/Database/InGame/EnemyTurnPlannerPreset (연구용)`.
2. 값을 바꾼다. 칸에 마우스를 올리면 뜻이 나오고, 맨 위 상자가 판 점수 식이다.
3. 조정 에셋 `EnemyAiTuning_Default.asset`의 **Planner Preset** 칸에 넣고 재생한다. 비우면 기본값이다.
4. 콘솔의 `[턴 계획 AI] 준비 시작부터 결정까지 …` 줄 끝에 쓴 값이 나온다.
5. 2026-11-19 전의 적과 견주려면 **Planner Preset** 칸에 `EnemyTurnPlannerPreset_Before1119`를 넣는다("자연스러움" 셋이 꺼진 값). 돌아올 때는 `EnemyTurnPlannerPreset_Default`를 다시 넣는다.

**지금 알아 둘 것 (2026-11-18 BG-a):** 계획은 일 스레드에서 돈다(`LLMTest/docs/2026-11-18-planner-background-parallel-design.md`). 그래서 계산하는 동안에도 프레임은 거의 떨어지지 않을 것으로 본다(추정, 재생 확인 전). 대신 기다림은 계산 시간 그대로라, 적 턴 첫 행동까지 Unity 에디터에서 약 20초로 본다(추정: 12ms 예산 때 사용자가 본 30초 이상에서 계산 몫만). 계획이 끝나면 콘솔에 `[턴 계획 AI] 준비 시작부터 결정까지 N초 …` 한 줄이 남는다. 첫 행동 뒤에는 보관한 계획에서 바로 꺼낸다. 여러 코어로 나눠 계산하는 일(BG-b)은 아직이다.

진단(`EnemyDecisionDiagnostics`, 세션마다):

| 칸 | 계획 AI에서의 뜻 |
|---|---|
| `CacheHits` | 보관한 턴 계획에서 행동을 꺼낸 수 |
| `CapHits` | 계획이 실패해(예외 또는 지금 판에 맞는 행동 없음) 그 행동을 지금 AI로 고른 수 |
| `ExpandedNodes` | 빠른 V로 매긴 판 수 |
| `PreviewCalls` | 엔진으로 돌린 행동 수(빔 + 2단 평가) |

## 3 develop 갱신 때

갱신 절차(인계 문서 §0·§10, 커밋 `c449c977`·`235b6291`의 방식, 2026-11-27 `CronicleDevelop` `20649fe65` 갱신도 같음)는 `LLMTest/` 밖을 develop과 똑같이 만든다. 이 작업을 지키려면 두 가지를 바꾼다.

0. 먼저 이 저장소의 `origin/main`을 받는다(다른 PC에서 올린 연구 커밋이 `LLMTest/` 밖 파일도 고친다 — 받지 않고 갱신하면 그 변경이 빠진다). 그다음 갱신할 브랜치와 그 LFS 개체를 받는다. 이 저장소의 LFS 저장소에는 새 그림·소리·모델이 없어서, LFS는 Project_L에서 받아야 체크아웃 때 포인터로 남지 않는다.

```bash
git pull --ff-only origin main
git fetch https://github.com/ANTI-LIKE/Project_L.git CronicleDevelop
git -c lfs.url=https://github.com/ANTI-LIKE/Project_L.git/info/lfs lfs fetch origin <FETCH_HEAD의 전체 해시>
```

1. develop에 없는 파일을 지울 때 `Assets/ResearchEnemyPlanner/`와 `Assets/ResearchEnemyPlanner.meta`를 목록에서 뺀다. 프리셋 SO·기본 프리셋(위 표의 새 파일)은 지워져도 3번 패치가 다시 만든다(`.meta` GUID도 패치 안에 있다).
2. 파일을 develop 판으로 맞출 때도 그 폴더를 뺀다.

```bash
git checkout FETCH_HEAD -- . ':(exclude)LLMTest' ':(exclude)Assets/ResearchEnemyPlanner' ':(exclude)Assets/ResearchEnemyPlanner.meta'
```

3. 그 뒤 연결 줄을 다시 붙인다. **충돌하면 멈추고 사용자에게 보고한다**(develop에서 그 파일이 바뀌었다는 뜻이다).

```bash
git apply --3way LLMTest/core_port/hooks.patch
```

4. **Core 람다 걷기를 다시 넣는다**(2026-11-19부터). develop 판 Core는 람다가 그대로이므로, 3번 뒤에 `python -I LLMTest/core_port/nolambda/make.py --apply`를 돌린다. 고칠 문장이 develop에서 바뀌었으면 스크립트가 멈춘다 — 그 자리를 `make.py`에서 고치거나 빼고 다시 돌린 뒤 사용자에게 보고한다. 새 파일 `Contracts/Common/TraitStatusScan.cs`(+ `.meta`)는 develop에 없는 파일이라 1번에서 지워져도 스크립트가 다시 만든다.
5. 재생 확인용 스테이지를 쓰려면 다시 만든다(develop에 없는 에셋이라 1번에서 지워진다): `python -I LLMTest/core_port/check_stage/make_check_stage.py`.
6. Unity 배치 컴파일(오류 0)과 측정 도구(아래)로 확인한다. **예상 피해 기억 확인 `memocheck`(아래 §4)를 꼭 돌린다.** 기억은 "Core 피해 식이 두 유닛 사실 말고 판에서 읽는 것"을 설계 시점에 확인한 목록에 기댄다. develop에서 피해 식이 새로 읽는 것이 생기면 어긋남이 나온다. 어긋남이 0이 아니면 멈추고 보고한다.
7. 연결 줄을 고쳤으면 패치를 다시 만든다: 위 표의 고친 파일(코드 여덟 + 조정 에셋)은 `git diff <갱신 기준 판> -- <파일>`(2026-11-27부터 `20649fe65`, 그 전은 `07561fc7`), 새 파일 여섯(프리셋 SO·기본 프리셋·옛 값 프리셋과 그 `.meta`)도 커밋된 뒤에는 같은 명령을 파일마다 이어 붙인다(아직 커밋 전인 새 파일은 줄 끝을 LF로 바꾼 내용으로 새 파일 꼴을 직접 만든다 — 2026-11-19 옛 값 프리셋을 그렇게 넣었다). `git apply -R --check`로 확인한다. 2026-12-01에 이 방식으로 `20649fe65` 기준으로 다시 만들었다(기믹 손실 무게 칸 넷을 더함. 그 전 패치는 줄 번호가 `07561fc7` 기준이었지만 내용은 같아 자리를 옮겨 붙었다). 갱신 기준 판에 그대로 붙는지는 그 판을 읽은 임시 인덱스에서 `git apply --cached --check`로 본다.

## 4 측정 도구

Unity 밖에서 Core 소스와 `Assets/Tests/EditMode`의 Core 시험 도우미를 묶어 빌드한다. .NET 8 SDK가 필요하다. 저장소 루트에서 돌린다(시험이 루트 기준 경로로 기준 기록을 읽는다).

```bash
dotnet build LLMTest/core_port/harness/Harness
```

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- N5,N8,G16 1
```

벤치마크 판(`EnemyAiBenchmarkFixtures`의 판 ID, 씨앗)마다 한 줄을 출력한다. 출력은 다음 셋이다.
- 지금 AI 결정 하나의 시간.
- 계획 하나의 시간·돌린 수·매긴 판 수.
- 계획 AI로 적 턴 전체를 게임처럼(행동마다 새 세션) 돌린 결과: 행동 수, 거절 수, 지금 AI로 넘긴 수, 보관 계획 사용 수.

판의 메인 지속 상태는 판의 메인 캐릭터에 맞춰 고친다(시험 판은 빈 판의 값을 쓰는데, 지금 AI는 플레이어 메인을 움직여 보지 않아 드러나지 않던 불일치다).

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- profile N8
```

행동 하나 돌리기, 공격 범위 조회, 판 평가 하나의 시간을 따로 잰다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- tests --where "class =~ Enemy"
```

기존 Core 적 AI 시험을 돌린다. 기본값(지금 AI)이 바뀌지 않았는지 볼 때 쓴다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- dump out.txt
```

기준 판 11개 × 씨앗 1·7의 계획과 적 턴 전체 행동을 파일에 적는다(시간 없음). 고치기 전후 파일을 그대로 비교해 결정이 같은지 본다. BG-0 기준은 `LLMTest/results/core_port/20261118_bg0_base_decisions.txt`. 끝 인자로 깊은 V 종류를 고른다(`dump out.txt N5,N8 1,7 l0`). 게임 길과 다른 종류면 계획만 적는다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- memocheck
```

예상 피해 기억 확인([기억 설계](../docs/2026-11-18-planner-damage-memo-design.md) DM4·§12). 기억한 답이 있어도 늘 다시 계산해 비교한다. 판 11개 × 씨앗 1·7 × l0·l1마다 물은 수·적중·막힘·어긋남을 적고, 어긋남이 하나라도 있으면 종료 값 1. 2026-11-18 결과: 적중 97.3%, 막힘 0, 어긋남 0(`LLMTest/results/core_port/20261118_dmb_memocheck.txt`).

어느 모드에나 `--no-memo`를 붙이면 기억을 끈다(기억 전후 비교). DM-a 기준 결정 기록은 `20261118_dma_base_l1.txt`·`_l0.txt`(기억 끔)이고, 기억 켠 기록이 이것과 같아야 한다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- lookahead
```

같은 실행에서 옛 깊은 V(l0)와 한 턴 더 보기(l1)의 계획 시간·할당·엔진 수·계획이 같은지를 판마다 적는다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- valuefix
```

"자연스러움" 값 확인([판 값 고치기 이식 설계](../docs/2026-11-19-research-planner-value-fix-port-design.md) §4·§8). 판 11개 × 씨앗 1·7을 값 넷(끔 / 행동 규칙 0.25만 / 걸음 벌점 대상 고정 + 기회 모으기 / 셋 다)으로 계획하고 적 턴 전체를 진행해 행동 수·제자리 유닛 수·적 턴 뒤 플레이어 메인 HP·거절·대체·후보 예외·계획 하나의 엔진 수와 시간을 적는다. 이어서 막판 판(HP 1인 플레이어 유닛 옆에 적 둘, 메인은 멀리)에서 값마다 그 유닛을 잡는지 적는다. 거절·대체·후보 예외가 있거나, 끈 값이 막판 판에서 잡거나, 대상 고정을 켠 값이 못 잡으면 종료 값이 0이 아니다. `valuefix N8,G16 1 show`처럼 판·씨앗을 고르고 `show`로 행동 목록을 본다. 2026-11-19 결과: `LLMTest/results/core_port/20261119_valuefix_vpc.txt`.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- seq N5,N8 weak
```

위험 판에서 플레이어 유닛마다 따로 고른 응수와 차례대로 둔 응수를 나란히 적는다. `style N8`은 기본값이 아닌 성향 값이 결정 설정·세션을 거쳐 계획 AI에 닿는지 본다. `weak`면 첫 유닛이 노린 적의 HP를 그 한 방으로 낮춰, 차례대로 둘 때 뒤 유닛이 다른 적을 노리는지 본다.

하네스는 `Assets/ResearchEnemyPlanner/CoreDecisionDump/`(Unity 시험 어셈블리용 내보내기 시험)를 묶음에서 뺀다(2026-12-01, 그 전에는 11-30부터 빌드되지 않았다).

다른 세션과 같이 쓸 때 `bin`이 잠기면 빌드 출력을 따로 둔다: `dotnet build LLMTest/core_port/harness/Harness --artifacts-path <다른 폴더>` 뒤 `<다른 폴더>/bin/Harness/debug/ProjectL.Tests.Core.exe <모드>`.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- cancel G16
```

계획 도중 세션을 버리면 일 스레드가 멈추는지 CPU 시간으로 본다. .NET의 단계 컴파일이 뒤에서 쓰는 CPU를 빼려면 `DOTNET_TieredCompilation=0`을 붙인다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- settle N8,T8,G16
```

정산 한 번의 사건 수, 정산·결과 묶음 검증·다음 판 만들기의 시간과 할당을 잰다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- allocbytype N5,N8,T8,G16
```

계획 하나(l0)가 할당한 메모리를 형식별로 나눈다(런타임 할당 표본). 결과 해석은 [병렬 설계](../docs/2026-11-18-planner-background-parallel-design.md) §15.

- 위 `dotnet build`·`dotnet run`은 Debug다. Release(`-c Release`)가 약 2배 빠르므로(병렬 설계 §16) 시간은 같은 설정끼리만 비교한다.
- `allocbysite N5,N8,T8,G16`: 계획 하나(l1)의 할당을 람다 묶음·반복기를 둘러싼 Core 함수 이름으로 나눈다. `bench N5,N8,T8,G16 3`: 판마다 데운 뒤 3번 잰 계획 시간·할당 평균. Core 람다를 반복문으로 바꾼 측정용 사본과 비교는 [`nolambda/README.md`](nolambda/README.md)(결과 [병렬 설계](../docs/2026-11-18-planner-background-parallel-design.md) §18).
- 계획 AI가 부른 Core 함수 안과 우리 코드의 몫을 나눠 재는 측정 사본, 예상 피해 되풀이·기억 열쇠 측정은 [`probe/README.md`](probe/README.md).
