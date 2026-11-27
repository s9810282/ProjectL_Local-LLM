# 챕터 2 로딩 화면(화산재·불씨) 설계

- 작성: 2026-11-24, 초안 (코드·에셋 변경 없음)
- 결정: 2026-11-24 완료 — 사용자 "다 해당 권장안으로" = Q-LA1~Q-LA8 모두 권장안(§5).
- Task 계획: [chapter2-loading-ash-plan](../plans/2026-11-24-chapter2-loading-ash-plan.md). 계획 중 찾은 것: 로딩 연결 어셈블리는 internal `BufferSystemKey`를 볼 수 없어 LA5의 "Buffer를 `StageUI`와 같은 길로 읽는다"가 그대로는 안 된다(계획 §0.1). 사용자 결정 TP-1 A(2026-11-24): `Systems/AssemblyInfo.cs`에 `InternalsVisibleTo("ProjectL.Render.JourneyUI.Integration")` 한 줄을 더하고 LA5의 길 그대로 읽는다.
- 요청: 챕터 2(지옥 테마) 로딩 화면을 만든다. 화산재·불씨 위주, 말·마차는 유지하되 조금 훼손된 느낌, 기존 구조를 변형하는 형태.
- 기준 문서: [UI/README.md](../../../Assets/ProjectL/Script/Render/Shader/View/CustomShader/UI/README.md), [UI/IMPLEMENTATION.md](../../../Assets/ProjectL/Script/Render/Shader/View/CustomShader/UI/IMPLEMENTATION.md) (민형님, 2026-11-01)

## 1. 지금 구조에서 확인한 사실

"로딩 씬"은 씬이 아니다. 공용 UI 프리팹 `GlobalUICanvas.prefab` 안의 화면 하나(`SandstormLoading`)이고, 모든 씬 전환에 똑같이 나온다.

| 층 | 파일 | 하는 일 |
|---|---|---|
| 로딩 시스템 | `GlobalSystem/LoadingSystem/LodingSystem.cs`, `ILodingPresentation.cs` | 씬 교체 순서. 표현 소유자는 하나만 연결할 수 있다 |
| 연결 | `UI/Loding/Integration/SandstormLoadingUI.cs` | `UIId.Loading` 화면. 로딩 서비스에 자신을 등록하고 위젯에 덮기·걷기를 시킨다 |
| 위젯 | `UI/Loding/Prefabs/SandstormJourney.prefab`, `Runtime/SandstormTransitionVisual.cs` | 덮기·대기·걷어내기 그림. 단계·시간 원본은 `SandstormPlayback` |

설계에 영향을 주는 사실은 다음과 같다.

- **위젯이 셰이더에 요구하는 것은 속성 넷뿐이다.** `_Phase`·`_Progress`·`_PresentationTime`·`_Aspect`. 검사(`ValidateConfiguration`)는 앞의 셋이 있는지만 본다. 같은 속성을 가진 새 셰이더는 위젯 코드를 고치지 않고 쓸 수 있다.
- **위젯은 모래·길·마차·말 참조가 모두 필수다.** 말·마차를 유지하므로 걸리지 않는다.
- **모래 셰이더는 색 둘만 바꿀 수 있다.** 알갱이는 가로로 흐르는 짧은 줄이고, 밝기 변화에 모래 색조 `(1, 0.84, 0.64)`가 코드에 박혀 있다. 색만 바꿔서는 화산재·불씨가 되지 않는다.
- **말·마차는 2048 아틀라스 한 장이다.** 좌표 원본은 `JourneySpriteLayout`이고, 그래픽마다 `atlas`·`material` 칸을 따로 가진다. 프리팹 변형에서 그래픽별로 바꿔 끼울 수 있다. 마차 그림에는 주황 후광이 이미 들어 있다.
- **길의 먼지·흔적 색은 코드에 박혀 있다**(`JourneyRoadGraphic`). 그래픽 `color`를 곱하므로 어둡게·붉게 물들이는 것까지는 된다.
- **로딩 화면은 후처리(블룸)를 받지 않는다.** 불씨의 빛 번짐은 셰이더가 직접 그려야 한다.
- **챕터 키는 로딩 시작 전에 이미 바뀌어 있다.** 1장 보스 승리 때 전투 정리 단계(`CombatChapterCompletionJob`)가 다음 챕터를 설치하고(`ProgressTransactions.InstallChapter` → `CurrentMapKey = 2`), 그 뒤에 결과 표시·확인·씬 전환이 온다. 맵 키는 1장 = 1, 2장 = 2다(`StageMap_Chapter1`·`StageMap_Chapter2`).
- **UI가 Buffer를 읽는 선례가 있다.** `StageUI`가 `resolver.GetService(BufferSystemKey.Buffer).CurrentProgressReadSink`로 읽는다. 로딩 연결 어셈블리(`ProjectL.Render.JourneyUI.Integration`)는 `ProjectL.Systems`를 이미 참조한다.

