# 챕터 2 로딩 화면(화산재·불씨) 세션 인계

- 작성: 2026-11-24
- 설계: [chapter2-loading-ash-design](../specs/2026-11-24-chapter2-loading-ash-design.md) (LA1~LA7, 결정 Q-LA1~Q-LA8 모두 권장안)
- 계획: [chapter2-loading-ash-plan](../plans/2026-11-24-chapter2-loading-ash-plan.md) (Phase LC-a~LC-d, 실행 기록 §4)
- 상태: LC-a~LC-c 완료 + 재생 보고 두 건 반영. **LC-d 남음.** 컴파일·재생은 사용자가 Unity에서 확인하는 중(첫 재생 화면 확인됨 — 화산재 배경·불씨·글자 "좋음"). 커밋 전.

## 1. 무엇을 만들었나

챕터 1 "로딩 씬"은 씬이 아니라 `GlobalUICanvas.prefab` 안의 공용 화면(`SandstormLoading`, 민형님 `Render/Shader/View/CustomShader/UI/Loding/`)이다. 로딩 시스템·표현 계약·위젯 클래스는 그대로 두고 **그림만 바꾼 2장 위젯을 하나 더 두고, 화면이 열릴 때 챕터로 고른다.**

| 파일 (`…/UI/Loding/` 아래, 따로 적은 것 제외) | 새로/수정 | 내용 |
|---|---|---|
| `Shaders/AshStormUI.shader` | 새로 | `ProjectL/UI/AshStorm` — 재 구름·아래쪽 붉은 불빛·재 조각·불씨(가는 꼬리 캡슐). 위젯이 넣는 속성 넷 이름 유지, 덮는 식 `Coverage`는 모래 셰이더 사본(diff로 같음 확인) |
| `Shaders/JourneyAtlasScorchedUI.shader` | 새로 | `ProjectL/UI/JourneyAtlasScorched` — 말·마차 어둡게·그을음 얼룩(부드러운 값 노이즈)·불빛 물들임 |
| `Materials/AshStorm.mat`, `Materials/JourneyAtlasScorched.mat` | 새로 | 위 셰이더 + 노이즈 `SandstormNoise.png` |
| `Prefabs/AshJourney.prefab` | 새로 | `SandstormJourney` Variant — 배경·마차·말 머티리얼, 길 색, 글자 색 |
| `Integration/SandstormLoadingUI.cs` | 수정 (민형님 파일) | 목록 `chapterVisuals`(맵 키 + 위젯), Buffer `CurrentMapKey`로 고름(`VisualFor`), 닫혀 있을 때만 고르고 닫힐 때까지 고정, 고른 위젯만 켬(`ShowOnly`) |
| `Systems/AssemblyInfo.cs` | 수정 (한 줄) | `InternalsVisibleTo("ProjectL.Render.JourneyUI.Integration")` — 로딩 연결 어셈블리가 internal `BufferSystemKey`를 읽게(TP-1 A) |
| `Prefabs/UI/GlobalUICanvas.prefab` | 수정 (121줄 추가) | `SandstormLoading` 아래 `SandstormJourney` 다음에 `AshJourney` 인스턴스(꺼짐), 목록 = 맵 키 2 |

새 에셋 `.meta`는 모두 GUID를 직접 지어 썼다(머티리얼·Variant·`GlobalUICanvas`가 GUID로 서로 가리킴). GUID·fileID는 계획 §4.1~§4.3 표에 있다. `GlobalUICanvas`의 중첩 인스턴스 fileID는 Unity 규칙 `(인스턴스 ^ 원본) & 0x7FFF…`로 셌고, 기존 `SandstormJourney` 인스턴스 번호로 규칙을 확인했다.

결과: 1장·맵 없음은 모래, 맵 키 2(1장 보스 승리 뒤 로딩부터, 2장 안 전환, 2장에서 로비로 돌아갈 때)는 화산재.

## 2. 진행 방식 (이번 세션에서 지킨 것)

