# 게임 Core 결정 내보내기 (연구 저장소 전용)

게임 Core의 적 AI를 운영 스테이지에서 돌리며, 적 결정마다 "결정 직전 판 + 고른 행동 + 후보 점수"를 파일로 내보낸다. 쓰임은 둘이다.

- 게임 AI(Utility)로 돌려, 시뮬레이터의 게임 AI 복제(`sim/game_ai.py`)와 엔진(`sim/rules.py`)이 게임과 같은지 맞대 본다. 방법·결과는 [맞대 보기 기록](../../docs/2026-11-30-core-replica-decision-compare.md).
- 연구용 턴 계획 AI(`Assets/ResearchEnemyPlanner/`)로 돌려, 게임 Core 안에서 계획 AI를 재고 시뮬레이터의 계획 AI와 맞대 본다. 방법·결과는 [Core 안에서 계획 AI 재기](../../docs/2026-12-01-core-planner-in-core.md).

## 1 파일

| 자리 | 내용 |
|---|---|
| `Assets/ResearchEnemyPlanner/CoreDecisionDump/EnemyStageBehaviorCorpus.DecisionDump.cs` | 내보내기 시험 `ResearchDumpEnemyDecisions`. 천명님 시험 `EnemyStageBehaviorCorpus`의 partial 파일이라 그 파일의 전투 조립 도우미를 그대로 쓴다(그 파일은 고치지 않음) |
| `Assets/ResearchEnemyPlanner/CoreDecisionDump/CoreDecisionDump.asmref` | 이 폴더를 시험 어셈블리 `ProjectL.Tests.CoreIntegration`에 붙인다 |
| `LLMTest/core_port/decision_dump/run_dump.ps1` | Unity를 배치 모드로 띄워 시험 하나를 돌린다 |
| `Assets/ResearchEnemyPlanner/CoreDecisionDump/PlannerJobProbe.cs` | 일 크기 탐침(측정 전용). 계획 하나를 같은 순서로 다시 세우며 빔의 (판, 유닛) 일과 다시 매김 후보 하나의 시간을 잰다. 측정 도구 `jobs` 모드도 이 파일을 쓴다 |
| `LLMTest/core_port/decision_dump/jobs_read.py` | `-Jobs`로 내보낸 기록에서 일꾼 수마다 이상적인 배수를 계산한다 |
| `Assets/ResearchEnemyPlanner/CoreDecisionDump/ResearchThreadScaling.cs` | 스레드 수별 처리량 측정 시험 `ResearchMeasureThreadScaling`(측정 전용, 계획 AI 코드는 부르지 않음). 스레드 1·2·3·6개에 같은 양의 일(할당 없는 계산, 작은 객체 할당, 작은 배열 할당, 둘을 섞은 것)을 주고 전체 시간을 잰다. 환경 변수 `RESEARCH_SCALING_OUT`이 없으면 건너뛴다 |
| `LLMTest/core_port/decision_dump/run_thread_scaling.ps1` | 위 시험을 Unity 배치 모드로 돌린다(`-Out <폴더>`, 결과는 `thread_scaling.txt`). 약 2분 |
| `LLMTest/tools/core_compare.py` | 배치 칸 내보내기, 정의·결정·엔진 견주기 |

환경 변수 `RESEARCH_DUMP_OUT`이 없으면 시험은 건너뛴다(평소 시험 실행에 영향 없음).

## 2 돌리기