### 1.1 보고만 하는 것 (고치지 않음)

- **F1 빌더·설치 메뉴의 경로가 낡았다.** `JourneyPackageBuilder.Root`는 `…/CustomShader/UI`인데 실제 파일은 `…/UI/Loding/` 아래에 있다. 지금 `Build Sandstorm Journey Assets`·`Install Journey Loading In Global Canvas`를 돌리면 파일을 못 찾아 멈출 것이다(실행해 보지 않음). 그래서 "빌더가 프리팹 배치를 덮어쓴다"는 걱정은 지금은 해당하지 않는다.
- **F2 `JourneyPrefabTests`도 같은 낡은 경로를 쓴다.**
- **F3 `JourneyLoadingIntegrationTests`는 오디오가 더해진 뒤 이미 실패할 것으로 보인다.** 시험용 Global 묶음의 `AudioServiceCommand`가 null인데 `BindUIService`가 null이면 예외를 낸다(실행해 보지 않음).

## 2. 결정

### LA1 구조는 그대로, 바꾸는 것은 그림뿐

로딩 시스템, 표현 계약, 재생 단계(`SandstormPlayback`), 위젯 클래스(`SandstormTransitionVisual`), 걸음 설정, 덮기·걷기 시간은 바꾸지 않는다. 2장 화면은 새 셰이더 둘 + 새 머티리얼 둘 + 프리팹 변형 하나로 만들고, 챕터를 고르는 코드만 연결 클래스 한 곳에 더한다.

| 종류 | 파일 (`UI/Loding/` 아래) | 새로/수정 |
|---|---|---|
| 배경 셰이더 | `Shaders/AshStormUI.shader` | 새로 |
| 말·마차 셰이더 | `Shaders/JourneyAtlasScorchedUI.shader` | 새로 |
| 머티리얼 | `Materials/AshStorm.mat`, `Materials/JourneyAtlasScorched.mat` | 새로 |
| 프리팹 변형 | `Prefabs/AshJourney.prefab` | 새로 |
| 챕터 고르기 | `Integration/SandstormLoadingUI.cs` | 수정 |
| 화면 연결 | `Prefabs/UI/GlobalUICanvas.prefab` | 수정 |

### LA2 배경: 화산재 셰이더 `ProjectL/UI/AshStorm`

모래 셰이더를 고치지 않고 새 파일로 둔다. 위젯이 쓰는 속성 넷과 UI 스텐실 속성은 이름을 그대로 맞춘다.

그리는 것은 네 층이다.

