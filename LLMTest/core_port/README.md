# 턴 계획 AI의 게임 Core 판 (연구 저장소 전용)

연구 시뮬레이터의 적 턴 계획 AI(`plan4:g1`)를 게임 Core에 옮긴 것이다. 설계·계획·구현 기록은 [Core 이식 설계](../docs/2026-11-18-core-turn-planner-port-design.md)에 있다. 2026-11-18부터 깊은 V는 한 턴 더 보기(`plan4:g1:l1`, [한 턴 더 보기 설계](../docs/2026-11-18-planner-two-turn-lookahead-design.md) §10)다.

- **이 저장소(Local LLM)에만 있다.** 팀 저장소(Project_L)·develop에는 올리지 않았다(2026-11-18 사용자 결정).
- 기본은 지금 게임 적 AI(Utility)다. 조정 에셋에서 고를 때만 계획 AI가 돈다.
- **2026-12-08부터 같은 폴더에 새 룰 `tac`의 Core 판도 있다**(`Assets/ResearchEnemyPlanner/Tac/`, [설계와 실행 기록](../docs/2026-12-08-tac-core-port-design.md)). 시뮬레이터 `sim/tac_ai.py`를 옮긴 것이고, 이것도 조정 에셋에서 고를 때만 돈다. 12-08에 하네스 빌드, 결정 내보내기, 시뮬레이터와의 견줌까지 확인했다(§4의 "새 룰 tac의 12-08 확인"). Unity 에디터 재생과 빌드는 확인하지 않았다.

## 1 파일

| 자리 | 내용 |
|---|---|
| `Assets/ResearchEnemyPlanner/` | 계획 AI 코드 전부(+ `.meta`). `ResearchEnemyPlanner.asmref`로 `ProjectL.Core.Application` 어셈블리에 붙는다 |
| `LLMTest/core_port/hooks.patch` | 기존 게임 파일에 넣은 연결 줄(아래 표) |
| `LLMTest/core_port/nolambda/make.py` | Core 계산기의 람다(LINQ·단계 함수 콜백)를 같은 결과의 반복문·단계 없는 판으로 바꿔 넣는 스크립트(2026-11-19부터 이 저장소의 Core에 적용, 아래 §3의 4번, [`nolambda/README.md`](nolambda/README.md)) |
| `LLMTest/core_port/autoplay/` + `Assets/ResearchEnemyPlanner/Editor/` | 열려 있는 에디터에서 재생·메인 배치·전투 진입·턴 종료를 스스로 돌려 계획 AI 콘솔 줄을 받는 자동 재생([`autoplay/README.md`](autoplay/README.md)) |
| `LLMTest/core_port/harness/` | Unity 밖에서 Core를 묶어 계획 AI를 돌려 보는 측정 도구(저장소 시험이 아니다) |
| `LLMTest/core_port/planner_host/` | 연구용 계획 프로그램(2026-12-03, [다른 프로세스 설계](../docs/2026-12-03-planner-out-of-process-design.md)): 게임 밖 .NET 8 프로그램이 표준 입력으로 판을 받아 계획을 세우고 표준 출력으로 돌려준다. 시작 코드만 있고 본체는 계획 AI 폴더의 `PlannerRemoteHost.cs`다. 인자 `--workers N`(일꾼 수), `--parent 프로세스번호`(그 프로세스가 끝나면 스스로 끝난다). `--warm 폴더`(2026-12-04, 설계 §14: 그 폴더의 판 파일 `*.bin`으로 뜨자마자 계획을 한 번씩 돌려 데운다. 진짜 요청이 오면 데우기를 멈춘다), `--check-warm 폴더`(계획을 받지 않고 그 폴더의 판을 읽을 수 있는지만 보고 끝난다. 읽지 못한 판 수가 종료 값). 데우는 판은 `planner_host/warm/`에 있고 빌드가 실행 파일 옆 `warm/`으로 복사한다(그 폴더의 README). 게임 쪽 연결은 `PlannerRemote.cs`다(2026-12-04, 실행 인자 `-researchPlannerHost`로만 켠다) |
| `LLMTest/core_port/planner_native/` | 연구용 계획 DLL(2026-12-05, [IL2CPP·배포 설계](../docs/2026-12-05-planner-il2cpp-deploy-design.md) §13): 계획 AI를 .NET의 NativeAOT로 미리 기계어로 만든 공유 라이브러리. 게임이 프로세스를 띄우지 않고 P/Invoke로 부른다(IL2CPP에서도 쓸 수 있는 길). 내보내는 함수(`Exports.cs`)와 "남길 것" 목록(`Roots.xml`)만 있고 본체는 계획 AI 폴더의 `PlannerRemoteHost.PlanBytes`다. 빌드와 함수 목록은 그 폴더의 `README.md`. Unity 에디터 배치·Mono 빌드·IL2CPP 빌드에서 불리는 것을 확인했다(2026-12-05 D-2, 같은 설계 §17). 빌드 폴더에 넣어 이름으로 찾는 것과 출시 조건 IL2CPP 빌드의 자체 점검도 됐다(2026-12-06 D-3, §20) | — |
| `LLMTest/core_port/decision_dump/` + `Assets/ResearchEnemyPlanner/CoreDecisionDump/` | 게임 Core의 적 AI(Utility)를 운영 스테이지에서 돌려 결정 직전 판·고른 행동·후보 점수를 내보내는 시험과 실행 스크립트. 시뮬레이터의 게임 AI 복제·엔진을 게임과 맞대 본다(2026-11-30, [`decision_dump/README.md`](decision_dump/README.md)). 2026-12-01부터 이 폴더의 턴 계획 AI로도 돌릴 수 있다(`-Model TurnPlanner`): Core 안에서 계획 AI를 재고 시뮬레이터 계획 AI와 맞대 본 기록은 [`docs/2026-12-01-core-planner-in-core.md`](../docs/2026-12-01-core-planner-in-core.md) |
| `LLMTest/core_port/check_stage/` | 재생 확인용 스테이지 `Combat_Research_AiCheck`를 만드는 스크립트(`make_check_stage.py`, `--remove`로 지움)와 시뮬레이터 미리 보기(`preview.py`). 스테이지 에셋 셋과 표 등록 둘을 만든다. 무엇을 보는 판인지는 [판 값 고치기 이식 설계](../docs/2026-11-19-research-planner-value-fix-port-design.md) §8.6 |

계획 AI 코드(`Assets/ResearchEnemyPlanner/`):

