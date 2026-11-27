# 전투 View 전용 클립 모델 재생을 하나로 — 빌드에서만 안 도는 문제 설계 초안

- 날짜: 2026-11-26
- 상태: **결정 완료 — Q-CM1 A·Q-CM2 A, P1~P5 그대로(2026-11-26 사용자 "권장안대로 진행").** [Task 계획](../plans/2026-11-26-combat-view-clip-sampling-plan.md) CM-a 코드 → CM-b 문서·공유.
- 요청: 사용자 "이전 빌드에서 기둥·꼬리 등이 Animator가 없어 실행이 안 되던 이슈 파악" → "세 곳의 클립 재생을 하나로 정리하는 설계 써줘".
- 영역: 모두 전투 View(`ViewSystem/Combat/`). 바뀌는 줄에 현강님·천명님·민형님 줄이 있어 고친 뒤 공유 메모로 넘긴다(§8).
- 관련: [기둥·플랫폼 계획](../plans/2026-11-18-combat-pillar-platform-view-plan.md) "2026-11-26 기둥 Animator 빌드 대응", [1장 보스 설계](2026-11-19-combat-stage1-boss-pattern-view-design.md) SW16, [꼬리 보스 설계](2026-11-20-combat-tail-boss-view-design.md) TB17~TB18, [폴더 배치 안내](../viewDocs/combat-view-folder-guide.md) §2.

## 1. 지금 사실

### 1.1 원인

- 기둥 붕괴 모델, 2장 보스 꼬리, 1장 보스 확성기는 유닛이 아니다. 그래서 유닛 클립 채널(`UnitClipChannel`)을 쓰지 않는다.
- 셋 다 처음 설계에서 "Animator·Controller 없이 `AnimationClip.SampleAnimation`으로 시각을 직접 넣는다"로 만들었다(1장 보스 SW16, 꼬리 보스 TB18, 폴더 안내 §2 "View 전용 필드 물체" 줄).
- 이 클립들은 Generic(Non-Legacy) 클립이다.
  - 에디터에서는 `SampleAnimation`이 Animator 없이도 돈다.
  - Player 빌드에서는 샘플 대상에 Animator가 없으면 샘플되지 않는다.
  - 근거는 Unity 이슈 제목 "non legacy animations cannot be sampled outside the editor without an animator"이다. 이슈 페이지 본문은 열리지 않아 제목만 확인했다.
  - 같은 내용이 지금 임시 수정의 주석에도 적혀 있다("빌드에서 Non-Legacy 클립을 샘플링하려면 대상인 모델 루트에 Animator가 필요합니다").
- 그래서 에디터 확인은 늘 통과하고 빌드에서만 드러났다.
- 세 프리팹 모두 Animator가 없었다.
  - 프로젝트 FBX는 모두 `animationType: 2`(Generic), `avatarSetup: 0`이다. 가져온 모델에 Animator가 저절로 붙지 않는 것으로 보인다.
  - 근거 1: 기둥 프리팹에는 민형님이 Animator를 직접 넣어야 했다.
  - 근거 2: 꼬리 프리팹 `Stage2BossTail.prefab`에는 Transform·SkinnedMeshRenderer만 있다.
  - 근거 3: 확성기 프리팹(FBX Variant)에는 추가 컴포넌트가 없다.
  - 유닛은 셋업 도구(`CharacterAnimationSetup` 등)가 Animator를 넣어 해당이 없다.
  - 기둥 옛 코드는 Animator를 찾으면 오히려 꺼 두었다(11-22 "그 Animator는 재생 동안 꺼 둡니다").

### 1.2 런타임에서 `SampleAnimation`을 부르는 곳

