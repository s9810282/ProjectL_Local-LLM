# 아티팩트 Drop·Idle 애니메이션과 복수 드롭 이펙트 연결 설계 (호진)

- 작성·갱신: 2026-11-23. Codex가 초안을 쓰고, Claude가 같은 날 검수해 보완했다(§11).
- 상태: 사용자 검토 뒤 Task 계획 작성(2026-11-23 사용자 "이제 계획 문서 작성") → [Task 계획](../plans/2026-11-23-artifact-drop-idle-presentation-plan-Hojin.md). 사용자 요구와 작성자 제안을 나눠 적는다. AP-a~AP-c 코드 완료(2026-11-23, 구현 메모 §12), 에셋 연결(AP-d)은 아티팩트 모델·클립 대기.
- 사용자 요청: 전투와 **연결 구조**를 맞추고, 아티팩트에 드롭 애니메이션·Idle 애니메이션·복수의 드롭 이펙트를 넣을 수 있게 한다. 전투 구조 전체를 똑같이 만드는 요구가 아니다.
- 추가 사용자 확정: **Idle은 드래그 중인 모델에서도 재생할 수 있게 한다.** 다만 애니메이션 작업자는 드래그 상황을 모르므로, 애니메이션을 보고 드래그에 어울리면 넣고 이상하면 빼도록 아티팩트마다 켜고 끈다(2026-11-23 보충).
- 추가 사용자 확정(2026-11-23): **전투 코드와 엮지 않는다.** 아티팩트 전용 애니메이션·이펙트다. 대신 애니메이션과 이펙트를 **연결하는 방식은 전투와 같게** 해서, DB/SO를 다루는 방법(외형 → 연출 묶음 → 클립·이펙트 목록, 이펙트 = 기준 시점 + 지연 + 보정)이 같아야 한다. **칸 이름은 전투 동작 칸을 따르지 않고 아티팩트에 맞게** 짓는다.
- 이번 범위는 로비 아티팩트 보드다. 전투 중 유물 발동 연출, Core 계산, FieldCamera, Architecture, 새 UI 화면, 사운드는 포함하지 않는다.

## 1. 현재 코드와 변경이 필요한 이유

| 현재 사실 | 근거 | 설계에 미치는 영향 |
|---|---|---|
| 외형 값은 이름·설명·아이콘·프리팹만 가진다 | `Data/View/Table/Artifact/Item/ArtifactViewDataSO.cs` | 연출 설정 참조가 필요하다 |
| 놓기는 입력 Buffer에 Place/Move 명령을 제출하고, Core 결과 번호가 대기 번호와 같을 때 소비한다. 숨김 중에도 소비하며 이때 `isVisible`이 거짓이다 | `ArtifactDragController.SelectReleased`, `ConsumeEditResult(bool isVisible)`, `ArtifactPopupController.Tick` | 성공한 드롭과 그때 보이는지를 이미 한 곳에서 안다. 새 상태가 필요 없다 |
| Place/Move 성공 결과에 ArtifactId·InstanceId가 있다 | `ArtifactActionResult.Success(artifactId, instanceId)` | View가 대상 인스턴스를 추정하지 않는다. Core 변경이 필요하지 않다 |
| 보드 갱신(`_refresher.Refresh`)이 결과 소비보다 먼저다(Tick·Show 둘 다) | `ArtifactPopupController.Tick`·`Show` | 보드를 확정 위치로 맞춘 뒤 같은 프레임에 그 모델의 Drop을 시작할 수 있다 |
| Render는 ClearBoard 뒤 모든 모델을 다시 빌린다 | `ArtifactPopupView.Render` | 하나를 놓을 때 다른 모델의 Idle이 모두 처음으로 돌아간다. InstanceId별 차이 반영이 필요하다 |
| 드래그는 별도 모델 풀을 쓴다. 끄는 동안 후보 칸이 바뀌거나 돌리면 새 프리뷰 답이 올 때까지 모델을 잠깐 끄고(`ClearPreview`), 판 밖이면 끈 채로 둔다(`Show`의 빈 모양). 놓으면 모델을 풀에 돌려준다(`Hide`) | `ArtifactDragDisplay.Begin`·`Show`·`ClearPreview`·`Hide`, `ArtifactDragController.ApplyCandidate` | 드래그 Idle은 집기(Begin)~놓기(Hide)에 묶는다. 칸을 옮길 때마다 꺼졌다 켜지므로 켜질 때 Idle을 처음부터 다시 시작하지 않는다 |
| 좌표·회전·배율은 `ArtifactBoardMapper.ApplyModelPose`가 인스턴스 루트에 쓴다 | `ArtifactBoardMapper` | 애니메이션은 루트 아래만 움직이면 서로 겹치지 않는다 |
| 팝업 Tick에는 deltaTime이 없다. `LobbyViewSystem.Tick(deltaTime)`이 받은 값을 아래로 넘기지 않는다 | `LobbyViewSystem.Tick`, `LobbyViewPopups.Tick`, `ILobbyPopup.Tick` | 시간 공급은 Unity 게임 시간 그래프로 한다(§6). Tick 서명 사슬을 바꾸지 않는다 |
| `EffectScope.Play`는 같은 종류도 요청마다 하나씩 낸다. 부모를 null로 주면 월드 자세로 놓는다. Play별 핸들·공개 Dispose는 없고, 서비스가 Scope를 Shutdown까지 쥔다 | `EffectScope.Play`·`StopAll`, `EffectSystem.CreateHandle` | Scope는 하나만 받아 다시 쓴다. 판 위에 고정되는 이펙트라 따라가는 받침이 필요 없다 |
| 전투는 Animator를 넘겨받아(컨트롤러 비움·루트 모션 끔·Animator 이벤트 끔) 게임 시간 그래프로 재생하고, 끝나면 되돌린다. 이벤트 시각은 DB가 클립의 `ClipEvent` 등에서 읽는다 | `UnitClipChannel`, `CombatClipEvents.ReadTimings`, `CombatAnimationEvents` | 아티팩트도 같은 방식으로 맞춘다(§2). 프리팹 컨트롤러를 "비워 두라"고 검사할 필요가 없다 |
| 전투 이펙트 큐 = 이펙트 종류 + 기준 시점(Start·Event·End 등) + 지연(초) + 자리 + 위치·회전 보정. 끝나지 않는 파티클은 종류마다 한 번 **경고**만 한다 | `CombatEffectCueEntry`, `CombatCueAnchor`, `CombatEffectWindow` | 드롭 이펙트 항목도 이 모양으로 맞춘다. 반복 파티클은 오류로 막지 않는다 |
| 새 이펙트가 생기면 그 작업을 하는 쪽이 `EffectType` 끝에 번호를 적어 값을 더하고 Render 이펙트 표 항목을 등록해 왔다(용근님 `BoomSmall`·`FallingRocksSmall`·`BlackFlame`·`RedFlame`·`SoundWind`·`TowerSmoke`, 천명님 `SelfDestruction`, 호진님 `StageNodeBreak*` 21~28, 민형님 `MagmaCannon`~`SkullEyeFire` 29~46) | `Data/Render/Table/Effect/Enum/EffectType.cs`와 그 git 기록 | 아티팩트 이펙트도 같은 방식으로 우리가 더한다(§3.2) |
| 아티팩트 모델 프리팹 셋과 바닥은 Default 레이어(0)다. 팝업은 출력 카메라 마스크에 설정 층(`outputLayerName` = UI)을 더한다 | `Prefabs/Artifacts/*.prefab`, `ArtifactPopupConfig_Default.asset`, `ArtifactPopupOutputMask` | 이펙트 프리팹 레이어를 모델과 같은 층으로 맞추면 보인다(§7.3) |
| 지금 아티팩트 프리팹 셋 모두 Animator·클립·파티클이 없다 | `Prefabs/Artifacts/*.prefab` | 애니메이션 확인은 아트가 들어온 뒤다. 이펙트만 있는 설정은 기존 Render 이펙트로 먼저 확인할 수 있다 |