| 층 | 모습 | 조절 속성 (기본값 초안) |
|---|---|---|
| 재 구름 | 어두운 숯빛 바탕에 느리게 흐르는 연기 얼룩 | `_AshColor` (0.10, 0.075, 0.07), `_SmokeColor` (0.30, 0.22, 0.20), `_Turbulence` 1, `_WindSpeed` 1 |
| 아래쪽 불빛 | 화면 아래에서 올라오는 붉은 빛, 연기 얼룩에 따라 일렁임 | `_GlowColor` (0.85, 0.22, 0.05), `_GlowHeight` 0.45, `_GlowStrength` 0.6 |
| 재 조각 | 회색 조각이 바람에 밀리며 천천히 내려앉음 | `_FlakeColor` (0.55, 0.52, 0.50), `_FlakeStrength` 0.35 |
| 불씨 | 주황 점이 흔들리며 위로 떠오르고 깜빡임. 밝은 심과 옅은 번짐을 함께 그림 | `_EmberColor` (1.0, 0.62, 0.18), `_EmberStrength` 0.9, `_EmberSpeed` 1 |

- 덮는 모양은 모래와 같다(왼쪽에서 오른쪽, 같은 진행 식). 시간·단계의 뜻이 1장과 같아야 로딩 시스템이 보는 "다 덮였다"가 같은 순간이 된다.
- 불씨·재 조각은 모래 알갱이와 같은 칸 해시 방식으로 그린다(텍스처 추가 없음). 크기가 다른 두 겹을 겹쳐 깊이를 낸다.
- 시간은 위젯이 넣어 주는 `_PresentationTime`만 쓴다. 셰이더 전역 `_Time`은 `timeScale`을 따라 멈추므로 쓰지 않는다.
- 노이즈 텍스처는 기존 `Textures/SandstormNoise.png`를 같이 쓴다.
- 덮는 진행 식은 두 셰이더에 같은 내용이 따로 있게 된다. 공통 파일로 빼려면 기존 모래 셰이더를 고쳐야 해서, 사본으로 두고 여기에 적어 둔다.

### LA3 말·마차: 그을린 아틀라스 셰이더 `ProjectL/UI/JourneyAtlasScorched`

아틀라스 그림은 그대로 쓰고, 셰이더가 그을린 느낌을 덧입힌다.

| 효과 | 내용 | 조절 속성 (기본값 초안) |
|---|---|---|
| 전체 어둡게 | 밝기를 낮춰 재를 뒤집어쓴 느낌 | `_Darken` 0.8 |
| 그을음 얼룩 | 노이즈로 군데군데 검게. 아틀라스 좌표 기준이라 걸음 변형에도 그림에 붙어 있음 | `_SootColor` (0.18, 0.13, 0.12), `_SootAmount` 0.45, `_SootScale` 6 |
| 불빛 물들임 | 밝은 면에 주황빛을 더함 | `_EmberTint` (1.0, 0.55, 0.30), `_EmberTintStrength` 0.25 |

- 시간에 따라 변하지 않는다. 아틀라스 머티리얼에는 위젯이 시간을 넣지 않기 때문이다. 움직임은 배경의 불씨가 맡는다.
- 마차·말에만 쓴다. 길은 기존 `JourneyAtlas.mat`을 쓰고 `color` 틴트로 물들인다.
- 찢어진 덮개, 부서진 바퀴 같은 **형태 훼손은 그림이 필요하다.** 같은 크기(2048)·같은 좌표로 그린 2장용 아틀라스가 오면 프리팹 변형의 `atlas` 칸만 바꾼다. 코드는 바꾸지 않는다.

### LA4 프리팹 변형 `AshJourney.prefab`

`SandstormJourney.prefab`의 변형(Variant)으로 만들고 아래만 덮어쓴다. 구조·배치·위젯 값은 원본을 따른다.

| 오브젝트 | 덮어쓰는 값 |
|---|---|
| `Sandstorm` (RawImage) | 머티리얼 → `AshStorm.mat` |
| `Journey/Wagon`, `Journey/Horse` | 머티리얼 → `JourneyAtlasScorched.mat` |
| `Journey/Road` | `color` → 어두운 붉은 갈색 (0.55, 0.38, 0.34) 초안 |
| `Journey/JourneyLabel` | 글자 색 → 밝은 재색 (0.86, 0.78, 0.70) 초안. 지금 색은 짙은 갈색이라 어두운 배경에서 안 보인다 |