Unity 에디터가 이 프로젝트를 열고 있으면 배치 모드가 돌지 않는다. 먼저 닫는다. 한 번에 게임 AI는 약 3분, 계획 AI는 약 15분이다(계획 하나에 평균 5초).

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/decision_dump/run_dump.ps1 -Out <폴더> -NoGimmicks
```

- `-NoGimmicks`: 전투 정의에서 스테이지 기믹(철도·토네이도·낙석·하붑)을 뺀다. 시뮬레이터 측정 조건과 같다. 빼면 실제 게임 그대로다.
- `-Stages 1120,1121`: 스테이지 키. 비우면 1120~1134(측정 15판).
- `-Scripts Hold,Advance,Fight`: 플레이어 각본. `Hold` = 아무것도 안 함, `Advance` = 1라운드만 전진, `Fight` = 매 라운드 전진 뒤 칠 수 있으면 침.
- `-Rounds 6`: 판마다 라운드 수.
- 아군 구성은 측정과 같은 메인 Akimbo + Cowboy·ShotGun·Ballista, 배치 칸은 시뮬레이터의 `deployment`를 그대로 쓴다(스크립트가 `placements.tsv`를 만든다).
- `-Model Utility`(기본) 또는 `-Model TurnPlanner`: 적 AI 종류. 이 저장소의 조정 에셋은 턴 계획 AI를 고르게 되어 있지만, 내보내기는 이 인자로만 정한다. 나머지 조정값은 운영 에셋 값이다.
- `-Style "g0,l0"`: 계획 AI 성향을 프리셋에서 바꾼다(쉼표로 이음). `g<수>` = 승리 대상 걸음(%), `l0`/`l1` = 한 턴 더 보기, `i<수>` = 행동 규칙, `v0`/`v1` = 걸음 기준 고정, `b0`/`b1` = 증원 확률, `k<수>` = 빔 너비, `r<수>` = 다시 매길 계획 수, `h<수>` = 기믹 손실 무게(0이면 기믹 경고를 읽지 않음). 비우면 프리셋(= 시뮬레이터의 기준 `plan4:g1:l1:i0.25:v1:b1`)이다. 쓴 값은 `meta.json`의 `style`에 남는다.
- 계획 AI로 돌리면 결정 줄에 `plan` 칸이 붙는다. 그 결정에서 계획을 새로 세웠으면 `plan.made`에 계획의 행동, 예측 씨앗, 시작 판의 값과 항, 본부 가치, 공격자마다의 예상 피해(`playerStrikes`·`enemyStrikes`), 다시 매김 후보(`rerank`), 시작 판의 기믹 노출(`hazards`), 하붑 진단(`haboob`), 탐색 통계(기믹 예보의 사실 수·물음 수·기억 적중·시간, 2026-12-01부터 도달 표를 새로 만든 수 `reachComputations`·선 칸 덮는 칸 계산 수 `coverComputations`·그 시간 `reachMs` 포함)가 들어간다.
  - `hazards`: 공통 위험 예보(`StageHazardForecast`)가 시작 판의 유닛마다 답한 것이다. 예보가 빈 판이면 `null`이다. `facts` = 예보 사실 수, `buildMs`·`askMs` = 만들고 묻는 데 쓴 시간, `units` = 노출이 있는 유닛(확정 `known`·가능 `possible`·점수용 `scored` 손실, 속박, 다음 공격을 예상할 수 있나, 표지, 근거 사실). 성향의 무게와 상관없이 적는다. 플레이어 유닛의 값은 두 경계를 합친 것이라 플레이어가 피할 수 있는 것이 섞여 있다. `stageEnds` = 예보 범위 안에서 메인·목표 대상이 기믹으로 확실히 죽어 전투가 끝나는 판인지, 유닛마다 `losesNextStrike` = 계획 AI가 그 우리 유닛의 다음 턴 기회를 빼는지(속박·위치 모름, 전투가 끝나는 판이면 늘 거짓).
  - `haboob`: 하붑이 있는 판에서만 적는다(없으면 `null`). `forgetRisk`·`forgetChance` = 구름이 플레이어의 다음 공격 전(이번 적 턴 끝)·우리의 다음 공격 전(다음 플레이어 턴 끝)에 옮겨 가 계획 AI가 그 도달 표에서 구름을 빼는지, `pairs` = 시작 판에서 구름을 빼면 닿는 비율이 달라지는 (공격자, 대상) 짝, `best*` = 공격자마다 가장 좋은 공격으로 잃게 하는 자산의 합(지금 구름·구름 뺌). 성향의 무게와 상관없이 적는다.
- **Unity에서는 일꾼을 늘려도 계획이 빨라지지 않는다**(2026-12-02: 일꾼 2명 1.13배, 3명 0.97배, 6명 0.80배). Unity 실행기에서 여러 스레드가 함께 할당하면 전체 처리량이 줄기 때문이다. 측정은 [여러 코어 계산 설계](../../docs/2026-12-02-planner-multicore-design.md) §12.3, 기록은 `LLMTest/results/core_compare/20261202_mcb_workers_curve/`·`LLMTest/results/core_port/20261202_mcb_thread_scaling_editor.txt`.
- `-Workers N`: 계획 AI의 일꾼 수를 정한다([여러 코어 계산 설계](../../docs/2026-12-02-planner-multicore-design.md) MC5). Unity에 실행 인자 `-researchPlannerWorkers N`으로 넘긴다. 빼면 게임 기본값이다(2026-12-03부터 논리 코어 6개 이상이면 2명. 그 전 기록은 1명으로 돈 것이다). 옛 기록과 시간을 견주려면 `-Workers 1`을 준다. 일꾼 수는 속도만 바꾸므로 결정 줄은 같아야 한다(`same`으로 견준다). 계획마다 쓴 일꾼 수는 `plan.made.stats.workers`·`bundles`에 남는다.
- `-Jobs`: 계획 AI로 돌릴 때 계획마다 일 크기를 잰다([여러 코어 계산 설계](../../docs/2026-12-02-planner-multicore-design.md) §12.1). 결정 줄의 `plan.made.jobs`에 빔 일(단계·유닛·시간·그 안의 후보 시간)과 다시 매김 후보 시간, 탐침이 고른 계획이 실제 계획과 같은지(`samePlan`)가 들어간다. 계획을 한 번 더 세우므로 시간이 약 두 배다. 빼면 출력은 전과 같다. 읽기: `python LLMTest/core_port/decision_dump/jobs_read.py <폴더>/decisions.jsonl`(`.gz`도 읽는다). 2026-12-02 기록은 `LLMTest/results/core_compare/20261202_mc0_jobs_gimmicks_on/`.
- 스크립트는 Unity 프로세스를 낮은 우선순위·논리 코어 10개로 띄운다.
- `run_dump.ps1`은 BOM 있는 UTF-8로 저장해야 한다. BOM이 없으면 Windows PowerShell 5.1이 한글 주석을 잘못 읽어 인자 선언 한 줄을 삼킨다.

나오는 파일: `decisions.jsonl`(적 결정마다 한 줄), `player_actions.jsonl`(플레이어 각본의 행동마다 앞 판·행동·뒤 판), `definitions.jsonl`(전투마다 Core가 읽은 유닛 정의), `runs.tsv`(판마다 라운드·결정 수·결과), `meta.json`(조정값), `results.xml`·`unity.log`.

Unity가 배치 모드로 뜨면서 폰트·FMOD 목록·패키지 설정 에셋을 고쳐 쓸 때가 있다. 이 작업과 무관하므로 `git checkout`으로 되돌린다.

## 3 견주기

`LLMTest`에서:

```bash
python tools/core_compare.py definitions <폴더>
```

```bash
python tools/core_compare.py compare <폴더>
```

```bash
python tools/core_compare.py transitions <폴더>
```

- `definitions`: Core가 읽은 유닛 정의(능력치·병과·특성·특성 수치)와 시뮬레이터의 에셋 읽기.
- `compare`: 내보낸 판을 시뮬레이터 상태로 옮겨 복제의 결정과 비교한다. 후보 목록과 점수 항(공격·위험·위협·접근·후속·다음 턴·묶임·자폭 위치)도 맞대 본다. `<폴더>/compare/summary.md`와 `mismatches.jsonl`을 쓴다.
- `transitions`: Core가 고른 행동을 시뮬레이터 엔진에 넣어 다음 판과 같은지(행동 하나), `Hold` 각본의 턴 경계(재생·보호막·상태 지속), 플레이어 행동 하나의 결과를 본다. 처치 연쇄는 무작위 대상이라, 결과가 다르면 시뮬레이터 씨앗을 바꿔 Core와 같은 결과가 나오는지 찾아 "고른 대상만 다름"과 "규칙이 다름"을 가른다.

계획 AI로 내보낸 폴더와 판 결과에는 이 셋을 쓴다.

```bash
python tools/core_compare.py runs <폴더> [<폴더2> …]
```

```bash
python tools/core_compare.py outcomes <폴더> --seeds 6
```

```bash
python tools/core_compare.py plans <폴더> --core-hq
```

- `same <폴더1> <폴더2>`: 두 내보내기의 결정이 줄마다 같은지 본다(회귀 확인). 계획을 새로 세운 줄은 계획의 행동 순서도 견준다. `--stages 1122,1129`를 주면 그 판만 본다.
- `hazards <폴더> [<폴더2> …]`: 플레이어가 공격하지 않는 각본(`Hold`·`Advance`)에서 적이 잃은 유닛·체력과 선로 칸 위 사망을 센다. 폴더가 여럿이면 나란히 낸다.
- `runs`: 판(스테이지 × 각본)마다 메인이 쓰러진 라운드, 턴당 공격·이동, 계획 수·다시 세운 계획·게임 AI로 넘어간 결정을 센다. 폴더를 둘 이상 주면 첫 폴더를 기준으로 같은 판끼리 짝 비교한다(부호 검정).
- `outcomes`: 기믹을 끈 내보내기의 `Hold`·`Advance` 각본을 시뮬레이터에서 같은 적 AI로 돌려, 메인이 쓰러진 라운드를 Core와 견준다. `Advance`의 1라운드 이동은 Core가 기록한 것을 그대로 재생한다.
- `plans`: Core가 턴마다 세운 계획과, 같은 판에서 시뮬레이터 계획 AI가 세운 계획을 견준다. 시작 판의 값과 항, 공격자마다의 예상 피해도 맞대 본다. 계획이 다르면 Core의 계획을 시뮬레이터 엔진으로 돌려 시뮬레이터의 식으로 값 매긴다. `--core-hq`는 본부 가치를 Core의 정의로 맞춘다. `--noise`는 시뮬레이터 계획을 예측 씨앗만 바꿔 다시 세워, 난수만으로 갈리는 정도를 함께 낸다. `<폴더>/plans/`(또는 `plans_corehq/`)에 `summary.md`와 `plans.jsonl`을 쓴다. 약 5분이다.

저장소의 증거(`LLMTest/results/core_compare/`): 게임 AI `20261130_gimmicks_off`(기믹 끔)·`20261130_gimmicks_on`(실제 게임), 계획 AI `20261130_planner_gimmicks_off`·`20261201_planner_gimmicks_on`, 계획 AI에서 `g1`·`l1`을 뺀 것 `20261201_planner_g0l0_gimmicks_off`·`20261201_planner_g0l0_gimmicks_on`, 기믹 경고 읽기 작업의 `20261201_gf0_rerank_gimmicks_on`(다시 매김 진단)·`20261201_gfa_gimmicks_off`·`20261201_gfa_gimmicks_on`(예보 진단, 결정은 앞의 계획 AI 보관본과 같음), `20261201_gfb_*`(기믹 손실 항을 넣은 계획 AI: 기믹 켬 `h0`·`h1`, 기믹 끔 `h1`, `g0,l0,h1`), `20261201_gfc_*`(그 위에 속박·위치 모름 규칙), `20261201_gfd0_haboob_diag`(하붑 다섯 판의 하붑 진단, 결정은 GF-c와 같음), `20261201_gfd_*`(그 위에 하붑 구름 빼기), `20261201_gfd_gimmicks_on_again`(같은 코드로 계획 시간 다시 잼), 평가식 맞추기의 `20261201_al_a_gimmicks_off`(본부 가치)·`20261201_al_b_gimmicks_off`(도달 표, `plans_al_b/`는 시뮬레이터 표식 고침 전 견주기)·`20261201_al_d_gimmicks_on`(기믹 켬) — 지금 계획 AI는 `al_b`·`al_d`. `plans --core-hq`는 2026-12-01 전 보관본(Core 본부 가치가 증원을 더하던 때)을 견줄 때만 쓴다. 기믹 묶음별(낙석·토네이도·하붑·하붑 아닌 판) 짝 비교는 `group_compare.py <기준 폴더> <새 폴더>`. 결정 파일은 `.gz`로 두었고 도구가 그대로 읽는다.

## 4 develop 갱신 때

- 내보내기 시험은 `EnemyStageBehaviorCorpus`의 private 도우미(`ProductionStage`·`DefinitionRead`·`Board`·`WalkableParents` 등)와 `CoreIntegrationTestData`의 private 칸 `_loadout`에 기댄다. 그쪽이 바뀌면 컴파일 오류나 시험 실패가 난다. 고친 뒤 다시 내보내 견주기를 돌린다.
- Unity를 띄우지 않고 컴파일만 보려면 `LLMTest/core_port/compile_check.py`를 쓴다. Unity가 만든 csproj에서 소스·참조·정의 기호를 읽어 `csc`를 부른다. 고친 어셈블리부터 차례로 적는다. 예: 계획 AI와 내보내기 시험을 고쳤으면 `python LLMTest/core_port/compile_check.py ProjectL.Core.Application ProjectL.Tests.CoreIntegration`.
- 계획 AI로 내보낸 결정 줄의 `plan.made.rerank`는 다시 매김 후보마다 "적 턴 끝과 플레이어 턴 끝을 엔진으로 지났을 때 바뀐 유닛"이다. 읽는 도구는 `rerank_read.py`다(기믹 경고 읽기 계획 GF-0).
- 견주기에서 일치율이 떨어지면 게임 쪽 변경이 복제나 엔진에 반영되지 않은 것이다. `compare`의 항별 표와 `mismatches.jsonl`에서 어느 항이 다른지부터 본다.

- 2026-12-03: `meta.json`에 `sourceFingerprint`(이 Unity 어셈블리의 소스 지문, [다른 프로세스 설계](../../docs/2026-12-03-planner-out-of-process-design.md) OP7)가 더해졌다. 계획 프로그램의 지문과 견주는 데 쓴다.
- 2026-12-04: `run_dump.ps1 -PlannerHost <계획 프로그램 경로>`를 주면 계획 AI가 계획을 게임 밖 계획 프로그램에 맡긴다([다른 프로세스 설계](../../docs/2026-12-03-planner-out-of-process-design.md) C-1b). Unity에 `-researchPlannerHost`와 로그 경로(출력 폴더의 `planner_host.log`)를 넘긴다. 에디터 배치는 개발 조건(`-p:ResearchDevelopment=true`)으로 빌드한 프로그램이어야 소스 지문이 맞는다. 결정은 같고 시간만 줄어든다: 측정 15판 전체 내보내기의 계획 시간 합이 1,012.8초(12-02, 게임 안 일꾼 6명)에서 96초가 됐고 내보내기 전체가 5분에 끝났다(`LLMTest/results/core_compare/20261204_c1b_remote_gimmicks_on/`).
- 2026-12-05: `run_dump.ps1 -PlannerNative <DLL 경로>`를 주면 계획 AI가 계획을 계획 DLL(`../planner_native`)에 맡긴다([IL2CPP·배포 설계](../../docs/2026-12-05-planner-il2cpp-deploy-design.md) §16~§17). Unity에 `-researchPlannerNative`와 로그 경로(출력 폴더의 `planner_native.log`)를 넘긴다. DLL도 개발 조건(`-p:ResearchDevelopment=true`)으로 빌드한 것이어야 소스 지문이 맞는다. 측정 15판 전체에서 계획 175개가 모두 DLL에서 세워졌고 결정 1,195줄이 12-02 기록과 같았다(`LLMTest/results/core_compare/20261205_d2_native_gimmicks_on/`). DLL이 잡지 못한 오류로 죽으면 Unity 배치 프로세스가 시스템 오류 창과 함께 죽는다.
