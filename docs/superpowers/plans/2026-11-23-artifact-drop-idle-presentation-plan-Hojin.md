# 아티팩트 Drop·Idle 연출 Task 계획 (호진)

- 설계: [아티팩트 Drop·Idle·복수 드롭 이펙트 설계](../specs/2026-11-23-artifact-drop-idle-presentation-design-Hojin.md). 이 계획은 그 설계를 Phase로 나눈 것이고, 설계와 다른 결정이 필요하면 구현하지 않고 먼저 묻는다.
- 작성: 2026-11-23, Claude(사용자 "이제 계획 문서 작성"). 코드 착수 전.
- 진행 규칙
  - Phase 하나가 끝나면 멈추고 보고한다. "진행해"는 그 Phase의 Task만이다.
  - 새 시험 코드·MSBuild·자동 EditMode 실행은 하지 않는다. 보고에는 **컴파일 미확인**을 적고, 컴파일·재생은 사용자가 Unity에서 확인한다.
  - 커밋·push는 사용자가 한다.
  - Phase 끝 Codex 검수는 자동 연결(개인 규칙 Phase B)이 아직 없어, 사용자가 원하면 직접 요청한다.
- 전투 코드·전투 SO 형식은 참조하지 않는다. 칸 이름은 아티팩트에 맞게 짓는다(설계 머리말 확정).

## 0 착수 전 확인

| 항목 | 지금 | 조치 |
|---|---|---|
| 작업 트리 | 이번 작업과 무관한 커밋 전 변경이 있다(`ArtifactPopupConfig_Default.asset` `cellSpacing` 1.79 → 1.8, `DeckEditUI.prefab`, 스프라이트 아틀라스·TextBox 삭제 등) | 건드리지 않는다. 커밋 때 이 작업 파일만 고른다 |
| 아트 | 아티팩트 프리팹 셋(`HealingChalice`·`SoulDrop`·`Thornheart`) 모두 Animator·클립·파티클이 없다 | 코드는 아티팩트 모델이 들어오기 전에 먼저 만든다. 애니메이션 확인은 모델·클립이 들어온 뒤(AP-d)로 미루고, AP-b·AP-c는 아트 없이 볼 수 있는 것만 확인한다(TP-13). 이펙트는 기존 Render 이펙트로 확인한다 |
| Core·다른 작업자 | Core 변경 없음. `ArtifactPopupUI`(현강님 UI)는 고치지 않는다 | 공유는 새 이펙트를 등록할 때 민형님(AP-d)만 |

## 1 Phase와 Task

### AP-a 데이터 계약 (화면 변화 없음)

| Task | 내용 | 파일 |
|---|---|---|
| a.1 | 기준 시점 열거 `ArtifactDropEffectAnchor` — `Start = 0`, `Event = 1`, `End = 2`(TP-2) | 새 `Data/View/Table/Artifact/Item/ArtifactDropEffectAnchor.cs` |
| a.2 | 드롭 이펙트 입력 `ArtifactDropEffectEntry`(effect·anchor·delay·positionOffset·rotationOffset)와 불변 값 `ArtifactDropEffect`. 값 조건: Empty가 아닌 정의된 EffectType, delay 0 이상, 정의된 anchor | 새 `…/Item/ArtifactDropEffect.cs` |
| a.3 | 연출 SO `ArtifactPresentationSO`(ScriptableObject, TP-3)와 불변 값 `ArtifactPresentationData` — `idle.clip`·`idle.speed`·`idle.playWhileDragging`(기본 켬), `drop.clip`·`drop.speed`·`drop.toIdleBlendSeconds`, `dropEffects[]`. `ToData()`가 Drop 클립의 첫 `ClipEvent` 시각을 읽고, 항목마다 내는 시각(기준 시점 클립 시각 ÷ `drop.speed` + `delay`)을 구해 **내는 시각 순(같으면 목록 순)으로 한 번 정렬**해 값에 담는다(TP-4·TP-18). 조건: speed 양수·유한, blend 0 이상, `Event`를 고른 항목이 있으면 Drop 클립과 `ClipEvent`가 있어야 함 | 새 `…/Item/ArtifactPresentationSO.cs`·`ArtifactPresentationData.cs` |
| a.4 | 프리팹 표시 컴포넌트 `ArtifactModelView`(`[DisallowMultipleComponent, RequireComponent(typeof(Animator))]`, 이름표 `ClipEvent()`, 찾기 함수 `FindIn(GameObject)` — 0개면 null, 2개 이상·Animator 없음이면 예외) | 새 `…/Item/ArtifactModelView.cs` |
| a.5 | `ArtifactViewDataSO` 입력에 선택 참조 `presentation` 한 칸, `ArtifactViewData`에 `Presentation`(없으면 null). `Validate`에 "클립이 하나라도 있으면 프리팹에 `ArtifactModelView`가 하나" 한 줄 | `ArtifactViewDataSO.cs`·`ArtifactViewData.cs` |

- 지금 외형 에셋은 새 칸이 비어 있어 그대로다. 에셋 변경 없음.
- **Ua(사용자 확인):** 컴파일, 부트 DB 생성 통과, 외형 SO 인스펙터에 `Presentation` 칸, 임시 연출 SO를 만들어 `Event` 항목 + `ClipEvent` 없는 클립이면 DB 생성 예외 문구에 클립 이름이 나오는지.

### AP-b 모델 유지·클립 재생