코드 경로에서 `Data/`는 `Assets/ProjectL/Script/Systems/DataBaseSystem/Data/`, 나머지 아티팩트 View 파일은 `Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/ArtifactPopup/` 아래다.

## 2. 연결 방식 — 전투와 맞추는 것

이 초안은 다음 **A안**을 제안한다. 사용자가 확정한 것은 연결 구조와 필요한 동작이며, 구체 재생 방식·세부 정책은 이 문서의 검토 대상이다.

| 방식 | 장점 | 비용·판단 |
|---|---|---|
| **A. 아티팩트 전용 연출 SO + 클립 재생 부품 + 공용 Effect 서비스** | 클립·이펙트 목록을 에셋으로 교체한다. 데이터, 시점 계산, 클립 재생, 이펙트 내기의 책임이 나뉜다 | 아티팩트용 작은 재생 부품이 필요하다. 전투 코드를 참조하지 않고 같은 모양으로 연결하므로 제안 |
| B. 프리팹마다 Animator Controller의 Idle/Drop 상태·파라미터를 맞춤 | Animator 작업자가 상태 전환을 편집하기 쉽다 | 클립·전환이 Controller와 SO로 나뉘고 상태 이름 계약이 생긴다. 이펙트 시점을 Controller에서 읽을 수 없다 |

전투와 맞추는 것은 **아래 표의 연결 모양**이다. 전투 코드(`CombatComposition`, `CombatPieceRun`, `UnitClipChannel`, `CombatEffectWindow`)와 전투 SO 형식(`CombatEffectCueEntry`, `CombatCueAnchor`, `CombatClipMotionInput` 등)을 아티팩트에서 참조하거나 공용화하지 않는다(사용자 확정). 아티팩트 전용 형식을 새로 두고, 칸 이름은 아티팩트 동작(Idle·Drop)에 맞게 짓는다(사용자 확정). 같게 맞추는 것은 연결의 모양뿐이다.

| 연결 지점 | 전투 | 아티팩트 |
|---|---|---|
| 외형 → 연출 묶음 | 유닛 외형 SO → 클립 묶음 SO(`CombatUnitAnimationSO`) | `ArtifactViewDataSO` → `ArtifactPresentationSO` |
| 동작 칸 | 공격·피격 칸 = 클립 + 재생 배율 + 섞기 + 큐 목록 | Idle 칸 = 클립 + 재생 배율, Drop 칸 = 클립 + 재생 배율 + Idle 복귀 섞기 + 드롭 이펙트 목록 |
| 이펙트 항목 | 종류 + 기준 시점 + 지연 + 자리 + 위치·회전 보정 + 끝 | 종류 + 기준 시점(Start·Event·End) + 지연 + 위치·회전 보정. 자리는 "놓인 자리" 하나, 끝은 자연 끝 하나라 칸을 두지 않는다 |
| 시점의 원본 | DB가 클립의 `ClipStart`·`ClipEvent`·`ClipEnd` 시각을 읽음(셋 다 필수) | Start = 0, End = Drop 클립 길이(표식 없이), Event = Drop 클립의 `ClipEvent` 시각(선택) |
| 프리팹 표시 | Animator와 같은 GameObject의 이름표 컴포넌트 `CombatAnimationEvents` | Animator와 같은 GameObject의 `ArtifactModelView` |
| 재생 | Animator를 넘겨받아 게임 시간 그래프, Idle 바닥 위에 사건 클립, 끝나면 되돌림 | 같은 방식. Idle 바닥 위에 Drop |
| 이펙트 창구 | Scope 하나, 요청마다 Play, 전체 정리는 StopAll | 같은 방식 |
| Idle 원본 | 프리팹 Animator 컨트롤러 | 연출 SO의 Idle 클립(차이: 아티팩트에는 기존 컨트롤러가 없고, 사용자가 데이터로 넣기를 요청) |

```mermaid
flowchart LR
    V[ArtifactViewDataSO] --> P[ArtifactPresentationSO]
    P --> A[Idle / Drop 클립]
    P --> E[드롭 이펙트 목록]
    C[Core 배치 성공 결과] --> R[결과 소비 · 대상 식별]
    R --> D[드롭 연출 시작]
    A --> D
    E --> D
    D --> M[모델 클립 재생]
    D --> F[공용 EffectScope]
```

## 3. 에셋 저작 계약

### 3.1 외형과 연출 설정

`ArtifactViewDataSO`의 기존 직렬화 입력에 선택 참조 `presentation`을 추가한다. 참조 형식은 새 `ArtifactPresentationSO`다. 런타임에는 SO가 아니라 검사된 불변 `ArtifactPresentationData`를 넘긴다(P2·P3).