| 부품 | 폴더 | 샘플 대상 | 프리팹 Animator | 지금 막은 방법 |
|---|---|---|---|---|
| `FieldTailBossTail` | `Display/Map/` | 꼬리 인스턴스 루트(`gameObject`) | 없음 | `[RequireComponent(typeof(Animator))]` — 천명님 `9a56b6fde`(11-25). 꼬리 표시가 `AddComponent`할 때 Animator가 같이 붙음 |
| `FieldStage1BossSpeaker` | `Display/Map/` | 확성기 FBX 루트(`gameObject`) | 없음 | 같은 줄 — 현강님 `4961b0369`(11-25) |
| `CombatPillarCollapsePlayer` | `Presentation/Environment/` | 모델 안 첫 Animator 객체, 없으면 모델 루트 | 민형님이 넣음(`75220087f`, 켜짐·컨트롤러 없음) | `ClipRootOf`가 없으면 모델 루트에 붙이고, 켜고, 컨트롤러를 비움 — 현강님 `5deffca77`(11-26) |
| `UnitClipChannel`(되돌린 뒤 보충 찍기 세 줄, `:727`·`:735`·`:756`) | `Display/Unit/` | 그 유닛 Animator 객체 | 늘 있음 | 해당 없음(채널이 Animator를 넘겨받아 씀) |

- 에디터 도구 `Tool/Editor/CharacterAppearanceSetup.cs:255`도 부르지만 에디터 전용이라 범위 밖이다.
- 열차(`FieldRailwayPresenter`), 아티팩트 모델(`ArtifactModelPlayback`), 유닛 채널 본 재생은 Animator + PlayableGraph로 돈다. 이 문제와 관계없다.

### 1.3 기둥: 병합에서 빠진 판

- 같은 파일을 현강님(`5deffca77`, 10:10)과 민형님(`75220087f`, 10:23)이 따로 고쳤다.
- 병합 `136f7c4e7`(10:23)에서 `CombatPillarCollapsePlayer.cs` 충돌을 **현강님 판으로** 풀었다. 지금 HEAD의 그 파일은 `5deffca77`과 같다.
- 민형님 판의 Manual PlayableGraph 코드는 없어졌다. 프리팹 Animator와 계획 문서 절은 남았다.
- 그 계획 절("2026-11-26 기둥 Animator 빌드 대응")은 없어진 판 기준으로 적혀 있다.
  - "Manual PlayableGraph로 평가", "재생 코드에 … SampleAnimation 호출 없음"이라고 적혀 있다.
  - 사용자 Player 빌드 확인 기록도 그 판의 것이다.
- **지금 들어가 있는 조합(현강님 코드 + 민형님 프리팹 Animator)을 빌드에서 확인한 기록은 찾지 못했다.**

### 1.4 "Animator 없음"이 남아 있는 문서

- 폴더 배치 안내
  - 머리 갱신 줄 28(기둥)·45(꼬리): "Animator 없음".
  - §2 "View 전용 필드 물체" 줄 162: "클립은 `AnimationClip.SampleAnimation`으로 넣고".
  - §2 "몸과 다른 부위" 줄 197: "부위 모델 클립은 모델 부품(`SampleAnimation`)이 돌린다".
- 1장 보스 설계 SW16(`:239`): "기둥 붕괴처럼 … (Animator·Controller 없음)".
- 꼬리 보스 설계 `:329` "Animator 없음"은 프리팹 사실이라 그대로 맞다.

### 1.5 두 재생 방식의 성질 (이 프로젝트에서 본 것)

| | `SampleAnimation` + Animator | Manual PlayableGraph(`AnimationClipPlayable` → `AnimationPlayableOutput`) |
|---|---|---|
| 쓰는 곳 | 지금 세 부품, 유닛 채널 보충 찍기 | 열차, 유닛 채널 본 재생, 아티팩트 모델, 민형님 기둥 판(병합에서 빠짐) |
| 곡선 쓰기 | 부를 때마다 클립의 곡선을 모두 쓴다(값이 일정한 곡선도). 기둥의 "되돌리기 → 샘플 → 길이·착지 보정"이 이것에 기댄다 | 바깥에서 Transform을 되돌리면 값이 일정한 곡선을 다시 써 주지 않는 경우가 있다. 꼬리 보스 계획 §8.12·§8.13에서 재생 진단 로그로 확인했고, 그래서 유닛 채널이 `SampleAnimation`으로 한 번 더 찍는다. 민형님 기둥 판은 "평가 뒤 자세를 되돌림 기준으로 다시 기억"해 피했다 |
| 클립 이벤트 | 내지 않는다 | 낸다. 확성기 공격 클립(`ClipEvent` 0.75초)·꼬리 클립(`ClipEvent` 0.767초)은 받는 컴포넌트가 없어 `fireEvents`를 꺼야 한다 |
| 수명 | 없음 | 그래프를 만들고 지워야 한다(정상 끝·실패 길·`OnDestroy`) |
| 빌드 비용 | 재지 않았다. 부르는 수: 꼬리 보일 때 프레임당 1, 확성기 수만큼 프레임당, 기둥 붕괴 중 프레임당 1(+ 준비 때 3) | 한 번 묶고 평가 |