### LA5 챕터 고르기: `SandstormLoadingUI` 한 곳

표현 소유자는 하나뿐이므로, 화면 하나가 위젯 둘을 갖고 열릴 때 하나를 고른다.

- 직렬화 칸: 기존 `visual`(기본 모습 — 1장, 맵 없음, 목록에 없는 챕터)은 이름·뜻을 그대로 두고, 새 목록 `chapterVisuals`(맵 키 + 위젯)를 더한다. 2장은 `{ 2, AshJourney }` 한 줄이다.
- 고르는 순간: `Open()`에서 화면을 켜기 전. Buffer의 `HasMap`·`CurrentMapKey`를 읽어 목록에서 찾고, 없으면 기본 위젯을 쓴다. 고른 위젯만 켜고 나머지는 끈다.
- 고른 위젯은 화면이 닫힐 때(`OnUIHidden`)까지 바꾸지 않는다. `IsCovered`·`IsHidden`·`BeginReveal`·정리는 고른 위젯에 묻는다. 로딩 도중 챕터 키가 바뀌어도 그림이 바뀌지 않는다.
- 검사(`ValidateConfiguration`): 목록의 위젯이 비었거나, 화면의 자식이 아니거나, 맵 키가 0 이하이거나, 같은 맵 키가 두 줄이거나, 기본 위젯과 같으면 예외. 위젯마다 기존 검사를 그대로 돌린다.
- Buffer는 `BindUIService`에서 `BufferSystemKey.Buffer`로 얻는다(`StageUI`와 같은 길). 없으면 예외다.
- `LodingSystem`·`ILodingPresentation`은 바꾸지 않는다.

`GlobalUICanvas.prefab`에는 `SandstormLoading` 아래에 `AshJourney` 인스턴스를 `SandstormJourney` **다음 순서**로 더하고(전체 늘임, 꺼 둠) 목록에 연결한다. 기본 위젯이 첫 자식이어야 기존 시험 도우미가 그것을 찾는다.

### LA6 2장 모습이 나오는 로딩

화면이 열리는 순간의 챕터 키로 고르므로 다음과 같이 된다.

| 로딩 | 모습 |
|---|---|
| 1장 안의 전환, 로비, 튜토리얼(맵 키 1000), 맵 없음 | 1장 (모래) |
| 1장 보스 승리 뒤 스테이지 맵으로 가는 로딩 | **2장** — 키가 정리 단계에서 이미 2가 된다. 지옥으로 들어가는 첫 화면이 된다 |
| 2장 안의 전환(스테이지 맵 ↔ 전투) | 2장 |
| 2장에서 Run이 끝나 로비로 돌아가는 로딩 | 2장 — 키가 아직 2다 |

### LA7 범위 밖

- 로딩 소리(지금 `UiEvent.Loading` 하나)의 2장 전용 소리.
- 마차 앞을 지나는 불씨 층(Q-LA6). 넣으려면 위젯에서 시간을 읽는 새 컴포넌트가 하나 필요하다.
- 2장용 새 문구(Q-LA7). 지금 "여정 중" 그대로 두고 색만 밝게 한다(LA4).
- 걸음·흔들림(`JourneyMotion.asset`)과 덮기·걷기 시간의 2장 전용 값. 필요하면 프리팹 변형에서 값만 덮어쓸 수 있다.
- 빌더·설치 메뉴와 기존 시험의 낡은 경로 고치기(F1~F3).
- 형태가 훼손된 2장용 아틀라스 그림.

## 3. 원칙 점검

