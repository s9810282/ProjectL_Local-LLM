# Unity에서 LLM이 고르기 — 설계와 Task 계획 (RB-f2, 2026-12-09)

상태: **Q-G1~Q-G5 모두 권장대로(2026-12-09 사용자 "권장대로 시작"): 두 순서로 묻는다 · LlamaLib 객체를 직접 부르는 길을 먼저 · 조정 에셋의 Decision Model에 값 둘 · 새 폴더 `Assets/ResearchEnemyLlm/` · 측정에 쓴 모델 파일을 경로로 가리킨다. **RB-f2.1(Core 쪽)과 RB-f2.2(Unity 쪽 코드)가 끝났다(12-09, 세션 `tac-llm-core`, §9.2 ~ §9.5): 확인 U0~U3은 모두 넘었고(§9.4), Unity 쪽 폴더는 패키지가 없는 상태로 컴파일된다(§9.5). 다음은 사용자의 에디터 재생과 패키지 설치, 그 뒤가 RB-f2.3이다.** 중점은 결론형으로 정해졌고 느린 층은 관문에서 닫혀 Unity에 넣지 않는다([중점 문서](2026-12-09-rule-vs-llm-focus-and-criteria.md) §8 · §9). 이유 문장(FU8)은 주 비교에서 내렸으므로 끄고 켤 수 있게만 만든다. 실행 기록은 §9. (이 상태 줄은 12-10에 룰 다시 짜기 세션이 맞췄다.)**

- 뼈대: [룰 다시 짜기 뒤의 단계](2026-12-08-rule-ai-next-phases-plan.md) §6, [LLM 단계 계획](2026-12-04-llm-unit-choice-plan.md)의 TP-22. 채우는 목표는 G3(Unity 안에서 돈다, 필수)다.
- 넘겨받는 것: [새 룰 위의 LLM 고르는 층](2026-12-08-tac-llm-layer-design.md) §10.7(폭 100‰, 지시문 v2, 화면, 두 순서), [새 룰의 게임 Core 판](2026-12-08-tac-core-port-design.md)(고르는 자리, 기믹 읽기).
- 무엇을 보이려는 것인지는 [룰 AI와 LLM — 중점과 비교 기준](2026-12-09-rule-vs-llm-focus-and-criteria.md)에 따로 적었다.
- §1의 패키지 사실은 문서를 읽은 것이다(2026-12-09). 설치해서 확인한 것이 아니다.

## 0 결론 먼저

1. **게임 Core에는 "묻고 기다리는 길"이 이미 있다.** 턴 계획 AI가 다른 스레드의 계산을 기다릴 때 쓰는 기다림 표시다. 새 룰의 세션에 그 표시를 잇는 연결 줄 한 줄이면 된다.
2. **Core 쪽은 패키지 없이 끝까지 만들고 확인할 수 있다.** 허용 범위, 묶음, 화면 글자, 두 순서, 복귀는 Core의 연구용 폴더에 두고 시뮬레이터와 글자까지 맞춘다. LLM 대신 가짜 답으로 하네스와 결정 내보내기에서 확인한다.
3. **Unity 쪽은 새 폴더 하나다.** LLM for Unity 패키지를 참조하는 어셈블리를 따로 두고, 패키지가 없으면 컴파일에서 빠지게 한다. 패키지가 없거나 모델이 없거나 답이 늦으면 룰의 선택으로 간다.
4. **패키지 설치는 사용자가 한다**(`Packages/manifest.json`이 바뀐다). 그 뒤의 컴파일 확인과 고침은 이 세션이 하고, 에디터 재생은 사용자가 한다.
5. **잰 AI와 넣는 AI가 같은지는 둘로 확인한다:** 같은 판에서 화면이 글자까지 같은가, 같은 화면에서 게임의 답이 시뮬레이터가 저장한 답과 같은가.
6. **멈추는 곳은 셋이다:** Core 쪽 확인 뒤, 사용자의 패키지 설치 앞, 에디터 재생 확인 뒤.

## 1 출발점

**게임 쪽에 있는 것**(코드를 읽어 확인, 2026-12-09)

| 것 | 어디 | 쓰임 |
|---|---|---|
| 새 룰의 고르는 자리 | `Assets/ResearchEnemyPlanner/Tac/EnemyTactical.cs`의 `EnemyTactical.Choose` · `TacChoice`(판, 유닛, 조건을 지난 후보, 룰의 선택) | 여기에 고르는 층을 건다. 지금은 답을 바로 돌려주는 함수만 받는다(기다림 없음) |
| 기다림 표시 | `EnemyDecisionSession.IsWaiting`. 턴 계획 AI의 단계가 `waiting => _waiting = waiting`으로 켠다 | 켜져 있으면 전투 진행 쪽(`CombatAdvanceService`)이 프레임마다 세션을 한 번만 부르고 그 프레임을 넘긴다. 게임은 멈추지 않는다 |
| 세션의 수명 | 결정 하나(이동 · 공격 · 진영 종료)마다 세션을 새로 만든다. 턴 안의 상태는 `EnemyDecisionSideCache.TacTurn`에 둔다 | 이동 뒤의 공격은 이어 둔 것을 내므로 다시 묻지 않는다 |
| 후보가 들고 있는 사실 | `TacOption`: 맞히는 대상 · 피해 · 쓰러짐, 닿는 상대 수, 잃는 몫, 잡힐 수 있나, 함께 덮임, 다음 턴에 칠 수 있나, 걸음, 점수 | 화면의 재료가 모두 있다 |
| 유닛 이름 | 유닛 정의의 키(예: `Unit_Akimbo`). 시뮬레이터의 유닛 이름과 같은 글자다 | 화면의 머리 |
| Unity 쪽 연구 코드 | `Assets/ResearchEnemyPlanner/Runtime/`(어셈블리 `ProjectL.Research.Runtime`). 게임 어셈블리를 참조하지 않고 리플렉션으로 잇는다 | 같은 방식으로 새 폴더를 둔다 |
| 확인 도구 | 하네스(`core_port/harness`), 결정 내보내기(`core_port/decision_dump`), 견줌(`tools/core_compare.py`) | Core 쪽 확인 |
| LlamaLib을 부르는 코드 | `core_port/llm_probe/Program.cs`(LLM 단계 세션의 커밋 전 파일). 시뮬레이터가 측정에 쓴 실행기다 | Unity 쪽이 같은 호출을 한다 |