| 파일 | 하는 일 | 시뮬레이터 원본 |
|---|---|---|
| `EnemyTurnPlanner.cs` | 세션이 부르는 입구. 보관 계획 확인, 계획, 2단 평가, 거절 처리, 예외가 나면 지금 AI로 | `planner.PlannerPolicy` |
| `EnemyTurnPlannerConfig.cs` | 고정 값 둘(끝난 판 값, 계산 스레드 우선순위 Lowest)과 일꾼 수(`Workers`: 측정 전용 값 → 실행 인자 `-researchPlannerWorkers N` → 기본값 = 식, 2026-12-03 할당 줄이기 설계 Q-AR4 A·여러 코어 계산 설계 §12.7). 식은 `논리 코어 ÷ 2 − 1`(최소 1·최대 2, `AutoWorkers`)이다: 논리 코어 6개 이상이면 2명, 그보다 적으면 1명(나누지 않음). 측정 도구의 `--workers auto`도 이 식을 쓴다. 12-02~03에는 어느 PC에서나 1명이었다. 일꾼 수를 전투 진행 서비스의 콘솔 줄이 읽어서 형식이 공개다. 성향·계산 크기 값은 조정 에셋 프리셋으로 옮김(아래 §2) | `PlannerConfig` |
| `EnemyTurnPlan.cs` | 한 적 턴의 계획(행동마다 행동 전 판 서명)과 계획 수치(2026-12-01부터 기믹 예보의 사실 수·물음 수·시간도, 2026-12-02부터 일꾼 수·만든 묶음 수 — 기억·예보의 수치는 묶음마다 센 것의 합) | — |
| `PlannerBoard.cs` | 공정 입력(적이 모르는 칸 빼기 + 난수 씨앗), 판 서명, 입력 다시 만들기, 행동 돌리기(`PlannerSimulator`) | `planner.signature`, `prediction_seed` |
| `PlannerEvaluator.cs` | 빠른 V(자산·위험·기회·거리 벌점·G1), 도달 표, 예상 피해, 빠른 이동 점수. 걸음 벌점 대상 고정(`StepTargets`)·기회 모으기(`Opportunity`)는 프리셋 값이 켤 때만(2026-11-19). 2026-12-01부터 기믹 손실 항(판 값·빠른 이동 점수), 기믹으로 다음 차례에 칠 수 없는 우리 유닛의 기회 빼기, 하붑 구름이 다음 공격 전에 옮겨 가면 구름을 뺀 도달 표([기믹 경고 읽기 설계](../docs/2026-12-01-planner-gimmick-forecast-design.md)). 2026-12-01 평가식 맞추기([설계](../docs/2026-12-01-planner-evaluator-alignment-design.md)): 본부 가치는 처음 배치된 적만, 도달 표는 선 칸마다 조준별 지정 칸 + 벽 가림(`Cover`, 실제 공격 판정의 두 함수). 2026-12-02 기억 값 고침([여러 코어 계산 설계](../docs/2026-12-02-planner-multicore-design.md) MC2·§12.2): 도달 표는 계획 시작 판의 그 유닛으로 만들고, 거리 표 열쇠에 걸어 들어갈 수 없는 칸 집합을 넣었다(결정 같음) | `evaluate.Evaluator`(기믹 항은 Core 판에만, 기억은 "처음 물은 판" 꼴 그대로) |
| `PlannerHazards.cs` | 계획 하나 동안 게임 AI의 공통 위험 예보(`StageHazardForecast`)를 한 번 만들어, 판·칸마다 우리 유닛이 기믹으로 잃는 전력, 다음 차례에 칠 수 없는지, 전투가 기믹으로 끝나는지, 하붑 구름을 잊는지 답한다. 기믹 무게가 0이거나 예보가 비면 만들지 않는다(2026-12-01, [기믹 경고 읽기 설계](../docs/2026-12-01-planner-gimmick-forecast-design.md)). 칸별 답은 마지막으로 물은 (유닛 사실, 칸) 하나만 기억한다(2026-12-02, 여러 코어 계산 설계 MC2) | — (Core 판에만) |
| `PlannerDamageMemo.cs` | 예상 피해 기억(계획 하나 동안, 대표 객체 열쇠). 같은 답이 확실한 질문만 다시 쓴다([기억 설계](../docs/2026-11-18-planner-damage-memo-design.md) §12) | — (Core 판에만) |
| `PlannerCandidates.cs` | 유닛 하나의 후보(제자리 공격·이동·이동 + 공격, 도발 규칙) | `analysis.unit_options` |
| `PlannerBeam.cs` | 빔 탐색, 다시 매김 후보 모음. 행동 규칙 벌점(`IdleCost`·`PlanValue`, 프리셋 값이 0이면 0). 2026-12-02부터 단계마다의 일((남긴 판, 남은 유닛) 짝 = `CandidateSteps` 한 번)을 일꾼들에게 맡기고 일 번호 순서로 합친다([여러 코어 계산 설계](../docs/2026-12-02-planner-multicore-design.md) MC3) | `PlannerPolicy._make_plan`·`idle_cost` |
| `PlannerWorkers.cs` | 일꾼 묶음(평가기·시뮬레이터·기믹 예보 한 벌)과 일 나눠 돌기(2026-12-02, 여러 코어 계산 설계 MC1·MC6). 일꾼이 하나면 부른 스레드에서 차례로(전과 같은 길), 둘 이상이면 스레드 풀에서 일꾼 수만큼 돌며 일을 하나씩 꺼내 간다. 고르는 계획은 일꾼 수와 상관없이 같다. 에디터에서는 일꾼을 늘려도 거의 빨라지지 않지만(2명 1.13배, 6명 0.80배, 여러 코어 계산 설계 §12.3) 빌드에서는 2명이 1.29~1.40배다(§12.5·§12.6) | — (Core 판에만) |
| `PlannerBoardCodec.cs` | 연구용 시제품(2026-12-03, [다른 프로세스 확인 단계 설계](../docs/2026-12-03-planner-out-of-process-check-design.md)): 계획 AI가 받는 판·타일 규칙·성향 값을 리플렉션으로 훑어 바이트로 바꾸고 되살린다. 계획 계산을 게임 밖 .NET 프로그램에 맡길 수 있는지 알아보는 데만 쓴다. 평소에는 아무도 부르지 않는다 | — (Core 판에만) |
| `PlannerBoardDump.cs` | 연구용 측정(2026-12-03, 같은 설계 C-0b): 실행 인자 `-researchDumpBoards 폴더`가 있을 때만, 게임이 계획 하나를 세울 때마다 판 바이트(`board_NN.bin`)와 그 실행기가 세운 계획·시간(`board_NN.txt`)을 적는다. 인자가 없으면 아무 일도 하지 않는다 | — (Core 판에만) |
| `PlannerRemote.cs` | 연구용(2026-12-04, 다른 프로세스 설계 C-1b): 게임 쪽 연결. 실행 인자 `-researchPlannerHost 프로그램경로`가 있을 때만, 계획을 도는 일 스레드(`EnemyTurnPlanner.Run`)가 계획을 게임 밖 계획 프로그램에 먼저 맡긴다. 처음 필요할 때 프로그램을 자식 프로세스로 띄우고 표준 입출력으로 틀을 주고받는다. 소스 지문이 다르거나, 파일이 없거나, 오류 답·통로 끊김·시간 넘김(기본 30초, `-researchPlannerHostTimeout 밀리초`)이면 그 실행 동안 끄고 null을 돌려줘 그 자리에서 지금처럼 계산하게 한다. `-researchPlannerHostLog 파일`을 주면 요청마다 시간을 적는다. 인자가 없으면 돌지 않는다 | — (Core 판에만) 미리 띄우기(2026-12-04, 설계 §14 C-2b): 게임이 시작할 때 `Runtime/ResearchPlannerPrestart.cs`가 리플렉션으로 `Prestart()`를 부르면 일 스레드가 프로그램을 그때 띄우고 실행 파일 옆 `warm` 폴더(또는 `-researchPlannerWarm 폴더`)를 `--warm`으로 넘긴다. 프로그램이 보내는 "데움" 틀은 로그와 상태 줄(`warmed 3/3`)에만 적는다. `-researchPlannerPrestart off`면 전처럼 첫 계획 요청 때 띄우고 데우지 않는다 |
| `PlannerRemoteProtocol.cs` | 연구용(2026-12-03, 다른 프로세스 설계 C-1a): 게임과 계획 프로그램이 주고받는 틀(길이 + 종류 + 요청 번호 + 본문)의 읽기·쓰기와 소스 지문(Core 어셈블리 셋의 형식 이름·필드 이름을 해시한 값) | — (Core 판에만) |
| `PlannerRemoteHost.cs` | 연구용(같은 설계): 계획 프로그램의 본체. 요청을 읽는 스레드와 계획을 도는 스레드를 따로 두고, 취소가 오면 돌던 계획을 멈추며, 들어오는 줄이 닫히면 끝난다. 계획 프로그램(다른 어셈블리)이 불러야 해서 형식이 공개다. 게임은 부르지 않는다. "판 바이트 → 계획 바이트" 한 걸음은 `PlanBytes`로 묶여 있고(2026-12-05) 계획 DLL도 이것을 부른다 | — (Core 판에만) |
| `PlannerNative.cs` | 연구용(2026-12-05, IL2CPP·배포 설계 §13): 게임 쪽에서 계획을 네이티브 DLL(`LLMTest/core_port/planner_native`)에 맡기는 연결. 실행 인자 `-researchPlannerNative DLL경로`가 있을 때만, 계획을 도는 일 스레드가 먼저 DLL에 맡긴다. DLL을 올리고 소스 지문을 견주며, 없음·지문 다름·오류·30초 넘김이면 그 실행 동안 끄고 게임 안에서 계산한다. 취소 신호는 DLL의 취소 함수로 전한다. `-researchPlannerNativeWorkers N`, `-researchPlannerNativeLog 파일`. 꺼질 때는 까닭과 예외 내용을 로그에 적는다. Windows 전용. IL2CPP 빌드에서는 아래 `link.xml`이 있어야 한다. 인자 값 `on`이면 빌드의 Plugins 폴더에서 이름으로 찾는다. 자체 점검 `SelfCheck`(2026-12-06, §19 DP2): 저장된 판으로 "판을 바이트로 → DLL → 계획 되살리기"를 밟아 계획 기록과 견준다. 게임 시작 때 `Runtime/ResearchPlannerSelfCheck.cs`가 실행 인자 `-researchPlannerSelfCheck 판폴더`가 있을 때만 부른다(출시 조건 빌드에는 전투로 바로 들어가는 개발 진입이 없어서 만든 확인 길이다) | — (Core 판에만) |
| `link.xml` | 연구용(2026-12-05, IL2CPP·배포 설계 §17.2): IL2CPP 빌드가 걷어내지 말아야 할 기본 라이브러리 형식 목록(`List`, `Dictionary`, `HashSet`, `ReadOnlyCollection` 등 여덟). 판 옮기기(`PlannerBoardCodec`)가 그 형식들의 멤버를 이름으로 찾는데 IL2CPP는 코드가 직접 쓰지 않는 멤버를 걷어낸다. 없으면 IL2CPP 빌드에서 "판을 바이트로"가 실패해 DLL 연결이 꺼진다. Mono 빌드와 에디터에는 영향이 없다. 2026-12-06에 Core 어셈블리 셋(`ProjectL.Core.Contracts`·`Domain`·`Application`)을 통째로 남기는 줄을 더했다: 걷어내기 수준이 Minimal보다 세면 쓰지 않는 Core 형식이 걷혀 소스 지문이 DLL과 달라지기 때문이다(High에서 확인, §20). 이 프로젝트의 IL2CPP 기본 수준 Minimal에서는 그 줄이 하는 일이 없다 | — (Core 판에만) |
| `PlannerReply.cs` | 깊은 V: 한 턴 더 보기(위험 판에서 플레이어 유닛을 차례대로 둔 뒤 판의 빠른 V). 옛 깊은 V(위험 판·기회 판에서 따로 고른 응수)도 남김. 한 턴 더 본 끝 판에는 기믹 손실 항을 넣지 않는다(기믹이 이미 일어난 판) | `reply.py` |