| Task | 내용 | 파일 |
|---|---|---|
| b.1 | `ArtifactPopupItem`에 `Presentation`(null 허용), `ArtifactBoardRefresher.ToItems`가 외형의 연출 값을 함께 실음. 드래그용으로 `GetPresentation(artifactId)` 한 줄 | `ArtifactPopupBoard.cs`, `ArtifactBoardRefresher.cs` |
| b.2 | 모델 재생 부품 `ArtifactModelPlayback`: 풀 인스턴스마다 하나(TP-5). 클립이 있는 연출을 **처음 묶을 때** Animator를 넘겨받고 그래프를 만듦(TP-16 — 원래 컨트롤러·루트 모션·이벤트 켜짐 기억 → 비움·끔), 게임 시간 그래프(Idle 바닥 + Drop 위층 섞개), Animator 아래 Transform 기본 자세 저장·복원, `PlayIdle`·`PlayDrop`·`StopDrop`·`DropTime`·`Release`(반환 때 그래프 멈춤·자세 복원)·`Dispose`(그래프 Destroy·Animator 되돌림) | 새 `ViewSystem/ArtifactPopup/ArtifactModelPlayback.cs` |
| b.3 | 모델 풀 `ArtifactModelPool`(TP-14): 프리팹별 `CustomPool` + 인스턴스마다 재생 부품. 빌리기 = 꺼내고 연출 값 묶기, 반환 = `Release` 뒤 저장소로(풀 수명 `OnBeforeReturn` 한 곳), `Dispose` = 만든 재생 부품을 모두 `Dispose`(그래프가 남지 않게, TP-15). 판과 드래그가 이 형식을 각자 하나씩 씀 | 새 `ViewSystem/ArtifactPopup/ArtifactModelPool.cs` |
| b.4 | 배치 모델 보관부 `ArtifactPlacedModels`(TP-17): InstanceId → 모델. `Render`의 차이 반영(같은 InstanceId·같은 프리팹이면 자세만 Mapper로, 새 것만 빌리고 사라진 것만 반환, 임시 목록 재사용), 전체 반환, InstanceId로 찾기, 드래그 중 원래 표시 숨김·되켜기. `ArtifactPopupView`는 바닥·표시·위임만 남김. `ClearBoard`는 전체 정리로 남김. `OnDestroy`가 판·드래그 풀을 `Dispose` | 새 `ViewSystem/ArtifactPopup/ArtifactPlacedModels.cs`, `ArtifactPopupView.cs` |
| b.5 | 드래그: `IArtifactDragPresenter.BeginDrag`에 연출 값 인자(TP-6), `ArtifactDragDisplay`가 자기 풀을 `ArtifactModelPool`로 바꾸고, `Begin`이 `idle.playWhileDragging`이면 Idle 시작, `Hide`가 반환(멈춤·복원은 풀이 함). `Show`·`ClearPreview`(잠깐 끔)는 Idle을 건드리지 않음. 호스트 감싸개 한 줄, 끌기 입력이 `GetPresentation`을 넘김 | `IArtifactDragPresenter.cs`, `ArtifactDragDisplay.cs`, `ArtifactPopupHostGuards.cs`, `ArtifactDragController.cs`, `ArtifactPopupView.cs` |

- **Ub(사용자 확인, 아트 없이 볼 수 있는 것 — TP-13):** 설정 없는 아티팩트는 지금처럼 놓기·옮기기·회수·드래그가 됨, 하나를 놓을 때 다른 모델이 깜빡이거나 다시 생기지 않음(차이 반영), 팝업 닫기·다시 열기·로비 재진입 뒤에도 문제없음. Idle 반복·드래그 Idle·`playWhileDragging` 끄기는 아티팩트 모델·클립이 들어온 뒤 AP-d에서 확인한다.

### AP-c 드롭 연결·복수 이펙트

| Task | 내용 | 파일 |
|---|---|---|
| c.1 | 이펙트 창구 `ArtifactDropEffects`: `IEffectSystemServices`를 받아 처음 낼 때 Scope 한 번, `Play(type, 월드 위치, 월드 회전)`(부모 null), `StopAll` | 새 `ViewSystem/ArtifactPopup/ArtifactDropEffects.cs` |
| c.2 | 로비 조립: `LobbyViewSystem.Compose`가 `global.RenderServiceCommand.CoreGroup.EffectSystemServices`로 `ArtifactDropEffects`를 한 번 만들고(TP-9), `ArtifactPopupServices`에 `DropEffects` 한 칸 | `LobbyViewSystem.cs`, `ArtifactPopupServices.cs` |
| c.3 | 드롭 연출 계약 `IArtifactDropPresentation`(`PlayDrop(instanceId)`)과 구현 `ArtifactDropPresentation`(진행은 b.4에서 연결한 `IArtifactPopupPresenter.Tick`이 부름, §6.2): 대상 모델은 배치 모델 보관부에서 찾고 Drop 시작, 이펙트 자리 계산(TP-10), Drop 재생 시각을 읽어 정렬된 목록의 커서를 앞으로 옮기며 지난 항목을 모두 내기(TP-18), 대상별 안 낸 항목 취소, 전체 취소. 진행 중인 드롭이 없으면 `Tick`은 바로 돌아가고, 진행 목록은 다시 써서 프레임마다 할당하지 않음 | 새 `IArtifactDropPresentation.cs`·`ArtifactDropPresentation.cs` |
| c.4 | 소유·연결(TP-7·TP-8): `ArtifactPopupView.Configure`가 드래그 표시처럼 드롭 연출을 만들고(배치 모델 보관부·Mapper·이펙트 창구를 넘김) 계약을 명시 구현. 호스트 감싸개도 계약을 구현(현재 호스트만). `Hide`가 전체 취소 → `StopAll`. 판 모델 집기(`BeginDrag`, placed)가 그 인스턴스 취소. Factory는 `Configure`에 `_services.DropEffects`만 더 넘김 | `ArtifactPopupView.cs`, `ArtifactPopupHostGuards.cs`, `ArtifactPopupViewFactory.cs` |
| c.5 | 결과 연결: `ArtifactDragController.ConsumeEditResult`에서 성공한 Place/Move이고 `isVisible`이면 `PlayDrop(결과 InstanceId)`. 대상이 보드 표시에 없거나 ID가 비면 원인 번호·ID 예외. 드롭 진행은 뷰의 `Tick`(b.4에서 컨트롤러 Tick에 연결)이 함께 부름 | `ArtifactDragController.cs` |