## 2. 목표와 범위

- **목표**
  1. 빌드에서만 깨지는 원인(샘플 대상에 Animator 없음)을 한 곳에서 막는다. 빠뜨리면 컴파일이 막게 한다.
  2. 세 부품의 동작·시각·자세는 그대로 둔다.
  3. 다음 "View 전용 클립 물체"가 같은 함정을 밟지 않게 규칙과 문서를 고친다.
  4. 기둥 계획 문서를 지금 코드와 맞춘다.
- **범위 밖**
  - 클립·프리팹·DB 값. 민형님이 넣은 기둥 프리팹 Animator는 그대로 둔다(CM4).
  - Core, Factory, 서비스 키.
  - 에디터 도구(`Tool/Editor/`).
  - 열차·아티팩트·유닛 채널 본 재생(이미 Animator를 거침).

## 3. 설계 (Q-CM1 권장 A 기준)

### CM1 공용 정적 부품 `Presentation/Pieces/CombatClipSampling`

- 자리: 폴더 안내 §1.1에서 `Presentation/Pieces/`가 "클립 재생 단위"의 자리다(`CombatClipPlayback`·`CombatClipPiece`와 같은 곳). `Display/Map/`(꼬리·확성기), `Presentation/Environment/`(기둥), `Display/Unit/`(유닛 채널)이 함께 부른다.
- 멤버 둘:
  - `internal static Animator PrepareModel(GameObject clipRoot)` — View 전용 모델용이다. 유닛 표시 Animator에는 부르지 않는다(유닛 채널이 넘겨받으므로).
    1. `clipRoot` 자신에 붙은 Animator를 찾는다. 자식은 보지 않는다(P1).
    2. 없으면 붙인다.
    3. 컨트롤러 비움, 루트 모션 끔, `cullingMode = AlwaysAnimate`, 켬(P2).
    4. 그 Animator를 돌려준다.
  - `internal static void Sample(Animator target, AnimationClip clip, float time)` — 인자를 검사한 뒤 `clip.SampleAnimation(target.gameObject, time)`을 부른다.
- 핵심은 서명이다. **샘플 대상을 GameObject가 아니라 Animator로 받으므로, Animator 없는 대상에는 샘플할 수 없다.** 조건을 주석이 아니라 컴파일이 지킨다. 다만 서명이 지키는 것은 "Animator가 붙은 객체"까지다. 켜짐·활성·클립 루트인지는 부르는 쪽이 맞춘다(View 전용 모델은 `PrepareModel`이 켬).
- 시간·상태(Idle 반복, 한 번 재생, 바깥 시계, 솟은 정도, 길이·착지 보정)는 그대로 각 부품이 갖는다. 이 부품은 "이 시각의 자세를 넣는다" 하나만 한다.

### CM2 부르는 쪽

| 부품 | 바뀌는 것 |
|---|---|
| `FieldTailBossTail` | `[RequireComponent(typeof(Animator))]`를 걷는다(P4). `Bind`에서 `_animator = CombatClipSampling.PrepareModel(gameObject)`. `Sample()` 세 줄을 `CombatClipSampling.Sample(_animator, …)`로 바꾼다. remarks의 Animator 문장은 "Animator는 `CombatClipSampling`이 준비"로 고친다 |
| `FieldStage1BossSpeaker` | 같다. 준비는 `Bind`에서 한다. `Sample()`은 `_animator`가 없으면 아무것도 하지 않는다. `Spawn`이 `AddComponent` 바로 뒤에 `Bind`를 불러 그 사이에 `Update`는 돌지 않지만, 순서에 기대지 않는다 |
| `CombatPillarCollapsePlayer` | 클립 루트 고르기는 지금 규칙 그대로다(모델 안 첫 Animator 객체, 없으면 모델 루트). 고른 객체로 `PrepareModel`을 부른다. `ClipRootOf`의 Animator 설정 줄은 걷는다. `Prepare`·`Sample`의 두 줄을 `CombatClipSampling.Sample`로 바꾼다. 길이·착지 보정은 무변경 |
| `UnitClipChannel`(Q-CM2 A) | 보충 찍기 세 줄 `clip.SampleAnimation(target, t)`를 `CombatClipSampling.Sample(_animator, clip, t)`로 바꾼다. 같은 호출이라 동작이 같다 |