새 룰 tac 코드(`Assets/ResearchEnemyPlanner/Tac/`, 2026-12-08. 계획 AI의 파일은 고치지 않고 부르기만 한다):

| 파일 | 하는 일 | 시뮬레이터 원본(`sim/tac_ai.py`) |
|---|---|---|
| `EnemyTactical.cs` | 세션이 부르는 입구 `Steps`, 고르는 자리 `Choose`(기본은 룰의 선택), 세션 하나의 일(남겨 둔 공격 잇기 → 순서대로 유닛 매기기 → 한 번 더 묻기 → 진영 종료), 예외·거절이면 지금 AI로 넘김, 결정 기록 | `TacPolicy.act`·`_act`·`_decide`·`_ordered` |
| `TacContext.cs` | 유닛 하나의 결정 동안의 계산: 잃는 것, 함께 맞음, 다음 턴, 전진, 병종 자리, 내가 칠 수 있는 칸, 기다리는 칸, 후보 매기기 | `_Context`, `TacPolicy.options` |
| `TacBoard.cs` | 판 읽기, 자리만 옮긴 판(`CombatMovementCalculator.MoveTo` + `WithWorld`. 엔진으로 이동을 돌리지 않는다), 조준과 맞는 대상, 피해(`CombatDamageCalculator.Attack`, 공통 피해는 기본 공격력), 벽 가림(게임의 벽 형상과 `WallSegmentClipper`), 걸음 지도(막는 칸을 받는다) | `_relocated`·`_walk`·`_hits`·`estimate` |
| `TacReach.cs` | 상대 유닛마다 병종 수준의 도달(설 수 있는 칸 × 사거리 네모, 포병의 둘레 번짐) | `class_reach` |
| `TacOption.cs` | 후보 하나, 동점 열쇠, 기록용 JSON | `Option` |
| `TacTurn.cs` | 적 진영 턴 하나 동안의 상태(`EnemyDecisionSideCache.TacTurn`에 둔다), 전투별 기억(대치 깨기의 수), 준비가 취소된 세션의 상태 되돌리기 | `TacPolicy`의 턴 상태 |
| `TacValues.cs` | 상수, 병종 줄, 성격 줄, 유닛 값 식 | 상수, `value_loss` |
| `TacHazards.cs` | 기믹 경고 읽기(2026-12-08, 설계 문서 §12): 게임 AI와 같은 공통 위험 예보(`StageHazardForecast`)를 세션마다 한 번 만들고, 후보 칸마다 기믹으로 잃는 것을 묻는다. 확실히 죽는 칸은 조건 F4로 빼고, 그 밖의 손실은 여덟째 항 "기믹"으로 점수에 뺀다. 스위치 `TacValues.ReadHazards`(기본 켬) | — (게임 쪽 판에만. 시뮬레이터에는 기믹이 없다) |

새 룰 위의 LLM 고르는 층(같은 폴더, 2026-12-09, [설계와 실행 기록](../docs/2026-12-09-tac-llm-unity-design.md). Core 쪽만 있다. LLM을 부르는 Unity 쪽 폴더는 아직 없다):

| 파일 | 하는 일 | 시뮬레이터 원본 |
|---|---|---|
| `TacScreen.cs` | LLM에게 주는 화면 글자: 머리(유닛 · 플레이어 · 우리), 후보의 사실, 글자가 같은 후보의 묶음, 정해진 순서와 뒤집은 순서, 묶음 상한 8, 답의 형식(JSON 스키마) 글자. 시뮬레이터와 글자까지 같다 | `sim/tac_llm.py`의 `build_view` · `screen_facts` · `View.render`, `sim/llm_policy.py`의 `answer_schema` |
| `TacPicker.cs` | 고르는 층: 허용 범위(최고점 − 100‰), 이기는 수는 묻지 않음, 묶음 하나면 그것, 두 순서로 하나씩 묻기, 같으면 채택 · 다르면 룰의 선택, 답 읽기, 같은 (지시문, 화면, 형식)의 답 기억(전투 동안), 시간 초과, 오류가 세 번 이어지면 그 전투에서는 그만 묻기. 결정 기록의 `picks` 줄 | `TacPickerPolicy.choose` · `_pick` · `_ask`, `read_answer` |
| `TacOracle.cs` | 묻는 길의 자리. **이 폴더에서 이 파일의 두 형(`TacOracle` · `TacOracleTicket`)만 공개다**(Unity 쪽 어셈블리가 채운다). 문자열만 주고받는다: (지시문, 화면, 형식) → 표(끝났나 · 답 글자 · 오류 종류 · 걸린 ms). 시간 제한 둘(요청 20초, 첫 답 전 120초), 이유 문장 스위치 `WantReason`(기본 끔), 알림 자리 `Notice` | 실행기(`LlamaLibRunner.ask`) |
| `TacPrompts.cs` | 지시문 v2 둘의 글자(상수)와 고정한 SHA256. `LLMTest/prompts/battle.tac.v2.*.txt`에서 만든 것이다. 손으로 고치지 않는다 | `PROMPT_FILES` |
| `TacFakeOracle.cs` | 가짜 묻는 길(하네스 · 결정 내보내기용. 게임은 부르지 않는다): 덜 맞는 쪽 `safest`, 앞서는 쪽 `boldest`, 늘 첫 별칭 `first`, 못 읽을 답 `garbage`, 요청 오류 `refuse`, 답 없음 `silent`, 화면마다 넷을 섞는 `mixed`. 같은 규칙이 `tools/core_tac_compare.py`에 있다 | 시험의 가짜 실행기 |
| `TacJsonReader.cs` | 작은 JSON 읽기와 글자 적기(JSON 라이브러리를 쓰지 않는다). 받아들이는 글자를 파이썬 `json.loads`에 맞췄다. LLM의 답과 가짜 묻는 길이 쓴다 | `json` |

- `TacOracle`에는 Unity 쪽이 채우는 자리가 셋 있다: `Ask`(묻는 길), `Notice`(알림 한 줄), `Decided`(고르는 층을 지난 결정 하나의 JSON 글자. 12-09 RB-f2.2에서 더했다. 겹쳐 그리기와 기록이 채택 · 갈림 · 룰 복귀를 보이는 데 쓴다. 결정에는 쓰이지 않고 받는 쪽의 예외는 삼킨다).
- `EnemyTactical.cs`의 유닛 하나의 결정은 셋으로 나뉘었다: `Weigh`(후보와 룰의 선택) → `Layer`(고르는 층. LLM의 답을 기다릴 수 있다) → `Settle`(기록). LLM이 아닌 종류는 `Layer`에서 지금까지처럼 `EnemyTactical.Pick`을 지나고 멈추지 않는다.
- `TacTurn.cs`의 전투별 기억(`TacBattles`)에 고르는 층의 오류가 이어진 수가 더 있다. 새 전투가 시작하면 기억해 둔 LLM의 답도 비운다.