- **Uc(사용자 확인, 아트 없이 가능):** 임시 연출 SO에 기존 Render 이펙트(예: `Boom`·`Smoke`)만 넣어 확인한다(Drop 클립 없음 = Start·End 0초). `Event` 시점과 클립 길이에 맞춘 `End`는 아티팩트 Drop 클립이 들어온 뒤 AP-d에서 본다 — Place·Move 성공에 나오고 실패·취소·Return·다시 열기에는 안 나옴, 같은 종류 두 항목이 둘 다, Start·End·지연이 맞음, 클립 없음이면 Start = End = 0, 판의 다른 칸·다른 회전에서도 자리·방향이 맞음, 연출 중 다시 집으면 안 낸 것 취소·낸 것은 제자리에서 끝남, 닫기·씬 이탈 때 남는 이펙트 없음, 반복 놓기·로비 재진입에서 Scope가 늘지 않음(Profiler). 이펙트가 안 보이면 프리팹 레이어(하위 포함)를 모델과 같은 Default로.

### AP-d 에셋 연결·문서·공유 (아트가 들어온 뒤)

| Task | 내용 |
|---|---|
| d.1 | 아티팩트마다 연출 SO를 만들고 외형 SO에 연결. 프리팹의 Animator 오브젝트에 `ArtifactModelView`(권장: 루트가 아닌 자식). 필요하면 Drop 클립에 `ClipEvent` |
| d.2 | 아티팩트용 새 이펙트가 있으면 `EffectType` 맨 끝에 번호를 적어 값을 더하고, Render 이펙트 표 항목(`DataBaseSO/RenderGroup/EffectTable/Items/`)을 만들어 `EffectDataTable`에 넣는다. 레이어는 모델과 같은 층(하위 포함). 전투와 같이 쓰는 프리팹은 바꾸지 말고 사본 |
| d.3 | 설계 §12 구현 메모(계획과 다른 점), 민형님 공유 메모(새 `EffectType`·Render 표 항목, 새로 등록한 경우만, 미전달) |
| d.4 | DB 에셋을 바꿨으므로 기존 `DataBaseAssetTests`를 사용자 확인 항목에 넣음 |

- **Ud(사용자 확인):** 설계 §9 확인 항목 1~9 전체.

## 2 계획에서 정한 것 (사용자 확인 대상)

