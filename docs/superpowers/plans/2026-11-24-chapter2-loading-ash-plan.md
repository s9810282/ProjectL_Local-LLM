# 챕터 2 로딩 화면(화산재·불씨) Task 계획

- 작성: 2026-11-24, 코드 착수 전
- 설계: [chapter2-loading-ash-design](../specs/2026-11-24-chapter2-loading-ash-design.md) (LA1~LA7, 결정 Q-LA1~Q-LA8 모두 권장안)
- 진행 규칙
  - Phase마다 멈추고 보고한다. 다음 Phase는 사용자 지시 뒤.
  - View 작업이라 새 시험을 쓰지 않는다. 컴파일·재생 확인은 사용자가 Unity에서 하고, 보고에는 "컴파일 미확인"을 적는다.
  - 다른 사람이 쓴 기존 시험은 고치지 않는다(§1 TP-9).
  - 커밋·push는 사용자가 한다.
  - 계획과 다른 결정이 필요하면 구현하지 않고 먼저 묻는다.

## 0. 계획 중 찾은 것 (설계와 다른 점)

### 0.1 로딩 연결 어셈블리는 Buffer를 읽을 수 없다 — **TP-1 결정 A (2026-11-24 사용자)**

설계 LA5는 "Buffer는 `BindUIService`에서 `BufferSystemKey.Buffer`로 얻는다(`StageUI`와 같은 길)"고 적었다. 코드를 보니 그대로는 컴파일되지 않는다.

- `SandstormLoadingUI`는 `ProjectL.Render.JourneyUI.Integration` 어셈블리에 있다. `StageUI`·`CombatCardInfoUI`는 `ProjectL.Systems` 안에 있다.
- `BufferSystemKey`(`Systems/ServiceKeys/Runtime/BufferSystemKey.cs:6`)와 `IBufferQuery`(`BufferSystemGroup.cs:104`)는 둘 다 `internal`이다.
- 공개된 그룹 서비스(`IGlobalSystemGroupService`·`IInGameSystemGroupService`)에는 지금 챕터를 읽는 길이 없다.
- `Systems/AssemblyInfo.cs`의 `InternalsVisibleTo`는 시험 어셈블리 넷뿐이다.

| 안 | 내용 | 바뀌는 곳 | 평가 |
|---|---|---|---|
| **A (권장)** | `Systems/AssemblyInfo.cs`에 `[assembly: InternalsVisibleTo("ProjectL.Render.JourneyUI.Integration")]` 한 줄 | 공용 파일 한 줄 | 가장 작다. 설계대로 `StageUI`와 같은 길로 읽는다. 대신 연결 어셈블리가 Systems의 internal 전체를 볼 수 있다(쓰는 것은 Buffer 읽기 하나로 제한, 공유 메모에 적음) |
| B | Systems에 공개 읽기 계약 하나(예: `ILoadingChapterSource`)를 두고 Global 그룹이 내놓음 | Global 그룹(FW, 민형님 영역) | FW 계약을 바꿔서 영역 규칙에 어긋난다 |
| C | 챕터 고르기 컴포넌트를 Systems 어셈블리에 두고 Systems asmdef가 `ProjectL.Render.JourneyUI`를 참조 | Systems asmdef 참조 추가 | 순환은 없지만 게임 서비스 어셈블리가 렌더 위젯을 알게 된다. 고르는 곳이 둘로 나뉜다 |

사용자가 A를 골랐다(2026-11-24). 아래 LC-c Task c.1이 그 한 줄이다. 연결 어셈블리가 Systems internal에서 쓰는 것은 Buffer 읽기(`BufferSystemKey.Buffer` → `CurrentProgressReadSink`) 하나로 제한하고, 공유 메모에 적는다.

### 0.2 그 밖에 확인한 것

- 기존 시험 `LoadingPresentationTests.cs`의 `JourneyLoadingFixture`(호진님 `819a34cde`)는 가짜 Global 묶음 하나만 등록한다. `AudioServiceCommand`가 null이라 지금도 `BindUIService`에서 예외가 날 것이다(설계 F3). 이번 변경으로 Buffer도 요구하게 되지만 오디오 검사에서 먼저 멈추므로 결과는 같다. 고치지 않고 공유 메모에 적는다(TP-9).
- 시험 도우미는 `GetComponentInChildren<SandstormTransitionVisual>(true)`로 첫 위젯을 잡는다. 기본 위젯 `SandstormJourney`가 첫 자식이어야 한다(설계 LA5대로).
- 설치 메뉴 `JourneyLoadingInstaller`는 `visual` 칸만 다시 쓰고 새 목록은 모른다. 지금은 경로가 낡아 돌지 않는다(설계 F1). 누가 경로를 고쳐 다시 돌리면 `AshJourney` 인스턴스·목록이 어떻게 되는지는 확인하지 않았다. 공유 메모에 적는다.
- `GlobalUICanvas.prefab` 안 `SandstormJourney` 인스턴스는 라벨 색(`m_fontColor32`)을 덮어쓰고 있다(`4279838521`). 새 `AshJourney` 인스턴스에는 이 덮어쓰기를 옮기지 않는다(TP-8).

## 1. 계획에서 정한 것 (사용자 확인 대상)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-1 | Buffer 읽기 길 = §0.1 A (`InternalsVisibleTo` 한 줄) | **결정 완료**(2026-11-24 사용자) |
| TP-2 | 고르지 않은 위젯은 GameObject를 꺼 둔다. 고르기는 `Open()`에서 `base.Open()` 전에 한다 | 위젯 `Prepare`가 `isActiveAndEnabled`를 요구한다. 화면이 켜지기 전에 자식 켜짐 값만 맞추면 켜질 때 고른 위젯만 `OnEnable`이 돈다 |
| TP-3 | 고르는 규칙은 `SandstormLoadingUI` 안 순수 함수 하나 `VisualFor(bool hasMap, int mapKey)`. 맵이 없거나 목록에 없으면 기본 `visual` | 대응 원본 한 곳(SSOT) |
| TP-4 | 고른 위젯은 필드 `_current`에 둔다. `IsCovered`·`IsHidden`·`BeginReveal`·`OnUIHidden`은 `_current`(없으면 기본)를 쓴다. 닫혀도 비우지 않고 다음 `Open`에서 다시 고른다 | 닫힌 뒤에도 로딩 시스템이 `IsHidden`을 물을 수 있다. 그때 방금 쓴 위젯에 묻는 것이 맞다 |
| TP-5 | 새 셰이더·머티리얼·프리팹의 `.meta`는 Claude가 GUID를 지어 직접 쓴다 | 머티리얼이 셰이더를, 프리팹이 머티리얼을 GUID로 가리킨다. Unity가 나중에 만들면 참조가 끊긴다 |
| TP-6 | 그을음 노이즈는 머티리얼 `_NoiseTex`에 기존 `SandstormNoise.png`를 넣고 아틀라스 UV로 읽는다 | 텍스처 추가 없음(설계 LA2·LA3). 아틀라스는 위젯이 `mainTexture`로 넣으므로 `_MainTex`와 겹치지 않는다 |
| TP-7 | 불씨 번짐은 셰이더 안에서 거리 함수 두 겹(밝은 심 + 넓고 옅은 번짐)으로. 섞기 방식은 모래 셰이더와 같은 알파 섞기 | 로딩 화면은 블룸을 받지 않는다(설계 §1) |
| TP-8 | 라벨 색은 `m_fontColor`(0.86, 0.78, 0.70, 1)와 `m_fontColor32.rgba`(ABGR, r 219·g 199·b 178 → `4289906651`, 구현 때 Unity 변환 규칙으로 다시 셈)를 함께 덮어쓴다 | TMP는 둘을 따로 저장한다. 하나만 바꾸면 에디터에서 되돌아갈 수 있다 |
| TP-9 | 기존 시험은 고치지 않는다(호진님·민형님 작성). 공유 메모에 "고칠 때 Buffer도 필요"를 적는다 | CLAUDE.md 시험 규칙 |
| TP-10 | 덮는 진행 식(`Coverage`)은 모래 셰이더 것을 글자 그대로 옮기고 "사본, 원본 `SandstormUI.shader`" 주석을 단다 | 설계 LA2 — 두 셰이더에 같은 식이 있어야 "다 덮였다"가 같은 순간 |
| TP-11 | `GlobalUICanvas`의 `AshJourney` 인스턴스 RectTransform 덮어쓰기는 기존 `SandstormJourney` 인스턴스와 같은 값(전체 늘임)으로, `m_IsActive` 0 | 설계 LA5 |