### CM3 규칙

- 폴더 안내 §2에 줄 하나를 더한다: "**런타임 코드에서 `AnimationClip.SampleAnimation`은 `CombatClipSampling.Sample` 안에서만 부른다.**"
  - View 전용 모델은 `PrepareModel`로 Animator를 받아 쓴다.
  - 에디터 도구는 예외다.
  - 지키는지는 `Tool/Editor` 밖에서 `SampleAnimation`을 grep해 그 부품 한 곳만 나오는지로 본다.
- §2의 "View 전용 필드 물체" 줄과 "몸과 다른 부위" 줄은 클립 문장을 "`CombatClipSampling`으로 넣는다"로 고친다.

### CM4 기둥 프리팹 Animator

- 민형님이 넣은 프리팹 Animator(켜짐·컨트롤러 없음)는 그대로 둔다(P3).
  - `PrepareModel`이 그것을 찾아 쓰므로 런타임에 붙이는 일이 없다.
  - 원본 기둥 표시에도 붙어 있지만, 컨트롤러가 없고 기둥에는 `CombatAnimationEvents`가 없어 유닛 채널이 넘겨받지 않는다. 아무것도 하지 않는다.

### CM5 문서

- 기둥 계획 "2026-11-26 기둥 Animator 빌드 대응" 절 머리의 정정 줄(PlayableGraph 판이 병합에서 빠졌다는 사실, 빌드 확인은 그 판 기준)은 사실이라 이 설계를 쓸 때 먼저 달았다. CM-b에서는 구현 결과(대신함)를 덧붙인다.
- 폴더 안내
  - 머리 줄 28·45의 "Animator 없음"을 고친다.
  - §1.1 `Presentation/Pieces/` 예에 `CombatClipSampling`을 더한다.
  - §2 줄 셋을 고치거나 더한다(CM3).
- 1장 보스 설계 SW16에 "대신함(이 설계 CM1)" 한 줄을 단다.
- 이 설계 끝에 구현 메모를 단다.

### CM6 Q-CM1 B를 고르면 (Manual PlayableGraph)

- 같은 자리에 정적 부품 대신 작은 클래스 `CombatClipModel`을 둔다. Animator 준비, Manual 그래프, 클립 바꾸기, `Dispose`를 갖는다.
- 세 부품은 `OnDestroy`에서 `Dispose`를 부른다. `fireEvents`는 끈다.
- 기둥은 민형님 판처럼 평가 뒤 자세를 되돌림 기준으로 다시 기억한다.
- 꼬리(솟아 뚫기 ↔ Idle ↔ Hit)·확성기(Idle ↔ 나옴·공격)는 클립을 바꿀 때 값이 일정한 곡선이 다시 써지는지 먼저 확인해야 한다(§1.5).
- 유닛 채널 보충 찍기는 그래프 위에 곡선을 채우는 용도라 `SampleAnimation`이 남는다. CM3 규칙은 "View 전용 모델은 이 부품으로"로 좁아진다.
- 세 부품 모두 빌드에서 다시 확인해야 한다.

## 4. 바뀌는 동작

- **화면 변화 없음 예상.** 같은 `SampleAnimation` 호출을 같은 대상에 하고, Animator 설정도 지금과 같다(켜짐·컨트롤러 없음).
- 꼬리·확성기의 Animator는 지금은 `RequireComponent`가 `AddComponent` 순간에 붙인다. 바꾸면 `Bind`가 붙인다. 두 곳 모두 `AddComponent` 바로 뒤에 `Bind`를 불러 같은 순간이다.
- 기둥은 Animator 설정 줄이 `ClipRootOf`에서 공용 부품으로 옮겨질 뿐이다.