| 연출 SO 칸 | 뜻 |
|---|---|
| `idle.clip` | 반복 재생할 Idle AnimationClip. 없으면 기본 자세 |
| `idle.speed` | 양수 재생 배율. 기본 1 |
| `idle.playWhileDragging` | 끄는 동안의 드래그 모델에도 Idle을 재생할지. 기본 켬. 애니메이션이 드래그에 어색하면 끈다(끄면 드래그 모델은 기본 자세) |
| `drop.clip` | 배치 성공 때 한 번 재생할 Drop AnimationClip. 없으면 동작 없이 이펙트만 |
| `drop.speed` | 양수 재생 배율. 기본 1. 클립의 `ClipEvent` 시각에도 같이 적용되고, 초 단위 지연·섞기 초는 바꾸지 않는다 |
| `drop.toIdleBlendSeconds` | Drop 끝에서 Idle/기본 자세로 섞는 시간. 0 이상, 기본 0 |
| `dropEffects[]` | **0개 이상**의 드롭 이펙트 항목. 모두 실행하며 같은 종류의 중복도 허용 |

Drop으로 들어가는 섞기는 두지 않는다. 새로 놓은 모델은 막 나타나고, 옮긴 모델은 자리가 바로 바뀌므로 섞을 이전 자세가 없다. 클립에는 `ClipStart`·`ClipEnd` 표식을 찍지 않아도 된다(Start = 0, End = 클립 길이). 받은 통짜 클립을 그대로 쓸 수 있게 하기 위해서다.

한 연출 SO를 여러 아티팩트가 같이 쓸 수 있다. 재생 시간·진행 위치는 모델별 런타임 상태이고 SO는 바꾸지 않는다. 연출 SO가 없으면 지금처럼 정적 모델이다. Idle만, Drop만, 이펙트만 설정하는 것도 유효하다.

### 3.2 드롭 이펙트 항목

전투 이펙트 큐 항목과 같은 이름·뜻을 쓴다.

| 항목 칸 | 뜻 |
|---|---|
| `effect` | Render DB의 `EffectType`. 프리팹을 View SO에 중복 등록하지 않는다 |
| `anchor` | 기준 시점. Drop 애니메이션 위의 순간이며 이펙트의 준비·사라짐이 아니다. `Start` = Drop 시작, `Event` = Drop 클립의 `ClipEvent` 시각, `End` = Drop 클립 끝 |
| `delay` | 기준 시점 뒤 초. 0 이상, 기본 0 |
| `positionOffset` | 놓인 자리(판 위 중심) 기준 위치 보정. x 오른쪽·y 위·z 아티팩트 앞(논리 회전 기준) |
| `rotationOffset` | 놓인 자리의 논리 회전 뒤에 더하는 회전(오일러 각) |

- 실제 내는 시각 = 기준 시점의 클립 시각 ÷ `drop.speed` + `delay`. Drop 클립이 없으면 Start = End = 0이다. 예: `Event`에 먼지·빛 두 개, `End`에 파편 하나, `End` + 0.2초에 잔광 하나. 이펙트가 사라지는 때는 정하지 않는다(스스로 끝남).
- `Event`는 Drop 클립의 `ClipEvent` 이벤트 시각이다. 표식 함수 이름만은 전투와 같은 `ClipEvent`로 둬서 애니메이션 작업자가 찍는 규칙을 하나로 한다. `ClipEvent`가 여럿이면 가장 이른 것을 쓰고, 다른 이름의 이벤트는 보지 않는다. 시각은 DB를 만들 때 한 번 읽는다(`AnimationClip.events`, 런타임에서도 쓸 수 있는 API). 작업자가 표식 없는 통짜 클립을 주면 Start·End + 지연만 쓰거나, Unity 애니메이션 창(FBX 클립이면 가져오기 설정의 Events)에서 `ClipEvent`를 직접 찍는다. 순간이 더 필요해지면 같은 규칙으로 기준 시점과 표식을 하나씩 더한다.
- 같은 시각의 항목은 같은 프레임에 목록 순서대로 모두 낸다. 한 프레임이 길어 여러 시각을 지나면 지난 항목을 모두 한 번씩 낸다.
- 이펙트 자리는 Drop을 시작할 때 Mapper로 구한 **판 위 확정 중심·논리 회전**이다. 모델의 애니메이션 흔들림·배율·프리팹 회전 보정은 따라가지 않는다.
- 드롭 이펙트는 스스로 끝나는 일회성 파티클을 기준으로 한다. 반복·Ring Buffer 파티클은 막지도 경고하지도 않는다. 받침 없이 내므로 인스턴스를 들여다볼 수 없고(전투는 따라가는 받침이 있어 종류마다 경고), 팝업을 닫으면 StopAll로 모두 거두므로 남지 않는다. 계속 도는 이펙트는 Unity 확인에서 눈으로 드러난다(계획 TP-11).
- 아티팩트별 이펙트 **선택과 시점**은 이 목록, 이펙트 **프리팹과 풀 설정**은 Render DB가 원본이다.
- 아티팩트용 새 이펙트가 생기면 전투와 같은 방식으로 우리가 등록한다(2026-11-23 사용자 확정): `EffectType` **맨 끝**에 번호를 적어 값을 더하고(에셋이 번호로 저장하므로 중간에 끼우지 않음), Render 이펙트 표 항목 에셋을 만들어 이펙트 표에 넣는다. 프리팹은 기존 규칙대로 루트에 `ParticleSystem`·`ParticleStopNotifier`가 있어야 한다. Render DB는 민형님 영역이라 바꾼 줄을 민형님께 공유한다. 기존 이펙트만 쓰면 등록할 것이 없다.

### 3.3 모델 바인딩

클립을 쓰는 프리팹에는 **Animator와 같은 GameObject**에 `ArtifactModelView`를 하나 둔다(전투 `CombatAnimationEvents`와 같은 자리). 이름표 역할을 하며, 애니메이션 창에서 고를 `ClipEvent()` 함수를 갖는다. 실행 중에는 Animator 이벤트를 꺼서 이 함수가 불리지 않는다.

```text
Prefab Root           ← ArtifactBoardMapper가 위치·회전·배율을 씀
└─ Model (Animator + ArtifactModelView)   ← 권장: 루트가 아닌 자식
   └─ 뼈·메시 …        ← Drop/Idle이 움직이는 대상
```