**패키지에 대해 문서에서 읽은 것**(LLM for Unity README · 릴리스 · API 문서, LlamaLib의 C# 안내)

| 읽은 것 | 설계에 주는 것 |
|---|---|
| 최신판 3.0.3. 설치는 Package Manager의 git URL `https://github.com/undreamai/LLMUnity.git` 또는 Asset Store. Unity 6에서 시험했다고 적혀 있다 | 사용자가 에디터에서 설치한다 |
| 3.0.3이 쓰는 LlamaLib은 릴리스 글에는 2.0.5, 변경 기록에는 2.0.4로 적혀 있다(서로 다르다) | 측정은 2.0.5로 했다. 설치 뒤 실제 판을 확인한다 |
| 컴포넌트 `LLM`(모델 올리기)과 `LLMAgent`(대화). `LLM.llmService`가 LlamaLib의 `LLMService`를 내준다 | LlamaLib 객체에 닿을 수 있다 |
| 코드로 만들 수 있다: 게임 오브젝트를 꺼 둔 채 `AddComponent<LLM>()`, `model`, `numGPULayers`, `contextSize`를 정하고 켠다 | 씬과 프리팹을 고치지 않는다 |
| `LLMAgent.Chat(query, callback, completionCallback, addToHistory)`는 비동기다. `systemPrompt`, `SetGrammar(GBNF나 JSON 스키마)`, `temperature`, `seed`(0은 무작위), `numPredict`, `cachePrompt`(기본 켬)가 있다 | 측정 조건(온도 0 · 씨앗 42 · 200 토큰 · 캐시 끔 · 형식 강제)을 걸 수 있다 |
| 컴포넌트의 기본값에 `repeatPenalty 1.1` · `topK 40` · `topP 0.9`가 있다 | **확인 프로그램은 이 값들을 정하지 않았다.** 기본값이 다르면 같은 화면에 다른 답이 나올 수 있다(§3 FU7) |
| LlamaLib의 C# 쪽에는 동기 `Chat`과 `ChatAsync`가 있다(확인 프로그램이 쓰는 호출). 스레드 안전은 적혀 있지 않다 | 부르는 길의 선택지(Q-G2) |
| Windows에서 어느 GPU 방식(cuBLAS · tinyBLAS · Vulkan)을 쓰는지, 고르는 법은 적혀 있지 않다. LlamaLib은 "실행 때 알맞은 방식을 고른다"고만 한다 | 측정은 cuBLAS로 했다. 방식이 다르면 답이 다르다(LLM 단계에서 확인). 맞대 보기로 잰다 |
| 모델은 모델 관리자에 넣거나 StreamingAssets에 둔다. 빌드에 함께 들어간다 | 에디터 재생에서는 지금 모델 파일을 가리키는 길을 먼저 시도한다(Q-G5) |

## 2 무엇을 만드나 (한 장면으로)

적 턴에 새 룰이 유닛 하나를 매긴다 → 이기는 수가 없고 허용 범위(최고점 − 100‰) 안에 화면 묶음이 둘 이상이면 → Core가 화면 글자를 만들어 "물어 달라"고 내놓고 기다림 표시를 켠다 → Unity 쪽이 LLM에 묻고 답을 채운다(그동안 게임은 프레임을 넘긴다) → 뒤집은 순서로 한 번 더 → 두 답이 같으면 그 후보를, 다르거나 답이 없으면 룰의 선택을 둔다 → 이유 문장이 있으면 화면 구석에 한 줄 보인다.

## 3 설계

### FU1 적 AI 종류

- `EnemyDecisionModel`에 값 둘을 더한다: `TacticalLlmReckless = 5`, `TacticalLlmCautious = 6`. 기본값은 그대로(`Utility`)다.
- 바닥 룰은 기준 `Tactical`이다(시뮬레이터와 같다). 룰의 계수 성격(`TacticalReckless` · `TacticalCautious`)과 섞지 않는다.
- 연결 줄: `EnemyDecisionSettings.cs`(값 둘), 조정 에셋의 설명 글(`EnemyAiTuningDataSO.cs`), 결정 내보내기와 견줌 도구의 종류 목록. `hooks.patch`를 다시 만든다.

### FU2 Core 쪽 새 파일 (`Assets/ResearchEnemyPlanner/Tac/`, Unity를 참조하지 않는다)

| 파일 | 내용 | 시뮬레이터의 무엇 |
|---|---|---|
| `TacScreen.cs` | 화면 글자: 머리(유닛 · 플레이어 · 우리), 후보의 사실, 묶음, 정해진 순서와 뒤집은 순서, 묶음 상한 8, 답의 형식(JSON 스키마) 글자 | `sim/tac_llm.py`의 `build_view` · `screen_facts` · `View.render`, `answer_schema` |
| `TacPicker.cs` | 허용 범위, 이기는 수는 묻지 않음, 묶음 하나면 그것, 두 순서로 묻기, 채택 · 불일치 · 오류, 답 읽기, 같은 화면의 답 기억 | `TacPickerPolicy.choose` · `_pick` · `_ask`, `read_answer` |
| `TacOracle.cs` | 묻는 길의 자리. `public static`이고 문자열만 주고받는다: (지시문, 화면, 형식) → 표. 표에는 끝났는지 · 답 글자 · 오류 · 걸린 시간이 채워진다 | 실행기(`LlamaLibRunner.ask`) |
| `TacPrompts.cs` | 지시문 v2 둘의 글자(상수). `LLMTest/prompts/battle.tac.v2.*.txt`에서 만들고, 하네스가 SHA256이 [RB-e 문서](2026-12-08-tac-llm-layer-design.md) §10.6에 고정한 값과 같은지 본다 | `PROMPT_FILES` |

- **화면은 시뮬레이터와 글자까지 같아야 한다.** 키의 순서, 빈칸 없음, `true/false/null`, 정수 나눗셈(`lost × maxHp // 1000`)까지 맞춘다. 기준은 `sim/tac_llm.py`다.
- `TacOracle`을 `public`으로 두는 까닭: Unity 쪽 어셈블리가 Core의 `internal` 타입을 볼 수 없다. 자리 하나만 공개하고 나머지는 지금처럼 `internal`이다.

### FU3 세션 안의 흐름과 기다림

- 지금 `TacSession.Decide`는 한 번에 끝난다. 이것을 "후보와 룰의 선택까지" → "고르는 층(기다릴 수 있다)" → "기록"으로 나눈다. 고르는 층이 기다리는 동안 세션의 단계는 기다림 표시를 켠 채 프레임마다 한 번씩 표를 본다.
- 연결 줄: `EnemyTactical.Steps`에 인자 `Action<bool> waiting`을 더하고, `EnemyDecisionSession`이 `waiting => _waiting = waiting`을 넘긴다(턴 계획 AI와 같은 줄). `CombatAdvanceService`는 고치지 않는다.
- 요청은 한 번에 하나다. 정해진 순서의 답을 받은 뒤 뒤집은 순서를 보낸다.
- **시간 제한:** 요청 하나에 20초(첫 요청은 모델을 올리는 시간까지 120초). 넘으면 룰의 선택을 두고 센다. 오류나 시간 초과가 세 번 이어지면 그 전투에서는 더 묻지 않고 콘솔에 한 줄 남긴다.
- **같은 화면은 한 번만 묻는다.** (지시문, 화면, 형식)의 글자로 답을 기억한다(전투 동안, 메모리). 세션이 같은 판에서 다시 만들어져도 답을 다시 쓴다.
- 이동 뒤에 이어 두는 공격과 이기는 수는 묻지 않는다(룰 그대로).

### FU4 복귀

| 일 | 놓는 수 | 기록 |
|---|---|---|
| 묻는 길이 비어 있다(패키지 없음, 꺼 둠, 하네스 · 내보내기) | 룰의 선택 | `how: rule`, 고르는 층의 `skip: no_oracle` |
| 못 읽은 답, 응답 없음, 시간 초과 | 룰의 선택 | `error`와 종류 |
| 두 순서의 답이 다르다 | 룰의 선택 | `disagree` |
| 고르는 층이 예외를 낸다 | 룰의 선택(새 룰의 결정은 그대로 살린다) | `error: exception` |
| 새 룰 자체가 실패한다 | 지금 게임 AI(지금과 같다) | `fallback` |

- **묻는 길이 비어 있을 때의 결정은 `Tactical`과 한 수도 다르지 않아야 한다**(확인 U1).

### FU5 Unity 쪽 새 폴더 `Assets/ResearchEnemyLlm/`

| 파일 | 내용 |
|---|---|
| `ProjectL.Research.Llm.asmdef` | 패키지의 어셈블리와 Core 어셈블리(공개 자리만)를 참조한다. **패키지가 있을 때만 컴파일된다**(versionDefines로 기호를 만들고 defineConstraints로 건다). 패키지가 없는 저장소도 그대로 컴파일된다 |
| `ResearchLlmHost.cs` | 게임이 시작할 때 묻는 길(`TacOracle.Ask`)을 채운다. 첫 요청 때 모델을 올린다. 요청을 하나씩 LLM에 보내고 표를 채운다. 씬 · 프리팹을 고치지 않고 실행 때 숨은 게임 오브젝트 하나를 만든다 |
| `ResearchLlmOverlay.cs` | 연구용 겹쳐 그리기(IMGUI): LLM의 상태(올리는 중 · 묻는 중 · 답 n초)와 최근 이유 문장 몇 줄. 게임의 View는 고치지 않는다(Q-C2) |
| `ResearchLlmLog.cs` | 요청과 답을 파일에 남긴다(지시문 SHA256, 화면, 형식, 답, 걸린 시간). 시뮬레이터의 저장한 답과 맞대 보는 데 쓴다 |

- 끄고 켜기: 적 AI 종류가 LLM 둘 가운데 하나일 때만 요청이 온다. 실행 인자 `-researchLlm off`로 묻는 길을 비울 수 있다(복귀 확인 U6).
- IL2CPP 빌드에서 깎이지 않게 `link.xml`에 필요한 형을 적는다(빌드 확인은 시간이 남을 때).

### FU6 LLM을 부르는 길 (Q-G2)

| 길 | 방법 | 좋은 점 | 걸리는 점 |
|---|---|---|---|
| **가(권장)** LlamaLib 객체를 직접 | 패키지가 들고 온 LlamaLib의 `LLMService` · `LLMAgent`로 확인 프로그램과 같은 호출을 한다: 에이전트에 설정(JSON)과 형식을 걸고 `ChatAsync(화면, 기록 안 함, 답 JSON)` | 측정에 쓴 호출과 같다. 기본값 차이(FU7)가 없다 | 패키지가 그 형을 밖에서 쓸 수 있게 내놓는지는 설치해 봐야 안다 |
| 나 | 컴포넌트 `LLM` + `LLMAgent.Chat` | 문서에 적힌 길이다 | 컴포넌트의 기본 샘플링 값을 측정과 같게 하나하나 맞춰야 한다 |

- 가가 안 되면 나로 간다. 어느 쪽이든 U5(같은 화면의 답이 같은가)로 잰다.

### FU7 측정 조건 맞추기

- 걸 값: `temperature 0`, `seed 42`, `n_predict 200`, `cache_prompt false`, 형식은 화면마다의 JSON 스키마, 대화 기록 없음, 지시문은 에이전트의 시스템 글.
- **나의 길을 쓰게 되면** 컴포넌트 기본값(`repeatPenalty` 등)을 확인 프로그램이 실제로 쓴 값과 같게 한다. 그 값은 확인 프로그램의 `one` 모드가 찍는 "적용된 설정"에서 읽는다.
- GPU 방식과 LlamaLib 판이 측정(cuBLAS, 2.0.5)과 같은지 설치 뒤 확인해 적는다. 다르면 U5의 값과 함께 보고한다.

### FU8 이유 문장 (중점 문서 Q-C1 · Q-C2에 달렸다)

- 정해진 순서의 요청에만 형식에 `reason`(한국어 한 문장, 80자까지)을 더한다. 뒤집은 순서는 점수와 선택만 받는다.
- 형식의 순서가 점수 → 선택 → 이유라서 선택은 이유를 받기 전과 같아야 한다. **같은지는 시뮬레이터에서 먼저 잰다**(중점 문서 B8).
- 채택된 결정의 이유만 겹쳐 그리기에 보인다. 룰로 돌아간 결정은 "룰의 선택"이라고만 적는다.

### FU9 기록과 내보내기

- 새 룰의 결정 기록(`tac`)에 고르는 층의 칸을 더한다: 범위 안 후보 수, 묶음 수와 잘린 수, 룰의 묶음, 고른 묶음, 어떻게(`single` · `adopted` · `disagree` · `error` · `skip`), 요청 시간, 이유. 지금 있는 칸은 그대로 둔다.
- 결정 내보내기에 화면 글자(정해진 순서)를 싣는 스위치를 둔다. 견줌 도구가 내보낸 판을 시뮬레이터에 넣어 만든 화면과 글자를 견준다.
- 내보내기와 하네스에서는 **가짜 묻는 길**을 쓸 수 있게 한다(화면의 사실만으로 답하는 함수 둘: 덜 맞는 쪽, 앞서는 쪽). 시뮬레이터의 시험이 쓰는 가짜와 같은 규칙이다.

### FU10 지연

- 시뮬레이터에서 요청 하나는 1.5~2.3초였다. 두 순서면 유닛 하나에 3~5초다. 판당 물을 결정이 16개쯤(적 턴 하나에 평균 둘쯤)이라 적 턴 하나에 6~10초, 유닛 넷을 묻는 턴은 12~20초로 어림한다.
- 게임에서 잴 것: 요청 하나의 시간, 유닛 하나를 정하는 데 든 시간, 적 턴 하나의 LLM 시간, 모델을 올린 시간, 기다리는 동안의 프레임 시간.
- 한 순서로 물으면 절반이 되지만 잰 설정이 아니다(Q-G1).

## 4 어디를 고치나

| 대상 | 하는 일 | 규칙 |
|---|---|---|
| `Assets/ResearchEnemyPlanner/Tac/`(새 파일 넷, `EnemyTactical.cs` · `TacTurn.cs` · `TacValues.cs` 고침) | 고르는 층, 화면, 묻는 자리, 지시문, 세션의 기다림 | 연구용 폴더. 고친다 |
| `Assets/ResearchEnemyLlm/`(새 폴더) | Unity 쪽 연결 | 새 연구용 폴더. **만들어도 되는지 여쭌다(Q-G4)** |
| `EnemyDecisionSettings.cs`, `EnemyAiTuningDataSO.cs`, `EnemyDecisionSession.cs` | 연결 줄(종류 값 둘, 설명 글, 기다림 표시 한 줄) | 연결 줄. `hooks.patch`를 다시 만든다 |
| `Assets/ResearchEnemyPlanner/CoreDecisionDump/`, `LLMTest/core_port/decision_dump/run_dump.ps1`, `LLMTest/core_port/harness/`, `LLMTest/tools/core_*.py`, `LLMTest/tests/` | 확인 도구 | 고친다 |
| `Packages/manifest.json`, `packages-lock.json` | 패키지 설치 | **사용자가 에디터에서 한다** |
| 게임 전체가 쓰는 규칙 함수, View, 씬, DB 에셋 | — | 고치지 않는다 |
| LLM 단계 세션의 파일(`core_port/llm_probe/`, `config/llm_runner.json`) | 읽기와 실행만 | 고치지 않는다 |

## 5 확인 — 선은 돌리기 전에 적는다

| # | 확인 | 방법 | 선 | 누가 |
|---|---|---|---|---|
| U0 | 컴파일 | 하네스 빌드, Unity 배치 컴파일 | 오류 0 | 이 세션 |
| U1 | 묻는 길이 비면 룰과 같다 | 결정 내보내기를 `TacticalLlmReckless`(묻는 길 없음)로 돌려 `Tactical`의 저장 기록과 견준다 | 결정 줄이 모두 같다 | 이 세션 |
| U2 | 화면이 글자까지 같다 | 내보낸 판을 시뮬레이터에 넣어 만든 화면과 견준다. 기믹이 낀 줄과 하붑 줄은 지금처럼 주 묶음 밖이다 | 주 묶음에서 98% 이상(기대는 100%) | 이 세션 |
| U3 | 흐름이 같다 | 같은 가짜 묻는 길로 게임 Core와 시뮬레이터가 같은 수를 두는가(채택 · 불일치 · 오류를 모두 지나게) | 주 묶음에서 결정이 98% 이상 같다 | 이 세션 |
| U4 | 게임에서 끝까지 | 에디터 재생, LLM 종류로 스테이지 하나 | 끝까지 간다. 못 읽은 답과 시간 초과를 센다 | **사용자** |
| U5 | 같은 화면에 같은 답 | 게임이 남긴 요청 기록의 화면을 시뮬레이터의 저장한 답과 견준다(없으면 확인 프로그램에 묻는다) | 보고(선택이 같은 비율). 90% 아래면 까닭을 찾는다 | 이 세션 |
| U6 | LLM 없이 복귀 | `-researchLlm off`로, 그리고 모델 파일 경로를 틀리게 해서 재생 | 끝까지 간다 | **사용자** |
| U7 | 지연 | U4의 기록에서 요청 · 유닛 · 적 턴의 시간 | 보고 | 이 세션 |

- 결정 내보내기는 Unity 에디터를 닫아야 돈다. 돌리기 전에 알린다.
- 확인하지 못한 것은 보고에 적는다(빌드, 다른 PC).

## 6 Phase와 Task

| Phase | Task | 끝나면 |
|---|---|---|
| **RB-f2.1** Core 쪽(패키지 없이) | 화면(`TacScreen`) → 고르는 층과 기다림(`TacPicker`, 세션 나누기, 연결 줄) → 종류 값 둘 → 지시문 상수 → 하네스 · 내보내기의 가짜 묻는 길 → 견줌 도구(화면 글자) → U0 · U1 · U2 · U3 | 멈추고 보고 |
| **RB-f2.2** Unity 쪽 코드 | 새 폴더와 어셈블리(패키지가 없으면 빠진다) → 묻는 길 · 겹쳐 그리기 · 기록. 패키지가 없는 상태로 저장소가 컴파일되는 것까지 확인 | **멈춤: 사용자가 패키지를 설치한다** |
| **RB-f2.3** 붙이기와 재생 | 패키지 안의 형을 읽어 부르는 길을 정한다(FU6) → 배치 컴파일과 고침 → 에디터에서 요청 하나 확인 → **사용자 에디터 재생**(U4 · U6) → U5 · U7 → 문서 | 판정 보고 |

- 날짜 어림(해 본 값이 아니다): f2.1은 12-09~10, f2.2는 12-10, 사용자 설치와 f2.3은 12-11~12. 그 뒤 이유 측정과 RB-g(12-12~14), 발표 준비(12-15~17).
- 밀리면 이유의 겹쳐 그리기(FU8)와 빌드 확인부터 줄인다. 에디터 재생(U4)은 줄이지 않는다.

## 7 위험

1. **패키지의 안쪽을 설치 전에는 볼 수 없다.** 부르는 길(FU6), 모델 파일을 가리키는 법, GPU 방식이 설치 뒤에야 정해진다. f2.3에서 한두 번 되풀이가 필요할 수 있다.
2. **게임의 답이 측정한 답과 다를 수 있다.** 판 · 방식 · 기본값이 다르면 그렇다. U5가 잰다. 다르면 "넣은 AI는 잰 AI와 n% 같다"로 적는다.
3. **지연.** 적 턴 하나에 10초를 넘을 수 있다. 재서 보고하고, 줄이는 길(한 순서, 답 기억)은 따로 정한다.
4. **GPU를 게임 화면과 나눠 쓴다.** 에디터가 GPU 메모리를 쓰는 만큼 모델이 덜 올라가거나 느려질 수 있다.
5. **기믹이 있는 스테이지에서는 화면 맞대 보기를 할 수 없다.** 게임 Core는 기믹을 점수에 넣고 시뮬레이터는 넣지 않는다. 그 줄은 지금처럼 주 묶음 밖이다.
6. **Unity 에디터 재생과 패키지 설치는 사용자 시간에 달렸다.**

## 8 결정 받을 것

| # | 질문 | 선택지 | 권장 |
|---|---|---|---|
| Q-G1 | 게임에서도 두 순서로 묻나 | **가** 두 순서(잰 설정 그대로. 유닛 하나에 3~5초) / **나** 한 순서(절반. 잰 설정이 아니고 자리 쏠림이 그대로 수가 된다) | **가.** 잰 AI를 넣는 것이 목표다. 지연은 재서 보고한다 |
| Q-G2 | LLM을 부르는 길 | **가** LlamaLib 객체를 직접(확인 프로그램과 같은 호출) / **나** 패키지의 컴포넌트 | **가를 먼저, 안 되면 나** |
| Q-G3 | 종류를 어떻게 켜나 | **가** 조정 에셋의 Decision Model에 값 둘을 더한다(지금 새 룰을 켜는 방식) / **나** 실행 인자나 에디터 메뉴 | **가** |
| Q-G4 | Unity 쪽 새 폴더 `Assets/ResearchEnemyLlm/`을 만들어도 되나 | **가** 만든다 / **나** 지금 연구용 폴더 `Assets/ResearchEnemyPlanner/` 아래에 둔다 | **가.** 패키지를 참조하는 코드를 한 폴더에 가둔다. 고칠 수 있는 범위의 표에 없는 새 폴더라 여쭌다 |
| Q-G5 | 에디터 재생에서 모델 파일을 어떻게 가리키나 | **가** 지금 측정에 쓴 파일(Ollama가 받아 둔 것)을 경로로 가리킨다. 안 되면 여쭌다 / **나** 처음부터 프로젝트 밖 폴더에 `.gguf` 이름으로 복사한다(2.7GB) | **가** |

## 9 실행 기록

### 9.1 결정 (2026-12-09)

- 사용자: "권장대로 시작". Q-G1 = 가(두 순서), Q-G2 = 가를 먼저 · 안 되면 나, Q-G3 = 가(Decision Model에 값 둘), Q-G4 = 가(새 폴더 `Assets/ResearchEnemyLlm/`), Q-G5 = 가(측정에 쓴 모델 파일을 경로로).
- [중점 문서](2026-12-09-rule-vs-llm-focus-and-criteria.md)의 Q-C1~Q-C3에는 아직 답을 받지 않았다. Core 쪽 작업은 그 결정과 무관하게 한다.

### 9.2 RB-f2.1 Core 쪽 (2026-12-09)

**상태: 코드와 확인 도구를 만들었고, Unity 밖에서 볼 수 있는 것은 모두 통과했다. 결정 내보내기로 보는 U1~U3은 돌리지 않았다**(Unity 배치 실행이라 에디터를 닫아야 하고 다른 측정과 CPU가 겹친다. 돌릴 명령은 이 절의 끝). 커밋하지 않았다. 문서 머리의 상태 줄은 이 절이 고치지 않았다.

> 같은 날 뒤에 U1~U3을 돌렸다. 처음에는 **U1만 넘고 U2 · U3은 넘지 못했다**(§9.3: 화면의 유닛 이름 하나). 이름을 맞추고 다시 내보낸 뒤에는 **모두 넘었다**(§9.4).

**만든 것과 고친 것**

| 곳 | 내용 |
|---|---|
| `Assets/ResearchEnemyPlanner/Tac/` 새 파일 여섯(`.meta` 포함), 1,267줄 | `TacScreen.cs` 254(화면 글자, 답의 형식) · `TacPicker.cs` 393(고르는 층) · `TacOracle.cs` 108(묻는 길의 자리와 표. **이 폴더에서 공개인 형은 이 둘뿐이다**) · `TacPrompts.cs` 88(지시문 v2 둘의 상수) · `TacFakeOracle.cs` 132(가짜 묻는 길) · `TacJsonReader.cs` 292(작은 JSON 읽기) |
| `Tac/EnemyTactical.cs` (+138 −23) | `Handles`에 LLM 종류 둘. `Steps`에 인자 `Action<bool> waiting`. 유닛 하나의 결정 `Decide`를 셋으로 나눔: `Weigh`(후보와 룰의 선택) → `Layer`(고르는 층. 기다릴 수 있다) → `Settle`(기록). 결정 기록에 `llm` · `picks` |
| `Tac/TacTurn.cs` (+26 −1) | 전투별 기억에 "오류가 이어진 수"와 그 읽기 · 세기. 새 전투와 `Forget`에서 기억해 둔 LLM의 답을 비움 |
| `Tac/TacBoard.cs` (+3) | 구조물 찾기 `FindStructure`(화면이 맞는 구조물의 체력을 읽는다) |
| 연결 줄 세 파일 | `EnemyDecisionSettings.cs`(열거형 값 `TacticalLlmReckless = 5` · `TacticalLlmCautious = 6`, +5 −1) · `EnemyDecisionSession.cs`(새 룰의 갈래에 `waiting => _waiting = waiting` 인자 하나와 설명 글, +3 −2) · `EnemyAiTuningDataSO.cs`(인스펙터 설명 글에 새 값 둘, +5 −1) |
| `CoreDecisionDump/EnemyStageBehaviorCorpus.DecisionDump.cs` (+22 −1) | 종류 목록에 둘. 환경 변수 `RESEARCH_DUMP_TAC_ORACLE`(가짜 묻는 길) · `RESEARCH_DUMP_TAC_SCREEN`(화면 싣기), `meta.json`의 `tacOracle` · `tacScreen`. 내보내기가 끝나면 묻는 길과 스위치를 되돌린다 |
| `core_port/decision_dump/run_dump.ps1` | `-Model`에 둘, `-TacOracle none\|safest\|boldest\|first\|garbage\|mixed`, `-TacScreen 0\|1` |
| `core_port/harness/Harness/Program.cs` (+367) | 모드 `tacllm`. 기존 모드는 그대로 |
| `core_port/harness/tac_llm_cases.json`(새 파일) | 하네스가 Core의 글자를 견주는 기대값(답의 형식 8, 답 읽기 43, 가짜 답 60). 시뮬레이터의 함수가 만든다 |
| `tools/core_tac_compare.py` (+201 −3) | 종류 둘, 가짜 묻는 길(같은 규칙 · 같은 글자), 고르는 층의 견줌 `compare_llm_decision`, 요약의 U2 · U3 절, `screen_diffs.jsonl` |
| `tools/core_tac_harness.py`(새 파일, 191줄) | 하네스 기록(`tac` · `tacllm`)을 줄마다 시뮬레이터와 맞대 본다. 12-08에 저장소 밖 임시 스크립트로 하던 것을 도구로 옮기고 고르는 층과 화면을 더했다 |
| `tests/test_core_tac_llm.py`(새 파일, 19건) | 지시문 상수 = 파일 = 고정한 SHA256, 기대값 파일 = 시뮬레이터의 값, 가짜 묻는 길의 규칙, 시뮬레이터가 스스로 남긴 줄을 견줌 도구에 넣으면 모두 같다고 나오는가, 종류 값 둘이 연결 줄과 도구에 모두 있는가 |
| `core_port/hooks.patch` · `core_port/README.md` | 바뀐 세 파일의 조각만 다시 만들었다(아래). README §1 · §2 · §4 |

- 고치지 않은 것: `LLMTest/sim/`, `LLMTest/prompts/`, 인계 문서, 게임 전체가 쓰는 규칙 함수, `CombatAdvanceService.cs`, `TacValues.cs` · `TacContext.cs` · `TacOption.cs` · `TacReach.cs` · `TacHazards.cs`, 계획 AI의 파일, 에셋 · 씬, LLM 단계 세션의 파일. Unity 쪽 폴더(`Assets/ResearchEnemyLlm/`)는 만들지 않았다.
- `hooks.patch`: 세 파일의 조각을 `git diff 20649fe65 -- <파일>`로 다시 만들어 끼웠다. 조정 에셋의 조각은 그대로 두었다(작업 폴더의 에셋에는 사용자가 에디터에서 바꾼 커밋 전 값이 있어, 그 조각의 `git apply -R --check`는 이 작업 전부터 통과하지 않는다). 조정 에셋을 뺀 나머지는 `git apply -R --check` 통과, 패치 전체는 기준 판 `20649fe65`를 읽은 임시 인덱스에서 `git apply --cached --check` 통과.

**결정 하나가 지나는 길(LLM 종류)**

1. `Weigh`: 지금까지와 같다. 후보를 매기고 룰의 선택을 정한다. 남겨 둔 공격을 잇는 결정은 여기서 끝난다(고르는 층을 지나지 않는다).
2. `Layer`: 이기는 수면 묻지 않는다 → 허용 범위(최고점 − 100‰) 안의 후보로 화면을 만든다 → 묶음이 하나면 그것 → 묻는 길이 비었으면 룰의 선택 → 이 전투에서 오류가 세 번 이어졌으면 룰의 선택 → 정해진 순서로 묻고, 답을 읽을 수 있으면 뒤집은 순서로 묻는다 → 두 답이 같으면 그 묶음에서 룰의 순서가 가장 앞인 후보, 다르면 룰의 선택. 답을 기다리는 동안만 세션의 기다림 표시를 켠다. 답이 바로 오면 한 번도 멈추지 않는다.
3. `Settle`: 고른 후보가 룰의 선택과 다르면 기록의 `how`가 `picked`다(지금까지와 같은 뜻).

- 같은 (지시문, 화면, 형식)은 전투 동안 한 번만 묻는다(읽을 수 있었던 답만 기억한다. 시뮬레이터의 저장한 답과 같은 규칙). 같은 판에서 세션이 다시 만들어지면 걸려 있던 요청을 이어 본다.
- 시간 제한은 Core가 표를 받은 때부터 잰다: 요청 하나 20초, 답을 한 번도 받지 못한 동안은 120초(`TacOracle.TimeoutMilliseconds` · `FirstTimeoutMilliseconds`로 바꿀 수 있다).
- 결정 기록: LLM 종류에서만 `llm`(성격)과 `picks`가 붙는다. `picks`는 그 세션에서 고르는 층을 지난 결정마다 한 줄이다(가만히 있기로 한 유닛의 것도 들어 있다): `unit` · `listed` · `groups` · `cut` · `rule` · `picked` · `how` · `skip` · `error` · `detail` · `ms` · `requests` · `cached` · `reason`, 스위치가 켜졌으면 `screen`. LLM이 아닌 종류의 기록은 글자까지 전과 같다.

**설계와 견줘 달라진 것 · 더한 것**(설계 §3은 고치지 않았다. 어긋난 결정은 없고, 설계가 정하지 않은 자리를 채운 것이다)

| # | 것 | 까닭 |
|---|---|---|
| 1 | 오류가 세 번 이어지면 **그 전투에서** 그만 묻는다(§3 FU3 그대로). 이 Phase를 맡긴 글에는 "그 턴에는"으로 적혀 있었다 | 두 글이 달라서 원본인 설계 문서를 따랐다. 답이 없는 LLM을 적 턴마다 다시 60초씩 기다리지 않는다. 턴 단위로 바꾸려면 수를 두는 곳을 `TacBattles`에서 `TacTurn`으로 옮기면 된다 |
| 2 | 새 파일이 넷이 아니라 여섯이다(`TacFakeOracle.cs` · `TacJsonReader.cs`). `TacValues.cs`는 고치지 않았고 `TacBoard.cs`에 세 줄을 더했다(§4의 표와 다르다) | 가짜 묻는 길은 할 일에 있었다. Core는 JSON 라이브러리를 쓰지 않아 답 읽기에 작은 읽기가 필요하다. 성격은 `TacPersona.Of`가 이미 기준 줄을 돌려준다 |
| 3 | 고르는 층의 칸을 결정 하나의 칸이 아니라 `picks` 목록으로 적는다 | 세션 하나가 여러 유닛을 매긴다(가만히 있기로 한 유닛들 뒤에 수를 두는 유닛). 진영 종료로 끝난 세션에서 물은 것도 남아야 화면과 흐름을 모두 견줄 수 있다 |
| 4 | `skip`의 값에 `win`(이기는 수라 묻지 않음)이 있다 | 시뮬레이터가 따로 세는 것(`win`)이다. `how`의 값 다섯은 설계 그대로다 |
| 5 | 알림 자리 `TacOracle.Notice`(문자열 하나) | 설계의 "콘솔에 한 줄"을 Core가 할 수 없다(Unity를 참조하지 않는다). 받는 쪽이 적는다 |
| 6 | LLM 종류는 답을 바로 주는 자리 `EnemyTactical.Choose`를 지나지 않는다 | 그 자리는 기다릴 수 없다. LLM이 아닌 종류는 지금까지처럼 그 자리를 지난다 |
| 7 | 가짜 묻는 길에 `refuse`(요청 오류) · `silent`(답 없음) · `mixed`(화면마다 넷을 섞음)를 더했다 | 판 하나에서 채택 · 불일치 · 오류를 모두 지나게 하고, 오류와 시간 초과의 길을 하네스에서 보려고 |
| 8 | 이유 문장은 채택된 결정의 기록에만 싣는다. 스위치 `TacOracle.WantReason`(기본 끔) | FU8 그대로. 켜고 돌린 확인은 하지 않았다(가짜 답의 글자와 형식 글자만 봤다) |

**확인한 것**(모두 Unity 밖. 하네스는 판 14종 × 씨앗 1 · 7 × 적 턴 3)

| 확인 | 결과 |
|---|---|
| U0 하네스 빌드 | 오류 0(평소 조건, 개발 조건 `-p:ResearchDevelopment=true` 둘 다) |
| LLM이 아닌 종류가 그대로인가 | `tac` 모드의 결정 기록 2,151줄(종류 `Tactical` · `TacticalReckless` · `TacticalCautious`)이 고치기 전과 **바이트까지 같다**(SHA256 `3cc403b5…0fcd8`). 행동 목록 · 거절 · 넘김 · 벽 견줌 · 준비 취소 흉내의 줄 85개도 같고 문제 0 |
| 글자 | 지시문 상수 둘 = 지시문 파일 = 고정한 SHA256. 답의 형식 글자 8개, 답 읽기의 판정 43개(통과 · parse · scores · choice), 가짜 묻는 길의 답 60개가 시뮬레이터가 낸 기대값과 같다 |
| 묻는 길이 비면 `Tactical`과 같다(U1의 하네스 판) | 56실행(판 14 × 씨앗 2 × LLM 종류 2) 모두 행동이 `Tactical`과 같고 묻는 수 0 |
| 가짜 묻는 길로 끝까지 | 252실행(가짜 아홉 가지) 문제 0: 거절 0, 지금 AI로 넘김 0, 예외 0. 지나간 길: 채택 2,276 · 불일치 598 · 묶음 하나 667 · 못 읽은 답 226 · 요청 오류 84 · **시간 초과 84** · 오류가 이어져 그만 묻기 1,200 · 이기는 수 122 · 묻는 길 없음 920. 묶음 상한 8을 넘어 잘린 결정 444, 그만 묻기 알림 88번 |
| 기다림 | 늦게 답하는 가짜와 답이 없는 가짜에서 기다림 표시가 켜진 걸음 2,045번. 결정이 끝난 뒤 표시가 켜져 있은 적 0 |
| 같은 화면은 한 번만 묻는다 | 같은 판에서 세션을 두 번 여는 56실행: 행동과 묻는 수가 한 번만 연 실행과 같고, 다시 연 세션이 새로 물은 수 0 |
| 기다리던 세션을 버리고 다시 연다 | 28실행: 버리면 기다림 표시가 꺼지고, 다시 연 세션은 걸려 있던 요청을 이어 봐서 행동과 묻는 수가 같다 |
| 시뮬레이터와 맞대 보기(U2 · U3의 하네스 판), 시뮬레이터에 같은 규칙이 있는 판 9종(N5 · N6 · N8 · W8 · U8 · G16 · MIX · TER · STL) | 198묶음 모두 같다: **결정 4,946/4,946**, 고른 후보의 항과 사실 4,946/4,946, 턴 상태 4,748/4,748, 고르는 층의 줄 4,946/4,946, **화면 글자 3,794/3,794** |
| 같은 맞대 보기, 기차 판 R8 · X8 | Core의 기믹 읽기를 켠 채로는 갈린다(결정 1,281/1,334). **끄면(`RESEARCH_TAC_HAZARD=0`) 44묶음 모두 같다**: 결정 1,296/1,296, 화면 907/907. 시뮬레이터는 기차를 읽지 않는다(12-08과 같은 까닭) |
| 같은 맞대 보기, A8(관통) · T8(도발) · H8(하붑 · 지뢰) | 갈린다: 결정 648/686 · 464/756 · 548/620. 시뮬레이터에 없는 규칙이고 12-08에도 갈린 판이다. **LLM이 아닌 세 종류도 같은 다섯 판에서만 갈린다**(나머지 9판 1,260/1,260) |
| 견줌 도구의 옛 출력 | 고친 `core_tac_compare.py`로 12-08의 `20261208_tac_base_gh` · `20261208_tac_reckless_gh`를 다시 견주면 요약 · 불일치 · 턴 상태 파일이 바이트까지 같다 |
| 내보내기 시험 파일의 컴파일 | 하네스 빌드에 들지 않는 파일이라 따로 봤다: 시험 어셈블리 `ProjectL.Tests.CoreIntegration`의 소스 176개를 Unity가 만들어 둔 어셈블리(Core 셋은 방금 빌드한 것)에 대고 형 검사, **오류 0**. Unity의 컴파일은 아니다 |
| 견줌 도구의 LLM 갈래가 도는가 | 12-08의 `Tactical` 폴더에 시뮬레이터가 만든 `picks`를 붙인 흉내 폴더로 `core_compare.py tac`을 돌려 끝까지 돌고 표가 나오는 것을 봤다(화면 457/457, 고르는 층의 다른 줄 0). **두 쪽이 모두 시뮬레이터라 U2 · U3의 확인이 아니다** |
| 전체 시험 | `python -m unittest discover -s LLMTest/tests` 646건 통과(건너뜀 1). 새 시험 19건이 들어 있다 |

- 출력은 `LLMTest/results/core_port/20261209_f21_tacllm/`에 있다(무엇이 무엇인지는 그 폴더의 `summary.md`). 기록 파일(JSONL)은 크기 때문에 두지 않았다. 같은 명령으로 다시 만들 수 있다.
- `tacllm`을 두 번 돌린 기록 8,342줄은 시간 초과로 끝난 요청의 `ms` 칸(Core가 잰 기다린 시간) 73줄만 다르고 나머지는 글자까지 같다.
- 하네스 판에는 플레이어 구조물을 치는 후보가 없어서 화면의 구조물 이름(`PS1` · `HQ1`) 길은 지나가지 않았다.
- CPU: 코어 10개 · 낮은 우선순위로 묶고 10초마다 적었다. **90%를 넘은 표본이 둘 있다.** 하나는 부모 세션의 측정(시뮬레이터 6개 프로세스)과 이 세션의 하네스 실행 · 견줌이 겹친 때 부모 세션이 본 90.3%다(13시 40~50분대). 또 하나는 이 세션의 기록에 남은 14:08:40의 90.6%다(흉내 폴더를 만드는 파이썬 하나가 부모 세션의 측정과 겹쳤다). 이 세션의 다른 표본의 최대는 86.6%다. 그 뒤로는 무거운 실행을 띄우기 전에 PC 전체 CPU가 50% 아래인지 본다(마지막 기차 판 실행 전 22%).

**확인하지 못한 것**

1. **U1 · U2 · U3(결정 내보내기)**: 운영 스테이지 15판에서 묻는 길이 비면 `Tactical`의 12-08 기록과 같은가, 화면이 시뮬레이터와 글자까지 같은가, 같은 가짜 묻는 길로 같은 수를 두는가. 코드와 도구는 있다.
2. **Unity의 컴파일과 재생.** Unity 어셈블리 `ProjectL.Systems`에 든 `EnemyAiTuningDataSO.cs`는 형 검사도 하지 않았다(고친 것은 설명 글의 문자열 넉 줄이다).
3. 진짜 LLM, 게임의 프레임에서의 기다림, 지연(U4~U7. 뒤 Phase).
4. 이유 문장 스위치를 켠 실행.
5. 턴 계획 AI를 게임 밖 계획 프로그램 · 네이티브 DLL에 맡기는 길: Core에 형이 늘어 소스 지문이 달라졌다. 그 길을 쓰려면 프로그램과 DLL을 다시 빌드해야 한다(평소에는 쓰지 않는 길이다).

**남은 확인을 돌리는 명령**(Unity 에디터를 닫고, 다른 측정과 겹치지 않게. 폴더 이름은 예시다)

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/decision_dump/run_dump.ps1 -Out LLMTest/results/core_compare/20261209_tacllm_none -Model TacticalLlmReckless -TacScreen 1
```

```powershell
python LLMTest/tools/core_compare.py same LLMTest/results/core_compare/20261208_tac_base_gh LLMTest/results/core_compare/20261209_tacllm_none
```

```powershell
python LLMTest/tools/core_compare.py tac LLMTest/results/core_compare/20261209_tacllm_none
```

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File LLMTest/core_port/decision_dump/run_dump.ps1 -Out LLMTest/results/core_compare/20261209_tacllm_mixed -Model TacticalLlmReckless -TacOracle mixed -TacScreen 1
```

```powershell
python LLMTest/tools/core_compare.py tac LLMTest/results/core_compare/20261209_tacllm_mixed
```

- 첫째 + 둘째 = U1(선: 결정 1,562줄이 모두 같다). 셋째 = U2(선: main의 화면 98% 이상, 기대 100%). 넷째 + 다섯째 = U3(선: main의 결정 98% 이상). 선은 §5에 적어 둔 그대로다.
- 12-08에 새 룰의 내보내기 하나는 100~112초 걸렸다. 견줌은 폴더 하나에 3분쯤이다.

**다음 Phase(RB-f2.2)가 알 것**

- Unity 쪽이 쓰는 것은 `TacOracle`과 `TacOracleTicket` 둘이다. 쓰는 법은 공유 노트 `rb-f2-1-core-handover.md`에 적었다.
- **채택 여부를 Unity 쪽이 알 길이 아직 없다.** 겹쳐 그리기(FU5 · FU8)는 채택된 결정의 이유만 보이는데, 채택 · 불일치 · 룰 복귀는 Core 안에서 정해지고 기록은 internal이다. 공개 자리 하나(고르는 층의 줄을 받는 `Action<string>`)를 더하면 된다. 이번 할 일에 없어서 넣지 않았다.

### 9.3 U1~U3 결정 내보내기 (2026-12-09, 사용자 "에디터 닫았어, U1~U3 내보내기 돌려")

**판정: U0(Unity 컴파일) 넘음 · U1 넘음 · U2 못 넘음 · U3 못 넘음.** 선은 §5에 돌리기 전에 적어 둔 그대로다. 못 넘은 까닭은 화면에 적는 유닛 이름 하나이고, 코드는 고치지 않았다(어떻게 맞출지 결정을 기다린다. 아래).

> 같은 날 뒤에 결정이 났다(아래 표의 가). 고치고 다시 내보낸 판정은 §9.4다. 이 절의 값은 고치기 전의 것이다.

**돌린 것**(운영 스테이지 15판 × 각본 셋 × 6라운드, 기믹 켬. §9.2 끝의 명령 그대로)

| 폴더(`LLMTest/results/core_compare/`) | 종류 · 묻는 길 | 결정 줄 | Unity | CPU 최대 |
|---|---|---:|---|---:|
| `20261209_tacllm_none` | `TacticalLlmReckless`, 묻는 길 없음, 화면 실음 | 1,562 | 종료 값 0, 272초(바뀐 스크립트의 컴파일 포함) | 73.4% |
| `20261209_tacllm_mixed` | `TacticalLlmReckless`, 가짜 `mixed`, 화면 실음 | 1,544 | 종료 값 0, 184초 | 60.0% |

**결과**

| # | 확인 | 선 | 결과 | 판정 |
|---|---|---|---|---|
| U0 | Unity 배치 컴파일 | 오류 0 | 두 번 모두 컴파일 오류 0, 내보내기 시험 통과 | 넘음 |
| U1 | 묻는 길이 비면 `Tactical`과 같다 | 결정 줄이 모두 같다 | 12-08의 `20261208_tac_base_gh`와 **1,562/1,562줄 같음** | 넘음 |
| U2 | 화면이 글자까지 같다 | main에서 98% 이상 | **16/457 = 3.50%**(줄 전체 22/991). 같은 폴더에서 고르는 층의 줄(범위 안 후보 수 · 묶음 수 · 잘린 수 · 룰의 묶음 · 고른 묶음 · 어떻게)은 main 821줄 모두 같다 | **못 넘음** |
| U3 | 같은 가짜 묻는 길로 같은 수 | main에서 결정 98% 이상 | **725/808 = 89.73%**. 고르는 층의 줄이 다른 줄 194, 화면 1/467 | **못 넘음** |

- 지금 게임 AI로 넘긴 결정은 두 폴더 모두 0이다.
- 가짜 `mixed`에서 Core가 지난 길: 채택 465 · 불일치 96 · 못 읽은 답 101 · 묶음 하나 338 · 오류가 이어져 그만 묻기 31 · 이기는 수 36.

**까닭: 유닛 이름**

- Core는 화면에 유닛 키의 열거 이름(`CharacterKey.ToString()`)을 적는다. 시뮬레이터는 유닛 에셋의 **파일 이름**을 적는다. §1의 "시뮬레이터의 유닛 이름과 같은 글자다"는 유닛 에셋 28개 가운데 26개에서만 맞다.

| 유닛 키 | Core(열거 이름) | 시뮬레이터(에셋 파일 이름) | 측정 15판에 |
|---:|---|---|---|
| 25 | `Unit_UndeadCannonCart` | `Unit_UndeadCannon` | 나온다(결정 줄의 판에 2,210번) |
| 13 | `Unit_Demon` | `Unit_Demon_SelfDestruct`(같은 키 13의 에셋 `Unit_Demon`도 따로 있다) | 측정 15판은 `Unit_Demon` 에셋을 쓴다. `Unit_Demon_SelfDestruct`는 나오지 않는다 |

- U2에서 다른 화면은 본 것 모두(도구가 남긴 40개) 이 이름 한 칸만 다르다(`self.unit` 또는 `allies[].unit`).
- U3이 함께 갈린 것은 가짜 `mixed`가 화면의 글자 합으로 규칙을 고르기 때문이다. 이름이 네 글자 다르면 다른 규칙이 걸린다.
- 하네스에서 이것이 드러나지 않은 까닭: 시험 판은 에셋이 없어 시뮬레이터 쪽 유닛 이름을 기록의 유닛 키 이름으로 만든다. 두 쪽이 처음부터 같은 이름이었다.

**진단(판정이 아니다): 시뮬레이터의 이름을 Core의 이름으로 바꿔 놓고 다시 견줌**

견줌 도구를 돌리는 프로세스 안에서만 시뮬레이터의 유닛 정의 이름을 열거 이름으로 바꿨다(바뀐 것은 `Unit_UndeadCannon` → `Unit_UndeadCannonCart` 하나). 시뮬레이터와 도구의 파일은 바꾸지 않았다.

| 폴더 | 결정(main) | 고르는 층의 줄이 다른 줄(main) | 화면 글자(main) |
|---|---|---:|---|
| `20261209_tacllm_none` | 821/821 | 0 | 457/457 |
| `20261209_tacllm_mixed` | **808/808** | 0 | 469/469 |

- **갈린 까닭은 이 이름 하나뿐이다.** 이름만 맞으면 운영 스테이지에서도 화면 · 묶음 · 순서 · 가짜 묻는 길의 흐름(채택 · 불일치 · 못 읽은 답 · 그만 묻기)이 시뮬레이터와 같다.
- 결과는 각 폴더의 `tac_compare_names_diag/`에 있다. 판정용 견줌은 `tac_compare/`다.
- outside(기믹 예보 · 하붑 영역이 낀 줄)의 화면은 진단에서도 다르다(줄 전체 867/991 · 887/1,028). Core만 기믹을 읽어 후보가 달라지는 줄이고, 설계 §7의 5에 적어 둔 대로 main 밖이다.

**결정 받을 것 — 화면의 유닛 이름을 어느 쪽에 맞추나**

| 선택지 | 하는 일 | 걸리는 점 |
|---|---|---|
| **가(권장)** Core의 화면이 시뮬레이터의 이름을 적는다 | `TacScreen`에 "열거 이름이 에셋 파일 이름과 다른 유닛"의 이름 표를 둔다(지금은 키 25 한 줄). 두 폴더를 다시 내보내 같은 선으로 다시 판정한다 | 맡기신 글의 "유닛 이름은 `CharacterKey.ToString()`"과 다르다. 키 13의 `Unit_Demon_SelfDestruct`는 Core가 키만 알아서 가를 수 없다(측정 15판에는 없다) |
| 나 시뮬레이터가 Core의 이름을 적는다 | `sim/tac_llm.py`의 화면이 열거 이름을 쓰게 한다 | 측정에 쓴 화면과 달라진다. 그 유닛이 낀 화면의 저장한 답을 다시 쓸 수 없고, 잰 설정과 다른 입력이 된다. 이 세션은 `sim/`을 고치지 않는다 |
| 다 그대로 두고 한계로 적는다 | 코드를 고치지 않는다 | 게임의 화면이 그 유닛이 있는 판에서 측정과 글자가 다르다. U5(같은 화면에 같은 답)를 그 판에서 볼 수 없다 |

- 권장이 가인 까닭: 목표가 "잰 AI를 게임에 넣는다"이고, LLM이 측정에서 본 글자는 시뮬레이터의 것이다.
- CPU: 이 절의 실행에서 90%를 넘은 표본은 없다(최대 73.4%). 띄우기 전마다 PC 전체 CPU가 50% 아래인지 봤다(21.7~48.0%).
- 내보내기 폴더는 각각 32~33MB였다(화면을 실은 `decisions.jsonl`이 압축 전). 커밋하면서 `.jsonl.gz`로 묶었다(§9.4의 끝).

### 9.4 화면의 유닛 이름을 맞추고 다시 판정 (2026-12-09, 사용자 "네, 고치고 다시" = §9.3의 가)

**판정: U0 · U1 · U2 · U3 모두 넘음.** 선은 §5 그대로이고, §9.3의 못 넘은 실행은 그대로 둔다(폴더와 기록을 덮어쓰지 않았다).

**고친 것**

| 곳 | 내용 |
|---|---|
| `Tac/TacScreen.cs` (+18) | `NameOf(EntityKey)`: 화면에 적는 유닛 이름. 열거 이름이 유닛 에셋의 파일 이름과 다른 유닛만 시뮬레이터의 이름으로 바꾼다. 지금은 한 줄이다(`Unit_UndeadCannonCart` → `Unit_UndeadCannon`). 머리의 세 자리(`self` · `players` · `allies`)가 이 함수를 쓴다 |
| `tools/core_tac_compare.py` | 같은 표 `SCREEN_NAMES` |
| `tools/core_tac_harness.py` | 시험 판(에셋 없음)에서 시뮬레이터의 유닛 이름을 만들 때 그 표를 지난다 |
| `tests/test_core_tac_llm.py` (+3건, 22건) | Core의 이름 표 = 도구의 표 = 유닛 에셋이 말하는 것. 같은 키에 에셋이 여럿인 유닛이 알고 있는 하나(키 13)뿐인가. 하네스 도구가 같은 이름을 쓰는가 |
| `core_port/harness/tac_llm_cases.json` · `harness/Harness/Program.cs` | 기대값에 유닛 이름 27개(유닛 에셋에서 만든다). `tacllm`의 글자 확인이 `TacScreen.NameOf`를 견준다 |

- **남는 한계**: 키 13은 에셋이 둘(`Unit_Demon` · `Unit_Demon_SelfDestruct`)인데 Core는 키만 안다. 화면에는 `Unit_Demon`을 적는다. `Unit_Demon_SelfDestruct` 에셋이 나오는 판에서는 화면의 그 이름이 시뮬레이터와 다르다(측정 15판에는 없다). 에셋이 바뀌어 이런 유닛이 늘면 시험이 걸린다.
- 맡긴 글의 "유닛 이름은 `CharacterKey.ToString()`"과 §1의 "시뮬레이터의 유닛 이름과 같은 글자다"는 이 표만큼 달라졌다.
- `hooks.patch`는 그대로다(연결 줄 파일을 고치지 않았다).

**다시 돌린 것**(같은 명령, 새 폴더)

| 폴더(`LLMTest/results/core_compare/`) | 종류 · 묻는 길 | 결정 줄 | Unity | CPU 최대 |
|---|---|---:|---|---:|
| `20261209_tacllm_none_fix1` | `TacticalLlmReckless`, 묻는 길 없음, 화면 실음 | 1,562 | 종료 값 0, 153초 | 65.1% |
| `20261209_tacllm_mixed_fix1` | `TacticalLlmReckless`, 가짜 `mixed`, 화면 실음 | 1,505 | 종료 값 0, 128초 | 37.1% |

**결과**

| # | 확인 | 선 | 결과 | 판정 |
|---|---|---|---|---|
| U0 | Unity 배치 컴파일 | 오류 0 | 두 번 모두 컴파일 오류 0, 내보내기 시험 통과 | 넘음 |
| U1 | 묻는 길이 비면 `Tactical`과 같다 | 결정 줄이 모두 같다 | 12-08의 `20261208_tac_base_gh`와 **1,562/1,562줄 같음** | 넘음 |
| U2 | 화면이 글자까지 같다 | main에서 98% 이상 | **457/457 = 100%**. 고르는 층의 줄이 다른 줄 0(main 821줄) | 넘음 |
| U3 | 같은 가짜 묻는 길로 같은 수 | main에서 결정 98% 이상 | **791/791 = 100%**. 고르는 층의 줄이 다른 줄 0, 그 폴더의 화면 445/445 | 넘음 |

- 가짜 `mixed`에서 Core가 지난 길: 채택 466 · 불일치 101 · 못 읽은 답 94 · 묶음 하나 314 · 오류가 이어져 그만 묻기 7 · 이기는 수 38. 채택 · 불일치 · 오류를 모두 지나며 시뮬레이터와 같은 수를 뒀다.
- 지금 게임 AI로 넘긴 결정은 두 폴더 모두 0이다.
- main 밖(outside: 기믹 예보나 하붑 영역이 낀 줄)은 묻는 길 없음 741줄 · `mixed` 714줄이고 그 줄의 결정과 화면은 갈린다(화면은 줄 전체로 867/991 · 814/973). Core만 기믹을 읽고 게임만 하붑의 지정 금지가 있어서다(12-08과 같은 묶음, §7의 5). **기믹이 있는 판에서 두 쪽이 같은지는 이 확인으로 말할 수 없다.**
- 값은 §9.3의 진단(시뮬레이터 쪽 이름을 바꿔 놓고 본 것)이 내다본 것과 같다: 묻는 길 없음 폴더는 화면 457/457 · 줄 전체 867/991로 수까지 같다.

**고친 뒤의 되돌림 확인**(하네스, 판 14종 × 씨앗 1 · 7 × 적 턴 3)

| 확인 | 결과 |
|---|---|
| 하네스 빌드 | 오류 0 |
| `tac` 모드(LLM이 아닌 세 종류) | 결정 기록 2,151줄이 이 Phase를 시작하기 전과 바이트까지 같다 |
| `tacllm` 모드 | 문제 0. 글자 확인에 유닛 이름 27개가 더해졌다. 기록 8,342줄은 이름 표를 넣기 전과 시간 초과의 `ms` 칸 78줄만 다르다(그 밖이 다른 줄 0). 그래서 §9.2의 시뮬레이터 맞대 보기 값은 그대로다 |
| 전체 시험 | 649건 통과(건너뜀 1) |

- CPU: 이 절의 실행에서 90%를 넘은 표본은 없다(내보내기 최대 65.1%, 하네스와 시험 최대 30.2%). 띄우기 전마다 PC 전체 CPU가 50% 아래인지 봤다(17.7~27.4%).
- 새 폴더 둘도 각각 30MB쯤이었다(압축 전).

**커밋에 앞서 한 것**(사용자 "커밋, 푸쉬 해")

- 내보내기 폴더 넷의 `decisions.jsonl` · `definitions.jsonl` · `player_actions.jsonl`을 12-08의 폴더들처럼 `.jsonl.gz`로 묶었다(풀어서 원본과 바이트까지 같은 것을 본 뒤 원본을 지웠다. 폴더 하나에 1MB 남짓). 견줌 도구는 `.gz`를 그대로 읽는다. `results.xml`과 `unity.log`는 커밋하지 않았다.
- **이 커밋에 없는 것**: 시뮬레이터의 고르는 층(`sim/tac_llm.py` · `sim/llm_policy.py`)과 지시문 파일(`prompts/battle.tac.v2.*.txt`), 이 문서가 가리키는 다른 12-08 · 12-09 문서들. 다른 작업의 커밋 전 파일이라 이 세션이 올리지 않았다. 그것들이 커밋될 때까지는 저장소만 받은 PC에서 LLM 종류의 견줌(`core_compare.py tac`의 LLM 갈래, `core_tac_harness.py`)을 돌릴 수 없고 하네스 `tacllm`의 글자 확인이 지시문 파일을 찾지 못한다.
- 그래서 그런 체크아웃에서도 깨지지 않게 했다: `tools/core_tac_compare.py`는 `sim/tac_llm.py`가 없어도 불러와지고(룰만 쓰는 종류의 견줌과 그 시험 14건은 그대로 돈다), `tests/test_core_tac_llm.py`는 기준 파일이 없으면 건너뛴다. 없는 체크아웃을 흉내 내어 확인했다(시험 14건 통과, 1묶음 건너뜀).

**이 Phase(RB-f2.1)에서 남은 것**

1. Unity 에디터 재생은 하지 않았다(사용자 확인). 지금은 LLM 종류를 골라도 묻는 길이 비어 `Tactical`과 같은 수를 둔다.
2. §9.2의 "확인하지 못한 것" 가운데 3(진짜 LLM · 프레임에서의 기다림 · 지연) · 4(이유 문장 스위치) · 5(계획 프로그램과 DLL의 소스 지문)는 그대로다.
3. §9.2의 "정해 주실 것"(오류 세 번 뒤 그만 묻는 범위, 채택 여부를 Unity 쪽에 알리는 자리)은 그대로 열려 있다.

### 9.5 RB-f2.2 Unity 쪽 코드 (2026-12-09, 사용자 "RB-f2.2 진행해")

**상태: Unity 쪽 폴더 `Assets/ResearchEnemyLlm/`을 만들었고, LLM for Unity 패키지가 없는 지금 상태로 저장소가 Unity에서 컴파일되는 것까지 확인했다. 여기서 멈춘다: 다음은 사용자의 패키지 설치다(§6).** 커밋하지 않았다. 에디터 재생은 하지 않았다(사용자 확인).

**정해진 것**(12-09 사용자, 구현 앞에 여쭘)

| 질문 | 답 | 설계와 달라진 것 |
|---|---|---|
| Unity 쪽 폴더를 어셈블리 하나로 두나 둘로 나누나 | **둘로 나눈다** | FU5는 "폴더 전체가 패키지가 있을 때만 컴파일된다"였다. 본체는 패키지 없이도 컴파일되고, 패키지를 부르는 파일 하나만 패키지가 있을 때 컴파일된다. 그래서 이번에 본체를 컴파일 확인할 수 있었고, 패키지 설치 전에 가짜 실행기로 에디터 재생을 볼 수 있다 |
| 채택 여부를 Unity 쪽에 알리는 공개 자리를 Core에 더하나(§9.2에서 열어 둔 것) | **더한다** | `TacOracle.Decided`(문자열 하나). FU2의 "자리 하나만 공개"에 자리가 하나 더 늘었다(공개 형은 그대로 둘) |

**패키지에 대해 소스에서 읽은 것**(GitHub `undreamai/LLMUnity` 태그 v3.0.3 · `undreamai/LlamaLib` 태그 v2.0.5. 설치해서 확인한 것이 아니다)

| 읽은 것 | 쓰임 |
|---|---|
| 패키지 이름 `ai.undream.llm`, 판 3.0.3, 어셈블리 `undream.llmunity.Runtime`. `com.unity.nuget.newtonsoft-json`에 기댄다(이 프로젝트에 이미 있다) | 패키지 쪽 어셈블리의 조건(`versionDefines` → `defineConstraints`)과 참조 |
| LlamaLib의 C# 소스가 패키지 안에 들어 있다(`Runtime/LlamaLib/`, 이름 공간 `UndreamAI.LlamaLib`, 형이 공개). `LLMUnitySetup.LlamaLibVersion = "v2.0.5"` | **부르는 길 가(LlamaLib 객체를 직접)가 될 것으로 본다.** 판도 측정에 쓴 2.0.5와 같다(§1에서 2.0.4인지 2.0.5인지 갈렸던 것) |
| 컴포넌트 `LLM`이 `public LLMService llmService`를 내준다. `model` · `numGPULayers` · `contextSize`를 정하고 켜면 `Awake`에서 다른 스레드로 모델을 올린다(`started` · `failed`) | 모델은 컴포넌트가 올리고(네이티브 라이브러리와 GPU 방식을 그쪽이 고른다), 그 서비스에 LlamaLib 에이전트를 만든다 |
| LlamaLib `LLMAgent(LLMLocal, string)`, `SystemPrompt`, `SetCompletionParameters(JObject)`, `SetGrammar(string)`, `Chat(화면, 기록에 남길지, 콜백, 답을 JSON으로)` | 확인 프로그램(`llm_probe`)의 물음 받기 모드와 같은 호출 |
| 네이티브 라이브러리는 패키지가 에디터에서 처음 올라올 때 내려받는다(`LlamaLib-v2.0.5.zip`. 확인 프로그램의 안내에는 1.8GB로 적혀 있다). 푸는 곳은 `Assets/StreamingAssets/` 아래로 읽었다 | 설치할 때 내려받는 양과 저장소에 넣지 않을 폴더 |
| 패키지의 `package.json`은 Unity 2022.3을 적는다(README는 Unity 6에서 시험했다고 한다) | 설치 뒤 컴파일에서 확인한다 |

**만든 것과 고친 것**

| 곳 | 내용 |
|---|---|
| `Assets/ResearchEnemyLlm/` 새 폴더(`.meta` 포함) | 어셈블리 둘, 스크립트 여섯(1,139줄), `link.xml` |
| `ProjectL.Research.Llm.asmdef` | 본체. `ProjectL.Core.Application`(공개 자리)과 `Unity.InputSystem`(겹쳐 그리기의 F9)만 참조한다. 패키지를 참조하지 않는다 |
| `ResearchLlmHost.cs` 375 | 게임이 시작할 때 `TacOracle.Ask` · `Decided` · `Notice`를 채운다. 요청을 줄에 세워 실행기에 하나씩 보내고 답이 오면 Core의 표를 채운다. 모델은 첫 요청 때 올린다. 실행기가 모델을 올리지 못하면 묻는 길을 비운다 |
| `ResearchLlmBackend.cs` 217 | 실행기의 자리 `IResearchLlmBackend`와 목록, 가짜 실행기(`same` · `first` · `garbage`) |
| `ResearchLlmConfig.cs` 145 | 설정(어떻게 돌릴지 · 모델 파일 · 기록 폴더). 요청 조건과 모델을 올리는 값은 측정에 쓴 값으로 고정(FU7) |
| `ResearchLlmLog.cs` 170 | `meta.json` · `requests.jsonl` · `decisions.jsonl` |
| `ResearchLlmOverlay.cs` 110 | 겹쳐 그리기(IMGUI)와 에디터 메뉴 `ProjectL/Research/LLM 묻는 길` |
| `LlmUnity/ProjectL.Research.Llm.LlmUnity.asmdef` · `LlmUnity/ResearchLlmUnityBackend.cs` 122 | 패키지로 LLM을 부르는 실행기. 패키지 `ai.undream.llm`이 3.x로 있을 때만 기호 `RESEARCH_LLM_UNITY`가 생기고 그때만 컴파일된다 |
| `Tac/TacOracle.cs` (+8) · `Tac/EnemyTactical.cs` (+26) | **적 AI 코드 변경.** 공개 자리 `TacOracle.Decided`와, 고르는 층이 끝날 때 그 자리에 알리는 `Announce`. 결정과 결정 기록은 바뀌지 않는다. 받는 쪽의 예외는 삼킨다 |
| `core_port/harness/Harness/Program.cs` (+46 −2) | `tacllm` 모드가 결정을 받는 자리를 더 본다 |
| `core_port/README.md` | §1(Unity 쪽 파일 표) · §2(켜고 끄기) |

- 연결 줄은 고치지 않았다(`hooks.patch` 그대로). 씬 · 프리팹 · 게임의 View · `Packages/manifest.json`도 그대로다.
- 고르는 층의 흐름과 화면 글자(Core)는 §9.2~§9.4에서 확인한 그대로다. 이 Phase가 Core에 더한 것은 알림뿐이다.

**게임에서의 흐름**

1. 게임이 시작하면 본체가 설정을 읽고 실행기를 고른다. 묻는 길을 비워 두는 때: 꺼 둠, 패키지가 없음, 모델 파일이 없음. 그때 콘솔에 `[새 룰 LLM]` 한 줄을 남기고 끝난다(Core는 룰의 선택을 둔다).
2. 적 AI 종류가 LLM 둘 가운데 하나이고 고를 것이 둘 이상이면 Core가 `Ask`를 부른다. 본체는 표를 만들어 바로 돌려주고 요청을 줄에 세운다.
3. 첫 요청이면 모델을 올리기 시작한다(그동안 요청은 줄에서 기다린다. Core의 첫 요청 시간 제한은 120초다).
4. 실행기가 답하면 다음 프레임에 표를 채우고 기록에 한 줄 남긴다. Core는 그 답을 읽고 뒤집은 순서를 묻거나 결정을 낸다.
5. Core가 결정 하나를 정하면 `Decided`로 알린다. 본체가 기록에 남기고 겹쳐 그리기에 한 줄을 더한다(채택 · 갈림 · 오류 · 오류가 이어져 묻지 않음).

**확인한 것**

| 확인 | 결과 |
|---|---|
| **Unity 배치 컴파일(패키지 없음)** | 오류 0. 본체 어셈블리 `ProjectL.Research.Llm.dll`이 만들어졌고 패키지 쪽 어셈블리는 만들어지지 않았다(의도대로). Unity가 다른 파일을 고치지 않았다 |
| Unity에서 결정이 그대로인가 | 같은 배치 실행에서 스테이지 1120을 가짜 `mixed`로 내보내 §9.4의 폴더와 견줌: 결정 71/71줄 같음 |
| 본체의 형 검사(Unity 밖) | 에디터 조건 · 빌드 조건 모두 오류 0, 경고 0 |
| 패키지 쪽의 형 검사 | 오류 0. **다만 진짜 패키지가 아니라, 위의 "소스에서 읽은 것"으로 만든 흉내에 대고 본 것이다** |
| 하네스 빌드 | 오류 0 |
| LLM이 아닌 세 종류가 그대로인가 | `tac` 모드의 결정 기록 2,151줄이 RB-f2.1을 시작하기 전과 바이트까지 같다 |
| 결정을 받는 자리 | `tacllm` 문제 0. 고르는 층의 줄마다 한 번 불렸고(6,177번) 글자의 꼴이 맞다. 받는 쪽이 예외를 내는 56실행에서 결정이 그대로다. 결정 기록 8,342줄은 더하기 전과 시간 초과의 `ms` 칸 71줄만 다르다 |
| 전체 시험 | 649건 통과(건너뜀 1) |

- 출력: `LLMTest/results/core_port/20261209_f22_unity/`, Unity 배치 실행은 `LLMTest/results/core_compare/20261209_tacllm_mixed_f22check/`.
- CPU: 90%를 넘은 표본 없음(Unity 배치 최대 59.6%, 하네스 최대 49.4%). 띄우기 전마다 PC 전체 CPU가 50% 아래인지 봤다.

**확인하지 못한 것**

1. **본체가 게임 안에서 도는 것.** 컴파일까지만 봤다. 요청을 줄에 세우고 표를 채우는 흐름, 겹쳐 그리기, 기록 파일은 에디터 재생에서 한 번도 돌지 않았다. 패키지 없이 가짜 실행기로 볼 수 있다(아래).
2. **패키지 쪽 실행기.** 진짜 패키지에 대고 컴파일한 적이 없다. 모델 파일을 절대 경로로 가리킬 수 있는지(Ollama가 받아 둔 파일은 확장자가 없다), 컴포넌트가 고르는 GPU 방식이 측정의 cuBLAS와 같은지, 다른 스레드에서 `Chat`을 불러도 되는지는 설치 뒤에야 안다(RB-f2.3).
3. IL2CPP 빌드, `link.xml`.

**사용자가 할 일**

| # | 할 일 | 무엇을 보나 |
|---|---|---|
| 1 | (패키지 설치 전에 할 수 있다) 에디터 메뉴 `ProjectL/Research/LLM 묻는 길`에서 `가짜: 늘 같은 후보 → 채택`을 고르고, 조정 에셋의 Decision Model을 `TacticalLlmReckless`로 두고 재생 | 적 턴에 적이 유닛마다 3초쯤(요청 둘 × 1.5초) 기다렸다 두는가. 그동안 화면이 멈추지 않는가. 왼쪽 위에 겹쳐 그리기가 뜨고 "채택" 줄이 쌓이는가. `LLMTest/results/unity_llm/날짜_시각/`에 기록이 남는가 |
| 2 | 패키지 설치: Package Manager → Add package from git URL → `https://github.com/undreamai/LLMUnity.git#v3.0.3` | 설치하면 패키지가 LlamaLib 네이티브 라이브러리를 내려받는다(1.8GB로 알고 있다. 받는 동안 에디터를 닫지 않는다). 콘솔에 컴파일 오류가 뜨면 그대로 알려 주면 된다(RB-f2.3에서 고친다) |
| 3 | 설치 뒤 메뉴를 `패키지로 묻기 (기본)`으로 되돌린다 | — |

- 1의 가짜 실행기는 Core의 견줌용 가짜(`TacFakeOracle`)와 다른 것이다. 화면의 후보 가운데 사실 글자가 글자 순서로 가장 앞인 것을 고른다(두 순서에서 같은 후보라 늘 채택된다). 수가 그럴듯한지 보는 용도가 아니라 흐름을 보는 용도다.
- 끝나면 메뉴와 Decision Model을 원래 값으로 되돌린다.

### 9.6 RB-f2.3 앞 점검 (2026-12-11, LLM 단계 세션. 사용자 "지금까지 한거 Unity 적용부터하자")

**상태: 패키지는 아직 설치되지 않았다(`Packages/manifest.json`에 줄이 없다). 코드는 고치지 않았다. 설치 전에 패키지의 소스(GitHub `undreamai/LLMUnity` 태그 v3.0.3)를 다시 읽어 §9.5의 "확인하지 못한 것" 2번을 미리 봤다. 설치해서 확인한 것이 아니다.** RB-f2.3은 12-11 사용자 지시로 이 세션(LLM 단계 세션)이 이어서 한다. 이 절은 그 세션이 더했다.

**저장소와 PC의 상태**(12-11)

- §9.5 뒤로 `Assets/` · `Packages/` · `ProjectSettings/`를 고친 커밋은 없다. 12-09의 배치 컴파일 확인이 그대로 유효하다.
- 조정 에셋의 Decision Model은 `Tactical`(2)이다(12-08 재생 때의 값, 커밋 전).
- `LLMTest/results/unity_llm/`은 없다. LLM 종류로는 가짜 실행기로도 재생한 적이 없다.
- 모델 파일은 둘 다 있다: 4B 2.74GB(`config/llm_runner.json`이 가리킨다), 9B 5.68GB. Unity 쪽은 4B를 읽는다.
- 디스크 여유는 C 42GB · D 269GB다.

**패키지 소스에서 읽은 것**

| 본 것 | 읽은 내용 | 그래서 |
|---|---|---|
| 실행기가 부르는 형과 시그니처 | 어셈블리 `undream.llmunity.Runtime`, `LLMUnity.LLM`의 `model` · `numGPULayers` · `contextSize` · `dontDestroyOnLoad` · `started` · `failed` · `llmService`, LlamaLib의 `LLMAgent(LLMLocal, string)` · `SystemPrompt` · `Chat(화면, 기록, 콜백, 답 JSON, …)`, 바탕 형의 `SetCompletionParameters(JObject)` · `SetGrammar(string)` | `ResearchLlmUnityBackend.cs`가 쓴 이름과 맞다. 진짜 컴파일은 설치 뒤에 본다 |
| 모델 파일을 절대 경로로 | `model`에 프로젝트 밖의 절대 경로를 주면 에디터에서는 그대로 받는다(빌드에 들어가지 않는다는 경고 한 줄). 확장자를 보는 코드는 찾지 못했다. 시작할 때 파일이 없으면 `failed`가 된다 | Ollama가 받아 둔 파일(확장자 없음)을 그대로 가리킬 수 있을 것으로 본다. GGUF를 읽는 부분(`GGUFReader`)은 읽지 못했다 |
| **GPU 방식** | **기본값이 tinyBLAS다.** 에디터가 뜰 때 `LlamaLib.libraryExclusion`에 `cublas`를 넣어 cuBLAS를 후보에서 뺀다. 뒤집는 스위치는 `LLM` 컴포넌트 인스펙터의 "Light build for Nvidia GPUs" 체크(PlayerPrefs `CUBLAS`)이고, 바꿔도 에디터가 코드를 다시 읽을 때에야 적용된다 | 측정은 cuBLAS로 했고(12-04 사용자 결정 Q-F4) 방식이 다르면 답이 달라진다. 우리는 컴포넌트를 실행 때 만들어 인스펙터가 없다. **모델을 올리기 직전에 실행기가 `libraryExclusion`을 `tinyblas`로 바꿔 cuBLAS를 쓰게 고친다(설치 뒤, RB-f2.3).** cuBLAS와 tinyBLAS는 같은 zip에 들어 있어 더 받는 것은 없다 |
| LlamaLib 판 | 코드의 상수는 `v2.0.5`, 변경 기록은 2.0.4라고 적는다(§1에서 본 것과 같다) | 측정과 같은 2.0.5로 본다. 내려받는 zip 이름으로 확인한다 |
| 네이티브 라이브러리 | 에디터가 패키지를 처음 읽을 때 `LlamaLib-v2.0.5.zip`을 `%APPDATA%\LLMUnity\cache\`에 받고, 그 안의 `runtimes/`를 **모든 플랫폼 것까지** `Assets/StreamingAssets/LlamaLib-v2.0.5/`에 푼다. 크기는 소스에 적혀 있지 않다(확인 프로그램의 안내로는 1.8GB) | 설치하면 `Packages/manifest.json` · `packages-lock.json`이 바뀌고 `Assets/StreamingAssets/` 아래에 추적되지 않는 폴더가 생긴다. 지시 없이는 커밋하지 않는다 |
| 다른 스레드에서 `Chat` | 패키지의 `ChatAsync`가 `Task.Run`으로 `Chat`을 부른다. 잠금이나 주 스레드 검사는 없다 | 우리 실행기와 같은 방식이다. 요청은 한 번에 하나만 보낸다 |
| 어느 방식으로 올렸는지 보는 줄 | 올린 뒤 콘솔에 `LLM service created successfully, using <이름>` | 재생 뒤 이 줄로 cuBLAS인지 본다 |
| Unity 판 | `package.json`은 2022.3, README는 Unity 6에서 시험했다고 적는다 | 설치 뒤 컴파일에서 본다 |

**범위**(이 세션이 읽은 것. 12-09 결정 그대로다)

- Unity에 넣는 것은 새 룰 세 종류(들어가 있고 12-08에 재생 확인)와 유닛별 LLM 고르는 층(4B, 지시문 v2, 두 순서)이다.
- 느린 층(지휘관)과 상대 턴 예측은 시뮬레이터의 측정으로 남긴다. 12-10의 9B 측정 뒤에도 느린 층을 Unity에 넣기로 정한 것은 없다.

**다음**: 사용자의 가짜 실행기 재생(§9.5의 할 일 1) → 사용자의 패키지 설치(할 일 2) → 설치된 소스로 실행기 확인 · cuBLAS 고침 · 컴파일 확인 → 사용자의 LLM 재생(U4 · U6) → U5 · U7 → 문서.

### 9.7 RB-f2.3 설치 뒤 확인과 고침 (2026-12-11 새벽, LLM 단계 세션. 사용자 "설치했음")

**상태: 패키지가 설치됐고 컴파일 오류가 없다. 실행기 파일 하나를 고쳤다(모델을 올리는 조건 둘을 측정에 맞춤). 여기서 멈춘다: 다음은 사용자의 에디터 재생(U4 · U6)이다.** 커밋하지 않았다. 게임 안에서 LLM에 물어 본 적은 아직 없다.

**설치된 것**

- `Packages/manifest.json`에 `"ai.undream.llm": "https://github.com/undreamai/LLMUnity.git#v3.0.3"`(커밋 `9931a9ea4690`)과 `packages-lock.json`의 그 줄.
- 네이티브 라이브러리: `LlamaLib-v2.0.5.zip` 1,818,284,209바이트(SHA256 `f3d85b2d…1156b`, 패키지가 함께 받은 `.sha256`과 같다)를 `%APPDATA%\LLMUnity\cache\`에 받았고, `Assets/StreamingAssets/LlamaLib-v2.0.5/`에 3.9GB로 풀렸다(플랫폼 폴더 아홉). 받는 데 3분 반쯤 걸렸다.
- Unity가 패키지 쪽 어셈블리 `ProjectL.Research.Llm.LlmUnity.dll`을 만들었다. **12-09에 소스만 읽고 쓴 실행기가 진짜 패키지에 대고 그대로 컴파일됐다.** 에디터 로그의 컴파일 오류 0.

**설치된 소스와 맞대 본 것**(`Library/PackageCache/ai.undream.llm@9931a9ea4690/`)

| 본 것 | 결과 |
|---|---|
| 형과 시그니처 | §9.6의 표대로 맞다(컴파일로 확인) |
| 모델 파일 경로 | 재생 중에는 `GetLLMManagerAssetRuntime`이 `Path.Combine(StreamingAssets, 절대 경로)`를 보는데, 절대 경로는 그대로 남아 파일을 찾는다. 확장자를 보는 코드는 없다. `ModelEntry`가 GGUF 머리를 읽는다. 게임 안에서 올려 본 것은 아니다 |
| **네이티브 라이브러리가 측정의 것과 같은가** | `llamalib_win-x64_cublas.dll` · `llamalib_win-x64_runtime.dll` · `cublas64_12.dll` · `cublasLt64_12.dll` · `cudart64_12.dll` 다섯이 확인 프로그램(측정)의 것과 **바이트까지 같다** |
| GPU 방식 | §9.6대로 기본이 tinyBLAS다. `win-x64/native`에 cublas · tinyblas · vulkan · CPU 넷이 함께 있다 → 고침 1 |
| 모델을 올리는 인자 | 확인 프로그램은 `new LLMService(모델, numGpuLayers: 99, contextSize: 8192)`(슬롯 1 · 스레드 −1 · flashAttention 끔 · **배치 2048**)다. 컴포넌트는 슬롯 1 · 스레드 −1 · 끔 · **배치 512**다 → 고침 2 |
| 생각 모드 | 컴포넌트는 올린 뒤 `EnableReasoning(false)`를 부르고 확인 프로그램은 부르지 않는다. LlamaLib v2.0.5의 C++ 소스(GitHub에서 읽음)에서 기본값이 `reasoning_enabled = false`이고 올릴 때 그 값을 적용하므로 같다. [LLM 단계 계획](2026-12-04-llm-unit-choice-plan.md) §7.2의 "Qwen의 생각 모드는 따로 끄지 않아도 꺼져 있다"와도 맞다 |
| 요청의 호출 | 확인 프로그램의 물음 받기 모드와 같다: 에이전트의 지시문 → 요청 조건 넷 → 형식 → `Chat(화면, 기록 안 함, 콜백 없음, 답 JSON)` |

**고친 것** — `Assets/ResearchEnemyLlm/LlmUnity/ResearchLlmUnityBackend.cs` 하나(+52 −3). 게임 파일 · 연결 줄 · Core · 본체 어셈블리는 그대로다.

1. **cuBLAS로 올린다**(`PreferCublas`). 모델을 올리기 직전에 `LlamaLib.libraryExclusion`을 `tinyblas`로 바꾼다. 패키지가 에디터가 뜰 때 넣어 둔 값(`cublas`를 뺌)을 뒤집는 것이고, 근거는 12-04 사용자 결정 Q-F4(GPU 방식 cuBLAS)다. cuBLAS 라이브러리 파일이 없으면 손대지 않는다(패키지의 빌드 기본값은 cuBLAS를 싣지 않는다).
2. **배치 크기 2048**. 확인 프로그램이 쓴 LlamaLib 기본값이다.
3. 실행기 설명 줄(`Describe`)에 올라온 라이브러리 이름을 더했다. 준비됐을 때 cuBLAS가 아니면 콘솔에 경고 한 줄을 남긴다.

**확인한 것**

| 확인 | 결과 | 출력 |
|---|---|---|
| 고친 실행기의 형 검사(Unity가 만든 진짜 패키지 어셈블리에 대고. 에디터 · Windows 빌드 · 그 밖의 조건 셋) | 오류 0, 경고 0 | `results/core_port/20261211_f23_unity/typecheck.txt` |
| 네이티브 라이브러리 견줌 | 다섯 파일 같음 | 같은 폴더의 `libs.txt` |

**확인하지 못한 것**

1. 고친 파일을 Unity가 컴파일한 것. 사용자의 에디터가 열려 있어 배치 컴파일을 돌리지 않았다(에디터가 초점을 받으면 다시 컴파일한다). 형 검사는 Unity의 컴파일이 아니다.
2. 게임 안에서 모델이 올라오는지, cuBLAS로 올라오는지, 답이 오는지(U4).
3. 같은 화면에 같은 답(U5), 지연(U7), LLM 없이 복귀(U6).
4. 빌드(IL2CPP 포함).
5. GPU 메모리. 확인할 때 12GB 가운데 8GB가 쓰이고 있었다. 4B 모델(2.7GB + 문맥)이 다 올라가지 않으면 요청이 느려진다.

**사용자가 할 일**

| # | 할 일 | 무엇을 보나 |
|---|---|---|
| 1 | 메뉴 `ProjectL/Research/LLM 묻는 길`이 `패키지로 묻기 (기본)`인지 보고, 조정 에셋의 Decision Model을 `TacticalLlmReckless`로 두고 재생. 스테이지 하나를 끝까지 | 첫 적 턴에 콘솔의 `[새 룰 LLM] 실행기 준비 n초: LLM for Unity(LlamaLib v2.0.5, …cublas…)` 줄. 왼쪽 위 겹쳐 그리기의 채택 · 갈림 줄. 기다리는 동안 화면이 멈추지 않는가. 끝까지 가는가(U4) |
| 2 | 메뉴를 `끔 (룰의 선택)`으로 바꿔 짧게 한 번 더 재생 | 기다림 없이 룰대로 두는가(U6) |
| 3 | 메뉴와 Decision Model을 원래 값으로 | — |

- 기록은 `LLMTest/results/unity_llm/날짜_시각/`에 남는다. 그 기록으로 U5 · U7을 센다.
- 저장소에는 추적되지 않는 `Assets/StreamingAssets/LlamaLib-v2.0.5/`(3.9GB)와 그 `.meta`가 생겼다. 지시 없이는 커밋하지 않는다.

### 9.8 첫 에디터 재생 — U5 · U7 (2026-12-11 02:35, 사용자 재생 뒤)

**상태: 게임 안에서 LLM이 답했고, 같은 요청에 게임 밖(측정에 쓴 실행기)과 글자까지 같은 답이 나온다(U5 15/15). 요청은 게임 밖보다 2.2배 느리다. 사용자가 끊김과 지연을 보고했고, 줄이는 안은 결정 대기다(Q-G6). 스테이지를 끝까지 두지는 않았다(U4 미완).**

- 사용자 보고: "첫 턴이 좀 많이 끊기는데. 유닛 간 딜레이도 심하고".
- 재생 둘: `results/unity_llm/20261211_023518`(요청 12, 결정 8), `20261211_023712`(요청 5, 결정 2). 종류는 `TacticalLlmReckless`다. 둘 다 도중에 재생을 멈췄다(마지막 요청은 "게임이 끝났다"로 끊겼다).
- U6(LLM 없이 복귀)을 했는지는 기록으로 알 수 없다(끈 재생은 폴더를 남기지 않는다).

| 본 것 | 값 |
|---|---|
| 올라온 라이브러리 | `llamalib_win-x64_cublas.dll`(§9.7의 고침 1이 들었다). 올리는 명령은 `-np 1 -c 8192 -b 2048 -ngl 99 -fa off`다 |
| 모델을 올린 시간 | 14.5초, 9.4초. 첫 요청이 그만큼 줄에서 기다렸다 |
| 요청 | 답이 온 것 15개, 못 읽은 답 0, 오류 0(재생을 멈출 때 끊긴 2개는 뺐다) |
| 결정 | 10개: 채택 3, 갈림 4, 묶음이 하나뿐 3 |
| **U5 같은 화면에 같은 답** | **15/15 글자까지 같다.** 게임이 남긴 (지시문, 화면, 형식)을 게임 밖 확인 프로그램에 그대로 다시 물었다. 측정의 저장한 답에 이미 있던 요청은 0개다 |
| **U7 요청 하나의 시간** | 게임 안 가운데값 3,112ms(2,858~4,614) 대 게임 밖 1,397ms. 입력을 읽는 속도 572 대 1,378토큰/초, 답을 쓰는 속도 18.0 대 40.6토큰/초 |
| 측정 때의 시간(견줌용) | 입력이 1,100~1,600토큰인 요청 2,526개의 가운데값 1,870ms |
| 유닛 하나를 정하는 데 든 시간 | 물은 결정 7개: 5.9~9.2초(가운데값 6.4초). 요청 둘의 합이다 |

- 출력: `results/core_port/20261211_f23_unity/u5_same_answer.txt`(도구 `u5_same_answer.py`, CPU 기록 `cpu_u5.tsv`: 표본 3, 최대 16.0%).
- 게임 밖의 값은 에디터를 켜 둔 채(재생은 멈춘 상태) 같은 PC에서 잰 것이다.

**읽은 것**

1. **넣은 AI가 잰 AI다.** 라이브러리가 같은 파일이고(§9.7), 같은 요청에 같은 답이 나왔다. 표본은 15개다.
2. **느린 까닭은 GPU를 게임 화면과 나눠 쓰는 것으로 본다(추정).** 입력 읽기와 답 쓰기가 같은 비율(2.3~2.4배)로 느리다. 프로젝트의 품질 설정은 수직 동기 0이고 게임 코드에 프레임 상한이 없어서 게임이 프레임을 제한 없이 그린다(12-06 속도 세션의 기록: 전투에서 초당 252~310장). 끊김도 같은 까닭으로 본다: LLM이 GPU를 쓰는 동안 그리기가 밀린다. 프레임 시간은 재지 않았다.
3. GPU 메모리가 넘쳐서 느렸을 가능성은 가르지 못했다(재생 전에 12GB 가운데 8GB가 쓰이고 있었고 모델이 3.5GB쯤 쓴다).
4. 첫 적 턴이 유난히 끊긴 것은 모델을 그때 올리기 때문이기도 하다(10~14초, 첫 요청은 입력 읽기도 398토큰/초로 더 느렸다).

**결정 받을 것 Q-G6: 지연과 끊김을 어떻게 줄이나**

| 안 | 무엇 | 기대 | 걸리는 점 |
|---|---|---|---|
| **가** | LLM에 묻는 재생에서는 프레임 상한을 60으로 둔다(연구용 폴더의 본체가 걸고, 끝나면 되돌린다. 게임 파일은 그대로) | 요청이 게임 밖 값(1.4초)에 가까워져 유닛 하나에 3초쯤. 끊김도 준다 | 기대값은 재 본 것이 아니다. 까닭 2가 맞는지 가르는 실험이기도 하다 |
| **나** | 모델을 게임이 시작할 때 미리 올린다(에디터 메뉴와 실행 인자로 켠다) | 첫 적 턴의 10~14초 기다림과 끊김이 플레이어의 첫 턴 쪽으로 옮겨 간다 | 켜 두면 LLM 종류가 아닌 재생에서도 모델이 GPU 메모리를 쓴다 |
| 다 | 한 순서로만 묻기, 또는 프롬프트 캐시 켜기 | 절반, 또는 입력 읽기의 대부분이 준다 | 잰 설정이 아니다(Q-G1 두 순서, 12-04 Q-F4 캐시 끔). 권하지 않는다 |

- 권장은 가와 나를 함께 넣는 것이다. 둘의 효과는 기록에서 따로 읽힌다(가는 요청의 `ms`, 나는 첫 요청의 `queuedMs`).

### 9.9 프레임 상한과 모델 미리 올리기 (2026-12-11 03시, 사용자 "일단 둘 다 넣어봐")

**상태: Q-G6 = 가와 나를 함께. 코드를 넣었고 형 검사를 통과했다. Unity의 컴파일과 재생은 아직이다(사용자의 에디터가 열려 있다). 여기서 멈춘다: 다음은 사용자의 재생이다.** 커밋하지 않았다.

- 사용자 물음 "프레임 상한 60으로 잡아도 보이는 뷰는 문제없나?"에 답하려고 게임 화면 코드를 훑었다(검토가 아니다): 시간(`deltaTime`)을 쓰는 줄이 340곳이고, 프레임마다 고정 비율로 움직이는 줄은 게임 화면 쪽에서 찾지 못했다. `Time.frameCount`는 같은 프레임인지 가리는 데 쓰인다. 12-06에 사용자가 60 상한 빌드로 플레이한 적이 있다. 움직임의 속도는 그대로이고 부드러움이 준다(모니터 165Hz).

**넣은 것**(모두 `Assets/ResearchEnemyLlm/`. 게임 파일 · 연결 줄 · Core는 그대로다. 답은 바뀌지 않는다)

| 파일 | 내용 |
|---|---|
| `ResearchLlmConfig.cs` (+88) | 설정 둘. **프레임 상한**: 실행 인자 `-researchLlmFrameCap 장수|off` → 에디터 메뉴 → 60. **미리 올리기**: 실행 인자 `-researchLlmPreload on|off` → 에디터 메뉴 → 에디터는 자동, 빌드는 끔. 자동은 조정 에셋 `EnemyAiTuning_Default.asset`의 Decision Model이 LLM 종류(5 · 6)일 때만 미리 올린다(에셋은 읽기만 한다) |
| `ResearchLlmHost.cs` (+113 −25) | ① 패키지의 실행기로 모델을 올리기 시작할 때 `QualitySettings.vSyncCount = 0` · `Application.targetFrameRate = 상한`을 걸고, 재생이 끝나거나 모델을 올리지 못하면 걸기 전의 값으로 되돌린다. 가짜 실행기에는 걸지 않는다. 이미 같거나 더 낮게 묶여 있으면 손대지 않는다. ② 미리 올리기가 켜져 있으면 첫 프레임에 모델을 올리기 시작한다. 기록 폴더는 지금처럼 첫 요청이 올 때 만든다. ③ 답을 기다리는 동안과 모델을 올리는 동안의 프레임 수 · 가장 긴 프레임을 센다. ④ 겹쳐 그리기는 모델을 올리기 시작하면 보인다 |
| `ResearchLlmLog.cs` (+33 −4) | `meta.json`에 `frameCap` · `preload`와 그 출처, 요청 줄에 `frames` · `maxFrameMs`, 새 파일 `load.json`(올린 시간, 올라온 라이브러리, 미리 올렸나, 올리는 동안의 프레임, 건 상한) |
| `ResearchLlmOverlay.cs` (+88) | 에디터 메뉴 둘: `ProjectL/Research/LLM 프레임 상한`(60장 · 82장 · 120장 · 걸지 않음), `ProjectL/Research/LLM 모델 미리 올리기`(자동 · 늘 · 끔) |

**확인한 것**

| 확인 | 결과 | 출력 |
|---|---|---|
| 두 어셈블리의 형 검사(Unity가 만든 Core · 패키지 어셈블리에 대고. 본체는 에디터 · Windows 빌드, 패키지 쪽도 둘) | 오류 0, 경고 0 | `results/core_port/20261211_f23_unity/typecheck2.txt`(도구 `typecheck_all.py`) |
| 줄 끝 | 고친 다섯 파일 모두 LF 그대로 | — |

**확인하지 못한 것**

1. Unity의 컴파일(에디터가 초점을 받으면 다시 컴파일한다).
2. 상한이 걸리는지, 요청이 빨라지는지, 끊김이 주는지, 미리 올리기가 도는지. 모두 다음 재생의 기록으로 본다.
3. 에디터의 게임 창에서 `Application.targetFrameRate`가 듣는지(Unity 문서로는 듣는다. 재생에서 본다).

**다음 재생에서 볼 것**(선은 재생 전에 적는다)

| # | 볼 것 | 어디서 | 기대 |
|---|---|---|---|
| P1 | 상한이 걸렸나 | 콘솔의 `[새 룰 LLM] 프레임 상한 60장` 줄, 요청 줄의 `frames`(기다린 시간 × 60에 가까운가) | 걸린다 |
| P2 | 요청 하나의 시간 | 요청 줄의 `ms` 가운데값 | 첫 재생 3,112ms보다 짧다. 게임 밖 1,397ms의 1.5배(2,100ms) 안이면 까닭 2(GPU를 그리기와 나눠 씀)가 맞는 것으로 읽는다. 그대로 3초 안팎이면 까닭이 다른 데 있다(GPU 메모리 등) |
| P3 | 미리 올리기 | `load.json`의 `preload`, 첫 요청의 `queuedMs` | 첫 요청이 모델을 기다리지 않는다(첫 재생 14.6초 · 9.4초 → 1초 안) |
| P4 | 끊김 | 요청 줄의 `maxFrameMs`, `load.json`의 `maxFrameMs`, 사용자의 눈 | 보고(견줄 앞 값이 없다) |
| P5 | GPU 메모리 | 재생 동안 1초마다 적은 `nvidia-smi` 기록 | 12GB에 닿으면 넘친 것으로 읽는다 |
| P6 | 답 | 요청을 게임 밖에 다시 물음(`u5_same_answer.py`) | 모두 같다 |

### 9.10 상한과 미리 올리기를 넣은 뒤의 재생 — P1 ~ P6 (2026-12-11 05:03, 사용자 "넘겼어")

**상태: 상한과 미리 올리기는 돈다. 답을 기다리는 동안의 끊김은 없어졌고 첫 적 턴은 모델을 기다리지 않는다. 요청은 3.1초에서 2.4초로 줄었지만 미리 적은 선(2.1초)에 못 미쳤고, 게임 밖의 2.3배인 것은 그대로다. 느린 까닭은 아직 가르지 못했다.** 커밋하지 않았다.

- 재생: `results/unity_llm/20261211_050301`(요청 22, 결정 21: 채택 5 · 갈림 7 · 묶음이 하나뿐 9). 그 앞 03:38의 재생은 LLM에 묻기 전에 멈춰 기록 폴더가 없다(콘솔 줄만 있다).
- Unity의 컴파일: 03:23에 에디터가 §9.9의 코드를 다시 컴파일했고 오류 0이다.

| # | 볼 것 | 결과 | 판정 |
|---|---|---|---|
| P1 | 상한이 걸렸나 | 콘솔에 `프레임 상한 60장(기본값). 걸기 전: 수직 동기 0, 상한 -1`. 답을 기다리는 동안 초당 60.2장(가운데값) | 걸렸다 |
| P2 | 요청 하나의 시간 | 가운데값 2,370ms(2,139~3,435). 첫 재생은 3,112ms | **선(2,100ms 안)에 못 미쳤다** |
| P3 | 미리 올리기 | `load.json`의 `preload: true`, 모델 8.3초. 첫 요청이 줄에서 기다린 시간 11ms(첫 재생 14.6초 · 9.4초) | 돈다 |
| P4 | 끊김 | 답을 기다리는 동안 가장 긴 프레임 21~32ms(요청 22개). 모델을 올리는 동안은 프레임 83장에 가장 긴 프레임 5,971ms(03:38의 재생은 79장 · 6,242ms) | 기다리는 동안은 끊기지 않는다. 게임이 시작할 때 6초쯤 멈춘다 |
| P5 | GPU 메모리 | 03:04~04:04의 기록(`gpu_play2.csv`, 표본 3,553): 모델이 올라간 채로 최대 8,535MiB. 05:03의 재생 동안은 기록하지 않았다(기록이 04:04에 끝났다) | 그 구간에서는 넘치지 않았다 |
| P6 | 답 | 요청 22개를 게임 밖에 다시 물어 22/22 글자까지 같다(`u5_same_answer_play3.txt`) | 같다 |

- 유닛 하나를 정하는 데 든 시간(물은 결정 11개): 4.4~6.9초, 가운데값 4.7초(첫 재생 6.4초).

**P2를 다시 읽으면 — 상한이 요청을 빠르게 했다고 말할 수 없다**

| | 첫 재생(02:35, 상한 없음) | 이번 재생(05:03, 상한 60) |
|---|---|---|
| 게임 안 요청 시간 | 3,112ms | 2,370ms |
| 같은 요청을 게임 밖에서 | 1,397ms | 1,018ms |
| 게임 안 ÷ 게임 밖 | 2.2배 | 2.3배 |
| 입력을 읽는 속도(게임 안 대 밖) | 572 대 1,378토큰/초 | 765 대 1,872토큰/초 |
| 답을 쓰는 속도(게임 안 대 밖) | 18.0 대 40.6토큰/초 | 24.1 대 56.4토큰/초 |
| 그때 다른 프로그램이 쓰던 GPU 메모리 | 7~8GB | 4.5GB쯤 |

- 게임 밖의 값도 함께 빨라졌다(다른 프로그램이 GPU를 덜 쓰던 때다). 게임 안과 밖의 비는 그대로다. 그러니 이번에 줄어든 0.7초가 상한 덕인지, 다른 프로그램이 GPU를 덜 써서인지 가를 수 없다.
- §9.8의 까닭 2(프레임 상한 없는 그리기와 GPU를 나눠 씀)는 미리 적은 선으로 **받쳐지지 않았다.** 상한이 한 일로 확인된 것은 기다리는 동안의 프레임이 고르다는 것뿐이다.
- 남는 후보: ① 상한 60에서도 에디터의 그리기(게임 창 · 씬 창)가 GPU의 절반쯤을 쓴다, ② 그리기와 상관없이 Unity 프로세스 안이라 느리다(Unity의 스레드와 LLM의 스레드 16개가 CPU를 다툼 등). 재지 않았다.

**다음에 재는 것**(코드와 도구를 넣었다. 답은 바뀌지 않는다)

| 재는 것 | 어떻게 | 무엇을 가르나 |
|---|---|---|
| 올리기를 시작하는 호출이 메인 스레드를 잡은 시간 | `ResearchLlmHost.BeginLoad`가 재서 콘솔 줄과 `load.json`의 `loadCallMs`에 적는다(`ResearchLlmHost.cs` · `ResearchLlmLog.cs`, 형 검사 `typecheck3.txt` 오류 0) | 게임이 시작할 때의 6초 멈춤이 패키지가 네이티브 라이브러리를 올리는 시간인지, 게임의 씬 읽기인지 |
| Unity 프로세스의 그리기 몫과 계산 몫 | Windows의 성능 카운터 "GPU Engine"을 3초쯤마다 적는 `gpu_engine_log.ps1`(05:11부터 90분, `gpu_engine_play4.tsv`) | 후보 ①인지 ②인지: 답을 기다리는 동안 Unity의 그리기 몫이 크면 ①이다 |

### 9.11 느린 까닭과 시작할 때 멈추는 까닭 — 재서 가름 (2026-12-11 05:22, 사용자 "재생했어")

**상태: 두 까닭을 재서 갈랐다. 시작할 때의 멈춤을 없애는 고침과, 답을 기다리는 동안만 상한을 더 낮추는 선택 메뉴를 넣었다. 형 검사를 통과했고 Unity의 컴파일과 재생은 아직이다. 여기서 멈춘다: 다음은 사용자의 재생이다.** 커밋하지 않았다.

- 재생: `results/unity_llm/20261211_052256`(요청 24, 답 24, 결정 21: 채택 10 · 갈림 4 · 묶음이 하나뿐 7). 상한 60, 미리 올림.
- GPU 몫의 기록: `results/core_port/20261211_f23_unity/gpu_engine_play4.tsv`(도구 `gpu_engine_log.ps1`. Windows의 성능 카운터 "GPU Engine"을 3초쯤마다 읽어 프로세스와 엔진 종류로 나눠 적는다).

**까닭 1 — 요청이 느린 것: 에디터의 그리기가 상한 60에서도 GPU의 절반 가까이를 쓴다**

| 때 | Unity의 그리기 몫 | Unity의 계산(LLM) 몫 | 다른 프로세스 |
|---|---|---|---|
| 재생 전(에디터만 열림) | 0.5% | 0 | — |
| 재생 중, 묻지 않을 때(상한 60) | 평균 45.9%(38~52%) | 4.8% | 그리기 11.1% · 그 밖 25.6% |
| 답을 기다리는 동안 | 평균 69.2% | 평균 92.0% | 그리기 27.8% · 그 밖 31.4% |

- §9.10의 후보 ①이 맞다. 그리기만으로 GPU의 절반쯤이 차 있어서 LLM의 계산이 제 속도의 절반쯤으로 돈다.
- 다른 프로그램도 GPU를 쓰고 있었다(영상 재생으로 보이는 몫 등). 이번 재생의 요청 가운데값은 2,901ms(입력 읽기 630토큰/초, 답 쓰기 19.5토큰/초)로 05:03의 2,370ms보다 느렸다. 물은 결정 하나는 가운데값 5.8초였다.
- 몫의 합이 100%를 넘는 것은 엔진 종류마다 따로 재는 값이기 때문이다. 그리기와 계산이 같은 GPU를 번갈아 쓰는 정도를 견주는 데만 쓴다.
- 빌드에서는 재지 않았다. 12-06의 빌드는 상한 없이 전투에서 초당 252~310장이었으므로 60장이면 그리기 몫이 에디터보다 작을 것으로 본다(추정).

**까닭 2 — 게임이 시작할 때 멈추는 것: 실행기가 올리기를 시작하는 호출이 메인 스레드를 5.9초 잡는다**

- `load.json`의 `loadCallMs` 5,866ms(가장 긴 프레임 9,699ms, 올리는 동안 프레임 48장, 모델 12.1초). 게임의 씬 읽기가 아니라 LLM 쪽이다.
- 그 호출 안에서 패키지가 메인 스레드로 하는 일이 둘이다. ① `model` 속성에 경로를 넣을 때 모델 파일의 머리(GGUF)를 통째로 읽는다(어휘 수십만 줄을 하나씩). 그 코드만 떼어 .NET 8에서 재면 0.66~0.91초다(에디터의 Mono에서는 재지 않았다. 더 걸릴 것으로 본다). ② 컴포넌트가 켜질 때 네이티브 라이브러리(cuBLAS와 CUDA 런타임, 1.3GB쯤)를 올린다. 둘의 몫은 가르지 못했다.
- 첫 재생에서 사용자가 본 "첫 턴이 많이 끊긴다"의 큰 몫이 이것으로 보인다(그때는 첫 적 턴에 올렸다).

**고친 것**(모두 `Assets/ResearchEnemyLlm/`. 게임 파일 · 연결 줄 · Core는 그대로다. 답은 바뀌지 않는다)

| 파일 | 내용 |
|---|---|
| `LlmUnity/ResearchLlmUnityBackend.cs` | 올리기를 두 걸음으로 나눴다. ① `Load`는 네이티브 라이브러리를 다른 스레드에서 미리 올리기만 시작한다(`new LlamaLib(gpu)`). ② 그 일이 끝난 프레임에 컴포넌트를 켠다(라이브러리가 이미 프로세스에 있어 금방 끝날 것으로 본다). 미리 올린 것은 모델이 준비된 뒤에 닫는다. 모델 경로는 패키지의 `model` 속성 대신 직렬화 칸 `_model`에 바로 넣어 머리 읽기를 건너뛴다(읽어서 얻는 문맥 상한 · 임베딩 전용 여부는 쓰지 않는다. 문맥 8192는 모델의 상한 262,144 아래다). 칸을 찾지 못하면 속성으로 넣는다 |
| `ResearchLlmHost.cs` · `ResearchLlmLog.cs` | 올리는 동안 실행기를 부르는 데 메인 스레드가 쓴 시간의 합과 가장 긴 한 번을 재서 콘솔 줄과 `load.json`(`loadCallMs` · `loadCallLongestMs`)에 적는다 |
| `ResearchLlmConfig.cs` · `ResearchLlmHost.cs` · `ResearchLlmOverlay.cs` | **답을 기다리는 동안의 상한**(선택. 기본은 따로 두지 않음): 메뉴 `ProjectL/Research/LLM 프레임 상한`의 "답을 기다리는 동안: 30장 · 20장", 실행 인자 `-researchLlmWaitFrameCap 장수|off`. 요청을 보낸 프레임에 낮추고 답을 받아 더 보낼 것이 없으면 되돌린다. `meta.json`에 `waitFrameCap`이 남는다 |

- 형 검사: 오류 0, 경고 0(`typecheck4.txt`).

**확인하지 못한 것**

1. Unity의 컴파일과, 두 걸음으로 나눈 올리기가 게임 안에서 도는 것. 네이티브 라이브러리 객체를 둘 만드는 길이라(미리 올린 것과 컴포넌트의 것) 재생에서 처음 돈다.
2. 시작할 때의 멈춤이 실제로 줄어드는지(`loadCallLongestMs`와 가장 긴 프레임으로 본다).
3. 기다리는 동안 30장으로 낮추면 요청이 얼마나 빨라지는지, 눈에 거슬리지 않는지.

**다음 재생에서 볼 것**(선은 재생 전에 적는다)

| # | 볼 것 | 기대 |
|---|---|---|
| S1 | `load.json`의 `loadCallLongestMs` | 500ms 아래(앞 값 5,866ms). 넘으면 메인 스레드에 남은 일이 더 있다 |
| S2 | 올리는 동안 가장 긴 프레임 | 보고(게임의 씬 읽기가 섞여 있다. 앞 값 9,699ms · 5,971ms · 6,242ms) |
| S3 | 답 | 게임 밖에 다시 물어 모두 같다 |
| S4 | (메뉴에서 "답을 기다리는 동안: 30장"을 골랐을 때) 요청의 `ms` 가운데값 | 같은 날 상한 60의 값(2,370~2,901ms)보다 짧다. 그리기 몫이 절반으로 주는 만큼이면 2초 안팎으로 어림한다(재 본 값이 아니다). GPU 몫의 기록으로 그리기 몫이 준 것을 함께 본다 |

### 9.12 두 걸음으로 올린 뒤의 재생 — S1 ~ S3 (2026-12-11 05:39, 사용자 "재생했어")

**상태: 시작할 때 LLM 때문에 멈추던 것이 없어졌다(S1 넘음). 답은 게임 밖과 같다(S3 넘음). 요청의 시간은 그대로다(2.9초, 게임 밖의 2.3배): 답을 기다리는 동안의 상한은 고르지 않은 재생이라 S4는 재지 못했다.** 커밋하지 않았다.

- 재생: `results/unity_llm/20261211_053943`(요청 30, 답 30, 결정 22: 채택 8 · 갈림 8 · 묶음이 하나뿐 6). 상한 60, 미리 올림, 기다리는 동안의 상한은 따로 두지 않음(기본).
- Unity의 컴파일: 에디터 로그의 컴파일 오류 0. §9.11의 코드가 게임 안에서 돌았다(cuBLAS로 올라옴).

| # | 볼 것 | 결과 | 판정 |
|---|---|---|---|
| S1 | 올리는 동안 실행기가 메인 스레드를 잡은 가장 긴 한 번 | 8ms(합 10ms). 앞 재생은 5,866ms | **넘음**(선 500ms 아래) |
| S2 | 올리는 동안 가장 긴 프레임 | 2,680ms(앞 값 9,699 · 5,971 · 6,242ms). 프레임 84장, 모델 7.0초(앞 값 12.1초) | 보고. 남은 2.7초는 실행기가 아니다(게임이 시작하며 씬을 읽는 때로 본다. 가르지 않았다) |
| S3 | 답 | 요청 30개를 게임 밖에 다시 물어 30/30 글자까지 같다(`u5_same_answer_play5.txt`) | **넘음** |
| S4 | 답을 기다리는 동안 30장 | 고르지 않았다 | 재지 못함 |

- 요청 하나: 가운데값 2,870ms(1,731~4,136), 입력 읽기 642토큰/초 · 답 쓰기 20.2토큰/초. 같은 요청의 게임 밖 값은 1,240ms다(2.3배).
- 답을 기다리는 동안: 초당 60.1장, 가장 긴 프레임 가운데값 26.5ms · 최대 105ms.
- 물은 결정 하나: 가운데값 5.7초(3.5~8.3초).
- GPU 몫: 묻지 않을 때 Unity의 그리기 50.3%, 답을 기다리는 동안 그리기 78.6% · 계산 91.1%. 다른 프로세스는 그리기 6~14% · 그 밖 21~26%. §9.11의 까닭 1과 같은 모양이다.
- 05:22의 재생(§9.11)의 요청 24개도 게임 밖에 다시 물었다: 24/24 같다(`u5_same_answer_play4.txt`).

**12-11의 재생 넷을 모으면**

| 재생 | 설정 | 요청 | 게임 밖과 같은 답 | 요청 가운데값 | 같은 요청의 게임 밖 | 물은 결정 하나 |
|---|---|---|---|---|---|---|
| 02:35 · 02:37 | 상한 없음, 첫 요청 때 올림 | 15 | 15/15 | 3,112ms | 1,397ms | 6.4초 |
| 05:03 | 상한 60, 미리 올림 | 22 | 22/22 | 2,370ms | 1,018ms | 4.7초 |
| 05:22 | 같음 | 24 | 24/24 | 2,901ms | 1,559ms | 5.8초 |
| 05:39 | 같음 + 두 걸음으로 올림 | 30 | 30/30 | 2,870ms | 1,240ms | 5.7초 |

- **같은 화면에 같은 답(U5): 91/91.** 넣은 AI가 잰 AI다.
- 게임 안은 늘 게임 밖의 2.2~2.3배다(05:22만 1.9배). 게임 밖의 값이 재생마다 다른 것은 그때 다른 프로그램이 GPU를 쓰던 정도가 달라서다.
- 못 읽은 답 0, 시간 초과 0(재생을 멈출 때 끊긴 요청은 뺐다).

**남은 것**

1. S4: 메뉴에서 "답을 기다리는 동안: 30장"을 고른 재생.
2. U4: 스테이지 하나를 끝까지 둔 재생은 아직 없다(가장 긴 재생이 요청 30개, 결정 22개다).
3. U6: LLM 없이 복귀하는 재생을 했는지 기록으로는 알 수 없다.
4. 빌드에서의 지연.

### 9.13 답을 기다리는 동안 30장 — S4 (2026-12-11 05:52, 사용자 "재생 끝났어")

**상태: S4를 넘었다. 답을 기다리는 동안만 30장으로 낮추면 요청이 2.9초에서 2.3초로 줄고, 게임 밖과의 비가 2.3배에서 1.6배로 준다. 답은 게임 밖과 같다.** 기본값으로 둘지는 사용자가 눈으로 보고 정한다(결정 대기). 커밋하지 않았다.

- 재생: `results/unity_llm/20261211_055252`(요청 20, 답 20, 결정 14: 채택 6 · 갈림 4 · 묶음이 하나뿐 4. 룰과 다른 수 4). 상한 60, 미리 올림, 답을 기다리는 동안 30장(에디터 메뉴).
- 사용자는 그 전까지 `ProjectL/Research`의 메뉴를 모두 기본값으로 두고 재생했다(재생 기록의 `meta.json`과 맞다).

| 본 것 | 상한 60만(05:22 · 05:39) | 기다리는 동안 30장(05:52) |
|---|---|---|
| 요청 하나(가운데값) | 2,901 · 2,870ms | **2,261ms**(1,862~3,561) |
| 입력을 읽는 속도 | 630 · 642토큰/초 | 963토큰/초 |
| 답을 쓰는 속도 | 19.5 · 20.2토큰/초 | 27.5토큰/초 |
| 같은 요청의 게임 밖 | 1,559 · 1,240ms | 1,410ms |
| 게임 안 ÷ 게임 밖 | 1.9 · 2.3배 | **1.6배** |
| 물은 결정 하나(가운데값) | 5.8 · 5.7초 | **4.7초**(3.8~6.8) |
| 답을 기다리는 동안의 프레임 | 초당 60장, 가장 긴 프레임 26~31ms | 초당 30.3장, 가장 긴 프레임 46.5ms(최대 64ms) |
| 답을 기다리는 동안 Unity의 그리기 몫 | 69.2 · 78.6% | 51.0% |
| 답을 기다리는 동안 Unity의 계산 몫 | 92.0 · 91.1% | 79.9% |

- **S4: 넘음.** 미리 적은 선은 "같은 날 상한 60의 값(2,370~2,901ms)보다 짧다"였고 2,261ms다. 어림(2초 안팎)보다는 조금 길다.
- **답: 20/20 글자까지 같다**(`u5_same_answer_play6.txt`). 12-11의 재생 다섯을 모으면 **111/111**이다.
- 시작할 때: 실행기가 메인 스레드를 잡은 가장 긴 한 번 11ms, 올리는 동안 가장 긴 프레임 3,269ms, 모델 8.1초. §9.12와 같은 모양이다(S1이 다시 넘었다).
- 묻지 않을 때의 Unity 그리기 몫이 27.6%로 앞 재생(45.9 · 50.3%)보다 낮았다. 까닭은 가르지 않았다(표본 12개. 화면의 구성이 달랐을 수 있다).
- 게임 밖의 값을 잴 때 PC 전체 CPU가 66.6~76.6%였다(표본 3개, 90%를 넘은 표본 없음. 사용자가 다른 일을 하던 때로 본다). 게임 밖의 값이 그만큼 길게 나왔을 수 있다.
- 스테이지를 끝까지 뒀는지는 기록으로 알 수 없다(마지막 요청은 끊기지 않고 답을 받았다).

**결정 받을 것 Q-G7: 답을 기다리는 동안의 상한을 기본값으로 둘 것인가**

| 안 | 무엇 | 따라오는 것 |
|---|---|---|
| **가** | 기본값을 30장으로 바꾼다 | 유닛 하나에 4.7초쯤. 적이 고르는 동안 화면이 30장이다 |
| 나 | 지금처럼 따로 두지 않는다(메뉴에서 고를 때만) | 유닛 하나에 5.7초쯤. 화면은 내내 60장이다 |
| 다 | 20장도 재 본 뒤에 정한다 | 재생 한 번이 더 든다 |

- 사용자의 눈 판단이 먼저다(30장이 거슬리는가). 권장은 거슬리지 않았다면 가다.

### 9.14 Q-G7의 답 — 30장은 카메라 이동에서 티가 난다 (2026-12-11 06시)

**상태: Q-G7 = 나(기본값으로 두지 않는다). 사용자의 눈 판단이다: "30장으로 두면, 카메라 이동 같은 데서 티가 너무 많이나는데". 선택 메뉴의 동작을 "화면이 멈춰 있을 때만 낮춘다"로 고쳤다. 형 검사를 통과했고 Unity의 컴파일과 재생은 아직이다.** 커밋하지 않았다.

- 기본값은 그대로다(답을 기다리는 동안의 상한을 따로 두지 않는다). §9.13의 값(요청 2.3초, 유닛 하나 4.7초)은 화면과 맞바꾼 값이라 기본으로 삼지 않는다.

**고친 것**(`Assets/ResearchEnemyLlm/`. 답은 바뀌지 않는다. 메뉴에서 고르지 않으면 동작도 그대로다)

| 파일 | 내용 |
|---|---|
| `ResearchLlmHost.cs` | 답을 기다리는 동안의 상한은 **화면이 멈춰 있을 때만** 건다. 카메라가 움직였거나(자리 · 방향 · 줌이 앞 프레임과 다름), 마우스를 움직이거나 누르거나 굴렸거나, 키를 누르고 있으면 움직이는 것으로 보고, 그 뒤 0.5초까지는 재생 내내의 상한(60장)으로 둔다 |
| `ResearchLlmOverlay.cs` | 메뉴 글자를 "답을 기다리는 동안(화면이 멈춰 있을 때만): 30장 · 20장"으로 |
| `ResearchLlmConfig.cs` | 설명 글 |

- 형 검사: 오류 0, 경고 0(`typecheck5.txt`).

**확인하지 못한 것**

1. Unity의 컴파일과 재생.
2. 카메라를 움직일 때 60장으로 돌아오는 것이 눈에 매끄러운지(사용자의 눈).
3. 게임이 카메라를 스스로 조금씩 흔들거나 움직이고 있으면 늘 움직이는 것으로 보여 낮춰지지 않는다. 요청 줄의 `frames`로 안다(기다린 시간 × 30에 가까우면 낮춰진 것이고 × 60에 가까우면 낮춰지지 않은 것이다).
4. 얻는 것은 사용자가 화면을 가만히 둔 시간만큼이다. 카메라를 계속 움직이면 §9.12의 값(요청 2.9초)과 같아진다.

### 9.15 화면이 멈춰 있을 때만 낮춘 재생, 그리고 §9.13의 정정 (2026-12-11 06:04, 사용자 "재생했어")

**상태: 고친 동작은 돈다(카메라나 마우스가 움직이면 60장으로 돌아온다). 그런데 이 재생 안에서 30장으로 기다린 요청이 60장으로 기다린 요청보다 빠르지 않았다. §9.13의 "30장으로 낮추면 요청이 2.3초로 준다"는 까닭을 잘못 짚었을 가능성이 크다: 05:52의 재생부터 Unity의 그리기 자체가 가벼워져 있었다.** 답은 게임 밖과 같다. 커밋하지 않았다.

- 재생: `results/unity_llm/20261211_060408`(요청 35, 답 34, 결정 19: 채택 11 · 갈림 7 · 묶음이 하나뿐 1. 룰과 다른 수 4). 상한 60, 미리 올림, 답을 기다리는 동안(화면이 멈춰 있을 때만) 30장.
- Unity의 컴파일: 오류 0. 시작할 때 실행기가 메인 스레드를 잡은 가장 긴 한 번 14ms(S1이 세 번째로 넘었다).
- 답: 34/34 글자까지 같다(`u5_same_answer_play7.txt`. 게임 밖을 잴 때 CPU 표본 4개, 47.0~61.5%). 12-11의 재생 여섯을 모으면 **145/145**다.

**이 재생 안에서**

| 답을 기다리는 동안의 장수 | 요청 | 입력을 읽는 속도 | 답을 쓰는 속도 |
|---|---|---|---|
| 내내 30장쯤(초당 36장 아래) | 6 | 847토큰/초 | 24.6토큰/초 |
| 섞임(36~54장) | 14 | 841토큰/초 | 23.6토큰/초 |
| 내내 60장쯤(54장 위) | 14 | 891토큰/초 | 25.3토큰/초 |

- 요청마다의 초당 장수는 30~58장으로 흩어졌다(사용자가 기다리는 동안 화면을 자주 움직였다). 고친 동작이 도는 것이다.
- 초당 장수와 속도의 상관은 입력 읽기 0.20 · 답 쓰기 0.12다. **장수를 낮춘 요청이 빠르지 않다.**
- Unity의 그리기 몫(GPU 몫의 기록과 겹친 요청 19개)과 입력 읽기 속도의 상관은 −0.81이다. 그리기 몫이 클수록 느리다는 §9.11의 까닭 1은 그대로 선다.
- 초당 장수와 그리기 몫의 상관은 −0.13이다. 장수를 절반으로 낮춰도 그 카운터의 그리기 몫은 줄지 않았다(30장쯤 65.0%, 60장쯤 61.0%). 까닭은 모른다(LLM이 GPU를 쓰는 동안에는 프레임 하나를 그리는 시간이 늘어나, 장수가 줄어도 그리기가 GPU를 잡고 있는 시간은 비슷한 것으로 짐작한다).

**재생 사이에서 — §9.13의 정정**

| 재생 | 기다리는 동안의 장수 | 입력을 읽는 속도 | 답을 쓰는 속도 | 묻지 않을 때 Unity의 그리기 몫(분마다의 평균) |
|---|---|---|---|---|
| 05:22 | 60 | 630토큰/초 | 19.5토큰/초 | 46~54% |
| 05:39 | 60 | 642토큰/초 | 20.2토큰/초 | 34% → 47~53% |
| 05:52 | 30 | 963토큰/초 | 27.5토큰/초 | 33~35% |
| 06:04 | 30~58(섞임) | 847토큰/초 | 24.4토큰/초 | 31~38% |

- 05:52의 재생부터 묻지 않을 때의 그리기 몫이 46~54%에서 31~38%로 내려가 있다. 상한 60은 그대로이고 스테이지와 유닛도 같다(요청의 화면으로 확인). 무엇이 달라졌는지는 모른다(창의 배치, 다른 프로그램 등. 사용자에게 여쭌다).
- 06:04의 재생은 대부분 45~58장으로 기다렸는데도 847토큰/초로, 60장만 쓴 앞의 두 재생(630 · 642)보다 05:52의 재생(963)에 가깝다.
- 그러니 §9.13에서 본 빨라짐의 큰 몫은 30장이 아니라 그리기가 가벼워진 데서 왔을 가능성이 크다. **§9.13의 판정(S4 넘음)은 미리 적은 선으로는 맞지만, "30장으로 낮춰서"라는 읽는 법은 거둔다.** 30장만의 몫은 가르지 못했고, 있더라도 05:52와 06:04의 차이(963 대 847토큰/초)보다 크지 않다.
- §9.13의 Q-G7에서 가(기본값을 30장으로)를 권한 것도 거둔다. 사용자의 답(§9.14)대로 기본값은 따로 두지 않는다.

**지금 서는 것과 서지 않는 것**

| 말 | 근거 |
|---|---|
| 넣은 AI가 잰 AI다 | 같은 요청에 같은 답 145/145 |
| 게임 안의 요청은 게임 밖의 1.6~2.3배 걸린다 | 재생 여섯 |
| 느린 까닭은 그리기와 GPU를 나눠 쓰는 것이다 | 그리기 몫이 클수록 느리다(상관 −0.81), 그리기 몫이 내려간 재생 둘이 빠르다 |
| 시작할 때의 멈춤은 실행기가 메인 스레드에서 올리던 일이었고 없앴다 | 5,866ms → 8~14ms(재생 셋) |
| 미리 올리면 첫 적 턴이 모델을 기다리지 않는다 | 첫 요청이 기다린 시간 11~31ms(재생 넷) |
| 프레임 상한 60이 요청을 빠르게 한다 | **서지 않는다**(§9.10). 기다리는 동안의 프레임이 고른 것만 확인됐다 |
| 답을 기다리는 동안 30장으로 낮추면 요청이 빨라진다 | **서지 않는다**(이 절) |

**권고**: 프레임 상한을 더 만지지 않는다. 기본값(상한 60 · 미리 올리기 자동 · 기다리는 동안의 상한 없음)으로 둔다. 선택 메뉴는 남겨 두되 권하지 않는다. 남은 것은 U4(스테이지를 끝까지) · U6(LLM 없이 복귀)과, 05:52부터 그리기가 가벼워진 까닭이다.

- **더함(06시 반, 사용자의 답): "바꾸건 없음".** 05:39와 05:52의 재생 사이에 사용자가 창의 배치나 다른 프로그램을 바꾼 것은 없다. 그러니 05:52부터 그리기 몫이 내려간 까닭은 모르는 채로 남는다. 재생마다 그리기 몫이 이만큼(46~54% 대 31~38%) 달라질 수 있다는 것만 적는다. 재생 사이의 요청 시간 차이(2.3~2.9초)는 이 흔들림 안에 있다.
- **더함(06시 반): 여기까지를 커밋하고 푸시했다**(사용자 "커밋, 푸쉬 진행하고 저 파일들은 제외해"). 올린 것: `Assets/ResearchEnemyLlm/`의 고친 파일 다섯, 이 문서와 `core_port/README.md`, 인계 문서의 이 세션 줄, `results/core_port/20261211_f23_unity/`, `results/unity_llm/`(재생 일곱). 올리지 않은 것: 패키지를 설치한 `Packages/manifest.json` · `packages-lock.json`, 네이티브 라이브러리 폴더 `Assets/StreamingAssets/LlamaLib-v2.0.5/`, 조정 에셋(Decision Model 값), `TestResult.xml`, 다른 세션의 파일. 위 절들의 "커밋하지 않았다"는 그 절을 쓴 때의 상태다.

### 9.16 빌드에서 잰 것 — RB-f2.4 (2026-12-11, 빌드 측정 세션. 원본은 [빌드 측정 문서](2026-12-11-tac-llm-build-measure.md))

**상태: 빌드에서 돈다. Mono와 IL2CPP 개발 빌드에서 게임 밖과 글자까지 같은 답이 나왔고(실행 다섯, 120/120, 서로 다른 요청은 24가지), 요청은 게임 밖의 1.48 ~ 1.53배다(에디터 1.60 ~ 2.33배). 유닛 하나에 2.7 ~ 3.0초다.**

- 이 문서가 남은 일로 적은 것 가운데 채운 것: 빌드(IL2CPP 포함)와 `link.xml`(고치지 않고 그대로 됐다), 빌드에서의 지연, U6(LLM 없이 복귀. Mono 빌드에서 `-researchLlm off`로 봤다: 기다림 없이 룰대로 두고 예외 0).
- **아직 남은 것: U4(스테이지를 사람이 끝까지), 출시 조건 빌드, 유닛이 많은 전투, 다른 PC.** 빌드의 전투는 자동 재생 한 가지다.
- **그대로 빌드하면 잰 AI가 아니게 된다.** 패키지가 cuBLAS 라이브러리를 빌드에서 빼고 tinyBLAS를 싣는다. LLM 빌드는 `build_player.ps1 -Llm`으로 만든다(`core_port/autoplay/README.md`).
- §9.11이 빌드에 대해 한 추정("그리기 몫이 에디터보다 작을 것")은 확인되지 않았다. 묻지 않을 때의 몫이 30.2 · 31.3%로 미리 적은 선(31%)에 걸쳤다. GPU가 할 일이 적으면 클록을 스스로 낮춰 같은 그림의 몫이 커 보인다. 이 절 앞의 그리기 몫들도 클록을 적지 않은 값이다.
- §9.13의 "답을 기다리는 동안 그리기 몫 51.0%"에는 기록 도구가 읽기에 실패해 0으로 적은 표본이 들어 있다. 그 표본을 빼고 1초가 모두 든 표본만 보면 58%쯤이다. 그 절의 판정(S4)은 요청 시간으로 한 것이라 바뀌지 않는다.

- **더함(같은 날 저녁): 나눠 줄 빌드.** 빌드에 모델을 넣어 exe만 띄우면 LLM이 돌게 했다([빌드 측정 문서](2026-12-11-tac-llm-build-measure.md) §10). `ResearchLlmConfig`가 빌드 안의 모델을 찾고(에디터는 전과 같다), `ResearchLlmUnityBackend`가 경로에 한글이 있을 때 패키지에 영문 상대 경로를 넘긴다. 사용자가 출시 조건 빌드로 로비부터 플레이해 LLM이 고르는 것을 봤고, 끊기지 않는다고 봤다.