| TP | 정한 것 | 이유 |
|---|---|---|
| TP-1 | 데이터 형식·`ArtifactModelView`는 `Data/View/Table/Artifact/Item/`, 재생·연출 부품은 `ViewSystem/ArtifactPopup/`. 새 폴더 없음 | 지금 아티팩트 외형·팝업 파일이 있는 곳. 표시 컴포넌트는 DB 생성 때 프리팹을 검사하므로 입력 계층 |
| TP-2 | 기준 시점 기본값 `Start = 0` | 새 항목을 만들면 바로 "Drop 시작"이 되어 기본값을 거절하는 검사가 필요 없음 |
| TP-3 | 연출 SO는 표 항목(`DatabaseItem`)이 아닌 일반 ScriptableObject이고 외형 SO가 참조 | 표에 따로 등록할 필요 없이 외형에서 고르고, 여러 아티팩트가 같이 씀 |
| TP-4 | `ClipEvent` 시각은 `ToData()`(DB 생성 때마다)에 읽음. 여럿이면 가장 이른 것 | 런타임 API라 에디터 전용 코드가 없고, 클립을 고치면 다음 DB 생성에 바로 반영 |
| TP-5 | 재생 부품은 풀 인스턴스마다 하나, 빌릴 때 연출 값을 묶고 반환 때 풂. Animator 넘겨받기는 묶은 연출에 클립이 있을 때만 | 같은 프리팹을 다른 연출이 쓸 수 있음. 클립 없는 아티팩트는 Animator를 건드리지 않음(설계 §3.3) |
| TP-6 | `BeginDrag`에 연출 값 인자를 더함(서명 변경 셋: 계약·뷰·감싸개 + 부르는 곳 하나). **사용자 확정(2026-11-23 "권장대로")** | 드래그는 보드 항목이 아니라 종류 ID로 시작하므로 연출 값을 따로 넘겨야 함. 같은 프리팹을 다른 연출이 쓸 수 있어 프리팹으로 찾을 수 없음. 모두 로비·아티팩트 코드 |
| TP-7 | 드롭 연출은 `ArtifactPopupView.Configure`가 만들고 뷰가 계약을 명시 구현 | 보드 변환기·드래그 표시와 같은 기존 방식. 모델 조회(InstanceId → 모델)를 뷰 밖에 열지 않음 |
| TP-8 | 매 프레임 진행 입구는 하나 — `IArtifactPopupPresenter.Tick()`(deltaTime 없음, 그래프 시간을 읽음)을 팝업 컨트롤러 Tick이 표시 중일 때 부르고, 뷰가 판 모델·드래그 모델·(AP-c) 드롭 연출을 진행. **AP-b에서 바뀜**(처음 계획은 `IArtifactDropPresentation.Tick()`) | Idle 반복·Drop 끝 섞기에 이미 매 프레임 입구가 필요해 AP-b에서 뷰 Tick을 만들었고, 드롭 진행도 같은 입구에 붙이면 컨트롤러 연결이 한 줄로 끝남. 로비 Tick 서명 변경 없음 |
| TP-9 | `ArtifactDropEffects`는 `LobbyViewSystem`이 한 번 만들어 서비스 묶음으로 넘김 | Scope를 로비 재진입마다 새로 받으면 서비스에 쌓임(설계 §7.1) |
| TP-10 | 이펙트 자리 = 판 루트 기준 차지 칸 평균 중심(높이 = 보드 평면, Mapper `CellPosition` 높이 0)을 월드로, 회전 = 판 루트 회전 × 논리 회전(`BoardRotation.Yaw`) × 회전 보정, 위치 보정은 그 회전 기준 | 모델 높이·배율·프리팹 회전을 타지 않는 판 위 고정 자리(설계 §3.2). 좌표 식은 Mapper 하나를 씀 |
| TP-11 | 반복·Ring Buffer 파티클은 검사도 경고도 하지 않음(설계 고침). 드롭 이펙트에는 한 번 터지고 끝나는 파티클만 넣는다는 규칙을 문서에 적음. **사용자 확정(2026-11-23 "권장대로")** | 받침 없이 내서 인스턴스를 들여다볼 수 없음. 잘못 넣으면 배치마다 판 위에 쌓였다가 닫을 때 `StopAll`로 사라지며, Unity 확인에서 바로 보임. 경고하려면 받침(구조 하나 더)이나 Render DB 조회 의존이 필요해 하지 않음 |
| TP-12 | 커밋 묶음: AP-a 코드(+ `.meta`) 한 커밋, AP-b·AP-c는 Phase마다, AP-d는 연출 SO·프리팹·`EffectType`·Render 표 항목을 한 커밋(값만 있고 표 항목이 없으면 첫 재생에 예외) | 에셋이 번호·참조로 묶여 있음 |
| TP-13 | 전투 유닛은 모델 오브젝트의 **Animator 컴포넌트 + `.anim` 클립**으로 움직인다(확인: `ShotGun.prefab` 등 아군 넷이 Animator 하나와 반복 Idle·`ClipEvent`가 찍힌 Attack `.anim`을 가짐). 아티팩트도 같은 방식(Animator + 클립)으로 만든다. 전투 애니메이션을 빌려 쓰지 않는다. **코드는 아티팩트 모델이 들어오기 전에 만들고**, 애니메이션 확인은 모델·클립이 들어온 뒤 AP-d에서 한다(2026-11-23 사용자 "전투 애니메이션을 빌려 쓰자는 것이 아니라 Animator인지 클립인지만 확인, 모델이 들어오기 전까지 일단 만들기") | 아티팩트 아트가 아직 없음. AP-b·AP-c의 아트 없이 볼 수 있는 부분(설정 없는 아티팩트·차이 반영·이펙트)은 먼저 확인 |
| TP-14 | 판(`ArtifactPopupView._modelPools`)과 드래그(`ArtifactDragDisplay._pools`)의 프리팹별 풀을 한 형식 `ArtifactModelPool`로 바꿈 | 재생 부품의 수명 규칙(만들 때 붙임·반환 때 Release·폐기 때 Dispose)이 두 곳에 따로 생기지 않게 한 곳에 둠. 풀 동작(프리팹별·저장소로 돌려놓기)은 지금과 같음 |
| TP-15 | 그래프는 `ArtifactModelPool.Dispose`가 없애고, `ArtifactPopupView.OnDestroy`가 판·드래그 풀을 `Dispose`. **사용자 확정(2026-11-23 "OnDestroy 유지")** | PlayableGraph는 직접 Destroy하지 않으면 남는다. 지금 `OnDestroy`는 목록만 비우고 드래그 표시는 정리 입구가 없음. **`OnDestroy`는 로비 씬을 나갈 때 팝업 뷰 오브젝트가 파괴되며 한 번만 불린다.** 배치·회수·다시 집기는 풀에서 꺼내고 돌려놓기만 해서 모델·그래프를 만들거나 없애지 않는다(아래 "반복 조작" 참고) |
| TP-19 | 같은 풀 인스턴스에 다른 연출을 묶을 때만 클립 재생 노드를 바꾸고, 바꿀 때 옛 노드를 그래프에서 없앤다. 같은 연출이면 노드를 그대로 다시 씀 | 다시 빌릴 때마다 노드를 새로 만들면 그래프 안에 쌓인다. 같은 프리팹은 보통 같은 연출이라 대부분 다시 씀 |
| TP-16 | 그래프·Animator 넘겨받기는 클립이 있는 연출을 처음 묶을 때만 | 드래그 풀이 보드 갱신마다 프리팹별로 미리 만드는 인스턴스와 정적 아티팩트에 그래프를 만들지 않음 |
| TP-17 | 배치 모델(InstanceId → 모델, 차이 반영, 찾기)을 `ArtifactPlacedModels`로 뷰에서 분리 | 설계 §6의 "배치 모델 보관부". 뷰(지금 208줄)에 차이 반영·드롭 대상 찾기를 더 넣지 않고, 드롭 연출이 뷰 내부를 몰라도 대상을 찾게 함 |
| TP-18 | 이펙트 내는 시각은 연출 값을 만들 때 한 번 계산·정렬, 진행은 커서 하나 | 프레임마다 계산·정렬·할당하지 않음 |

## 3 원칙 점검

- SSOT: 성공 여부·대상은 Core 결과, 좌표는 Mapper, 클립·이펙트 목록은 연출 SO, 이벤트 시각은 Drop 클립, 이펙트 프리팹은 Render DB. 계획이 새로 두는 상태는 모델별 재생 부품과 안 낸 이펙트 목록뿐이고 다른 곳의 사본이 아니다.
- SOLID: 데이터(AP-a) · 모델 재생(b.2) · 모델 풀과 재생 부품 수명(b.3) · 보드 모델 유지(b.4) · 드롭 시점(c.3) · 이펙트 자원(c.1)을 나눈다. 결과 소비에는 `PlayDrop` 계약 하나만 더한다.
- JMH/FW: Effect 서비스는 Global Context(`RenderServiceCommand.CoreGroup`)에서 받아 조립에서 넘긴다. 새 서비스·모듈 등록·루트 재노출 없음. 렌더 자원은 `EffectScope`의 Play·자연 끝·StopAll로만 돌려준다(FW-011). 새 UI·UIId 없음.
- 독립성: 이펙트 추가·시점 조정은 에셋만(AP-d), 애니메이션 섞기는 b.2만, 이펙트 회수 방식은 c.1만 고친다. 공통 경계는 모델 풀(b.3)·보드 모델 유지(b.4)와 팝업 Hide·Tick 연결(c.4·c.5)이라 그것을 바꾸면 보드·드래그·열기/닫기를 함께 확인한다.