## 5. 원칙 점검

- **SSOT.** "View 전용 모델에 클립 자세를 넣으려면 샘플 대상에 켜진 Animator가 있어야 한다"는 조건과 그 Animator 설정이 지금은 세 벌이다(`RequireComponent` 둘, `ClipRootOf`). 이것을 `PrepareModel` 하나로 모은다. 런타임 `SampleAnimation` 호출도 한 곳이 된다(Q-CM2 A).
- **SRP·SOLID.** 공용 부품은 "그 시각의 자세 넣기"만 한다. 시간 규칙·상태·보정은 각 부품이 갖는다. 새 물체는 부품을 부르기만 하면 되고 기존 셋은 바뀌지 않는다.
- **FW 계약.** 서비스·모듈 등록, Factory, 서비스 키 모두 무변경이다. 정적 도우미 하나다.
- **기능 변경 독립성.** 세 부품의 시간·상태 규칙은 서로 모른다. 공용 부품을 바꾸면 셋이 같이 바뀌는데, 이는 의도한 공유다(빌드 조건이 하나라서).
- **영역.** 모두 전투 View 안이다. 다른 작업자 줄(현강님 확성기·기둥, 천명님 꼬리, 민형님 기둥 줄)은 고친 뒤 공유한다.

## 6. 정할 것

| 번호 | 질문 | 권장 | 다른 안 |
|---|---|---|---|
| **Q-CM1** | 재생 방식 | **A** `SampleAnimation` + Animator를 공용 부품 한 곳으로(CM1~CM5). 원인은 Animator 유무 하나이고 서명이 그것을 막는다. 지금 빌드에서 도는 동작을 그대로 옮겨 다시 볼 것이 적다. 빌드 비용이 문제로 드러나면 그때 B | **B** Manual PlayableGraph(CM6). Unity가 런타임에 많이 쓰는 길이지만, 이 프로젝트에서 이미 겪은 함정 둘(값이 일정한 곡선, 클립 이벤트)을 세 부품에 새로 들이고 세 부품 모두 빌드 재확인이 필요하다 |
| **Q-CM2** | 유닛 채널 보충 찍기 세 줄도 공용 부품을 지나게 할지 | **A** 지나게(런타임 호출 한 곳 규칙을 grep으로 지킬 수 있다. 동작 같음) | **B** 그대로(채널은 Animator를 늘 갖는다. 규칙은 "View 전용 모델"만) |

설계에서 정한 것(확인 대상):
- **P1** `PrepareModel`은 샘플 대상 자신의 Animator만 찾는다. 기둥의 "첫 Animator 객체" 고르기는 기둥 부품에 그대로 남는다.
- **P2** Animator는 켠 채로 둔다. 지금 빌드에서 도는 상태(현강님 수정)를 그대로 옮긴 것이다. 꺼도 되는지는 확인하지 않았다.
- **P3** 기둥 프리팹 Animator는 그대로 둔다.
- **P4** 꼬리·확성기의 `RequireComponent`는 걷는다. Animator 규칙을 한 곳에 두기 위해서다.
- **P5** 에디터 도구는 범위 밖이다.

## 7. Phase(안)

- **CM-a 코드**
  - 새 `Presentation/Pieces/CombatClipSampling.cs`(+ `.meta`).
  - 고치는 파일: 꼬리·확성기·기둥 부품과 (Q-CM2 A면) 유닛 채널.
  - 새 시험 없음(View 작업 규칙). 컴파일 미확인으로 보고한다.
- **CM-b 문서·공유**
  - CM5 문서.
  - 공유 메모 `handoffs/2026-11-26-combat-view-clip-sampling-share.md`(미전달, §8).
  - 묶음 끝 검토 하나.
- **사용자 확인** — §9 목록. 개발 빌드 포함.

CM-a 전에 지금 HEAD 그대로 개발 빌드에서 §9 1~3을 한 번 보면 회귀 기준이 생기고, 지금 조합이 빌드에서 확인된 적 없는 문제(§1.3)도 함께 풀린다(권장, 사용자 몫).