- Animator는 프리팹 루트가 아닌 자식에 두기를 권장한다. 그러면 클립이 무엇을 움직여도 Mapper가 정한 판 위 자세와 겹치지 않는다. 이 배치는 검사로 막지 않는다(틀리면 모델이 판 원점에 붙어 보여 바로 드러난다).
- 클립이 움직일 수 있는 속성을 따로 제한하지 않는다. 다만 재생 부품이 되돌리는 것은 **Animator 아래 Transform의 로컬 위치·회전·배율**뿐이다. 재질 색·켜짐 같은 다른 곡선을 Drop에서 쓰면 Drop 마지막 값을 기본값과 같게 만든다(문서 규칙, 검사 없음).
- `ArtifactModelView`는 모델 인스턴스를 만들 때 한 번 찾는다(풀 생성 때, 프레임마다 아님). 프리팹 안 표시 컴포넌트이고 씬·서비스 검색이 아니다.
- 재생 부품은 전투 채널처럼 Animator를 넘겨받는다: 원래 컨트롤러·루트 모션·이벤트 켜짐을 기억하고, 컨트롤러를 비우고 루트 모션·이벤트를 끈 뒤 게임 시간 그래프로 재생한다. 최종 폐기 때 되돌린다. 프리팹 자체는 바꾸지 않는다. 연출 SO가 있는 아티팩트는 Idle도 SO에서만 읽는다.
- 넘겨받을 때 Animator 아래 Transform의 기본 로컬 자세를 한 번 저장하고, 풀 반환·드래그 끝·중단 때 그 값으로 되돌린다. 그래프는 풀 인스턴스와 수명을 같이하고, 반환 중에는 멈춘다.
- 클립이 하나도 없는 아티팩트(이펙트만·설정 없음)는 Animator를 만들거나 넘겨받지 않는다. 지금 정적 프리팹을 일괄 수정하지 않는다.
- `ArtifactModelView`는 DB 생성 때 프리팹을 검사하므로 전투 이름표처럼 입력 계층(`Data/View/Table/Artifact/Item/`)에 둔다.

## 4. 재생 정책

다음 중 드래그 Idle은 사용자 확정이다. 나머지 세부 동작은 작성자 제안이다.

| 상황 | 동작 |
|---|---|
| 팝업 최초 열기/재열기 | 보드의 모델은 Idle. 기존 배치를 새 드롭으로 재생하지 않음 |
| 보유 목록에서 집기 | `idle.playWhileDragging`이 켜져 있으면 드래그 모델의 Idle을 0부터 시작해 놓을 때까지 반복. 꺼져 있으면 기본 자세 |
| 판의 모델을 집기 | 그 모델의 Drop과 아직 안 낸 이펙트를 취소하고 원래 표시를 숨김(지금과 같음). 드래그 사본은 위와 같음 |
| 드래그 이동·회전·프리뷰 갱신 | 루트 자세·프리뷰만 갱신. Idle 재시작 없음 |
| 칸을 옮기거나 돌려 모델이 잠깐 꺼짐, 판 밖으로 나감 | 지금 코드가 새 프리뷰 답을 기다리는 동안·판 밖에서 드래그 모델을 끈다. 드래그는 이어지므로 다시 켜질 때 Idle을 처음부터 다시 시작하지 않음 |
| 판에 맞게 넣지 않고 마우스를 뗌 | 드래그 모델이 사라지며 Idle도 끝남(풀 반환). 다시 집으면 Idle을 0부터 다시 재생 |
| 새 Place 성공 | 결과가 가리킨 인스턴스에 Drop 1회 → Idle 반복 |
| Move 성공 | 옮긴 인스턴스에 같은 방식으로 Drop 1회 → Idle. 같은 칸·회전으로 성공한 Move도 포함 |
| 배치 거부·드래그 취소·판 밖에 놓기 | Drop·이펙트 없음. 남은 원래 모델은 Idle |
| 보유 목록으로 Return 성공 | 모델 반환. 드롭 연출 없음 |
| Drop 클립 없음 | Start = End = 0으로 보고 이펙트를 지연대로 낸다. 모델은 Idle/기본 자세 |
| Idle 클립 없음 | Drop 뒤 기본 자세로 돌아감 |
| 다른 인스턴스를 놓음 | 기존 모델의 Idle·Drop 시간은 그대로. 여러 인스턴스의 Drop이 동시에 진행될 수 있음 |
| 연출 중 다시 집기 | 그 모델의 Drop과 안 낸 이펙트 취소. 새 입력을 연출 끝까지 막지 않음 |
| 숨김·닫기·연결 교체·씬 이탈·오류 정지 | 안 낸 이펙트 취소, 낸 이펙트 회수(StopAll), 클립 정리 뒤 모델 반환. 나중에 몰아서 재생하지 않음 |

드래그 사본의 Idle은 집을 때 0부터 시작한다. 원본과 사본의 위상은 맞추지 않는다. 이미 낸 이펙트는 판 위 고정 자리에서 스스로 끝나며 재집기·재배치를 따라가지 않는다. 팝업을 숨기면 남은 이펙트도 바로 거둔다.

Drop의 끝은 클립 재생 끝이고 이펙트 전체 끝과 다르다. 클립이 끝나면 Idle로 섞고, `End` 뒤 지연이 남은 이펙트는 Idle 중에 마저 낸다. 게임의 배치 성공과 입력 가능 여부는 연출을 기다리지 않는다.

## 5. 결과와 연출을 잇는 경로

1. 드롭 입력은 지금처럼 `ArtifactViewBuffer.Submit`으로 낸다. 새 상태를 더하지 않는다.
2. Core가 보드와 결과를 게시한다. View는 지금 순서대로 보드 표시를 먼저 맞춘다.
3. `ArtifactDragController.ConsumeEditResult` 한 곳에서 기존 번호·입력 일치 검사를 한 뒤, **성공한 Place/Move이고 `isVisible`이 참이면** 새 좁은 계약 `IArtifactDropPresentation.PlayDrop(instanceId)`를 부른다. 대상 ID는 결과의 InstanceId다.
4. 성공 대상이 지금 보드 표시에 없거나 ID가 비어 있으면 원인 번호·ID를 넣은 예외를 낸다(Core 결과와 보드가 어긋난 계약 오류). 연출 설정이 없는 것은 정상 무연출이다.
5. 문구 갱신·입력 제거는 기존 소비 경로 그대로다. 결과는 한 번만 소비되므로 Drop도 한 번만 시작한다. 시작 실패는 기존 RuntimeFaultBoundary로 전파하고 다시 시도하지 않는다.
6. 숨김 중 도착한 결과는 `isVisible`이 거짓으로 소비되어 Drop이 없다. 다시 열 때 지난 결과로 Drop을 재생하지 않는다.

`LastCommand`를 재생 부품이 따로 매 프레임 읽거나, 스냅샷 차이로 Drop을 추정하지 않는다. 종류 ID만으로 같은 종류의 인스턴스 하나를 고르지 않는다. 재생 부품은 Buffer/Core를 모르고 대상과 연출 설정만 받는다.

## 6. 책임과 변경 경계

새 이름은 설계상의 이름이다. 세부 파일 분할은 같은 책임 경계를 지키는 범위에서 구현 계획이 정한다.