| 기준 | 점검 |
|---|---|
| SSOT | 단계·시간 = `SandstormPlayback` 하나(그대로). 지금 챕터 = Buffer 하나. 챕터 → 모습 대응 = `SandstormLoadingUI` 목록 한 곳. 덮는 진행 식은 셰이더 둘에 사본(LA2에 적음) |
| SRP | 위젯은 그리기만, 연결 클래스는 로딩 수명 + "어느 위젯인가"만. 챕터 판단이 위젯·로딩 시스템으로 새지 않는다 |
| OCP | 3장이 생기면 셰이더·머티리얼·프리팹 변형을 더하고 목록에 한 줄. 코드 수정 없음 |
| FW 계약 | `LodingSystem`·`ILodingPresentation`·UISystem 계약 무변경. 표현 소유자는 여전히 하나 |
| 변경 독립성 | 1장 에셋·셰이더·위젯 코드 무변경. 2장 그림을 고쳐도 1장에 영향 없음. 목록이 비면 지금과 같은 동작 |

## 4. Phase (안)

| Phase | 내용 | 기존 파일 수정 | 화면 변화 |
|---|---|---|---|
| LC-a | 셰이더 둘 + 머티리얼 둘 | 없음 | 없음 |
| LC-b | 프리팹 변형 `AshJourney` | 없음 | 없음 (프리팹 화면에서만 확인) |
| LC-c | `SandstormLoadingUI` 고르기 + `GlobalUICanvas` 연결 | 둘 | 2장 로딩이 바뀜 |
| LC-d | 민형님 공유 메모, 묶음 끝 검토 | 없음 | 없음 |

에셋(머티리얼 둘·프리팹 변형·`GlobalUICanvas` 연결)은 Claude가 YAML로 만들고 사용자가 Unity에서 확인한다(Q-LA8).

Unity 확인(LC-c 뒤): ① 1장 전환은 모래 그대로 ② 1장 보스 승리 뒤 로딩부터 화산재 ③ 2장 스테이지 맵 ↔ 전투 화산재 ④ 2장에서 로비로 돌아갈 때 화산재, 새 Run 출발은 모래 ⑤ 세로·가로 화면에서 불씨·재가 늘어나지 않음 ⑥ `timeScale = 0`에서도 불씨가 움직임 ⑦ 글자가 읽힘 ⑧ 걷어내기 페이드가 1장과 같은 길이.

## 5. 결정 (2026-11-24 완료)

사용자 "다 해당 권장안으로" — 모두 권장안으로 정했다.

| 번호 | 질문 | 결정 | 반영 자리 |
|---|---|---|---|
| Q-LA1 | 민형님 파일 둘(`SandstormLoadingUI.cs`, `GlobalUICanvas.prefab`)을 이 작업에서 고칠까 | A 이 작업에서 고치고, 변경을 민형님 공유 메모로 넘김 | LA1, LA5, LC-c·LC-d |
| Q-LA2 | 챕터 → 모습 대응을 어디에 둘까 | A `SandstormLoadingUI`의 직렬화 목록 `chapterVisuals` (View DB 표 안 만듦) | LA5 |
| Q-LA3 | 2장 모습이 시작되는 시점 | A 화면이 열릴 때의 챕터 키로 고르고 닫힐 때까지 고정 | LA5, LA6 |
| Q-LA4 | 덮는 방향 | A 왼쪽 → 오른쪽 그대로 (1장과 같은 진행 식) | LA2 |
| Q-LA5 | 훼손 표현 | A 1차는 셰이더 그을음, 형태가 훼손된 그림이 오면 아틀라스만 교체 | LA3 |
| Q-LA6 | 마차 앞을 지나는 불씨 층 | A 1차에서는 뺌, 배경 불씨만 | LA3, LA7 |
| Q-LA7 | 문구 | A "여정 중" 그대로, 글자 색만 밝게 | LA4, LA7 |
| Q-LA8 | 에셋(머티리얼·프리팹 변형·GlobalUICanvas 연결)을 누가 만들까 | A Claude가 YAML로 만들고 사용자가 Unity에서 확인 | §4 |

설계에서 정한 값(색·세기 초안, 파일 이름 `AshStorm`·`AshJourney`·`JourneyAtlasScorched`)은 확인 대상이다. 색과 세기는 Unity에서 보면서 머티리얼에서 조절한다.