## 2. Phase와 Task

### LC-a 셰이더 둘 + 머티리얼 둘 (기존 파일 수정 없음, 화면 변화 없음)

| Task | 파일 (`…/UI/Loding/` 아래) | 내용 |
|---|---|---|
| a.1 | `Shaders/AshStormUI.shader` + `.meta` | `Shader "ProjectL/UI/AshStorm"`. 모래 셰이더의 틀(UI 스텐실 속성·`_ClipRect`·알파 자르기·감마 변환)을 그대로 쓴다. 위젯 속성 넷 `_Phase`·`_Progress`·`_PresentationTime`·`_Aspect` 이름 유지. 층 넷: 재 구름(`_AshColor`·`_SmokeColor`, 노이즈 세 겹 + `Curl`), 아래쪽 불빛(`_GlowColor`·`_GlowHeight`·`_GlowStrength`, 연기 노이즈로 일렁임), 재 조각(`_FlakeColor`·`_FlakeStrength`, 칸 해시 두 겹, 아래로 흐름), 불씨(`_EmberColor`·`_EmberStrength`·`_EmberSpeed`, 칸 해시 두 겹, 위로 흔들리며 떠오르고 깜빡임, TP-7). 덮는 식은 TP-10. 시간은 `_PresentationTime`만 |
| a.2 | `Shaders/JourneyAtlasScorchedUI.shader` + `.meta` | `Shader "ProjectL/UI/JourneyAtlasScorched"`. 아틀라스 셰이더 틀 그대로 + `_NoiseTex`·`_Darken`·`_SootColor`·`_SootAmount`·`_SootScale`·`_EmberTint`·`_EmberTintStrength`. 순서: 아틀라스 색 → 어둡게 → 노이즈(아틀라스 UV × `_SootScale`)로 그을음 섞기 → 밝은 면에 불빛 더하기. 알파는 아틀라스 그대로. 시간 없음 |
| a.3 | `Materials/AshStorm.mat` + `.meta` | a.1 셰이더, `_NoiseTex` = `SandstormNoise.png`(`ae04ec55…`), 설계 LA2 표의 기본값 |
| a.4 | `Materials/JourneyAtlasScorched.mat` + `.meta` | a.2 셰이더, `_NoiseTex` = 같은 노이즈, 설계 LA3 표의 기본값 |

Ua (사용자, Unity):
1. 컴파일·셰이더 오류 없음(셰이더 둘을 고른 Inspector에 오류 줄 없음).
2. 머티리얼 둘의 Inspector에 속성이 보이고 셰이더가 연결돼 있음.
3. (선택) 빈 Canvas에 RawImage + `AshStorm.mat`, `_Phase` 2로 두면 화산재 화면이 보임.

### LC-b 프리팹 변형 `AshJourney` (기존 파일 수정 없음, 화면 변화 없음)

| Task | 파일 | 내용 |
|---|---|---|
| b.1 | `Prefabs/AshJourney.prefab` + `.meta` | `SandstormJourney.prefab`(`825a4b96…`)의 Variant. 덮어쓰기: 루트 이름 `AshJourney` / `Sandstorm` RawImage(`7793648886724536064`) `m_Material` → `AshStorm.mat` / `Wagon`(`5384291486351107960`)·`Horse`(`7312062817424878827`) `m_Material` → `JourneyAtlasScorched.mat` / `Road`(`6442416818076450462`) `m_Color` → (0.55, 0.38, 0.34, 1) / `JourneyLabel`(`1972974557532785616`) 글자 색(TP-8) |

Ub (사용자):
1. 프리팹을 열면 화산재 배경, 그을린 말·마차, 붉은 길, 밝은 글자가 보임(프리팹 화면에서 `_Phase`는 0이라 배경은 비어 보일 수 있음 — 위젯이 재생 때 넣음).
2. 원본 `SandstormJourney`는 그대로.

### LC-c 챕터 고르기 + `GlobalUICanvas` 연결 (기존 파일 셋 수정, 2장 로딩이 바뀜)

| Task | 파일 | 내용 |
|---|---|---|
| c.1 | `Systems/AssemblyInfo.cs` | TP-1 A 한 줄 |
| c.2 | `Integration/SandstormLoadingUI.cs` | 직렬화 줄 `ChapterVisual`(맵 키 `mapKey`, 위젯 `visual`)·목록 `chapterVisuals`. `BindUIService`에서 `resolver.GetService(BufferSystemKey.Buffer)?.CurrentProgressReadSink`를 받고 없으면 예외. `VisualFor`(TP-3). `Open()`: 검사 → 고르기 → 고른 위젯만 켜고 나머지 끔 → `base.Open()` → `_current.Cover()`. `IsCovered`·`IsHidden`·`BeginReveal`·`OnUIHidden`은 `_current ?? visual`(TP-4). `ValidateConfiguration`: 줄의 위젯이 비었거나, 화면의 자식이 아니거나, 맵 키 ≤ 0, 같은 맵 키 두 줄, 기본 위젯과 같으면 예외. 위젯마다 `UseExternalClock` 꺼짐·기존 검사. 기존 이름·동작(`visual`, 목록 비면 지금과 같음) 유지 |
| c.3 | `Prefabs/UI/GlobalUICanvas.prefab` | `SandstormLoading` 아래(부모 RectTransform `7849749381911166646`)에 `AshJourney` PrefabInstance를 `SandstormJourney` 다음 자식으로 더함(TP-11). 화면 컴포넌트에 `chapterVisuals: [{ mapKey: 2, visual: <AshJourney의 위젯 stripped 참조> }]` |

Uc (사용자, 설계 §4의 확인 여덟 그대로):
1. 1장 안 전환은 모래 그대로.
2. 1장 보스 승리 뒤 로딩부터 화산재.
3. 2장 스테이지 맵 ↔ 전투 화산재.
4. 2장에서 로비로 돌아갈 때 화산재, 새 Run 출발은 모래.
5. 세로·가로 화면에서 불씨·재가 늘어나지 않음.
6. `timeScale = 0`에서도 불씨가 움직임.
7. 글자가 읽힘.
8. 걷어내기 페이드가 1장과 같은 길이.

개발 진입으로 2장을 바로 보려면 Play From Boot에서 2장 스테이지로 들어가 전투 ↔ 맵 전환을 본다.

### LC-d 공유·문서·검토 (코드 변경 없음 예상)