| 구성 요소 | 책임 |
|---|---|
| `ArtifactPresentationSO/Data` | Idle·Drop·복수 이펙트의 입력·검사·불변 값. Drop 클립의 `ClipEvent` 시각도 여기서 한 번 읽음 |
| `ArtifactModelView` | 프리팹 안 Animator 자리 표시와 `ClipEvent` 이름표(입력 계층) |
| `ArtifactBoardRefresher` | Buffer → 표시 값 변환. `ArtifactPopupItem`에 연출 값을 함께 실음 |
| `ArtifactPopupView` | 바닥·표시 켜고 끄기·씬 루트·기존 표시 계약 유지. 아래 부품을 만들고 위임 |
| 배치 모델 보관부(`ArtifactPlacedModels`) | InstanceId별 모델 유지·추가·삭제·자세 갱신, InstanceId로 찾기 |
| 모델 풀(`ArtifactModelPool`) | 프리팹별 풀과 인스턴스마다 붙는 재생 부품의 수명(만들 때 붙임·반환 때 멈춤·폐기 때 그래프 해제). 판과 드래그가 각자 하나씩 씀 |
| `ArtifactModelPlayback` | 모델 하나의 Animator 넘겨받기·Idle/Drop 재생·섞기·중단·자세 복원. 클립 있는 연출을 처음 묶을 때만 그래프를 만듦. Effect 서비스/Buffer를 모름 |
| `ArtifactDropPresentation` | `PlayDrop` 대상의 Drop 시작, Drop 재생 시간에 맞춰 이펙트 항목 내기, 안 낸 항목 취소 |
| `ArtifactDropEffects` | 공용 EffectScope 하나, 요청마다 Play(월드 자세, 부모 없음), StopAll |
| `ArtifactDragDisplay` | 드래그 사본 대여 수명. 같은 모델 재생 부품으로 Idle만 실행 |
| `ArtifactPopupViewFactory` | 위 부품 생성·의존성 연결. 애니메이션/시점 진행은 구현하지 않음 |
| `ArtifactPopupController` | 기존 Tick/Show/Hide/Dispose에 드롭 연출의 진행·정리 호출을 연결 |

**배치 모델 유지:** `Render`의 전체 ClearBoard를 InstanceId별 차이 반영으로 바꾼다. 같은 InstanceId·같은 프리팹은 다시 빌리지 않고 자세만 Mapper로 고친다. 새 인스턴스만 빌리고 사라진 인스턴스만 반환한다. InstanceId는 한 아티팩트에 묶여 있어 연출 설정 비교는 하지 않는다. 바닥은 표시 수명당 하나다. ClearBoard는 초기화 안 됨·숨김·폐기 때의 전체 정리로 남긴다.

**시간:** 모델 그래프는 전투 채널처럼 Unity 게임 시간(`DirectorUpdateMode.GameTime`)으로 돈다. 이펙트 시점은 별도 시계를 두지 않고 기존 팝업 Tick에서 Drop 재생의 현재 시각을 읽어 판단한다. 그래서 재생 배율과 이펙트 시점이 어긋나지 않고, 로비 Tick 서명에 deltaTime을 더하지 않는다. 옵션 창이 timeScale을 0으로 만들면 연출도 함께 멈춘다. 드래그 모델이 프리뷰 때문에 잠시 꺼져도 그래프 시간은 이어진다.

## 7. 이펙트 서비스·수명·검사

### 7.1 기존 서비스 경로

생성·등록·조회는 지금 코드 기준이다.

- 생성: `RenderSystemFactory`가 EffectSystem 생성.
- 내부 등록: `EffectSystem.ExportServices`가 `IEffectSystemServices`와 모듈 등록.
- 보관: `RenderCoreGroup`이 내부 Reader로 받아 `EffectSystemServices`에 보관.
- 상위 노출: Render Group Context → Global의 `RenderServiceCommand` → 루트의 Global Context.
- 새 소비: `LobbyViewSystem.Compose`가 이미 쓰는 `global.RenderServiceCommand.CoreGroup`에서 `EffectSystemServices`를 받아 `ArtifactPopupServices`에 한 칸으로 넘긴다. 루트에 Effect 서비스를 추가 Export하거나 키로 우회 조회하지 않는다.

`ArtifactDropEffects`는 `LobbyViewSystem`과 같은 수명으로 한 번 만들고, Scope는 처음 낼 때 한 번 받아 로비 재진입·팝업 재열기에도 다시 쓴다(서비스가 Scope를 Shutdown까지 쥐므로 여러 번 받으면 쌓인다).

### 7.2 복수 재생과 회수

- 항목마다 `EffectScope.Play`를 한 번 부른다. 같은 EffectType도 항목 수만큼 나온다. 랜덤 선택·첫 항목만·종류별 중복 제거는 하지 않는다.
- 부모는 null로 주고 확정 월드 자세를 넘긴다. 그래서 단위 배율로 놓이고, 판·모델·씬이 꺼지거나 바뀌어도 이펙트 인스턴스가 함께 꺼지거나 파괴되지 않는다. 받침 오브젝트는 두지 않는다. 프리팹의 `EffectPrefabOriginOffset`은 기존 서비스가 적용한다.
- 스스로 끝나면 기존 서비스가 풀로 돌려준다.
- 팝업 숨김·폐기: 안 낸 항목을 버린 뒤 StopAll. 이 호출은 기존 표시 정리 경로(`IArtifactPopupPresenter.Hide`, 호스트 감싸개 안)에서 하므로 교체된 연결의 늦은 정리는 새 연결의 이펙트를 거두지 못한다. 새 세대 번호·발행 중 예약 같은 별도 장치는 두지 않는다.
- 지금 Scope API의 `Stop(effectType)`은 종류별 첫 항목만 멈추므로 쓰지 않는다. 개별 회수가 필요 없는 설계다(판 위 고정·자연 끝).

### 7.3 검사와 실패

검사는 틀리면 조용히 안 보이는 것만 막고, 저작 자유를 줄이는 검사는 두지 않는다.

| 검사 | 언제 | 실패 시 |
|---|---|---|
| 배율 양수·유한, 섞기 시간 0 이상, 지연 0 이상, 정의된 기준 시점, Empty가 아닌 EffectType | DB 생성(불변 값 생성자) | 예외 |
| `Event`를 고른 항목이 있는데 Drop 클립에 `ClipEvent`가 없거나 Drop 클립이 없음 | DB 생성 | 예외(그대로 두면 그 이펙트가 영영 안 나옴) |
| 클립이 하나라도 있는데 프리팹에 `ArtifactModelView`가 없거나 둘 이상, 또는 같은 GameObject에 Animator가 없음 | DB 생성 | 예외 |
| Render DB에 없는 EffectType | 첫 재생(기존 EffectSystem) | 기존 예외 그대로 |