LLM을 게임에 잇는 Unity 쪽 코드(`Assets/ResearchEnemyLlm/`, 2026-12-09 RB-f2.2, [설계와 실행 기록](../docs/2026-12-09-tac-llm-unity-design.md) FU5 · §9.5). 어셈블리가 둘이다:

| 파일 | 어셈블리 | 하는 일 |
|---|---|---|
| `ResearchLlmHost.cs` | `ProjectL.Research.Llm`(패키지 없이도 컴파일된다) | 본체. 게임이 시작할 때 `TacOracle.Ask`를 채우고, 요청을 줄에 세워 실행기에 하나씩 보내고, 답이 오면 Core의 표를 채운다. 모델은 첫 요청 때 올린다. 실행 때 게임 오브젝트 하나를 만든다(씬 · 프리팹은 그대로) |
| `ResearchLlmBackend.cs` | 같음 | 실행기의 자리(`IResearchLlmBackend`)와 이름으로 찾는 목록, 가짜 실행기(`same` · `first` · `garbage`. LLM 없이 기다림 · 겹쳐 그리기 · 기록의 흐름을 본다) |
| `ResearchLlmConfig.cs` | 같음 | 설정: 어떻게 돌릴지, 모델 파일, 기록 폴더. 요청 조건(온도 0 · 씨앗 42 · 200 토큰 · 프롬프트 캐시 끔)과 GPU 층 99 · 문맥 8192는 측정에 쓴 값으로 고정 |
| `ResearchLlmLog.cs` | 같음 | 기록 파일: `meta.json`, `requests.jsonl`(요청마다 지시문의 SHA256 · 화면 · 형식 · 답 · 시간), `decisions.jsonl`(고르는 층을 지난 결정마다) |
| `ResearchLlmOverlay.cs` | 같음 | 겹쳐 그리기(IMGUI, 왼쪽 위. F9로 끄고 켠다)와 에디터 메뉴 `ProjectL/Research/LLM 묻는 길` |
| `LlmUnity/ResearchLlmUnityBackend.cs` | `ProjectL.Research.Llm.LlmUnity`(**LLM for Unity 패키지 `ai.undream.llm` 3.x가 있을 때만 컴파일된다**) | 패키지로 LLM을 부르는 실행기. 패키지의 `LLM` 컴포넌트가 모델을 올리고, 그 서비스에 LlamaLib 에이전트를 만들어 확인 프로그램(`llm_probe`)과 같은 호출을 한다 |
| `link.xml` | — | IL2CPP 빌드가 두 어셈블리를 걷어내지 않게 한다(12-11에 IL2CPP 개발 빌드, 걷어내기 Minimal에서 확인했다) |

- 묻는 길을 비워 두는 때(Core는 룰의 선택을 둔다): 꺼 둠, 패키지가 없음, 모델 파일이 없음, 실행기가 모델을 올리지 못함. 그때 콘솔에 `[새 룰 LLM]` 한 줄이 남는다.
- **12-09 현재 패키지를 설치하지 않았다.** 패키지 쪽 파일은 패키지의 소스에서 읽은 시그니처로 썼고 진짜 형에 대고 컴파일한 적이 없다(설치 뒤 RB-f2.3에서 확인한다).
- **12-11에 패키지 v3.0.3을 설치했다**(사용자. `Packages/manifest.json`의 git 주소 줄). 12-09의 실행기가 진짜 패키지에 대고 그대로 컴파일됐고, 모델을 올리는 조건 둘을 측정에 맞췄다: 올리기 직전에 cuBLAS를 쓰게 하고(패키지 기본은 tinyBLAS), 배치 크기를 2048로 둔다. 패키지가 받은 cuBLAS 라이브러리는 측정에 쓴 것과 바이트까지 같다. 네이티브 라이브러리는 `Assets/StreamingAssets/LlamaLib-v2.0.5/`에 풀린다(3.9GB, 저장소에 넣지 않는다). 게임 안에서 물어 본 것은 아직 없다([설계와 실행 기록](../docs/2026-12-09-tac-llm-unity-design.md) §9.6 · §9.7).
- **패키지를 설치한 줄(`Packages/manifest.json` · `packages-lock.json`)은 저장소에 올리지 않았다**(12-11 사용자 결정. 올리면 다른 PC에서 저장소를 열 때 패키지와 네이티브 라이브러리 1.8GB를 자동으로 받는다). 다른 PC에서 LLM으로 돌리려면 Package Manager → Install package from git URL → `https://github.com/undreamai/LLMUnity.git#v3.0.3`으로 설치한다. 설치하지 않으면 지금처럼 묻는 길이 비어 룰의 선택을 둔다. 네이티브 라이브러리 폴더 `Assets/StreamingAssets/LlamaLib-v2.0.5/`도 올리지 않는다.
- **12-11에 게임 빌드에서 확인했다**(Mono와 IL2CPP 개발 빌드, [빌드 측정 문서](../docs/2026-12-11-tac-llm-build-measure.md) §9): 게임 밖과 글자까지 같은 답, 요청은 게임 밖의 1.5배, 유닛 하나에 3초쯤. **빌드는 `autoplay/build_player.ps1 -Llm`으로 만든다**: 패키지의 기본은 cuBLAS를 빌드에서 빼고 tinyBLAS를 싣는 것이라, 그대로 빌드하면 잰 AI가 아니게 된다. 빌드는 `llm_runner.json`을 읽지 않으므로 모델 경로를 실행 인자 `-researchLlmModel`로 준다. 만들고 띄우는 법은 [`autoplay/README.md`](autoplay/README.md)의 "LLM 고르는 층을 빌드에서". **나눠 줄 빌드는 `-ShipModel`을 함께 준다**: 모델이 빌드에 들어가고, 게임은 실행 인자가 없으면 그 모델을 찾아 타이틀에서 미리 올린다(exe만 띄우면 된다. 같은 문서 §10).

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
| `…/CoreSystem/CombatSystem/CombatAdvanceService.cs` | 계획 AI가 일 스레드를 기다리는 동안 그 프레임 준비를 멈춤, 새 계획이 나오면 콘솔에 시간·쓴 성향 값 한 줄(2026-12-02부터 일꾼 수도: "일꾼 N명"은 게임 안 설정 값이다)(2026-11-18 BG-a. 그 전의 12ms 예산 줄은 걷음, 예산은 모두 1ms). 기다리는 동안 프레임마다 시간과 GC 수집 여부를 모아 계획이 끝날 때 한 줄로 냄(프레임 진단, 병렬 설계 §13.1. 그 전의 GC 조각 1ms 실험은 걷음) |
| `…/LifeCycleSystem/LifeCycles/Combat/Plans/CombatPlan.cs` | 판단 12행: 연출이 남아 있어도 자동 국면의 적 결정 준비(`PrepareAdvance`)는 등록한다(2026-11-19 속도 방향 A, 병렬 설계 §20). 준비된 결정의 실행·그 밖의 자동 진행은 그대로 연출 끝 뒤 |
| `…/ViewSystem/Boot/GameBootstrap.cs` | 개발 빌드를 실행 인자 `-researchNoTutorial`로 띄우면 튜토리얼 자동 시작을 끔(2026-11-20, 빌드 자동 재생용, 병렬 설계 §26). 에디터·출시 빌드에는 영향 없음 |

새 룰 tac의 연결 줄(2026-12-08, 같은 `hooks.patch`. 위 표의 파일 가운데 넷에 더했다):

| 파일 | 넣은 것 |
|---|---|
| `…/Contracts/Combat/EnemyAi/EnemyDecisionSettings.cs` | 열거형 값 `Tactical = 2`·`TacticalReckless = 3`·`TacticalCautious = 4` |
| `…/Application/Combat/EnemyAi/EnemyDecisionSession.cs` | 생성자 갈래 하나: 그 세 값이면 `EnemyTactical.Steps`. 기다림 표시는 건드리지 않는다 |
| `…/Application/Combat/EnemyAi/EnemyDecisionSideCache.cs` | 턴 상태 보관 칸 `TacTurn`, 범위가 바뀌면 비움 |
| `…/EnemyAi/Item/EnemyAiTuningDataSO.cs` | 인스펙터 설명 글에 새 값 셋의 뜻 |