## 4 성능·관리 점검 (2026-11-23, 착수 전)

사용자 요청 "코드의 성능이나 관리가 정말 좋은지 확인"으로 계획을 지금 코드 흐름에 대조했다. 코드가 없어 실측이 아니며 프레임 성능은 Uc의 Profiler 확인이 근거다.

**프레임 비용 — 계획대로면 문제없음(추정)**

| 경로 | 비용 | 판단 |
|---|---|---|
| 판·드래그 모델 Idle | 표시 중이고 클립이 있는 모델마다 Animator 평가 한 번(게임 시간 그래프). 팝업을 닫으면 모델이 풀로 돌아가 그래프가 멈춤 | 판 위 아티팩트 수(수십 개 이하)만큼이라 작음 |
| 드롭 진행 `Tick` | 진행 중인 드롭이 없으면 바로 돌아감. 있으면 드롭마다 재생 시각을 읽고 커서를 옮김 | 거의 0 |
| 이펙트 | `EffectScope.Play`는 항목을 낼 때만. Scope는 하나를 다시 씀 | 보통 놓을 때 몇 개 |
| 보드 차이 반영 | 보드가 바뀔 때(편집 결과)만. 지금은 그때마다 모든 모델을 다시 빌리는데, 차이 반영이면 바뀐 것만 | 지금보다 줄어듦 |
| 결과 연결 | `ConsumeEditResult` 한 곳에서 `ArtifactViewCommandData.Kind`로 Place/Move를 가림 | 새 조회 없음 |

**관리 — 계획을 고친 곳(위 TP-14~TP-18로 반영)**

| 지적 | 고치기 전 계획 | 고친 계획 |
|---|---|---|
| 재생 부품 수명이 두 곳 | 판 풀과 드래그 풀에 재생 부품 붙이기·풀기를 각각 넣음 | 한 형식 `ArtifactModelPool`이 맡음(TP-14) |
| 그래프 해제 주인 없음 | 반환 때 멈춤만 적음. 지금 `OnDestroy`는 목록만 비움 | 풀 `Dispose`가 그래프를 없애고 뷰 `OnDestroy`가 부름(TP-15) |
| 쓸모없는 그래프 생성 | 풀 인스턴스마다 그래프 | 클립 있는 연출을 처음 묶을 때만(TP-16) |
| 뷰가 커짐 | 차이 반영·드롭 대상 찾기를 `ArtifactPopupView` 안에 | `ArtifactPlacedModels`로 분리(TP-17) |
| 프레임마다 시각 계산 | 정하지 않음 | 연출 값을 만들 때 정렬, 진행은 커서(TP-18) |

**반복 조작 — 배치·회수를 여러 번 해도 쌓이지 않음(2026-11-23 사용자 질문 "OnDestroy가 반복 배치마다 쌓이지 않나")**

| 조작 | 일어나는 일 | 만들기/없애기 |
|---|---|---|
| 놓기(Place·Move) | 판 풀에서 모델을 꺼내거나(새 인스턴스) 자세만 고침. 그래프는 그 인스턴스 것을 다시 재생 | 풀이 비었을 때만 인스턴스 하나 생성(지금과 같음). 그래프는 그 인스턴스의 첫 사용 때 한 번 |
| 회수(Return)·판 밖에 놓기 | 모델을 풀로 돌려놓고 그래프는 멈춤(`Release`) | 없음 |
| 다시 집기 | 드래그 풀에서 꺼내 Idle 재생 | 없음(드래그 풀은 프리팹별로 이미 있는 것을 씀) |
| 팝업 닫기·다시 열기 | 판 모델 전부 풀로 돌려놓고 다시 꺼냄 | 없음 |
| 로비 씬 나가기 | 팝업 뷰 오브젝트 파괴 → `OnDestroy` 한 번 → 풀이 만든 그래프를 모두 없앰 | 그래프 해제(씬당 한 번) |

풀 인스턴스 수는 "한 번에 판에 있었던 그 프리팹 모델의 최대 수"를 넘지 않고, 그래프는 인스턴스마다 최대 하나다(TP-16·TP-19). 이펙트도 Render 풀이 다시 쓰고 Scope는 하나다. 그래서 배치·회수 횟수에 따라 늘어나는 것이 없다. Uc의 Profiler 확인(반복 놓기·로비 재진입)에서 실제로 늘지 않는지 본다.

남는 위험(낮음): DB 실시간 반영(에디터 전용)으로 연출 SO를 고치면 이미 판에 있는 모델은 다시 빌릴 때까지 옛 값을 쓴다. 팝업을 다시 열면 맞춰진다.

## 5 후속 후보 (이 계획 밖)

- **아티팩트 애니메이션 준비 도구**(2026-11-23 사용자 "작업이 끝나면 애니메이션 Tool을 만들 것 같다, 어려우면 안 함"): 이 계획이 끝난 뒤 따로 설계한다. 어렵지 않다고 본다 — 비슷한 에디터 도구가 이미 있다(`Tool/Editor/CharacterClipCopier.cs`: FBX 테이크를 `.anim`으로 복사, `DemonEnemyAnimationSetup.cs`: 클립 복사·프리팹 Animator·이벤트 컴포넌트·묶음 SO를 한 메뉴로). 예상 범위: FBX 테이크를 Idle·Drop `.anim`으로 복사(Idle 반복 켬), 프리팹 Animator 오브젝트에 `ArtifactModelView`, 연출 SO 생성·외형 SO 연결, Drop 클립에 `ClipEvent` 찍기(시각 입력). 에디터 도구 C#은 Claude, 실행은 사용자.