| Task | 내용 |
|---|---|
| d.1 | 민형님 공유 메모 새 `docs/superpowers/handoffs/2026-11-24-chapter2-loading-minhyeong-share.md`: 바꾼 줄(`SandstormLoadingUI` 새 칸·고르기·Buffer 요구, `GlobalUICanvas` 인스턴스·목록, `AssemblyInfo` 한 줄), 새 에셋, 기존 시험 메모(TP-9), 설치 메뉴·빌더 경로 낡음(F1·F2)과 다시 돌릴 때 주의, 덮는 식 사본(TP-10) |
| d.2 | 설계 §6 구현 메모(계획과 다른 점), CLAUDE.md 현재 상태 줄 |
| d.3 | 묶음 끝 검토 에이전트 하나(SSOT·SOLID·FW 계약·변경 독립성·캡슐화·C#/Unity·If/Tick) → 결과 보고, 반영은 사용자 결정 |

## 3. 원칙 점검 (계획 기준)

| 기준 | 점검 |
|---|---|
| SSOT | 단계·시간 = `SandstormPlayback`. 지금 챕터 = Buffer `CurrentMapKey`. 챕터 → 모습 = `chapterVisuals` 한 곳, 고르는 규칙 = `VisualFor` 하나. 덮는 식은 셰이더 둘에 사본(주석으로 원본 표시) |
| SOLID | 위젯·셰이더는 그리기만. 연결 클래스가 수명 + 고르기. 3장은 셰이더·머티리얼·Variant + 목록 한 줄(코드 무변경) |
| FW 계약 | `LodingSystem`·`ILodingPresentation`·UISystem·Global 그룹 무변경. 공용 파일은 `AssemblyInfo` 한 줄(TP-1) |
| 변경 독립성 | 1장 에셋·셰이더·위젯 코드 무변경. 목록이 비면 지금과 같음 |
| If/Tick | 매 프레임 새 코드 없음. 고르기는 화면이 열릴 때 한 번 |

## 4. 실행 기록

### 4.1 LC-a 완료 (2026-11-24, 사용자 "Start LC-a", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Ua 대기)

새 파일 여덟(모두 `…/UI/Loding/` 아래, 기존 파일 수정 없음, 화면 변화 없음):

| 파일 | GUID |
|---|---|
| `Shaders/AshStormUI.shader` (+ `.meta`) | `564e690918604172905b2784ede9dc26` |
| `Shaders/JourneyAtlasScorchedUI.shader` (+ `.meta`) | `74c1a43a1bb840d1ae399f5b4ac859d5` |
| `Materials/AshStorm.mat` (+ `.meta`) | `cac5c16fb51642bbbc9795df314655db` |
| `Materials/JourneyAtlasScorched.mat` (+ `.meta`) | `d5ba683f24ae4e57a1f858c851633d1a` |

GUID 넷은 프로젝트에 겹치는 `.meta`가 없음을 확인했다. 두 머티리얼의 `_NoiseTex`는 기존 `SandstormNoise.png`(64×64, Repeat, 선형)다.

- `AshStorm`: 덮는 식 `Coverage`는 `SandstormUI.shader`와 글자 그대로 같음(diff로 확인, TP-10). 노이즈·`Eddy`·`Curl`·`Hash`도 모래 셰이더 사본. 색 속성은 모래 셰이더처럼 `Vector`(감마 값)로 두고 마지막에 `GammaToLinearSpace`. 층 넷 = 재 구름(왼쪽으로 느리게 흐르며 피어오름) → 아래쪽 불빛(연기에 따라 일렁임) → 재 조각(칸 해시 두 겹, 내려앉으며 돎) → 불씨(칸 해시 두 겹, 흔들리며 떠오르고 깜빡임, 심 + 번짐, 아래쪽일수록 밝음). 불씨 시간은 `_EmberSpeed`, 나머지는 `_WindSpeed`(둘 다 `_PresentationTime` 기준).
- `JourneyAtlasScorched`: 아틀라스 색 → `_Darken` → 노이즈 두 겹(아틀라스 UV × `_SootScale`)으로 그을음 → 밝은 면에 불빛. 색 속성은 `Color`(아틀라스 셰이더처럼 선형으로 받음).

계획과 다른 점:
- 불빛 물들임의 밝기 경계를 선형 색 공간 기준 0.12~0.6으로 정했다(처음 생각한 0.35~0.9는 선형 밝기라 거의 물들지 않음). 이 값은 속성으로 두지 않았다 — 세기는 `_EmberTintStrength`로 조절.
- 새 파일 줄 끝은 LF다(기존 셰이더·머티리얼은 CRLF). 코딩 규칙대로 LF로 두었다.

Ua (사용자, Unity):
1. 컴파일·셰이더 오류 없음 — `AshStormUI`·`JourneyAtlasScorchedUI`를 Project 창에서 골랐을 때 Inspector에 오류 줄 없음.
2. 머티리얼 둘의 Inspector에 속성이 보이고 셰이더가 연결돼 있음(분홍이 아님).
3. (선택) 빈 Canvas에 RawImage + `AshStorm.mat`, 머티리얼 `_Phase`를 2로 두면 화산재 화면이 보임. 불씨·재는 `_PresentationTime`을 손으로 바꿔야 움직인다(재생 때는 위젯이 넣음).

### 4.2 LC-b 완료 (2026-11-24, 사용자 "Start LC-b", Ua는 나중에 함께 확인, 컴파일 미확인, 새 시험 없음, Ub 대기)

새 파일 둘(기존 파일 수정 없음, 아직 아무도 쓰지 않아 화면 변화 없음):

| 파일 | GUID |
|---|---|
| `Prefabs/AshJourney.prefab` (+ `.meta`) | `1656ff4e088a40379eb8a2000d643860` |

`SandstormJourney.prefab`(`825a4b96…`)의 Variant(PrefabInstance 하나, 부모 없음, PrefabInstance fileID `6773157071787372960`). 덮어쓰기는 설계 LA4 표 그대로이고, 대상 fileID 여섯은 원본 프리팹의 어느 오브젝트인지 대조했다.

| 대상 (원본 fileID → 오브젝트) | 덮어쓰는 값 |
|---|---|
| `9152009571371924727` 루트 GameObject | `m_Name` = `AshJourney` |
| `7793648886724536064` → `Sandstorm` RawImage | `m_Material` = `AshStorm.mat` |
| `5384291486351107960` → `Wagon`, `7312062817424878827` → `Horse` | `m_Material` = `JourneyAtlasScorched.mat` |
| `6442416818076450462` → `Road` | `m_Color` (0.55, 0.38, 0.34), 알파는 원본 1 그대로 |
| `1972974557532785616` → `JourneyLabel` TMP | `m_fontColor` (0.86, 0.78, 0.70), `m_fontColor32.rgba` `4289906651`(TP-8) |

계획과 다른 점:
- `m_fontColor32` 값은 Unity의 Color → Color32 반올림 규칙으로 셌다(기존 `GlobalUICanvas` 덮어쓰기 `4279838521`이 원본 갈색 (0.224, 0.153, 0.098)과 이 규칙으로 맞음을 확인). b 0.70 → 178이라 TP-8에 적은 값과 같다.
- 원본 프리팹의 `m_fontColor32`는 흰색(`4294967295`)이고 `m_fontColor`만 갈색이다(원본 쪽 불일치, 보고만). Variant는 둘 다 같은 밝은 재색으로 맞췄다.
- 루트 RectTransform 덮어쓰기는 넣지 않았다. Unity가 Variant를 다시 저장하면 루트 위치 줄 몇 개를 스스로 더할 수 있다(값은 원본과 같음).

Ub (사용자, Unity):
1. `AshJourney.prefab`이 Project 창에서 Variant 아이콘(원본 `SandstormJourney`)으로 보이고, 열었을 때 Missing 참조가 없음.
2. 열면 마차·말이 어둡고 얼룩졌고, 길 흔적이 붉은 갈색, 글자가 밝은 재색. 배경(`Sandstorm`)은 프리팹 화면에서 `_Phase` 0이라 비어 보이는 것이 정상(재생 때 위젯이 넣음).
3. 원본 `SandstormJourney`는 그대로.
4. (Ua를 아직 안 봤다면) §4.1 Ua 1~2도 함께.

### 4.3 LC-c 완료 (2026-11-24, 사용자 "Start LC-c", Ua·Ub는 나중에 함께 확인, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Uc 대기)

기존 파일 셋을 고쳤다. 새 파일 없음.

| Task | 파일 | 바꾼 것 |
|---|---|---|
| c.1 | `Systems/AssemblyInfo.cs` | `[assembly: InternalsVisibleTo("ProjectL.Render.JourneyUI.Integration")]` 한 줄 + 쓰는 범위 주석(TP-1 A) |
| c.2 | `Integration/SandstormLoadingUI.cs` | 직렬화 줄 `ChapterVisual`(private struct, `mapKey` `[Min(1)]`·`visual`)·목록 `chapterVisuals`, Buffer 읽기 `_progress`, 고른 위젯 `_current`·읽기 `Current`(없으면 기본), 규칙 함수 `VisualFor`, 켜고 끄기 `ShowOnly`, 검사 `ValidateVisual`(기본·줄마다 같은 검사) |
| c.3 | `Prefabs/UI/GlobalUICanvas.prefab` | `SandstormLoading` 자식 목록에 `AshJourney` 인스턴스를 `SandstormJourney` 다음으로, 화면 컴포넌트에 `chapterVisuals: [{ mapKey: 2, visual: AshJourney의 위젯 }]` (121줄 추가, 지운 줄 없음, CRLF 유지) |

`SandstormLoadingUI` 동작:
- `BindUIService`: Global에 더해 `BufferSystemKey.Buffer` → `CurrentProgressReadSink`를 받는다. 없으면 예외.
- `Open()`: 검사 → 화면이 닫혀 있거나(`!gameObject.activeSelf`) 아직 고른 적 없을 때만 `VisualFor(HasMap, CurrentMapKey)`로 고르고 `ShowOnly`(TP-2) → `base.Open()` → 고른 위젯 `Cover()`. 열린 채 다시 열기 요청이 와도 그림이 바뀌지 않는다(TP-4).
- `IsCovered`·`IsHidden`·`BeginReveal`·`OnUIHidden`은 `Current`. 닫혀도 `_current`를 비우지 않는다(TP-4).
- 검사: 기본 위젯과 줄마다 "비었음·화면 자식 아님·외부 시간원" + 위젯 자체 검사. 줄은 추가로 "맵 키 ≤ 0·기본 위젯과 같음·같은 맵 키 두 줄·같은 위젯 두 줄"(같은 위젯 두 줄은 계획에 없던 것 — 켜고 끄기가 꼬여서 더함).
- 목록이 비면 고르는 결과가 늘 기본 위젯이라 지금과 같다.

`GlobalUICanvas` 인스턴스 fileID (Unity 중첩 규칙 `(인스턴스 ^ 원본) & 0x7FFF…`로 셈 — 기존 `SandstormJourney` 인스턴스의 stripped 번호 둘로 규칙이 맞음을 확인):

| 것 | fileID |
|---|---|
| 새 PrefabInstance | `1445406670718847481` (원본 = `AshJourney.prefab` `1656ff4e…`) |
| stripped RectTransform | `6921633693391265169` (Variant 안 루트 RectTransform `8359112597908968552`) |
| stripped `SandstormTransitionVisual` | `1698610476474292751` (Variant 안 위젯 `260558485747176438`) |
| 덮어쓰기 대상 루트 GameObject | Variant 안 `2521292654886948183` — `m_Name` `AshJourney`, `m_IsActive` 0 |

RectTransform 덮어쓰기는 기존 `SandstormJourney` 인스턴스와 같은 값(전체 늘임, TP-11). 기존 인스턴스의 라벨 색 덮어쓰기(`4279838521`)·`m_TextStyleHashCode`는 옮기지 않았다(TP-8). 작업 전 원본은 스크래치에 백업했다.

시험·편집 도구 대조(고치지 않음):
- `JourneyLoadingInstaller`·`JourneySceneInstaller`·`JourneyLoadingPlayVerification`·`LoadingPresentationTests`가 쓰는 멤버(`visual` 직렬화 이름, 컴포넌트 형식)는 그대로라 컴파일에 영향 없음.
- `LoadingPresentationTests`의 시험 도우미는 Buffer를 등록하지 않는다. 지금도 오디오 null 검사에서 먼저 멈출 것으로 보이므로(설계 F3) 결과는 같다(TP-9, 공유 메모 대상).

Uc (사용자, Unity — Ua·Ub도 함께):
1. 컴파일 오류 없음(특히 `SandstormLoadingUI`의 `BufferSystemKey` 접근).
2. `GlobalUICanvas.prefab`을 열면 `SandstormLoading` 아래 `SandstormJourney`(켜짐) 다음에 `AshJourney`(꺼짐)가 있고, 화면 컴포넌트 `Chapter Visuals`에 맵 키 2 · `AshJourney`가 연결돼 있음. Missing 없음.
3. 설계 §4 Unity 확인 여덟:
   1. 1장 안 전환은 모래 그대로.
   2. 1장 보스 승리 뒤 로딩부터 화산재.
   3. 2장 스테이지 맵 ↔ 전투 화산재.
   4. 2장에서 로비로 돌아갈 때 화산재, 새 Run 출발은 모래.
   5. 세로·가로 화면에서 불씨·재가 늘어나지 않음.
   6. `timeScale = 0`에서도 불씨가 움직임.
   7. 글자가 읽힘.
   8. 걷어내기 페이드가 1장과 같은 길이.

### 4.4 재생 보고 1 — 마차·캐릭터의 검은 점 (2026-11-24, 셰이더 한 곳, 컴파일 미확인)

사용자 재생 화면: 화산재 배경·불씨·글자는 좋음. 마차·말·캐릭터 전체에 검은 가루 같은 점이 빼곡함.

원인(LC-a 셰이더 결함): `JourneyAtlasScorched`가 그을음 노이즈를 `tex2D(_NoiseTex, uv × _SootScale)`로 바로 읽었다. `SandstormNoise.png`는 칸마다 독립인 64×64 무작위 값이라, 아틀라스(2048)에서 6번 반복하면 노이즈 한 칸이 아틀라스 약 5픽셀이 된다. 마차(아틀라스 가로 1536픽셀) 위에 약 290칸이 깔리고, 그 값을 `smoothstep` 경계로 자르니 얼룩이 아니라 낱낱의 점이 됐다.

고침: 배경 셰이더와 같은 부드러운 값 노이즈 `Noise(p)`(칸 사이를 smoothstep으로 이음, 원본 `SandstormUI.shader`)를 쓰고, `_SootScale`의 뜻을 "아틀라스 한 변에 들어가는 얼룩 칸 수"로 바꿨다. 두 겹 = `Noise(uv × 6) × 0.65 + Noise(uv × 13.8 + 7.1) × 0.35` → 마차 위에 큰 얼룩 약 4~5개 + 작은 얼룩. 머티리얼 값(`_SootScale` 6·`_SootAmount` 0.45)은 그대로.

확인(사용자): 마차·말·캐릭터에 점 대신 큰 그을음 얼룩 몇 개. 너무 적으면 `_SootAmount`를 올리고, 얼룩이 너무 크면 `_SootScale`을 올린다(머티리얼 `JourneyAtlasScorched.mat`).

### 4.5 재생 보고 2 — 불씨를 더 얇게·더 빛나게·더 빠르게 (2026-11-24 사용자 "너무 동그란 거 같아", `AshStormUI.shader` 한 곳, 컴파일 미확인)

`Embers`를 둥근 점에서 **움직이는 반대쪽으로 꼬리를 늘인 가는 캡슐**로 바꿨다(머리가 밝고 꼬리로 갈수록 옅음). 머티리얼 값은 그대로(`_EmberSpeed` 1·`_EmberStrength` 0.9).

| 항목 | 전 | 후 |
|---|---|---|
| 모양 | 원, 반지름 0.025~0.06칸 | 캡슐, 반지름 0.010~0.022칸, 꼬리 0.08~0.16칸(칸마다 기울기 조금씩 다름) |
| 위로 오르는 속도 (가까운 겹 / 먼 겹) | 0.9 / 0.55칸/초 | 2.2 / 1.4칸/초 (가까운 겹 기준 화면 높이의 약 0.37배/초) |
| 옆으로 흐르는 속도 | 0.35 / 0.35 | 0.7 / 0.45 |
| 좌우 흔들림 | 진폭 0.08, 2.3 | 진폭 0.06, 3.1 |
| 깜빡임 최저 밝기 | 0.55 | 0.7 |
| 번짐 세기 × 넓이 | 0.55 × exp(−d²/0.01) | 1.1 × exp(−d²/0.003), 꼬리 쪽은 옅게 |
| 심 색 흰빛 섞기 / 심 세기 | 0.45 / × 1 | 0.6 / × 1.3 |
| 아래쪽 밝기 하한(`heat`) | 0.45 | 0.55 |

머리 자리를 칸 안 0.2~0.5로 좁혀 꼬리·번짐이 칸 경계에서 잘리지 않게 했다.

조절(머티리얼 `AshStorm.mat`): 전체 속도 `_EmberSpeed`, 밝기 `_EmberStrength`. 꼬리 길이·굵기는 셰이더 상수다(속성이 더 필요하면 말씀 주세요).

확인(사용자): 불씨가 가늘고 꼬리가 있으며 더 밝고 빠르게 왼쪽 위로 날아감. `timeScale = 0`에서도 움직임.

### 4.6 재생 보고 3 — 한 방향으로만 흐름·배경이 탁함 → 사방 불씨·붉은 지옥 불빛 (연기·불빛은 §4.7이 대신함, 2026-11-24 사용자, `AshStormUI.shader` 다시 씀 + 머티리얼 둘 값, 컴파일 미확인)

사용자 보고: 화산재가 한 방향으로만 흐르고, 뒷배경이 탁하고 해상도가 낮아 보인다. 불씨는 사방에서 휘날리게, 화산재는 지옥으로 가는 느낌으로, 더 붉게.

원인(LC-a 셰이더의 한계):

- 연기 얼룩 세 겹이 모두 왼쪽으로만 흘렀고, 재 조각 두 겹은 왼쪽 아래로만, 불씨 두 겹은 왼쪽 위로만 움직였다.
- 연기는 노이즈 세 겹뿐이고 가장 굵은 겹의 몫이 65%였다(가장 가는 겹도 한 칸이 화면 높이의 1/22 = 1080p에서 약 50픽셀). 그래서 뭉개진 덩어리로만 보였다.
- 바탕색이 회갈색 둘(0.10 ↔ 0.30) 사이라 대비가 낮았고, 어두운 색이 천천히 변하는 곳에 색 띠가 생길 수 있었다.

고친 것(`AshStormUI.shader`). 위젯이 넣는 속성 넷, UI 스텐실 속성, 덮는 식 `Coverage`(모래 셰이더 사본)는 그대로다. 위젯·프리팹·`SandstormLoadingUI`는 바꾸지 않았다.

| 층 | 전 | 후 |
|---|---|---|
| 재 구름 | 노이즈 세 겹, 모두 왼쪽으로 | 다섯 겹 노이즈(`Fbm`, 겹마다 좌표를 돌림) 두 덩어리 — A는 왼쪽 위로, B는 오른쪽 아래로. 화면 비율을 편 좌표라 가로로 늘어나지 않음 |
| 가는 줄기 | 없음 | `Ridged` 네 겹 — 위로 치솟는 가는 연기 줄기. 불빛 가까이에서 밝게 빛남(`_WispStrength`) |
| 불빛 | 화면 아래 한 곳(주황) | 화면 아래 용암빛 + **가는 쪽(오른쪽) 너머의 지옥 불빛**(천천히 숨 쉬듯 밝아졌다 어두워짐, `_HellColor`·`_HellStrength`). 식은 곳은 깊은 붉은색, 뜨거운 곳은 주황. 화면 전체에 옅은 붉은 기운 |
| 가장자리 | 없음 | 가장자리를 어둡게 눌러 가운데 깊이를 냄(`_Vignette`) |
| 재 조각 | 두 겹, 왼쪽 아래로 | 세 겹 — 왼쪽 아래 / 오른쪽 아래 / 열기에 떠밀려 위로 |
| 불씨 | 두 겹, 왼쪽 위로 | **다섯 겹, 겹마다 다른 쪽**(왼쪽 위·오른쪽 위·오른쪽 아래·왼쪽 아래·위). 돌풍이 겹의 방향을 시간에 따라 흔들고, 불씨마다 제 방향으로 조금 튀었다가 꺼지고 다시 피어남. 먼 겹 둘은 붉게, 가까운 겹 셋은 주황으로. 양은 `_EmberDensity` |
| 색 띠 | — | 픽셀마다 아주 작은 값을 더해 흩음(`Dither`) |

머티리얼 값:

| 머티리얼 | 속성 | 전 | 후 |
|---|---|---|---|
| `AshStorm.mat` | `_AshColor` | (0.10, 0.075, 0.07) | (0.045, 0.022, 0.022) |
| | `_SmokeColor` | (0.30, 0.22, 0.20) | (0.24, 0.10, 0.085) |
| | `_GlowColor` / `_GlowHeight` / `_GlowStrength` | (0.85, 0.22, 0.05) / 0.45 / 0.6 | (1.0, 0.30, 0.05) / 0.5 / 0.85 |
| | `_FlakeColor` | (0.55, 0.52, 0.50) | (0.50, 0.44, 0.42) |
| | 새 칸 `_HellColor` / `_HellStrength` / `_WispStrength` / `_Vignette` / `_EmberDensity` | — | (0.72, 0.05, 0.03) / 0.6 / 0.6 / 0.55 / 0.75 |
| `JourneyAtlasScorched.mat` | `_EmberTint` / `_EmberTintStrength` | (1.0, 0.55, 0.30) / 0.25 | (1.0, 0.36, 0.20) / 0.32 (말·마차에 붉은 불빛이 더 묻음, 셰이더는 그대로) |

확인한 방법(Unity가 아님):

- 셰이더 본문을 Unity 매크로 대신 임시 정의를 붙여 Windows SDK `fxc`(ps_4_0·vs_4_0)로 컴파일 — 오류 없음. Unity 컴파일 확인은 아니다.
- 같은 식을 파이썬으로 옮겨 1280×720 한 장을 그려 봄(그 그림은 §4.7 미리보기로 바뀌어 남아 있지 않다). 처음 값(연기 좌표 비틀기 0.55)에서는 좌표가 접혀 연기가 세로 줄로 늘어져 보여 0.3으로 줄였다(소용돌이 몫도 0.9 → 0.6).

조절(머티리얼 `AshStorm.mat`): 붉은 정도 `_HellColor`·`_HellStrength`, 아래 불빛 `_GlowStrength`·`_GlowHeight`, 연기 줄기 `_WispStrength`, 가장자리 어둡기 `_Vignette`, 불씨 양 `_EmberDensity`·속도 `_EmberSpeed`·밝기 `_EmberStrength`. 지옥 불빛의 자리(화면 오른쪽 88%, 위에서 62%)와 겹별 불씨 방향은 셰이더 상수다.

걱정되는 점: ① 화면 아래 불빛이 밝아져 "여정 중" 글자(밝은 재색)가 덜 또렷할 수 있다 — 그러면 `_GlowHeight`를 낮추거나 글자 색을 더 밝게. ② 노이즈 읽기가 3번 → 16번, 불씨 2겹 → 5겹으로 늘었다(전체 화면 한 번 그리기). PC에서는 문제없을 양이지만 로딩 중 프레임이 떨어지면 알려 달라.

확인(사용자): ① 셰이더 오류 없음(분홍 화면 아님) ② 불씨가 여러 방향으로 날리고 꺼졌다 피어남 ③ 연기가 한쪽으로만 흐르지 않고 결이 또렷함 ④ 오른쪽에서 붉은 빛이 번지고 전체가 더 붉음 ⑤ 말·마차·글자가 읽힘 ⑥ 세로 화면에서 늘어나지 않음 ⑦ 덮기·걷어내기 길이는 그대로.

### 4.7 재생 보고 4 — 불씨 60% 줄임·붉은 곳 줄임·각진(로우 폴리) 연기 (2026-11-24 사용자, `AshStormUI.shader` 연기 부분 다시 씀 + 머티리얼 둘 값, 컴파일 미확인)

사용자 보고(§4.6을 본 뒤): 불씨가 너무 많다(60% 줄이기). 붉은 부분이 너무 많다 — 원한 것은 **어두운 연기가 1장 모래처럼 화면을 꽉 채우고 그 사이사이로 붉은 것이 빛나 보이는** 모습. 작위적이다, 더 자연스럽게. 연기는 로우 폴리처럼(말·마차·캐릭터 화풍에 맞게). 참고 그림은 뭉게뭉게한 검은 연기.

§4.6에서 넣은 것 가운데 걷은 것: 노이즈 연기 두 덩어리(`Fbm`)·가는 줄기(`Ridged`)·화면 아래 용암빛·오른쪽 지옥 불빛·화면 전체 붉은 기운, 재 조각 셋째 겹. 속성 `_HellStrength`·`_WispStrength`·`_GlowHeight`도 없앴다. 남긴 것: 불씨 다섯 방향, 가장자리 어둡게, 색 띠 흩기.

새 연기(위젯이 넣는 속성 넷·스텐실 속성·덮는 식 `Coverage` 사본은 그대로, 위젯·프리팹·`SandstormLoadingUI` 무변경):

| 부분 | 내용 |
|---|---|
| 덩어리 (`Puffs`·`Smoke`) | 칸마다 하나씩 놓인 둥근 반구들이 서로 겹쳐 뭉게뭉게한 모양을 만든다. 큰 겹(화면 높이에 3칸)과 작은 겹(6.2칸) 가운데 위에 있는 쪽을 쓴다. 반구는 제자리에서 천천히 맴돌고 작은 겹은 따로 흐른다. 윤곽이 동그랗게만 보이지 않게 좌표를 조금 민다(`Lump`) |
| 각진 면 (`Facet`) | 화면을 고르지 않은 다각형(화면 높이에 `_FacetScale` = 20칸)으로 나누고, 연기의 밝기를 면의 씨앗 자리에서 한 번만 셈한다 → 면 하나가 한 가지 색. 빛은 왼쪽 위에서 온다. 색은 `_AshColor`(그늘 면) ↔ `_SmokeColor`(밝은 면) |
| 움직임 | 연기 전체가 왼쪽 위로 천천히 오른다(면도 함께). 소용돌이(`Curl`)에 조금 밀린다 |
| 붉은 틈 | 연기 뒤에서 불이 타는 구역(느리게 흐르는 노이즈 `mask`)에서만, 덩어리 사이 낮은 면이 붉게 드러난다. 깊을수록 `_HellColor`(깊은 붉은색) → `_GlowColor`(주황). 면마다 조금씩 일렁임 |
| 불빛 번짐 | 이것만 면으로 나누지 않고 픽셀 자리의 높이로 셈해 틈 둘레로 부드럽게 번진다. 아래를 향한 낮은 면은 불빛을 받아 붉어진다 |
| 덮는 앞머리 흔들림 | LC-a 때와 같은 부드러운 노이즈 두 겹(면으로 나누면 앞머리가 계단이 된다) |

머티리얼 값:

| 머티리얼 | 속성 | §4.6 | 지금 |
|---|---|---|---|
| `AshStorm.mat` | `_EmberDensity` | 0.75 | **0.3 (60% 줄임)** |
| | `_AshColor` / `_SmokeColor` | (0.045, 0.022, 0.022) / (0.24, 0.10, 0.085) | (0.03, 0.027, 0.03) / (0.25, 0.228, 0.225) — 붉은 기 없는 숯빛 |
| | `_GlowColor` / `_HellColor` | (1.0, 0.30, 0.05) / (0.72, 0.05, 0.03) | (1.0, 0.42, 0.08) / (0.62, 0.05, 0.03) |
| | `_GlowStrength` / `_Vignette` | 0.85 / 0.55 | 1 / 0.4 |
| | `_FlakeColor` / `_FlakeStrength` | (0.50, 0.44, 0.42) / 0.35 | (0.46, 0.43, 0.42) / 0.22 |
| | 새 칸 `_FacetScale` / `_GlowAmount` / `_GlowLow` | — | 20 / 0.5 / 0.5 |
| | 없앤 칸 | `_HellStrength`·`_WispStrength`·`_GlowHeight` | — |
| `JourneyAtlasScorched.mat` | `_EmberTint` / `_EmberTintStrength` | (1.0, 0.36, 0.20) / 0.32 | (1.0, 0.55, 0.30) / 0.25 (LC-a 값으로 되돌림) |

확인한 방법(Unity가 아님):

- Windows SDK `fxc`(ps_4_0·vs_4_0)로 문법 컴파일 — 오류 없음, 픽셀 셰이더 약 1,750 명령. Unity 컴파일 확인은 아니다.
- 같은 식을 파이썬으로 옮겨 1280×720으로 여러 시각을 그려 보며 값을 잡았다: [미리보기](2026-11-24-chapter2-loading-ash-preview.png)(말·마차·글자 없음, 다 덮인 상태). 거친 길:
  - 삼각 격자에 높이를 얹은 방식 → 연기가 아니라 다각형 배경처럼 보여 버림.
  - 다각형 면 + 포물선 덩어리 → 자갈처럼 보임. 반구 법선으로 바꾸니 뭉게뭉게한 덩어리로 읽힘.
  - 붉은 틈을 덩어리 사이 높이만으로 정하면 시각에 따라 붉은 넓이가 0.7% ~ 3.8%로 크게 흔들리고 덩어리 윤곽을 따라 둥근 띠가 생김 → 덩어리 겹침을 늘리고(반지름 0.66 → 0.80) 맴도는 폭을 줄이고(0.30 → 0.20), 불 구역 `mask`를 따로 둠. 지금 값에서 밝은 불빛 면은 화면의 약 1 ~ 2%.

조절(머티리얼 `AshStorm.mat`): 붉은 틈의 양 `_GlowAmount`(0.6 근처부터 덩어리 옆면까지 붉어져 넓어진다), 밝기 `_GlowStrength`, 아래쪽에 더 많이 `_GlowLow`, 면 크기 `_FacetScale`(작을수록 면이 크고 더 각짐), 연기 밝기 `_SmokeColor`, 불씨 양 `_EmberDensity`.

걱정되는 점: ① 연기 면이 화면에서 약 54픽셀(1080p)이라 말·마차 그림의 면보다 작거나 클 수 있다 — `_FacetScale`로 맞춘다. ② 멈춘 그림은 식은 용암 바위처럼 보일 수 있다. 움직임(덩어리가 맴돌며 오르고 틈이 열렸다 닫힘)은 그림으로 확인하지 못했다. ③ 셈이 §4.6보다 늘었다(칸 해시 약 45번 + 불씨 다섯 겹, 전체 화면 한 번).

확인(사용자): ① 셰이더 오류 없음 ② 어두운 각진 연기가 화면을 꽉 채움 ③ 붉은 것이 틈 사이로만 보임 ④ 불씨가 줄었고 여러 방향으로 날림 ⑤ 움직일 때 연기로 읽히는지(바위처럼 보이지 않는지) ⑥ 말·마차·글자가 읽힘 ⑦ 세로 화면 ⑧ 덮기·걷어내기 길이 그대로.

### 4.8 재생 보고 5 — 너무 각지고 자잘함 → 면을 키우고 부드러운 음영과 섞음 (2026-11-24 사용자 "마인크래프트인 줄", `AshStormUI.shader` 한 곳 + 머티리얼 값, 컴파일 미확인)

사용자 보고(§4.7을 Unity에서 본 뒤): 연기가 너무 로우 폴리다. 너무 각지고 자잘한 조각이 너무 많다. 이 정도로 하지 말고 중화시켜 달라.

원인(§4.7): 연기의 밝기·붉은 틈을 **전부** 면의 씨앗 자리 값으로만 칠해 면마다 색이 뚝뚝 끊겼고, 면이 화면 높이에 20칸(1080p에서 약 54픽셀)이라 조각 수가 많았다.

고친 것:

| 항목 | §4.7 | 지금 |
|---|---|---|
| 연기 값 | 면의 씨앗 자리에서만 셈(면 하나 = 한 색) | 픽셀 자리(매끈함)와 씨앗 자리(면) 두 곳에서 셈해 `_FacetAmount`만큼 섞음. 높이·법선 둘 다 |
| 새 칸 `_FacetAmount` | — | 0.4 (0 = 매끈한 덩어리, 1 = §4.7처럼 면마다 한 색) |
| 면 크기 `_FacetScale` | 20칸 | 11칸(1080p에서 약 98픽셀) — 조각 수 약 30% |
| 붉은 틈 | 면마다 한 색으로 뚝 끊김, 면마다 따로 일렁임 | 섞은 높이로 셈해 가장자리가 부드럽고, 일렁임은 부드러운 노이즈 위상으로 |
| 불 구역(`mask`) | 씨앗 자리 | 픽셀 자리 |
| 면마다 밝기 흔들기 | ±0.015 | 섞는 양에 비례(±0.006) |
| 연기가 오르는 속도 | 면 크기에 묶임 | 화면 기준으로 고정(면 크기를 바꿔도 같은 속도) |

셈은 늘지 않았다(§4.7도 번짐용으로 픽셀 자리 높이를 이미 셈하고 있었다).

확인한 방법(Unity가 아님): `fxc` 문법 컴파일 오류 없음. 파이썬 미리보기를 지금 값으로 다시 그림 — [미리보기](2026-11-24-chapter2-loading-ash-preview.png). 뭉게뭉게한 덩어리에 면이 살짝 잡힌 정도로 보인다.

조절(머티리얼 `AshStorm.mat`): 각진 정도 `_FacetAmount`(더 매끈하게 = 낮춤, 0이면 면 없음), 면 크기 `_FacetScale`(더 큰 면 = 낮춤).

확인(사용자): ① 셰이더 오류 없음 ② 각진 정도가 알맞은지 ③ 움직일 때 연기로 읽히는지 ④ 붉은 틈·불씨 양 그대로.

### 4.9 재생 보고 6 — 연기가 더 이동하게·붉은 틈이 한 곳에만 있음 (2026-11-24 사용자 "비주얼은 이 정도면 충분", `AshStormUI.shader` 값 넷 + 새 칸 하나, 컴파일 미확인)

사용자 보고(§4.8을 Unity에서 본 뒤): 검은 연기가 조금 더 이동하는 느낌이면 좋겠다. 연기 사이 붉은 것이 한 곳에만 있어 이상하다. 모양은 충분하다.

원인:

- 연기 전체가 1초에 화면 높이의 0.025배 왼쪽·0.055배 위로만 움직였다(화면 가로를 지나는 데 약 70초).
- 불 구역(`mask`) 노이즈가 화면 높이에 1.25칸이라 화면에 구역이 하나쯤만 들어왔다.

고친 것:

| 항목 | §4.8 | 지금 |
|---|---|---|
| 연기 전체 이동 | 왼쪽 0.025 · 위 0.055 (화면 높이/초) | 왼쪽 0.10 · 위 0.04 × 새 칸 `_SmokeDrift`(1). 마차가 오른쪽으로 가므로 연기는 왼쪽으로 지나간다. 화면 가로를 약 18초에 지남 |
| 작은 덩어리 겹의 따로 흐름 | (−0.10, 0.08)칸/초 | (−0.20, 0.12)칸/초 |
| 덩어리가 맴도는 빠르기 | 0.20~0.45 | 0.30~0.65 |
| 불 구역 크기 | 화면 높이에 1.25칸, 문턱 0.36~0.70 | 2.7칸, 문턱 0.36~0.66 → 화면에 서너 곳으로 흩어짐. 구역은 연기와 함께 흘러간다 |

모양(면·색·불씨)은 바꾸지 않았다. 파이썬 미리보기 네 시각에서 붉은 틈이 화면 두 곳에서 네 곳에 나뉘어 보였다(움직임은 그림으로 확인 못 함). `fxc` 문법 컴파일 오류 없음.

조절(머티리얼 `AshStorm.mat`): 이동 빠르기 `_SmokeDrift`(2면 두 배), 붉은 틈의 양 `_GlowAmount`.

확인(사용자): ① 셰이더 오류 없음 ② 연기가 왼쪽으로 지나가는 빠르기 ③ 붉은 틈이 여러 곳에 나뉘어 보이고 연기와 함께 흘러감.

### 4.10 기획 의견 — 구름(각진 연기 덩어리)을 걷고 처음 버전 배경으로 (2026-11-24 사용자 전달, `AshStormUI.shader` 배경 부분 + 머티리얼 값, 컴파일 미확인)

기획자 의견(사용자 전달, 첫 재생 화면 스크린샷과 함께): 이 버전이 더 나았다. 구름을 걷어내고 1장 로딩처럼 재와 불씨가 휘날리는 느낌으로.

한 것: 배경을 **LC-a 버전(§4.1, 스크린샷의 모습)으로 되돌렸다.** §4.6~§4.9에서 넣은 배경(노이즈 덩어리·줄기·지옥 불빛 → 각진 연기 덩어리·붉은 틈)은 모두 걷었다.

| 층 | 지금 | 출처 |
|---|---|---|
| 재 구름 | 부드러운 연기 얼룩 세 겹이 화면을 채우며 흐름, 색 (0.10, 0.075, 0.07) ↔ (0.30, 0.22, 0.20) | LC-a 그대로 |
| 아래쪽 불빛 | 화면 아래에서 올라오는 붉은 빛, `_GlowHeight` 0.45·`_GlowStrength` 0.6 | LC-a 그대로 |
| 재 조각 | 세 겹이 세 방향으로(왼쪽 아래·오른쪽 아래·위), 세기 0.35 | 색·세기는 LC-a, 방향은 §4.6 |
| 불씨 | 가는 꼬리 캡슐, 다섯 겹이 다섯 방향으로, 튀었다 꺼짐, 양 `_EmberDensity` 0.3 | 모양 §4.5, 방향 §4.6, 양 §4.7 |
| 색 띠 흩기 | 그대로 둠(눈에 띄는 변화 없음) | §4.6 |

스크린샷과 다른 점 둘(사용자가 그 뒤에 직접 고쳐 달라고 한 것이라 남겼다): ① 불씨가 둥근 점이 아니라 가는 꼬리 모양이고 여러 방향으로 날린다(§4.5 "너무 동그람", §4.6 "사방에서"). ② 말·마차의 검은 가루 점은 없다(§4.4에서 고친 결함).

없앤 속성: `_FacetScale`·`_FacetAmount`·`_SmokeDrift`·`_GlowAmount`·`_GlowLow`·`_HellColor`·`_Vignette`. 되살린 속성: `_GlowHeight`. 함수 `Facet`·`Puffs`·`Smoke`·`Lump`·`Hash2`를 지웠다. 위젯이 넣는 속성 넷·덮는 식 `Coverage` 사본·위젯·프리팹·`SandstormLoadingUI`는 처음부터 지금까지 그대로다.

`fxc` 문법 컴파일 오류 없음. [미리보기 그림](2026-11-24-chapter2-loading-ash-preview.png)은 걷은 버전(§4.9)의 것이라 지금 모습이 아니다.

조절(머티리얼 `AshStorm.mat`): 불씨 양 `_EmberDensity`·속도 `_EmberSpeed`·밝기 `_EmberStrength`, 재 조각 `_FlakeStrength`, 아래 불빛 `_GlowStrength`·`_GlowHeight`, 연기 흐름 `_WindSpeed`.

확인(사용자): ① 셰이더 오류 없음 ② 배경이 스크린샷과 같은 모습 ③ 재와 불씨가 여러 방향으로 날림 ④ 불씨 양이 괜찮은지. 불씨 모양은 가는 꼬리로 정했다(2026-11-24 사용자 "가는 꼬리 유지").

### 4.11 메인별 마차 그림 — 스나이퍼면 스나이퍼 마차 (2026-11-24 사용자 "메인이 스나이퍼일 때 이 이미지, 메인이 정해지지 않으면 아킴보 기본", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 대기)

계획에 없던 기능이다(사용자 직접 지시). 챕터 고르기(§4.3)와 따로 돈다 — 챕터가 위젯(배경·그을음)을, 메인이 그 위젯의 마차 그림을 정한다.

- 그림: 사용자가 준 1536×1024 투명 PNG(원본과 픽셀 대조 — 마차·바퀴·운전석 자리 같음, 바퀴 원판 알파 차이 0) → 새 `SourceArt/JourneyWagonSide_Sniper.png`, 지금 아틀라스를 복사해 마차 칸(0,0,1536,1024)만 바꾼 새 `Textures/JourneyAtlas_Sniper.png`(말 칸·나머지 픽셀 같음 확인). `.meta`는 원본 둘을 복사해 GUID만 새로(`693d3725…`·`26e8b52d…`). 바퀴 회전·운전자 흔들림은 같은 좌표라 코드 그대로 돈다.
- `Runtime/JourneyGraphic.cs`(민형님): 실행 중 덮어쓰는 아틀라스 `SetAtlasOverride(Texture2D)`(null = 기본, 크기 검사, 저장 안 함), `mainTexture`가 덮어쓴 것을 먼저.
- `Runtime/SandstormTransitionVisual.cs`(민형님): `SetWagonAtlas(Texture2D)` — 마차만, 말·길 그대로.
- `Integration/SandstormLoadingUI.cs`: 목록 `mainWagonAtlases`(메인 키 + 아틀라스, 검사 = 키 정의·2048 크기·중복 없음), Buffer `RunDeckReadSink`·`CharacterReadSink`를 받고, 열릴 때(닫혀 있을 때만) 확정 덱 메인 키 → 아틀라스(`TryReadMain` → `WagonAtlasFor`). **덱이 없거나(Run 전·Combat 직접 개발 진입 등) 보유 기록이 맞지 않거나 목록에 없는 메인이면 위젯 기본 아틀라스(아킴보)** — 로딩은 메인을 몰라도 열려야 하므로 예외 대신 기본.
- `Integration/ProjectL.Render.JourneyUI.Integration.asmdef`: 참조 `ProjectL.Core.Contracts` 하나(`EntityKey`·덱·보유 기록 형식).
- `GlobalUICanvas.prefab`: `mainWagonAtlases` = 메인 12(`Unit_Sniper`) → `JourneyAtlas_Sniper`(3줄, CRLF 유지).
- 확인한 순서: 로비 출발은 `RunStartJob`(새 Run 게시) 다음 `LobbyTransitionJob`(전환)이라 첫 로딩부터 새 메인이 보인다.
- 한계: 빌더(`JourneyPackageBuilder`)는 `JourneyAtlas.png`만 다시 만든다 — 스나이퍼 아틀라스는 원본 그림이 바뀌면 다시 만들어야 함. 총의 조준경·개머리판이 옛 머리 흔들림 구역(x 1020~1080, y 420~530)에 있어 좌우로 일렁일 수 있음(재생 확인).
- 기존 시험 `LoadingPresentationTests`는 이미 오디오 null에서 멈춰 결과 같음(고치지 않음).

Unity 확인: ① 메인 아킴보로 출발 → 지금 그림 ② 메인 스나이퍼(로즈)로 출발 → 스나이퍼 마차, 바퀴 굴러감 ③ 2장(맵 2)에서도 스나이퍼 마차 + 재·그을음 ④ Combat 직접 개발 진입 → 아킴보 그림, 예외 없음 ⑤ 총 일렁임이 거슬리는지.

## 5. 커밋 묶음 (권장)

- LC-a·LC-b: 새 파일 여섯 + `.meta` 여섯은 한 커밋(머티리얼·Variant가 셰이더·머티리얼 GUID를 가리킴).
- LC-c: `AssemblyInfo.cs`·`SandstormLoadingUI.cs`·`GlobalUICanvas.prefab`은 한 커밋. LC-a·LC-b 뒤이거나 함께(`GlobalUICanvas`가 `AshJourney`를 가리킴). 코드만 커밋하면 목록이 비어 지금과 같고, 프리팹만 커밋하면 없는 칸이라 Unity가 무시한다.
- LC-d: 문서.