- 설계 → 결정 → Task 계획 → Phase 하나씩 구현 → Phase마다 멈추고 보고(사용자 "Start LC-x"로 다음 Phase).
- 계획 중 설계와 다른 사실을 찾으면 구현하지 않고 먼저 물었다(TP-1: 설계 LA5의 "Buffer를 `StageUI`처럼 읽는다"가 어셈블리 경계 때문에 안 됨 → 사용자가 A 선택).
- 계획에서 Claude가 정한 것은 TP-2~TP-11로 적어 확인받았다(사용자 "그대로").
- View 작업이라 **새 시험 없음, MSBuild 안 돌림, 컴파일은 사용자 Unity** — 보고마다 "컴파일 미확인".
- 에셋(머티리얼·Variant·프리팹 연결)은 에디터 없이 YAML로 만들었다(Q-LA8). 만들 때 대상 fileID를 원본 프리팹과 하나씩 대조했다.
- 다른 사람이 쓴 기존 시험은 고치지 않았다(`LoadingPresentationTests` — 호진님·민형님, 지금도 오디오 null 검사에서 먼저 멈출 것으로 보임, TP-9).
- 기록: Phase·재생 보고마다 계획 §4에 실행 기록, CLAUDE.md "현재 상태" 11-24 줄을 갱신.
- 커밋·push는 하지 않았다(사용자가 함).

## 3. 재생 보고로 고친 것

| 보고 | 원인 | 고침 | 기록 |
|---|---|---|---|
| 마차·캐릭터에 검은 가루 같은 점이 빼곡 | 그을음 노이즈를 칸마다 독립인 64×64 텍스처에서 아틀라스 × 6으로 바로 읽음 → 마차 위 약 290칸의 낱낱 점 | 배경 셰이더와 같은 부드러운 값 노이즈 `Noise(p)`, `_SootScale` = 아틀라스 한 변의 얼룩 칸 수 | 계획 §4.4 |
| 불씨가 너무 동그람 → 얇게, 더 빛나게, 빠르게 | — | 꼬리 달린 가는 캡슐(반지름 0.010~0.022칸, 꼬리 0.08~0.16칸), 번짐 ×2·심 흰빛↑, 속도 약 2.5배 | 계획 §4.5 |
| 화산재가 한 방향으로만 흐름, 배경이 탁하고 해상도가 낮아 보임 → 불씨는 사방에서, 더 지옥답고 붉게 | 연기·재 조각·불씨 겹이 모두 한쪽으로만 움직임, 연기 노이즈 세 겹(굵은 겹 65%), 회갈색 낮은 대비 | `AshStormUI.shader` 다시 씀 — 서로 반대로 흐르는 다섯 겹 노이즈 연기 두 덩어리 + 가는 줄기, 아래 용암빛 + 오른쪽 지옥 불빛, 가장자리 어둡게, 재 조각 세 방향, 불씨 다섯 방향(돌풍·튀었다 꺼짐), 색 띠 흩기. `AshStorm.mat` 색·새 칸 다섯, `JourneyAtlasScorched.mat` 불빛 물들임 더 붉게 | 계획 §4.6 |
| 불씨가 너무 많음(60% 줄이기), 붉은 곳이 너무 많음, 작위적 → 어두운 연기가 화면을 채우고 틈 사이로만 붉게, 연기는 로우 폴리로 | §4.6의 노이즈 연기·줄기·아래 불빛·오른쪽 불빛이 화면을 붉게 덮음 | `AshStormUI.shader` 연기 부분 다시 씀 — 겹치는 반구 덩어리(`Puffs`)를 다각형 면(`Facet`)마다 한 색으로, 불 구역에서만 덩어리 사이 낮은 면이 붉게 + 부드러운 번짐. `AshStorm.mat` 불씨 양 0.75 → 0.3·숯빛·새 칸 `_FacetScale`·`_GlowAmount`·`_GlowLow`, `JourneyAtlasScorched.mat` 물들임은 LC-a 값으로 | 계획 §4.7 |
| 연기가 너무 각지고 자잘함("마인크래프트인 줄") → 중화 | 연기 값을 전부 면의 씨앗 자리로만 칠했고 면이 화면 높이에 20칸 | 픽셀 자리(매끈함)와 씨앗 자리(면)를 `_FacetAmount` 0.4만큼 섞음, 면 크기 `_FacetScale` 20 → 11, 붉은 틈·일렁임도 부드럽게 | 계획 §4.8 |
| 연기가 더 이동하는 느낌으로, 붉은 틈이 한 곳에만 있어 이상함(모양은 충분) | 연기 이동이 느림(화면 가로 약 70초), 불 구역이 화면에 하나쯤 | 연기 전체 이동 왼쪽 0.10·위 0.04 × 새 칸 `_SmokeDrift`, 작은 겹 흐름·맴도는 빠르기 올림, 불 구역을 화면 높이에 2.7칸으로 잘게(서너 곳) | 계획 §4.9 |
| 기획 의견: 첫 재생 버전이 더 나음 — 구름을 걷고 1장처럼 재와 불씨가 휘날리게 | — | 배경을 LC-a 버전(부드러운 연기 얼룩 세 겹 + 아래쪽 불빛)으로 되돌림, 각진 연기·붉은 틈과 그 속성 일곱을 걷음. 재 조각 세 방향·불씨 다섯 방향(가는 꼬리, 양 0.3)은 남김 | 계획 §4.10 |