LLM 고르는 층의 연결 줄(2026-12-09, 같은 `hooks.patch`. 위 표의 파일 가운데 셋에 더했다):

| 파일 | 넣은 것 |
|---|---|
| `…/Contracts/Combat/EnemyAi/EnemyDecisionSettings.cs` | 열거형 값 `TacticalLlmReckless = 5`·`TacticalLlmCautious = 6` |
| `…/Application/Combat/EnemyAi/EnemyDecisionSession.cs` | 새 룰의 갈래에 기다림 표시를 넘기는 인자 하나(`waiting => _waiting = waiting`, 턴 계획 AI와 같은 줄). `IsWaiting`의 설명 글 |
| `…/EnemyAi/Item/EnemyAiTuningDataSO.cs` | 인스펙터 설명 글에 새 값 둘의 뜻 |

## 2 켜고 끄기

1. Unity에서 `Assets/ProjectL/DataBaseSO/InGameGroup/EnemyAi/Item/EnemyAiTuning_Default.asset`을 연다.
2. "적 AI 종류 (연구용)"의 **Decision Model**을 `TurnPlanner`로 바꾸고 재생한다. 값은 게임 시작 때 한 번 읽는다.
3. 끝나면 `Utility`로 되돌린다. 에셋에 칸이 없거나 `Utility`면 지금 게임과 똑같다.

새 룰 tac(2026-12-08): 같은 **Decision Model** 칸에서 `Tactical`(기준)·`TacticalReckless`(무모)·`TacticalCautious`(신중)를 고른다. Planner Preset 칸과 위의 세 조정값은 쓰지 않는다. 콘솔 줄은 남기지 않는다. 끝나면 원래 값으로 되돌린다. 값은 게임 시작 때 한 번 읽으므로 재생을 누르기 전에 바꾼다. 12-08 현재 에셋의 값은 `TurnPlanner`다.

LLM 고르는 층(2026-12-09): 같은 칸에 `TacticalLlmReckless`·`TacticalLlmCautious`가 있다. 묻는 길(`TacOracle.Ask`)은 Unity 쪽 폴더 `Assets/ResearchEnemyLlm/`이 게임이 시작할 때 채운다.

- **LLM for Unity 패키지가 없으면 묻지 않는다**(지금 상태): `Tactical`과 같은 수를 둔다.
- 어떻게 돌릴지는 에디터 메뉴 `ProjectL/Research/LLM 묻는 길`에서 고른다(이 PC의 에디터 설정에 남고, 재생을 누를 때 읽는다): `패키지로 묻기 (기본)` · `가짜: 늘 같은 후보 → 채택` · `가짜: 늘 첫 후보 → 두 순서가 갈림` · `가짜: 못 읽을 답 → 오류` · `끔 (룰의 선택)`. 가짜는 패키지 없이 돈다.
- 실행 인자(빌드, 또는 인자를 주고 띄운 에디터. 메뉴보다 먼저다): `-researchLlm auto|off|fake:규칙[:ms]`, `-researchLlmModel 모델파일`, `-researchLlmLog 폴더|off`, `-researchLlmOverlay off`, `-researchLlmReason on`(이유 문장), `-researchLlmGpuLayers N`.
- 모델 파일은 실행 인자 → 환경 변수 `RESEARCH_LLM_MODEL` → (에디터에서만) `LLMTest/config/llm_runner.json`의 `model` 순서로 찾는다. 측정에 쓴 파일을 그대로 가리킨다.
- 기록은 에디터에서 `LLMTest/results/unity_llm/날짜_시각/`에 남는다(첫 요청이 올 때 만든다. LLM 종류로 돌지 않은 재생은 폴더를 남기지 않는다).
- 화면 왼쪽 위의 겹쳐 그리기가 상태(모델 올리는 중 · 묻는 중 n초)와 최근 결정(채택 · 갈림 · 오류)을 보인다. F9로 끄고 켠다.
- **프레임 상한(2026-12-11)**: 패키지의 실행기로 모델을 올린 재생에서는 프레임 상한 60이 걸리고 재생이 끝나면 되돌아간다(그리기와 LLM의 계산이 GPU를 나눠 써서, 상한이 없던 첫 재생은 요청이 게임 밖의 2.2배로 느렸다). 메뉴 `ProjectL/Research/LLM 프레임 상한`(60장 · 82장 · 120장 · 걸지 않음), 실행 인자 `-researchLlmFrameCap 장수|off`.
- **답을 기다리는 동안의 상한(2026-12-11, 선택)**: 같은 메뉴의 "답을 기다리는 동안: 30장 · 20장"(기본은 따로 두지 않음), 실행 인자 `-researchLlmWaitFrameCap 장수|off`. 에디터의 그리기가 상한 60에서도 GPU의 절반 가까이를 써서 요청이 게임 밖의 2배를 넘게 걸린다. LLM에 묻는 동안만 장수를 낮춰 LLM의 몫을 늘린다([설계와 실행 기록](../docs/2026-12-09-tac-llm-unity-design.md) §9.11).
  - 같은 날 고침: 이 상한은 화면이 멈춰 있을 때만 걸린다(카메라가 움직이거나 마우스 · 키를 쓰는 동안과 그 뒤 0.5초는 60장 그대로). 30장이면 카메라 이동에서 티가 많이 난다는 사용자의 눈 판단에 따른 것이고, 기본값으로는 두지 않는다(§9.14).
- **모델 미리 올리기(2026-12-11)**: 메뉴 `ProjectL/Research/LLM 모델 미리 올리기`(자동 · 늘 · 끔), 실행 인자 `-researchLlmPreload on|off`. 에디터의 기본은 자동이다: 조정 에셋의 Decision Model이 LLM 종류일 때만 게임이 시작할 때 모델을 올린다. 빌드의 기본은 끔이다(첫 요청 때 올린다).
- 기록 폴더에 `load.json`(모델을 올린 시간 · 올라온 라이브러리 · 올리는 동안의 프레임)이 더 남고, 요청 줄에 기다리는 동안의 프레임 수 `frames`와 가장 긴 프레임 `maxFrameMs`가 붙는다.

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
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- tac [판 목록] [씨앗 목록] [기록 파일] [적 턴 수]
```

새 룰 tac의 연기 시험(2026-12-08): 벤치마크 판(기존 11종 + 병종·지형을 섞은 MIX·TER, 대치 깨기가 도는 STL)에서 세 종류로 적 턴을 게임처럼(결정마다 새 세션) 끝까지 두고, 줄마다 결정 수·거절 수·지금 AI로 넘긴 수·결정 시간·벽 가림 견줌·준비 취소 흉내를 적는다. 문제가 없으면 마지막 줄이 `tac smoke: no problems`다. 인자를 비우면 판 14종 × 씨앗 1 × 적 턴 1이다.

Unity의 운영 스테이지에서 시뮬레이터 `tac`과 맞대 보는 것은 결정 내보내기로 한다: `run_dump.ps1 -Model Tactical`(또는 `TacticalReckless`·`TacticalCautious`) → `python LLMTest/tools/core_compare.py tac <폴더>`(설계 문서 §5의 V3~V5).

- 새 룰로 내보낸 결정 줄에는 칸 셋이 더 붙는다: `tac`(결정 기록), `tacTiming`(결정 시간: `ms`, 구간 수 `steps`, 가장 긴 구간 `maxStepMs`), `haboob`(하붑 기믹의 지금 영역. 기믹이 없으면 null).
- 게임은 하붑 영역 안팎을 가로지르는 칸 조준을 거절하고 시뮬레이터에는 그 규칙이 없다. 그래서 하붑이 있는 판(P27 · P28 · P31 · P33 · P34)에서 결정이 갈린다. 견줌 도구는 하붑 영역이 있는 줄을 outside 묶음에서 따로 세고(12-08 사용자 결정 Q-F6), 그 줄을 main에 둔 처음 묶음으로 센 값도 요약 첫머리에 함께 적는다. `core_compare.py tac <폴더> --haboob-rule`은 그 규칙을 시뮬레이터에 덧씌우고 견주는 진단이다(결과는 `tac_compare_haboob_rule/`). 12-08 실행의 결과와 판정은 설계 문서 §11.3 · §11.4에 있다.
- `run_dump.ps1 -TacTop <수>`는 결정 기록에 남기는 위쪽 후보 수를 늘리는 진단 스위치다(평소 6). 결정은 바뀌지 않는다.
- 기믹 읽기(2026-12-08, 설계 문서 §12): 새 룰은 기본으로 기믹 경고를 읽는다. `run_dump.ps1 -TacHazard 0`과 하네스의 환경 변수 `RESEARCH_TAC_HAZARD=0`이 끈다(넣기 전과 같은 결정). `meta.json`의 `tacHazard`에 켬 · 끔이 남는다. 예보가 있는 세션의 결정 기록에는 `gimmick: {cells, doomed}`와 후보의 `terms.hazard` · `facts.gimmick` · `facts.doomed`가 더 붙는다. 견줌 도구는 `gimmick.cells > 0`인 줄을 outside로 센다(시뮬레이터가 읽지 않는 것).
- `python LLMTest/tools/core_compare.py gimmick <폴더> [<폴더> …]`는 적 유닛이 전투가 아닌 일(기믹 · 지형)로 잃은 체력과 쓰러진 수를 센다(본체는 `tools/core_gimmick_loss.py`). 판 사진을 차례로 놓고 적의 이동 · 적 진영 종료 · 플레이어 턴 끝 사이에 준 체력을 센다.

LLM 고르는 층의 확인(2026-12-09, [설계와 실행 기록](../docs/2026-12-09-tac-llm-unity-design.md) §5 · §9.2). LLM은 쓰지 않고 가짜 묻는 길로 본다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- tacllm [판 목록] [씨앗 목록] [기록 파일] [적 턴 수]
```