두지 않는 검사(초안에서 뺌): 허용 곡선 목록, 3단 계층(PlacementRoot/AnimationHost/VisualRoot) 강제, Animator 컨트롤러 비움·루트 모션 충돌 검사(넘겨받기로 대신), 반복·Ring Buffer 파티클 오류·경고, 출력 Layer 런타임 검사.

**레이어는 검사하지 않고 이펙트 프리팹 레이어를 맞춘다**(2026-11-23 사용자 확정). 아티팩트 모델과 같은 층(지금 Default)으로 두면 로비 출력 카메라에 보인다. 주의할 것 둘:

- 파티클은 오브젝트마다 자기 레이어로 그려지므로, 레이어를 바꿀 때 하위 오브젝트까지 함께 바꾼다(Unity가 묻는 창에서 "하위 포함").
- 전투와 같이 쓰는 이펙트 프리팹의 레이어를 바꾸면 전투 화면에도 영향이 간다. 두 화면에서 모두 보이는 층이 아니면 아티팩트용 사본을 만들어 새 `EffectType`으로 등록한다(§3.2). 코드가 풀 인스턴스의 레이어를 바꾸지 않는다.

## 8. 구조 원칙 점검

| 기준 | 이 설계의 적용 |
|---|---|
| SSOT | 성공 여부·대상·좌표 = Core 결과/Buffer, 클립·이펙트 목록 = 연출 SO, 이벤트 시각 = Drop 클립의 `ClipEvent`, 이펙트 프리팹 = Render DB, 진행 시각 = Drop 재생의 그래프 시간 |
| S | 결과 소비, 모델 보관, 클립 재생, 시점 계산, 이펙트 수명을 나눔. Controller가 곡선/파티클 구현을 갖지 않음 |
| O | 다른 아티팩트의 클립·이펙트 추가는 에셋 수정. 새 표현 종류는 해당 재생 부품과 필요한 조립만 확장 |
| L | 정적/애니메이션 모델 모두 같은 표시 수명. Hide/Dispose는 재생을 완료로 알리지 않고 여러 번 불려도 같음 |
| I | 결과 소비에는 `PlayDrop` 계약만, 모델에는 클립 값만, 이펙트 내기에는 Effect 서비스만 |
| D | Global Context에서 서비스 인터페이스를 받아 Factory로 주입. 프레임마다 씬/서비스 검색 없음 |
| JMH | Factory는 생성·조립, 부품은 기능·수명. SO를 런타임 저장소로 쓰지 않음. 받침·세대 번호 같은 필요 없는 장치를 두지 않음(§27·§28) |
| FW-001~004 | 기존 등록 계층·단일 Build 유지. 내부 노드/Buffer 우회 없음. 내부 부품을 각각 Service로 등록하지 않음 |
| FW-005~009 | 입력 Submit/수신 슬롯·UIBase 기반 `ArtifactPopupUI`·UI 이력 유지. 새 화면·UIId·Policy 없음 |
| FW-011~014 | EffectScope의 Play·자연 끝·StopAll로만 반환. DB 필수 조건(루트 ParticleSystem·Notifier)은 기존 EffectSystem이 봄 |
| FW-016 | 기존 로비 모듈의 Tick/Shutdown 수명 안에서 진행·정리. 모델 풀 반환 전에 그래프 정리 |