## 6 실행 기록

### 6.1 AP-a 데이터 계약 — 코드 완료 (2026-11-23, 사용자 "AP-a 진행", 컴파일 미확인, 새 시험 없음, Ua 대기)

- 새 파일 다섯(`Data/View/Table/Artifact/Item/`): `ArtifactDropEffectAnchor.cs`(Start 0·Event 1·End 2), `ArtifactDropEffect.cs`(입력 `ArtifactDropEffectEntry` + 불변 값 `ArtifactDropEffect`), `ArtifactPresentationSO.cs`(메뉴 `ProjectL/Database/View/Artifact Presentation`, 칸 `idle`·`drop`·`dropEffects`), `ArtifactPresentationData.cs`(내는 시각 계산·정렬, `TimedEffect`, `HasClip`·`DropSeconds`), `ArtifactModelView.cs`(MonoBehaviour, `ClipEvent()` 이름표, `FindIn`).
- 바꾼 파일 둘: `ArtifactViewDataSO.cs`(입력 칸 `presentation` 한 줄 + `ToData`), `ArtifactViewData.cs`(생성자 끝 선택 인자 `presentation`, 속성 `Presentation`, `Validate`에 "클립 있는 연출이면 프리팹에 `ArtifactModelView` 하나" 한 줄).
- 검사(DB 생성 때 예외): 배율 0보다 큰 유한값, 섞기 0 이상, 지연 0 이상, Empty가 아닌 정의된 이펙트, 정의된 기준 시점, Event인데 Drop 클립·`ClipEvent` 없음, 클립 있는데 프리팹에 표시 컴포넌트 없음·둘 이상·Animator 없음. 위치·회전 보정·클립 반복 설정·곡선은 보지 않는다(설계 §7.3).
- 계획과 다른 점: 없음. 정한 것 하나 — 내는 시각 정렬은 DB 생성 때 한 번이라 단순 삽입 정렬(같은 시각은 입력 순서 유지).
- AP-b에서 정할 것(메모): Idle 클립의 반복 설정(Loop Time)이 꺼져 있어도 재생 부품이 반복해 돌린다. 데이터에서 반복 설정을 검사하지 않기로 했으므로(검사 줄이기) 재생 쪽이 맞춘다.
- 정적 확인: 같은 네임스페이스 참조·`using`·nameof 대상·접근 수준을 대조했다. `ArtifactViewData` 생성자를 부르는 곳은 `ArtifactViewDataSO` 하나다(시험 참조 없음). `git diff --check` 공백 오류 없음. 새 파일은 LF, 바꾼 두 파일은 기존 줄바꿈 그대로다.
- 화면·에셋 변화 없음: 지금 외형 에셋 셋은 새 칸이 비어 있어 연출이 없다.
- 커밋: 새 `.cs` 다섯과 Unity가 만들 `.meta` 다섯, 바꾼 두 파일을 한 커밋(TP-12). `ArtifactModelView.cs.meta`의 GUID는 나중에 프리팹이 참조하므로 반드시 함께 넣는다.
- 2026-11-23 12:08 Unity가 새 파일 다섯을 가져가 `.meta`를 만들었고, 이어진 컴파일이 성공했다(Editor.log "Tundra build success", `error CS` 없음). Ua의 ②~⑤ 결과는 아직 받지 못했다.
- **Ua(사용자 확인):** ① 컴파일 ② 부트 DB 생성 통과(외형 에셋은 연출 칸이 비어 그대로) ③ 아티팩트 외형 SO 인스펙터의 Presentation 칸, Create 메뉴 `ProjectL/Database/View/Artifact Presentation` ④ 확인용 연출 SO에 `Event` 항목만 넣고 외형 SO에 연결하면 DB 생성이 "Event 시점은 Drop 클립이 있어야 합니다" 예외로 멈추는지(확인 뒤 연결을 되돌림) ⑤ 이펙트를 Empty로 두면 이펙트 종류 예외. 확인용 연출 SO·외형 연결은 커밋하지 않는다.

### 6.2 AP-b 모델 유지·클립 재생 — 코드 완료 (2026-11-23, 사용자 "Ua 확인 후 AP-b", 컴파일 미확인, 새 시험 없음, Ub 대기)