```bash
python LLMTest/tools/core_tac_harness.py <기록 파일>
```

- `tacllm`은 저장소 루트에서 돌린다. 먼저 글자를 본다: 지시문 상수가 파일 · 고정한 SHA256과 같은가, 답의 형식 글자 · 답 읽기 · 가짜 묻는 길이 시뮬레이터와 같은가(기대값은 `harness/tac_llm_cases.json`. 시험 `tests/test_core_tac_llm.py`가 그 파일을 시뮬레이터의 함수와 견준다. 다시 만들 때는 `python LLMTest/tests/test_core_tac_llm.py --write-cases`).
- 그다음 판마다 LLM 두 종류로 ① 묻는 길을 비우고 돌려 `Tactical`과 같은 행동인지, ② 가짜 묻는 길 일곱 가지와 늦게 답하는 가짜로 끝까지 돌려 채택 · 불일치 · 오류 · 시간 초과 · 그만 묻기를 세고, ③ 같은 판에서 세션을 두 번 열어도 같은 화면을 다시 묻지 않는지, ④ 기다리던 세션을 버리고 다시 열어도 새로 묻지 않는지 본다. 문제가 없으면 마지막 줄이 `tac llm: no problems`다. 인자를 비우면 판 14종 × 씨앗 1 × 적 턴 2다.
- `core_tac_harness.py`는 그 기록 파일(또는 `tac` 모드의 기록 파일)을 줄마다 시뮬레이터와 맞대 본다: 행동, 고른 후보의 항과 사실, 턴 상태, 고르는 층의 줄, 화면 글자. 다른 것이 있는 묶음 수가 종료 값이다. Unity 없이 돈다.

Unity의 운영 스테이지에서 보는 것은 결정 내보내기로 한다(설계 §5의 U1~U3). 에디터를 닫고 돌린다.

| 확인 | 내보내기 | 견줌 |
|---|---|---|
| U1 묻는 길이 비면 룰과 같다 | `run_dump.ps1 -Out <폴더A> -Model TacticalLlmReckless -TacScreen 1` | `python LLMTest/tools/core_compare.py same <Tactical로 내보낸 폴더> <폴더A>`(결정 줄이 모두 같아야 한다) |
| U2 화면이 글자까지 같다 | 위의 폴더A(화면을 실었다) | `python LLMTest/tools/core_compare.py tac <폴더A>`의 "U2 화면 글자(main)" 줄(선 98%, 기대 100%) |
| U3 같은 가짜 묻는 길로 같은 수 | `run_dump.ps1 -Out <폴더B> -Model TacticalLlmReckless -TacOracle mixed -TacScreen 1` | `python LLMTest/tools/core_compare.py tac <폴더B>`의 main 같음 비율(선 98%)과 "U3 고르는 층의 줄" |

- `-TacOracle`은 `none`(기본, 묻는 길을 비운다) · `safest` · `boldest` · `first` · `garbage` · `mixed`다. `-TacScreen 1`은 결정 기록에 화면 글자를 싣는다(결정은 바뀌지 않는다). 둘 다 `meta.json`에 남고 견줌 도구가 읽는다.
- LLM 종류로 내보낸 결정 줄의 `tac` 칸에는 `llm`(성격)과 `picks`(고르는 층을 지난 결정마다 한 줄: `unit` · `listed` · `groups` · `cut` · `rule` · `picked` · `how` · `skip` · `error` · `detail` · `ms` · `requests` · `cached` · `reason`, 스위치가 켜졌으면 `screen`)가 더 붙는다. `how`는 `single` · `adopted` · `disagree` · `error` · `skip`이고 `skip`은 `win`(이기는 수) · `no_oracle`(묻는 길이 빔) · `errors`(오류가 이어져 그 전투에서 그만 묻기)다.
- 견줌 도구는 Core만 가진 규칙(묻는 길이 빔, 그만 묻기, 고르는 층의 예외)으로 Core가 묻지 않은 결정에서는 시뮬레이터도 묻지 않게 하고 룰의 선택을 둔다. 기믹 예보나 하붑 영역이 낀 줄은 지금처럼 outside다(그 줄의 화면은 U2의 main에 세지 않는다).
- 12-09에 하네스의 확인과 결정 내보내기(U1~U3)를 했다. 처음에는 U1만 넘고 U2 · U3은 넘지 못했다(화면 글자 main 16/457, 가짜 `mixed`의 결정 main 725/808). 까닭은 화면의 유닛 이름 하나였다: Core는 유닛 키의 열거 이름 `Unit_UndeadCannonCart`를, 시뮬레이터는 유닛 에셋의 파일 이름 `Unit_UndeadCannon`을 적는다(설계 문서 §9.3).
- 그래서 화면의 유닛 이름은 `TacScreen.NameOf`를 지난다: 열거 이름이 에셋 파일 이름과 다른 유닛만 시뮬레이터의 이름으로 바꾼다(지금은 한 줄. 같은 표가 `tools/core_tac_compare.py`의 `SCREEN_NAMES`에 있고 시험이 유닛 에셋과 견준다). 키 13은 에셋이 둘(`Unit_Demon` · `Unit_Demon_SelfDestruct`)이라 Core가 가를 수 없어 `Unit_Demon`을 적는다.
- **고친 뒤 다시 내보낸 판정은 모두 넘음이다**(설계 문서 §9.4): U1 1,562/1,562줄, U2 화면 글자 main 457/457, U3 가짜 `mixed`의 결정 main 791/791(고르는 층의 줄이 다른 줄 0). 폴더는 `results/core_compare/20261209_tacllm_none_fix1` · `_mixed_fix1`(못 넘은 처음 실행은 `_none` · `_mixed`).

새 룰 tac의 12-08 확인(운영 스테이지 15판 × 각본 셋 × 6라운드, 기믹 켬. 자세한 기록은 설계 문서 §11.3 · §11.4):

| 확인 | 결과 |
|---|---|
| 기존 두 종류가 그대로인가 | 지금 게임 AI 1,564줄, 턴 계획 AI 1,195줄과 계획 175개가 앞 기록과 모두 같다 |
| 지금 게임 AI로 넘긴 결정 | 세 종류 모두 0 |
| 시뮬레이터 `tac`과 같은 결정(미리 적은 선 98%) | 처음 적어 둔 묶음으로 기준 97.96% · 무모 97.64% · 신중 97.64%. **선을 넘지 못했다.** 갈린 줄은 모두 하붑 영역이 있는 줄이고, 그 줄을 따로 세면 남는 열 판은 세 종류 모두 100%다 |
| 결정 시간(Unity 에디터 배치, Mono) | 평균 35~39ms, 최대 0.3초쯤. 결정 하나의 계산이 거의 한 구간에 몰려 있어 적 턴에 한 프레임이 그만큼 멈출 수 있다. 기믹 읽기를 켜면 평균이 4ms쯤 는다(34.9 → 38.9ms) |
| 기믹으로 잃는 것(기믹 읽기를 넣기 전 → 넣은 뒤) | 쓰러진 유닛 25 · 20 · 22기 → 1 · 1 · 2기, 잃은 체력 427 · 309 · 391 → 24 · 28 · 38. 지금 게임 AI는 5기 · 80이다. 끄면 넣기 전과 결정이 모두 같다(설계 문서 §12.7) |