기준: [설계 원칙 §4, 특히 §4.6](../handoffs/2026-09-30-combat-view-design-session-handoff.md#4-반드시-지킬-설계-원칙), [JMH 개발 지침 §2·23·25~28](../framework/Framework%20Development%20Guidelines.md), [FW 개발 가이드 §3·5·6](../../../Assets/ProjectL/Script/Systems/Documentation/framework-programmer-guide.md).

| 대표 변경 | 변경·이해·확인 범위 |
|---|---|
| 한 아티팩트의 Drop/Idle 교체 | 그 연출 SO·프리팹. 전투/입력/Core 변경 없음 |
| 드롭 이펙트 하나 추가·시점 조정 | 그 SO의 목록(또는 Drop 클립의 `ClipEvent` 위치)과 필요 시 Render 항목. 목록 소비 코드 변경 없음 |
| 애니메이션 섞기 보정 | 모델 재생 부품과 그 호출 계약. 배치 판정·이펙트 풀 확인 불필요 |
| 이펙트 회수 방식 변경 | `ArtifactDropEffects`와 공용 API 계약. 모델 클립/보드 규칙 변경 불필요 |
| 표시 수명·모델 차이 반영 변경 | 보드·드래그·팝업 열기/닫기 통합 확인 필요. 공통 영향이라 분리만으로 확인을 생략하지 않음 |

## 9. 구현 계획에 넘길 범위와 확인 항목

설계 승인 뒤 Task 계획에서 DB 계약 → 모델 유지/클립 → 결과/복수 이펙트 → 에셋 연결·Unity 확인으로 나눠 Phase별 리뷰 지점을 둔다. 이 문서는 Task 계획이나 다음 Phase 승인으로 쓰지 않는다.

수정 예상 범위: Artifact View Data/연출 SO·`ArtifactModelView`, ArtifactPopup의 표시·드래그·결과 연결·Factory, `ArtifactPopupServices` 한 칸, `LobbyViewSystem.Compose`의 아티팩트 서비스 묶음 한 줄. 로비 Tick 서명은 바꾸지 않는다. 아티팩트용 새 이펙트가 들어오면 `EffectType` 끝 값·Render 이펙트 표 항목을 더하고 민형님께 공유한다(§3.2). 전투, Core/Buffer 형식, Framework/Render 내부 구현, FieldCamera, Architecture는 수정하지 않는다.

사용자가 Unity에서 확인할 항목(새 Test 코드·MSBuild·자동 EditMode 실행 없음):

1. 설정 없는 기존 아티팩트가 지금처럼 배치·회수되고, 애니메이션 없는 이펙트 전용 설정도 동작한다.
2. 판/드래그 모델의 Idle이 반복되고, 포인터로 칸을 옮기거나 돌릴 때와 다른 아티팩트를 배치할 때 처음으로 돌아가지 않는다. `idle.playWhileDragging`을 끄면 드래그 모델은 기본 자세다.
3. Place/Move 성공은 가리킨 인스턴스만 Drop 1회 후 Idle. 실패·취소·Return·팝업 재열기는 Drop 0회.
4. 복수 이펙트가 `Start`·`Event`·`End`·지연에 맞춰 모두 나오고, 같은 EffectType 두 항목도 둘 다 나온다. 낮은 프레임에서도 빠지거나 두 번 나오지 않는다.
5. 재집기·재배치 때 안 낸 이펙트가 취소되고, 이미 나온 파티클은 옛 자리에서 스스로 끝난다. 서로 다른 Drop은 동시에 진행한다.
6. 닫기·열기·씬 이탈·오류 정지 때 이펙트·그래프가 남지 않는다. 숨김 중 도착한 결과가 다음 열기에서 재생되지 않는다.
7. 모델 배율·논리 회전·보드 위치가 달라도 드롭 이펙트의 기준점과 크기가 맞는다. 이펙트가 안 보이면 프리팹(하위 포함) 레이어가 모델과 같은지 본다.
8. 반복 조작/로비 재진입에서 Scope가 매번 늘지 않고 모델 재사용이 유지되는지 Profiler로 확인한다. 설계만으로 무할당·프레임 성능을 보증하지 않는다.
9. DB 에셋을 실제로 고치는 Phase에서는 기존 `DataBaseAssetTests`를 사용자 확인 항목에 넣는다.

## 10. 사용자 검토 대상

- **확정:** Drop/Idle 연결, 드래그 중 Idle(아티팩트마다 켜고 끔), 복수 드롭 이펙트, 새 이펙트는 전투처럼 우리가 `EffectType`·Render 표에 등록, 레이어는 검사 대신 이펙트 프리팹 레이어를 맞춤, 전투 코드와 엮지 않는 아티팩트 전용 형식, 애니메이션·이펙트 연결 방식은 전투와 같게, 칸 이름은 아티팩트에 맞게.
- **제안:** SO 직접 클립 지정(A안), 이펙트 시점 = 기준 시점(Start·Event·End) + 지연, Event = Drop 클립의 `ClipEvent`(선택, 확정 원칙에 따라 포함), Animator 넘겨받기(검사 대신), 게임 시간 그래프, 성공 Place/Move에서 Drop(재배치 포함), 새 입력을 연출로 잠그지 않음, 이펙트는 판 위에 고정되어 스스로 끝남(반복 파티클도 검사하지 않음), 드래그 시작의 Idle 위상은 0부터.
- 구현 상태는 §12. 처음 설계 때의 "코드·에셋 변경 없음"은 지금 사실이 아니다.

## 11. 설계 검토 기록

- 2026-11-23 Codex: 별도 읽기 전용 검토자가 결과/스냅샷 소비, 모델 풀, EffectScope 수명·재진입, UI 콜백, 시간 공급과 의존성 경계를 코드에 대조했다. 애니메이션 허용 곡선과 기본 자세 복원 범위를 보완했다.
- 2026-11-23 Claude 검수: 사용자 요구 "전투와 **연결 구조**를 맞춘다"와 "강제성이 높은 검사는 피한다"를 기준으로 코드와 다시 대조해 고쳤다. 고친 것과 이유:

| 고친 곳 | 초안 | 보완 | 근거 |
|---|---|---|---|
| 이펙트 시점(§3.2) | Drop 진행률 `normalizedTime` 0~1 | 기준 시점(Start·Event·End) + 지연(초) | 전투 큐 항목 모양(`CombatEffectCueEntry`·`CombatCueAnchor`)과 맞춤. 클립이 없을 때 "0만 허용" 규칙도 필요 없어짐 |
| 시점 원본(§3.2·§3.3) | AnimationEvent를 계약에서 뺌 | Drop 클립의 `ClipEvent` 시각을 DB가 읽음(선택), Animator 이벤트는 끔 | 전투(`CombatClipEvents`·`CombatAnimationEvents`)와 같은 연결. 착지 프레임에 이펙트를 맞추기 쉬움 |
| 바인딩(§3.3) | Inspector에 Animator·VisualRoot 지정, 3단 계층 | Animator와 같은 GameObject의 이름표 하나, 루트가 아닌 자식 권장(검사 없음) | 전투 이름표와 같은 자리. 루트 아래만 움직이면 Mapper와 겹치지 않음 |
| 곡선·컨트롤러(§3.3·§7.3) | 허용 곡선 에디터 검사, 컨트롤러 비움·루트 모션 충돌 검사 | 검사 없음. 전투 채널처럼 Animator를 넘겨받고(컨트롤러 비움·루트 모션·이벤트 끔) 폐기 때 되돌림 | 사용자 지시(과한 검사 피함), `UnitClipChannel` 125~130·553~555행 |
| 반복 파티클(§3.2·§7.3) | 연결 자산 검사·최초 재생 검사에서 오류 | 종류마다 경고 한 번 | 전투 EL6(경고만). 숨김 때 StopAll로 남지 않음 |
| 시간 공급(§6) | Tick이 받은 deltaTime으로 진행 | 게임 시간 그래프 + Tick에서 Drop 재생 시각을 읽음 | 팝업 Tick에 deltaTime이 없음(`LobbyViewSystem.Tick`이 넘기지 않음). 전투 Q-AC10 A와 같음. Tick 서명 사슬 변경 불필요 |
| 연출 자격·표시 세대(§5) | 요청 번호·표시 세대를 따로 보관 | 기존 `ConsumeEditResult(isVisible)`만 씀 | 숨김 중 결과는 이미 `isVisible = false`로 소비됨. 같은 사실을 두 곳에 두지 않음 |
| 이펙트 받침·세대 번호·발행 중 예약(§7) | 독립 루트 받침 재사용, 씬 연결 세대 번호, Play 콜백 중 End 예약 | 부모 null + 월드 자세, StopAll은 기존 호스트 감싸개 안 Hide 경로 | 판 위 고정·자연 끝이라 받침이 할 일이 없음. `EffectScope.Play` 안에 게임 콜백이 없어 재진입 경로가 없음 |
| 차이 반영 비교(§6) | 외형 캐시·설정 식별 비교 | InstanceId + 프리팹 | InstanceId가 한 아티팩트에 묶여 있음 |
| SO 칸 이름(§3.1·§3.2) | — | `clip`·`speed`·`toIdleBlendSeconds`, 기준 시점 `Start`·`Event`·`End` 유지 | 같은 날 전투 동작 칸 이름(`body`·`animSpeed`·`blendIn`·`blendOut`·`Event1`)으로 바꿨다가, 사용자 "전투 동작 칸 이름을 맞추라는 것이 아니라 아티팩트에 맞게"로 되돌림. 맞추는 것은 연결 모양뿐 |

- 같은 날 사용자 확정 셋을 반영했다:

| 고친 곳 | 전 | 후 | 근거 |
|---|---|---|---|
| 새 이펙트 등록(§1·§3.2·§9) | "Render DB 등록이 필요하다"고만 적음 | 전투처럼 우리가 `EffectType` 맨 끝에 번호를 적어 더하고 Render 표 항목을 등록, 민형님 공유 | `EffectType.cs` git 기록: 용근님·천명님·호진님·민형님이 이펙트를 들일 때마다 끝에 값을 더해 옴 |
| 출력 레이어(§7.3·§9) | Unity 확인 항목 | 이펙트 프리팹(하위 포함) 레이어를 아티팩트 모델과 같은 층(Default)으로 맞춤. 전투와 같이 쓰는 프리팹은 바꾸지 말고 사본 | 아티팩트 모델·바닥이 Default 레이어로 이미 보임 |
| 드래그 Idle(머리말·§3.1·§4) | 늘 재생 | `idle.playWhileDragging`(기본 켬)으로 아티팩트마다 켜고 끔. 판 밖에서 놓으면 끝나고 다시 집으면 0부터. 칸을 옮길 때 잠깐 꺼지는 것은 지금 코드 동작이라 다시 켜질 때 처음부터 시작하지 않음 | 사용자: 작업자는 드래그를 모르니 보고 넣거나 뺀다. `ArtifactDragController.ApplyCandidate` → `ClearPreview`가 새 프리뷰 답까지 모델을 끔 |

- 계획 작성 중 고친 것(2026-11-23): 반복·Ring Buffer 파티클 "종류마다 경고 한 번"을 뺐다(§3.2·§6·§7.3·§10). 이펙트를 받침 없이 부모 null로 내면 `EffectScope.Play`가 인스턴스를 돌려주지 않아 들여다볼 수 없다. 전투는 따라가는 받침 아래에 내서 받침으로 파티클을 찾는다. 닫을 때 `StopAll`로 거두므로 남는 문제는 없다.
- `Event` 기준 시점은 확정 원칙(연결 방식 같게)에 따라 넣었다. 클립에 표식이 없어도 Start·End + 지연으로 동작한다. 위 표의 나머지는 제안이며 사용자가 검토한다.
- 이 기록은 설계 검토이며 사용자 승인이나 Unity 실행 검증이 아니다. 문서 보완 뒤 Codex 재검수는 하지 않았다.

## 12. 구현 메모 (2026-11-23)

계획 [AP-a~AP-c](../plans/2026-11-23-artifact-drop-idle-presentation-plan-Hojin.md#6-실행-기록)로 코드를 만들었다. 단계별 파일·확인 항목의 원본은 계획 §6이고, 여기에는 설계와 달라진 점과 남은 것만 적는다.

**만든 구조(설계 §6 표대로)**

```text
ArtifactViewDataSO ──presentation──▶ ArtifactPresentationSO ──ToData──▶ ArtifactPresentationData
                                                                        (Idle·Drop 클립, 이펙트 내는 시각 정렬)
결과 소비 ArtifactDragController.ConsumeEditResult ──PlayDrop(InstanceId)──▶ ArtifactDropPresentation
   ├─ ArtifactPlacedModels.TryGetPlacement → 재생 부품·연출·판 위 월드 자세(Mapper.PlacedWorldPose)
   ├─ ArtifactModelPlayback.PlayDrop (게임 시간 그래프, Idle 바닥 + Drop 위층)
   └─ 시각 커서 → ArtifactDropEffects.Play (Scope 하나, 부모 없음, 월드 자세)
팝업 Tick ──▶ IArtifactPopupPresenter.Tick ──▶ 드롭 진행 · 판 모델 재생 · 드래그 모델 재생
모델 빌리기·돌려놓기 ArtifactModelPool(판·드래그 각자 하나) — 재생 부품 수명, OnDestroy에서 그래프 해제
```

**설계와 달라진 점**

| 곳 | 설계 | 구현 | 이유 |
|---|---|---|---|
| 매 프레임 진행(§6 시간) | 드롭 연출이 팝업 Tick에서 재생 시각을 읽음 | 진행 입구는 `IArtifactPopupPresenter.Tick()` 하나. Idle 반복·Drop 끝 섞기는 그래프 시간을 읽고, 드롭 이펙트 시각은 Drop 시작의 `Time.time`과의 차이로 봄 | Idle 반복·섞기에도 매 프레임 입구가 필요했고, Drop 클립이 없는 연출(이펙트만)에는 읽을 재생 시각이 없음. 둘 다 같은 게임 시간이라 어긋나지 않고 timeScale 0이면 함께 멈춤 |
| Animator 되돌림(§3.3) | 최종 폐기 때 되돌림 | 클립 없는 연출을 묶을 때만 되돌리고, 폐기(`Dispose`)는 그래프만 없앰 | 폐기는 씬과 함께 인스턴스가 파괴될 때만 불려 되돌릴 의미가 없고, 파괴된 Animator에 접근하면 예외 |
| Idle 반복 | 클립 설정을 따름(검사 없음) | 클립의 Loop Time이 꺼져 있어도 재생 부품이 시간을 감아 반복 | 데이터 검사를 줄인 대신 재생이 맞춤 |
| 바닥 모델 | 표시 수명당 하나 | 같음. 판 풀로 빌림(연출 없음) | 풀 형식 하나 |
| 드롭 연출 의존(§6) | 결과 대상 시작·시각·취소 | 같음. 판 위 자세는 보관부가 Mapper로 구해 줌(보관부가 칸·방향을 이미 앎) | 드롭 연출이 칸·보드 크기를 따로 들지 않음 |

**남은 것**

- 아티팩트 모델·클립이 들어오면(계획 AP-d d.1·d.2): 연출 SO 연결, 프리팹 Animator 오브젝트에 `ArtifactModelView`, 필요하면 Drop 클립에 `ClipEvent`, 새 이펙트면 `EffectType` 끝 값·Render 표 항목(민형님 공유).
- 아트로만 확인할 수 있는 것: Idle 반복·드래그 Idle·`playWhileDragging` 끄기, Drop → Idle 섞기, `Event`·클립 길이 기준 `End`, 드래그 모델이 잠깐 꺼진 동안 Idle 시간이 이어지는지, Idle 클립 없이 Drop이 끝나면 기본 자세로 돌아가는지(믹서 가중치 0 = 기본값이라는 가정).
- 지금까지 컴파일은 Editor.log로 확인했다(AP-a 12:08·AP-b 15:22·AP-c 15:29 가져온 뒤 `error CS` 없음). Unity 확인 Ua~Uc의 항목별 결과는 받지 못했다.