- 새 파일 셋(`ViewSystem/ArtifactPopup/`): `ArtifactModelPlayback.cs`(b.2), `ArtifactModelPool.cs`(b.3), `ArtifactPlacedModels.cs`(b.4).
- 바꾼 파일 아홉: `ArtifactPopupBoard.cs`(항목에 `Presentation`), `ArtifactBoardRefresher.cs`(항목에 연출 싣기·`GetPresentation`), `ArtifactPopupView.cs`(판 모델은 보관부·풀에 맡김, 바닥은 표시 수명당 하나, `Tick`, `OnDestroy`가 두 풀 `Dispose`), `ArtifactDragDisplay.cs`(풀을 `ArtifactModelPool`로, `Begin(prefab, presentation)`, `Tick`, `Dispose`), `IArtifactPopupPresenter.cs`(`Tick` 추가·`Render` 설명), `IArtifactDragPresenter.cs`(`BeginDrag`에 연출 인자), `ArtifactPopupHostGuards.cs`(감싸개 `Tick`·`BeginDrag`), `ArtifactDragController.cs`(연출 값을 넘김), `ArtifactPopupController.cs`(표시 중 `_presenter.Tick()` 한 줄).
- 재생 방식: 클립 있는 연출을 처음 묶을 때 Animator를 넘겨받고(컨트롤러 비움·루트 모션·이벤트 끔) 게임 시간 그래프(믹서 입력 둘: Idle·Drop)를 만든다. `Tick`은 그래프 시간을 읽어 Idle을 감고(Loop Time이 꺼져 있어도 반복), Drop이 끝나면 `toIdleBlendSeconds`만큼 Idle/기본 자세로 섞는다. 풀 반환 때 그래프를 멈추고 기본 자세로 되돌린다. 다른 연출을 묶을 때만 클립 노드를 바꾸고 옛 노드를 없앤다(TP-19). `PlayDrop`은 만들었지만 부르는 곳은 AP-c에서 붙인다.
- 계획과 다른 점
  - TP-8: 매 프레임 입구를 `IArtifactPopupPresenter.Tick()` 하나로 했다(위 TP-8 표). AP-c의 c.3·c.5도 그에 맞춰 고쳤다.
  - b.2 `Dispose`: 그래프만 없애고 Animator 설정을 되돌리지 않는다. `Dispose`는 인스턴스가 씬과 함께 파괴될 때만 불려 되돌릴 의미가 없고, 이미 파괴된 Animator에 접근하면 예외가 나기 때문이다. 클립 없는 연출을 묶을 때는 되돌린다(`HandBack`).
  - 바닥 모델도 판 풀(`ArtifactModelPool`)로 빌린다(연출 없음).
  - 보관부 `Render`가 같은 InstanceId가 두 번 오면 원인 ID를 담아 멈춘다(사전 추가 때 어차피 나던 예외에 문구만 붙임).
- 확인이 필요한 가정(아트가 들어온 뒤 AP-d)
  - 드래그 모델이 잠깐 꺼진 동안 그래프 시간이 이어지는지 멈추는지는 확인하지 않았다. 어느 쪽이든 다시 켜질 때 처음부터 시작하지 않는다.
  - Idle 클립이 없는 연출에서 Drop이 끝나면 믹서 가중치 0이 되어 Animator가 기본값(기본 자세)을 낸다고 봤다.
- 정적 확인: 바꾼 계약(`IArtifactPopupPresenter`·`IArtifactDragPresenter`)을 구현하거나 부르는 곳은 아티팩트 폴더 안 넷뿐이며 모두 고쳤다. 옛 필드(`_modelPools`·`_placedModels`·`_activePool`) 남은 참조 없음. `git diff --check` 공백 오류 없음.
- 화면 변화: 연출 없는 지금 아티팩트는 놓기·옮기기·회수가 그대로이고, 보드가 바뀔 때 다른 모델을 다시 빌리지 않는다(차이 반영). 바닥도 보드가 바뀔 때마다 다시 빌리지 않는다.
- 커밋: 새 `.cs` 셋과 Unity가 만들 `.meta`, 바꾼 아홉 파일을 한 커밋. AP-a 커밋 뒤이거나 함께(AP-b가 AP-a 형식을 씀).
- 2026-11-23: AP-a·AP-b는 사용자 커밋 `878cb0f65`에 들어갔다. 15:22 Unity가 AP-b 새 파일 셋을 가져가 `.meta`를 만들었고 이어진 컴파일에 `error CS`가 없다(Editor.log). 사용자 "Ub 확인 후 AP-c".
- **Ub(사용자 확인, 아트 없이):** ① 컴파일 ② 로비 아티팩트 팝업에서 지금 아티팩트를 놓기·옮기기·회수·드래그(판 밖에 놓기 포함)가 전과 같음 ③ 하나를 놓거나 옮길 때 다른 아티팩트와 바닥이 깜빡이거나 튀지 않음 ④ 팝업 닫기·다시 열기, 로비 나갔다 들어오기 뒤에도 정상, 콘솔에 PlayableGraph 관련 경고 없음.

### 6.3 AP-c 드롭 연결·복수 이펙트 — 코드 완료 (2026-11-23, 사용자 "Ub 확인 후 AP-c", 컴파일 미확인, 새 시험 없음, Uc 대기)

- 새 파일 셋(`ViewSystem/ArtifactPopup/`): `ArtifactDropEffects.cs`(c.1, Scope 하나·`Play(종류, 월드 위치, 월드 회전)`·`StopAll`), `IArtifactDropPresentation.cs`(c.3, `PlayDrop(instanceId)` 하나), `ArtifactDropPresentation.cs`(c.3, Drop 시작·시각 커서로 이펙트 내기·대상 취소·전체 취소).
- 바꾼 파일 열(아티팩트 팝업 아홉 + 로비 하나)
  - `LobbyViewSystem.cs`: 아티팩트 서비스 묶음에 `dropEffects: new ArtifactDropEffects(global.RenderServiceCommand.CoreGroup.EffectSystemServices)` 한 줄(c.2).
  - `ArtifactPopupServices.cs`: 생성자 끝 인자·속성 `DropEffects`(c.2).
  - `ArtifactBoardMapper.cs`: 차지한 칸 평균 중심 식을 `CellsCenter` 하나로 꺼내 모델 자세와 새 `PlacedWorldPose`(이펙트 기준 자리, TP-10)가 함께 씀. 모델 자세 결과는 전과 같음.
  - `ArtifactPlacedModels.cs`: 항목마다 연출·칸·방향을 들고(옮기면 칸·방향만 갱신), 마지막 보드 크기 기억, `TryGetPlacement`(재생 부품·연출·판 위 월드 자세)·`PlaybackOf(instanceId)`. AP-b의 `TryGet`은 쓰는 곳이 없어 이것으로 바꿈.
  - `ArtifactModelPlayback.cs`: `StopDrop()`(다시 집을 때 Drop을 그 자리에서 끝냄, b.2 계획의 `StopDrop`).
  - `ArtifactPopupView.cs`: `Configure`에 이펙트 창구 인자(실행 중 바뀌면 예외 — 표시 설정과 같은 규칙), 드롭 연출을 만들고 `IArtifactDropPresentation` 명시 구현, `Tick`이 드롭 진행도 부름, `Hide`가 먼저 `CancelAll`(안 낸 것 버림 → `StopAll`), 판 모델 집기가 그 인스턴스 `Cancel`.
  - `ArtifactPopupHostGuards.cs`: 감싸개가 `IArtifactDropPresentation`도 구현(현재 호스트만), 생성자 인자 하나.
  - `ArtifactPopupController.cs`: 생성자 인자 `drop` 하나, 감싸개·끌기 입력에 넘김.
  - `ArtifactPopupViewFactory.cs`: `Configure`에 `_services.DropEffects`, 컨트롤러에 `root.PopupView`(드롭 연출) 한 칸.
  - `ArtifactDragController.cs`: 생성자 인자 `drop`, `ConsumeEditResult`에서 보이는 중 성공한 Place·Move면 결과 InstanceId로 `PlayDrop`(InstanceId가 비면 요청 번호를 담아 예외). 입력 제거 뒤에 부름.