- 하붑이 있는 네 판(P27 · P28 · P33 · P34)은 모든 줄에 영역이 있어서 견줌의 main에 남지 않는다. 그 판에서 두 쪽이 같은 룰이라는 근거는 `--haboob-rule` 진단(세 종류 모두 main 100%, 항과 턴 상태 차이 0)이다.
- 확인하지 않은 것: Unity 에디터 재생, 빌드(IL2CPP), 빌드에서의 결정 시간.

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

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- jobs N5,N8,G16
```

일 크기 측정([여러 코어 계산 설계](../docs/2026-12-02-planner-multicore-design.md) §12.1). 판마다 계획 하나를 탐침(`Assets/ResearchEnemyPlanner/CoreDecisionDump/PlannerJobProbe.cs`)으로 다시 세우며 빔의 (판, 유닛) 일과 다시 매김 후보 하나의 시간을 재고, 일꾼 2·3·4·6·8명일 때의 이상적인 배수(유닛 단위·후보 단위·완전히 고르게 나뉠 때)를 적는다. 판 ID를 비우면 기준 판 11개다. 탐침이 고른 계획이 실제 계획과 다르면 종료 값 1. 2026-12-02 결과: `LLMTest/results/core_port/20261202_mc0_jobs_fixtures.txt`. 실제 스테이지에서 재려면 Core 내보내기의 `-Jobs`를 쓴다([내보내기 안내](decision_dump/README.md) §2).

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- scale N5,N8,T8,G16 3 1,2,3,6
```

일꾼 수별 계획 시간(여러 코어 계산 설계 §8-4·6, §12.3). 판마다 일꾼 1명으로 데우고(그 계획이 기준), 라운드마다 일꾼 수를 차례로 바꿔 재어 평균 시간과 일꾼 1명 대비 배수를 적는다. 잴 때마다 고른 계획·정산 수·판 매김 수가 기준과 같은지 견주고, 다르면 종료 값 1. 둘째 줄은 묶음마다 기억을 따로 채우는 몫(도달 표 만든 수, 예상 피해 기억 적중률, 기믹 물음 수)이다. GC 종류에 따라 배수가 달라지므로 환경 변수로 바꿔 잴 수 있다(`DOTNET_gcServer=1`). 2026-12-02 결과: `LLMTest/results/core_port/20261202_mcb_scale_*.txt`.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- alloccount N5,N8,T8,G16
```

계획 하나가 만드는 객체 수를 어림한다([할당 줄이기 설계](../docs/2026-12-02-planner-allocation-design.md) §3.1). 런타임의 할당 표본(약 100KB마다 객체 하나의 형식과 크기)에서 판마다 할당 바이트·객체 수·평균 크기·정산 + 판 매김 하나당 객체 수를 적고, 크기 구간별·형식별 몫을 적는다. 2026-12-02 결과: 판 넷에 4,944MB·9,786만 개·평균 53B(`LLMTest/results/core_port/20261202_ar0_alloccount.txt`).

같은 기준 판의 계획 시간을 Unity(Mono)에서 재려면 시험 `ProjectL.Tests.Core.ResearchFixturePlanTiming.ResearchMeasureFixturePlans`(`Assets/ResearchEnemyPlanner/CoreFixtureTiming/`)를 Unity 배치 모드로 돌린다. 환경 변수 `RESEARCH_FIXTURE_OUT`에 결과 파일 경로를 주고(없으면 건너뜀), `RESEARCH_FIXTURE_IDS`로 판을 고른다(비우면 N5·N8·T8·G16). 실행 인자는 `run_thread_scaling.ps1`과 같은 꼴에 `-testFilter`만 이 시험으로 바꾼다. 2026-12-02 결과: 같은 판 넷이 .NET 6.9초, Unity 34.2초(4.9배, `…_ar0_fixture_unity_mono.txt`·`…_ar0_fixture_dotnet.txt`). 이 폴더는 시험 어셈블리 `ProjectL.Tests.Core`에 붙고(`CoreFixtureTiming.asmref`), 측정 도구 빌드에서는 뺀다(`harness/Application/Application.csproj`).

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- boardcodec
```

판 옮기기 시제품 확인([다른 프로세스 확인 단계 설계](../docs/2026-12-03-planner-out-of-process-check-design.md) C-0a). 기준 판 11개 × 씨앗 1·7마다 (판, 규칙, 성향)을 `PlannerBoardCodec`으로 바이트로 바꾸고 되살려, 옮길 수 없는 형식 수·되살린 판의 계획이 원래와 같은지·다시 바꾼 바이트가 처음과 같은지·바이트 수·객체 수·바꾸는 시간·되살리는 시간을 적는다. 끝에 판에 들어 있던 형식별 객체 수를 적는다. 선을 못 지킨 판 수가 종료 값이다. 판 ID와 씨앗을 줄 수 있다(`boardcodec N5,G16 1`). 2026-12-03 결과: 22개 모두 통과, 판 하나 약 17KB·1ms 아래(`LLMTest/results/core_port/20261203_c0a_boardcodec.txt`).

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- boardplan LLMTest/results/core_port/20261203_c0b_boards/p22 1,2,6 3
```

내보낸 판으로 계획 세우기(같은 설계 C-0b). 폴더의 `board_NN.bin`(Unity 빌드가 `-researchDumpBoards`로 적은 판)마다 되살려 계획을 세우고, 같은 이름의 `.txt`에 적힌 "그 빌드가 세운 계획"과 견준다(행동 줄·행동 전 판 서명, 정산 수·판 매김 수는 따로). 둘째 인자는 일꾼 수들, 셋째는 판마다 일꾼 수마다 재는 횟수다. 되살리는 시간(처음 한 번과 데운 뒤 중간값), 계획 시간(판마다 한 번 데운 뒤 중간값), 프로세스의 첫 계획 시간, 합과 Unity 대비 배수, 옮기는 시간을 적는다. 계획이 다른 판 수가 종료 값이다. 판은 빌드를 `run_player_cpu.ps1 … -Extra "-researchDumpBoards <폴더>"`로 돌려 만든다([빌드 자동 재생](autoplay/README.md)). 2026-12-03 결과: 판 9개 모두 같은 계획, .NET 일꾼 6명이 Unity 빌드 기본값(Mono, 일꾼 2명)의 13~15배(`LLMTest/results/core_port/20261203_c0b_boards/summary.txt`). 읽는 쪽과 쓴 쪽의 Core 소스가 다르면(필드 이름 목록이 다르면) 멈춘다.

```bash
dotnet build LLMTest/core_port/planner_host -c Release
```

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- hostcheck <ProjectL.PlannerHost.exe 경로> LLMTest/results/core_port/20261203_c0b_boards/p22,LLMTest/results/core_port/20261203_c0b_boards/p30 2 --workers 6
```

계획 프로그램과 통로 확인([다른 프로세스 설계](../docs/2026-12-03-planner-out-of-process-design.md) C-1a, 판정 선 L0). 계획 프로그램을 자식 프로세스로 띄워 표준 입출력으로 틀을 주고받는다. 폴더들(쉼표로 나눔)의 `board_NN.bin`을 셋째 인자만큼 되풀이해 보내, 받은 계획이 `.txt`의 "그 빌드가 세운 계획"과 같은지 보고 요청 하나의 왕복 시간·프로그램이 잰 시간·계획 말고 든 시간을 적는다. 이어서 틀린 본문, 취소, 죽임, 들어가는 줄 닫기를 시험한다. 선을 못 지킨 수가 종료 값이다. `--workers N`을 주면 그 수를 계획 프로그램에 넘긴다(없으면 프로그램이 자기 PC의 논리 코어 수로 정한다: `논리 코어 ÷ 2 − 1`, 최대 6). 2026-12-03 결과: 문제 0, 데운 뒤 판 9개 합 7.8~8.7초, 계획 말고 든 시간 4.3ms 아래(`LLMTest/results/core_port/20261203_c1a_hostcheck/`).

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- remotecheck LLMTest/results/core_port/20261203_c0b_boards/p22 normal -researchPlannerHost <ProjectL.PlannerHost.exe 경로>
```

게임 쪽 연결 코드 확인(다른 프로세스 설계 C-1b). 게임이 쓰는 것과 같은 `PlannerRemote.TryPlan`을 이 도구 안에서 부른다. 이 도구의 실행 인자 `-researchPlannerHost 경로`로 켠다(`-researchPlannerHostLog`·`-researchPlannerHostTimeout`도 같이 쓸 수 있다. 이 셋은 모드 인자에서 걸러진다). 폴더들의 판마다 계획을 맡기고, null이 오면 게임처럼 그 자리에서 계산한 뒤 기록과 견준다. 둘째 인자는 `normal`·`kill`(셋째 판 도중 프로그램을 죽인다)·`cancel`(첫 판을 150ms 뒤에 취소한다)이다. 끝에 연결 코드의 상태 줄을 적는다. 계획이 다른 판 수가 종료 값이다. 2026-12-03 결과: 여섯 가지 상황 모두 계획이 같음(`LLMTest/results/core_port/20261204_c1b_remote/`). drill `prestart`는 게임이 시작할 때처럼 `PlannerRemote.Prestart`를 먼저 부르고 "데움" 알림을 기다린 뒤 판을 맡긴다(데우는 판을 모두 계획했어야 한다). `prestartearly`는 부르자마자 첫 판을 맡긴다(데우기가 도중에 그만뒀다고 알려 와야 한다). `-researchPlannerPrestart off`를 함께 주면 미리 띄우기가 아무 일도 하지 않는지를 본다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- nativecheck LLMTest/results/core_port/20261203_c0b_boards/p22,LLMTest/results/core_port/20261203_c0b_boards/p30 3 -researchPlannerNative <ProjectLPlannerNative.dll 경로> -researchPlannerNativeWorkers 6
```