앞의 두 고침은 셰이더만 바꿨고, 셋째는 셰이더와 머티리얼 둘의 값을 바꿨다(속성 계약·위젯·프리팹·`SandstormLoadingUI`는 그대로). 셋째·넷째는 `fxc` 문법 컴파일과 파이썬 미리보기(지금 그림은 넷째 것)([그림](../plans/2026-11-24-chapter2-loading-ash-preview.png))으로만 봤다. 사용자 Unity 확인은 아직(점 → 얼룩, 불씨 모양, 넷째 고침 전체 — 특히 움직일 때 연기로 읽히는지).

## 4. 남은 일 (새 세션 시작점)

1. **사용자 확인 결과 받기**: 계획 §4.1 Ua·§4.2 Ub·§4.3 Uc(설계 §4의 Unity 확인 여덟), §4.4·§4.5 재생 확인. 색·세기 조절은 머티리얼에서(`AshStorm.mat`의 `_EmberDensity`·`_EmberSpeed`·`_FlakeStrength`·`_GlowStrength` 등, `JourneyAtlasScorched.mat`의 `_SootAmount`·`_SootScale`). 불씨 꼬리 길이·굵기를 머티리얼로 빼 달라고 하면 셰이더 속성으로 옮긴다(지금은 상수).
2. **LC-d** (계획 §2 LC-d):
   - d.1 민형님 공유 메모 새 `docs/superpowers/handoffs/2026-11-24-chapter2-loading-minhyeong-share.md` — 바꾼 줄(`SandstormLoadingUI` 새 칸·고르기·Buffer 요구, `GlobalUICanvas` 인스턴스·목록, `AssemblyInfo` 한 줄과 쓰는 범위), 새 에셋, 기존 시험 메모(TP-9: 고칠 때 Buffer도 필요), 설치 메뉴·빌더·`JourneyPrefabTests` 경로 낡음(설계 F1~F3)과 설치 메뉴를 다시 돌리면 `visual`만 다시 쓰고 `chapterVisuals`·`AshJourney`를 모름, 덮는 식 사본(TP-10), 원본 `SandstormJourney` 라벨의 `m_fontColor32`(흰색)·`m_fontColor`(갈색) 불일치.
   - d.2 설계 §6 구현 메모(계획과 다른 점: 같은 위젯 두 줄 검사, 불빛 물들임 밝기 경계, 그을음 노이즈 방식 바뀜, 불씨 모양 바뀜, 파일 줄 끝 LF), CLAUDE.md 줄.
   - d.3 묶음 끝 검토 에이전트 하나(SSOT·SOLID·FW 계약·변경 독립성·캡슐화·C#/Unity·If/Tick) → 결과 보고, 반영은 사용자 결정.
3. **커밋**(사용자): 계획 §5. 셰이더·머티리얼·Variant 새 파일 + `.meta` 열 개는 한 커밋, `AssemblyInfo.cs`·`SandstormLoadingUI.cs`·`GlobalUICanvas.prefab`은 한 커밋(그 뒤이거나 함께). **작업 트리의 `New Fmod Event Catalog.asset`·`FMODStudioCache.asset`·글꼴 SDF 둘은 에디터가 바꾼 것이라 이 작업이 아니다.**

## 5. 범위 밖 (설계 LA7)

로딩 소리 2장 전용, 걸음·흔들림·덮기 시간 2장 값, 빌더·설치 메뉴·기존 시험 경로 고치기, 형태가 훼손된 2장 아틀라스 그림(오면 Variant의 `atlas` 칸만 교체), 마차 앞을 지나는 불씨 층(Q-LA6), 2장 새 문구(Q-LA7).