## 8. 공유

| 대상 | 내용 |
|---|---|
| 현강님 | 확성기 `RequireComponent` 줄(`4961b0369`)과 기둥 `ClipRootOf`(`5deffca77`)가 공용 부품으로 옮겨짐. 동작 같음 |
| 천명님 | 꼬리 `RequireComponent` 줄(`9a56b6fde`)이 공용 부품으로 옮겨짐 |
| 민형님 | 병합 `136f7c4e7`에서 PlayableGraph 판이 빠지고 현강님 판이 남은 사실. 프리팹 Animator는 그대로 씀. 계획 절에 정정을 단 것. 다시 PlayableGraph로 갈지는 Q-CM1 B로 열려 있음 |

## 9. 확인 목록 (사용자)

1. **개발 빌드, 1장 보스:** 확성기가 나오는 클립 → Idle 반복 → 음파 예고 때 이동 → 음파 공격 클립(쏘는 순간과 피격이 맞음).
2. **개발 빌드, 2장 꼬리 보스:** 솟아 뚫기 → Idle → 맞을 때 Hit → 회수 역재생·내려감. 꼬리가 처음 보이는 첫 프레임과, 숨겼다가 Idle로 다시 보일 때 자세가 튀지 않는지(첫 샘플은 아직 꺼진 객체에 들어감 — HEAD와 같은 순서, 묶음 끝 검토 1).
3. **개발 빌드, 기둥:** 쓰러지는 클립, 길이 유지, 착지 칸 맞춤, 1초 충돌, 1.2초 잔해 교체. 붕괴 도중 포기·씬 종료 뒤 남는 모델이나 오류가 없는지.
4. 에디터 재생에서도 1~3이 같은지.
5. 콘솔에 Animator·클립 관련 경고가 없는지.
6. (선택) 개발 빌드 Profiler로 2·3 동안 `SampleAnimation` 비용. 크면 Q-CM1 B를 다시 본다.

## 출처

- [Unity Issue Tracker — non legacy animations cannot be sampled outside the editor without an animator](https://issuetracker.unity3d.com/issues/non-legacy-animations-cannot-be-sampled-outside-the-editor-without-an-animator-error-pops-up-when-animator-is-added) (제목만 확인, 본문은 열리지 않음)
- [Unity Discussions — SampleAnimation works in editor but not in build](https://discussions.unity.com/t/animationclip-s-function-sampleanimation-works-well-in-unity-editor-but-its-not-work-when-build/673342)

## 10. 구현 메모 (2026-11-26, CM-a·CM-b, 컴파일·빌드 미확인)

- 새 `Presentation/Pieces/CombatClipSampling.cs`(+ `.meta`). 꼬리·확성기·기둥·유닛 채널이 부른다.
- 계획 TP-1: 꼬리·확성기는 `Bind`가 아니라 "처음 샘플할 때" 준비한다(지연 속성 `Model`). 꼬리가 숨긴 채 붙어 `Awake`가 늦기 때문이다. 준비되는 시각은 `Bind`의 첫 샘플로 지금과 같다.
- 기둥 `ClipRootOf`는 Animator를 돌려준다. 고르는 규칙은 그대로다.
- 런타임 `.SampleAnimation(` 호출은 공용 부품 한 곳이다(`Tool/Editor` 제외, grep).
- 문서
  - 폴더 배치 안내: 갱신 줄, 머리 줄 두 곳, §1.1 `Pieces/`, §2 줄 둘 고침, 새 §2 줄 "View 전용 클립 모델".
  - 1장 보스 설계 SW16에 대신함 줄.
  - 기둥 계획 정정 줄에 구현 결과.
  - 공유 메모 [clip-sampling-share](../handoffs/2026-11-26-combat-view-clip-sampling-share.md)(미전달).
- 묶음 끝 검토 약 8.9(컴파일 오류 후보 0·높음 0·중간 1·낮음 6). 반영 내용과 그대로 둔 것은 [계획 §5.2](../plans/2026-11-26-combat-view-clip-sampling-plan.md).