네이티브 DLL 확인([IL2CPP·배포 설계](../docs/2026-12-05-planner-il2cpp-deploy-design.md) §13, 판정 선 P2~P6). 게임이 쓰는 것과 같은 연결 코드(`PlannerNative`)로 이 도구의 프로세스 안에 계획 DLL을 올려 부른다. 폴더들의 `board_NN.bin`을 셋째 인자만큼 돌며 판을 바이트로 바꿔 DLL에 넘기고, 받은 계획을 `.txt`의 계획과 견준다. 이어서 틀린 바이트(오류 값이 오고 다음 계획이 정상인지), 취소(1초 안에 멈추는지), 게임의 입구 `TryPlan`으로 한 바퀴를 본다. DLL 빌드는 `planner_native/README.md`. DLL이 잡지 못한 오류로 죽으면 이 도구가 Windows 시스템 오류 창과 함께 죽는다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- selfcheck LLMTest/results/core_port/20261203_c0b_boards <결과 파일> -researchPlannerNative <ProjectLPlannerNative.dll 경로> -researchPlannerNativeWorkers 6
```

자체 점검(같은 설계 §19 DP2). 게임이 시작할 때 도는 것과 같은 함수(`PlannerNative.SelfCheck`)를 이 도구에서 부른다. 판 폴더 바로 아래 폴더들의 `board_NN.bin`을 읽어 다시 바이트로 바꾸고 DLL에 맡겨 `.txt`의 계획과 견준다. 결과 파일의 첫 줄이 `status=ok …`가 아니면 종료 값이 1이다. 측정 도구와 DLL은 같은 조건(둘 다 `-p:ResearchDevelopment=true`, 또는 둘 다 없이)으로 빌드해야 지문이 맞는다.

```bash
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- warmboards <폴더>
dotnet run --project LLMTest/core_port/harness/Harness --no-build -- warmcheck <ProjectL.PlannerHost.exe 경로> <데우는 판 폴더> LLMTest/results/core_port/20261203_c0b_boards/p22,LLMTest/results/core_port/20261203_c0b_boards/p30 3000 500 --workers 6
```

계획 프로그램 미리 데우기([다른 프로세스 설계](../docs/2026-12-03-planner-out-of-process-design.md) §14 C-2a). .NET은 메서드를 처음에는 대충 컴파일하므로 막 뜬 계획 프로그램의 첫 계획이 몇 배 느리다. 프로그램을 `--warm 폴더`로 띄우면 그 폴더의 판으로 계획을 한 번씩 돌려 둔다.

- `warmboards <폴더> [판 이름들] [씨앗]`: 데우는 판을 만든다. 시험용 판(기본 11개: N8, A8, R8, X8, T8, H8, G16, W8, U8, N5, N6, 씨앗 1)을 판 바이트로 바꿔 `warm_NN_이름.bin`으로 적는다. 폴더에 있던 `warm_*.bin`은 먼저 지운다. **이 도구와 계획 프로그램이 같은 소스·같은 컴파일 조건으로 빌드돼 있어야** 프로그램이 이 판을 읽는다(개발 빌드에 쓸 것이면 둘 다 `-p:ResearchDevelopment=true`). 소스가 바뀌면 다시 만든다. **이 판은 데우는 판의 본안이 아니다**: 2026-12-04 확인에서 P57의 첫 계획이 덜 데워졌고(판정 선 M1 미달, 비 1.37) 데우는 데 10~12초가 걸렸다. 본안은 Unity 빌드가 `-researchDumpBoards`로 내보낸 진짜 판(각 스테이지의 `board_01.bin`)을 `warm/`에 복사해 쓰는 것이다(M1·M2 통과, 4.6~6.7초. 설계 §14.10).
- `warmcheck <계획 프로그램> <데우는 판 폴더> <판 폴더들> [쉬는 ms] [끼어드는 ms]`: 판정 선 M1·M2를 본다. 폴더들의 첫 판(`board_01.bin`)마다 프로그램을 세 번 새로 띄운다: 데우지 않고 계획(cold), 데우고 쉰 뒤 계획하고 두 번 더(warm, M1 = 첫 계획이 그 뒤 값의 1.2배 안), 데우는 도중에 요청(interrupt, M2 = 답이 오고 왕복이 cold보다 길지 않다). 받은 계획은 `.txt`의 계획과 견준다. 선을 못 지킨 수가 종료 값이다.

**개발 빌드 조건.** Core 소스에는 `#if UNITY_EDITOR || DEVELOPMENT_BUILD` 조건부 코드가 있다(개발용 즉시 승리 명령 등, 계획 계산에는 닿지 않는다). 이 도구와 계획 프로그램은 평소 그 기호 없이 빌드한다(출시 빌드와 같은 꼴). Unity 에디터·개발 빌드와 같은 꼴로 빌드하려면 `dotnet build … -p:ResearchDevelopment=true`를 준다(다른 출력 폴더에). 계획 프로그램의 소스 지문은 이렇게 빌드해야 개발 빌드의 지문과 같다.

어느 모드에나 `--workers N`(또는 `--workers auto`)을 붙이면 계획 하나를 일꾼 N명으로 나눠 돈다. 붙이지 않으면 1(나누지 않음)이라 측정이 전과 같다. 일꾼 수를 바꿔도 `dump`의 파일은 같아야 한다(2026-12-02: 일꾼 1·2·3·4·6·8명 모두 같음). `--workers auto`는 게임 기본값과 같은 식이다(2026-12-03부터 상한 2, 이 PC에서 2명). 이 도구(.NET 8)의 배수는 Unity와 다르다: 여기서는 일꾼 6명에 2.5배(서버 GC면 3.4배)지만 Unity 에디터(Mono)에서는 0.8배이고, Unity 빌드에서는 2명 1.29~1.40배·6명 1.37배다(여러 코어 계산 설계 §12.5·§12.6). 빌드에서의 시간은 [빌드 자동 재생](autoplay/README.md)으로, 에디터에서의 시간은 Core 내보내기의 `-Workers`로 잰다([내보내기 안내](decision_dump/README.md) §2).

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
- `allocbysite N5,N8,T8,G16`: 계획 하나(l1)의 할당을 람다 묶음·반복기를 둘러싼 Core 함수 이름으로 나눈다. `bench N5,N8,T8,G16 3`: 판마다 데운 뒤 3번 잰 계획 시간·할당 평균(2026-12-02부터 할당은 프로세스 전체의 것 — 일꾼이 여럿이면 다른 스레드의 할당도 세야 해서다). Core 람다를 반복문으로 바꾼 측정용 사본과 비교는 [`nolambda/README.md`](nolambda/README.md)(결과 [병렬 설계](../docs/2026-11-18-planner-background-parallel-design.md) §18).
- 계획 AI가 부른 Core 함수 안과 우리 코드의 몫을 나눠 재는 측정 사본, 예상 피해 되풀이·기억 열쇠 측정은 [`probe/README.md`](probe/README.md).