- 시간: 이펙트 시각은 Drop 시작 때 기록한 `Time.time`과 지금 `Time.time`의 차이로 본다. 모델 그래프(게임 시간)와 같은 시계라 timeScale이 0이면 함께 멈춘다. 결과 소비 → `PlayDrop` → 같은 프레임 뷰 `Tick`이라 0초 항목은 놓은 프레임에 나온다.
- 계획과 다른 점
  - c.3: 계약에 `Tick`을 두지 않았다(TP-8 바뀜, §6.2). 드롭 연출에는 Mapper를 넘기지 않고, 판 위 자세는 보관부가 Mapper로 구해 준다(보관부가 칸·방향을 이미 들고 있음).
  - c.4: 컨트롤러 생성자에 드롭 연출 인자가 하나 늘었다(감싸개가 현재 호스트만 부르게 하려면 원본이 필요). Factory 한 줄.
- 정적 확인: 바꾼 생성자·계약을 부르는 곳(`Configure`·`OwnedArtifactPresenter`·`ArtifactDragController`·`ArtifactPopupController`·`ArtifactPopupServices`)은 각각 한 곳뿐이고 모두 고쳤다. `git diff --check` 공백 오류 없음.
- 화면 변화: 연출 없는 지금 아티팩트는 전과 같다(`PlayDrop`이 연출 없음을 보고 바로 돌아감).
- 커밋: 새 `.cs` 셋과 Unity가 만들 `.meta`, 바꾼 열 파일을 한 커밋.
- **Uc(사용자 확인, 아트 없이):** 확인용 연출 SO(클립 비움, `dropEffects`에 기존 Render 이펙트 예: `Boom`·`Smoke`)를 만들어 아티팩트 외형 SO 하나에 연결하고(커밋 안 함) — ① 컴파일 ② Place·Move 성공 때 나오고, 실패·취소·Return·팝업 다시 열기에는 안 나옴 ③ 같은 종류 두 항목이 둘 다 나옴 ④ `Start` + 지연이 맞음, `End`도 클립이 없으니 0초 기준 ⑤ 판의 다른 칸·다른 회전에서도 자리·방향이 맞음(보정 값을 넣어 확인) ⑥ 지연이 긴 항목을 둔 채 다시 집으면 안 나온 것은 취소되고 이미 나온 것은 제자리에서 끝남 ⑦ 팝업을 닫으면 남는 이펙트 없음 ⑧ 반복 놓기·로비 재진입에서 Profiler상 늘어나는 것이 없음. 이펙트가 안 보이면 프리팹(하위 포함) 레이어를 모델과 같은 Default로.
- 2026-11-23 15:29 Unity가 AP-c 새 파일 셋을 가져가 `.meta`를 만들었고 이어진 컴파일에 `error CS`가 없다(Editor.log). 로그에 아티팩트 관련 런타임 예외 없음. 사용자 "Uc 확인 후 AP-d" — Uc 항목별 결과는 받지 못했다.

### 6.4 AP-d — 문서 부분 완료, 에셋 연결은 아트 대기 (2026-11-23, 사용자 "Uc 확인 후 AP-d")

- d.3 문서: 설계 §12 구현 메모(만든 구조·설계와 달라진 점·남은 것), 설계 머리말 상태 갱신. 민형님 공유 메모는 쓰지 않았다 — 이번 코드는 Render·Factory·`EffectType`을 바꾸지 않았고(Effect 서비스는 기존 Global Context 경로로 받기만 함), 공유가 필요한 것은 d.2에서 새 이펙트를 등록할 때다.
- d.1·d.2 대기: 아티팩트 모델·클립이 들어오면 진행한다(연출 SO 연결, 프리팹 Animator 오브젝트에 `ArtifactModelView`, 필요하면 `ClipEvent`, 새 이펙트면 `EffectType` 맨 끝 값·Render 표 항목 + 민형님 공유). Unity 에셋 작업이라 사용자 또는 Codex가 한다(개인 규칙 §2). 아티팩트 애니메이션 준비 도구(§5 후속 후보)를 먼저 만들면 이 작업을 메뉴 하나로 할 수 있다.
- d.4: DB 에셋을 바꾸는 d.1·d.2 때 기존 `DataBaseAssetTests`를 사용자 확인 항목에 넣는다(지금은 DB 에셋 변경 없음).
- 커밋: AP-c 코드(새 `.cs` 셋 + `.meta` 셋, 바꾼 열 파일)와 이번 문서 둘(설계·계획)이 커밋 전이다.
- **Ud(사용자 확인, 아트가 들어온 뒤):** 설계 §9 확인 항목 1~9 전체. 지금 할 수 있는 것은 Uc까지다.
- Phase 끝 Codex 검수: 자동 연결이 없어 하지 않았다. 원하면 사용자가 직접 요청한다.
