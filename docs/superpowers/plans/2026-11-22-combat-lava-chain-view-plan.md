# 전투 용암 사슬 View 구현 계획

2026-11-22 · Phase 1~3 구현 반영 · Phase 4에서 Unity 확인 일괄 진행 예정

**목표**　대기 중에는 빨간 ① 머리만 표시한다. 발동하면 머리 뒤로 노란 ② 몸통이 뻗고, 접촉한 유닛의 기존 전투 연출을 거쳐 최종 칸에 머리가 남는다. [승인된 설계](../specs/2026-11-22-combat-lava-chain-view-design.md) · [사용자 표시 원본](../specs/2026-11-22-lava-chain-head-body.png) · [Core 인계 §3](../handoffs/2026-11-18-meteor-lava-chain-lava-eruption-core-view-handoff.md)

**구조**　Unity 6000.0.73f1, C#, 기존 전투 필드 Presenter와 순서 재생기를 사용한다. 스냅샷은 정지 모습을 복원하고, 결과 안의 사건은 발동 중 모습을 진행시킨다. Factory가 같은 사슬 표시 인스턴스를 두 경로에 연결한다.

**진행 규칙**　실행은 `superpowers:executing-plans`로 한 Phase씩 진행하고, 아래 체크 항목과 Unity 확인 방법을 보고한 뒤 멈춘다. 컴파일·재생은 사용자가 Unity에서 확인한다. View 테스트 작성 및 전투 View MSBuild 실행은 하지 않는다. 커밋·push는 사용자가 담당한다.

## 현재 연결 상태와 변경 경계

- `Chain_Rig.prefab`의 단일 `ChainMesh`와 기존 `HeadAnchor`가 외형 원본이다. Render DB의 `Chain.asset`도 이 프리팹을 가리킨다. 사슬 표시를 추가할 때 현재 작업 트리의 프리팹 편집을 보존한다.
- 기존 `CombatFieldDisplay`는 `state.Gimmicks`를 `CombatEntryDeferredDisplay`에 넘긴다. `CombatSceneEventPresenter.BeginPresentation(CombatResult)`에서는 결과 전체를 읽을 수 있다. 사슬 전용 사건 두 개는 현재 미등록이다.
- 규칙의 단일 출처는 Core의 상태·사건이다. View는 머리의 점유·목표·밀림·생존을 판정하지 않는다. 외형과 속도 변경은 사슬 표시 안에서 끝나고, 일반 이동·체력 처리와 다른 기믹의 구현은 독립적으로 유지한다. 새 Framework 서비스·Job·Buffer 쓰기 없이 기존 표시·재생·자원 해제 계약을 따른다.
- 아래 `Combat/`은 `Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/`, `Factory/`는 `Assets/ProjectL/Script/Systems/Factory/Runtime/InGame/View/`이다. 새 Unity 파일에는 `.meta`를 함께 둔다.

## Phase 1 · 전투판에 머리와 경고 방향 표시

**리뷰할 결과**　사슬이 있는 전투에 들어가면 ①만 지정 칸에 보인다. 경고가 있는 스냅샷을 그리면 대각선을 포함해 방향을 읽을 수 있다.

- [x] **외형 준비.** 기존 프리팹의 정지 자세와 `HeadAnchor`를 기준으로 ①만 표시할 수 있게 한다. 계획상 방식은 View 전용 표시에서 원본 메시의 머리·몸통 경계를 한 번 정하고, ① 영역만 그리는 것이다. 경계·축·외형 조정값은 사슬 설정 한 곳에 둔다. 프리팹에 추가 앵커를 요구하거나 런타임에 이름으로 본들을 매 프레임 찾지 않는다.
- [x] **설정 연결.** `DataBaseSystem/Data/View/Table/CombatPresentationSettings/Item/`의 기존 설정 조립 방식에 따라 사슬 전용 설정 `CombatLavaChainVisualSettings`를 추가한다. `CombatPresentationSettings_Default.asset`에서 표시 원본과 필요한 표시값을 제공한다. 기믹이 없는 기존 스테이지도 진입 가능해야 한다.
- [x] **필드 연결.** 신규 `Combat/Display/Map/FieldLavaChainPresenter.cs`의 `Render(StageGimmickStateSet, FieldGridMapper)`가 기믹 ID별로 머리를 만들거나 재사용한다. 먼저 방향을 정한 뒤 앵커를 `HeadCell`에 맞춘다. `IsWarning`이고 `Heading`이 있을 때만 기존 `FieldArrowhead`와 보드 방향 변환을 사용한다. `CombatEntryDeferredDisplay.RenderNow`, `CombatFieldDisplay`의 Clear·Release 목록, `Factory/CombatSceneDisplayFactory.cs`에 연결한다.
- [ ] **사용자 Unity 확인.** 개발 확인용 전투에서 정지 시 몸통 노출 0, 경고 시 8방향과 중심 정렬, 방향 없는 경고에서 머리 유지, 재진입 시 중복 0, 사슬 없는 전투에서 잔상 0을 확인한다. 현재 테스트 설정과 `DataBaseAssetTests` 확인 순서는 Phase 4를 따른다.

**Phase 1 구현 기록 (2026-11-22)**

- 원본 FBX의 `Chain_Base`에 가중치 1로 묶인 정점 38개가 표시 ①에 해당한다. 그 면과 노멀·UV로 `LavaChain_Head.asset`을 추출했다. 몸통 46개 구간과 원본 리그는 대기 표시에서 인스턴스화하지 않는다. 원본 모델의 머리 형상이 바뀌면 이 정지 메시도 갱신한다.
- 기본 연출 SO가 작업 중인 원본 프리팹의 `HeadAnchor`·`ChainMesh`를 직접 참조한다. 기준점 위치를 프리팹에서 읽고 원본 재질을 공유한다. 머리 배율 0.3, 표면 높이 보정 0.2, 주황색 화살표는 첫 Unity 확인용 외형값이다.
- 상태 집합이 종류별로 한 항목을 허용하므로 현재 기믹 ID의 표시 하나를 재사용한다. 운석·분출·백염과 같은 진입 보류 및 결과 후 갱신 경로에서 그리며, 전투 재설치·교체·해제 시 머리와 화살표를 정리한다.
- 소스 호출부, 직렬화 GUID·fileID, 메시 인덱스·원본 정점 대응을 정적으로 대조했다. 컴파일 미확인. 위 사용자 Unity 확인 및 `DataBaseAssetTests` 대기.

## Phase 2 · 접촉 없는 발동에서 뻗기와 회수 완성

**리뷰할 결과**　빈 경로에서 ①이 선두로 움직이고 ②가 필요한 길이만큼 따라 나온다. 끝에서는 꼬리가 머리 쪽으로 들어간다.

- [x] **몸통 길이 제어.** 신규 `Combat/Display/Map/FieldLavaChainBody.cs`가 머리 자세와 표시 길이를 받는다. ② 전체를 반복 구간 하나로 사용하고, 온전히 보일 구간 수와 마지막 구간의 노출 길이를 월드 거리로 구한다. 마지막 구간은 사슬 전용 표시 재질의 길이 마스크로 자른다. 고리와 머리는 원래 비율을 유지하고, 추가 구간은 몸통만 재사용한다. ①과 ②의 경계는 Phase 1 설정을 공유한다.
- [x] **재생 경로 연결.** `CombatEventTypeTable`·`CombatEventHandlerTable`에 사슬 슬롯과 `CombatLavaChainEvent`를 등록한다. 신규 `Combat/Playback/Handlers/CombatLavaChainEventHandler.cs`에서 `Warning`은 해당 사건의 `Final`로 표시하고, `Retracted`는 순서대로 기록된 `HeadPath`를 재생한다. `CombatFieldEventPorts`와 런타임·특성 프리뷰 양쪽 Factory의 기존 조립 호출을 함께 맞춘다.
- [x] **움직임과 종료.** 신규 `Combat/Presentation/Pieces/CombatLavaChainMovePiece.cs`를 기존 `ICombatPresentationPiece`와 `CombatPieceRunPlayer`로 실행한다. 전진 중에는 출발점에서 머리까지 몸통을 보이고, 회수 중에는 `Final.HeadCell`에 머리를 고정한다. 출발 칸만 있고 접촉도 없으면 즉시 완료한다. 결과의 최종 스냅샷이 재생보다 먼저 머리를 옮기지 않도록 기존 갱신 순서를 유지한다.
- [ ] **사용자 Unity 확인.** ②보다 짧은 거리, 정확히 한 구간, 한 구간을 넘는 긴 대각선에서 끝부분 노출과 고리 이음새를 비교한다. 회수 후 최종 칸에 머리 하나만 남고 다음 입력이 열려야 한다. 이 Phase의 시연은 접촉 없는 경로로 한정한다.

**Phase 2 구현 기록 (2026-11-22)**

- ②는 원본 FBX의 몸통 고리 46개 전부를 추출한 단일 메시다. ①과 같은 메시 좌표계에서 원래 배율로 표시한다. 앞뒤 고리가 서로 물리는 간격을 유지하도록 반복 간격을 28.15912 메시 단위로 설정했다. 머리 배율 0.3, 필드 배율 1에서는 약 8.45 월드 단위마다 같은 몸통이 반복된다.
- 몸통 UV와 두 픽셀 길이 마스크를 사용하는 URP Lit 전용 재질로 마지막 구간을 자른다. 이미 만든 구간 표시를 재사용하고 회수 끝에 숨긴다. 머리·몸통은 같은 마커에 속해 필드를 정리할 때 함께 해제된다.
- 운영·특성 프리뷰가 각각 기존 Factory로 사슬 창구를 연결한다. 경고와 제자리 발동은 즉시 끝난다. 경로가 있는 발동은 기존 행동 재생 조각이 완료를 맡는다. 실제 칸 표면을 지난 월드 거리로 전진하고, 마지막 칸에서 머리를 고정한 채 꼬리가 같은 경로를 따라온다. 전진 10·회수 14 월드 단위/초는 기본 연출 SO의 첫 조정값이다.
- 현재 개발용 Test 스테이지의 사슬이 이미 켜져 있다. 짧은 빈 경로와 한 몸통보다 긴 대각선 빈 경로에서 끝 고리 노출, 이음새, 회수 중 머리 고정 및 다음 입력을 확인한다. 접촉 타이밍은 Phase 3 확인 항목이다. 컴파일 미확인. Unity 재생 및 View DB 변경에 따른 `DataBaseAssetTests` 확인 대기.

## Phase 3 · 접촉 순간과 유닛 반응 연결

**리뷰할 결과**　머리가 유닛에 닿은 다음 유닛이 밀리거나 피해를 받고, 같은 발동에서 이미 지난 칸을 다시 뻗지 않는다.

- [x] **결과 단위 대응.** 신규 `Combat/Playback/Support/CombatLavaChainPaths.cs`를 `CombatSceneEventPresenter.BeginPresentation`에서 채운다. 결과 원본 사건 순서대로 기믹 ID별 접촉을 모아 같은 ID의 다음 `Retracted` 요약에 연결한 뒤 그 회차를 닫는다. 접촉 없는 요약도 보존한다. 조회는 원본 사건을 기준으로 하고, 결과 종료·취소 시 비운다.
- [x] **접촉 처리.** 기존 사슬 슬롯에 `CombatLavaChainContactEvent`를 등록한다. 회차별 마지막 재생 위치에서 다음 접촉까지 진행하고, 해당 칸에 닿은 시점에 기존 재생기에게 완료를 알린다. 같은 `PathIndex`의 다음 대상은 전진을 반복하지 않는다. 성공 경로 밖의 접촉은 `ContactCell`에서 반응만 보이고 직전 성공 칸에 정착한다. 이때 `HeadPath[PathIndex]`를 읽지 않는다. 마지막 요약은 남은 경로와 회수만 재생한다.
- [x] **유닛 연출과 수명.** 강제 이동·도착·체력·사망은 원래 사건 순서대로 한 번 처리한다. `Failure`만으로 사망을 표시하지 않는다. 중단·전투 교체는 진행 중 조각과 임시 몸통을 정리하고, 다음 스냅샷으로 머리를 복원한다. 완료·취소는 기존 결과 확인 계약을 따르며 오래된 콜백이 다음 전투 표시를 바꾸지 않아야 한다.
- [ ] **사용자 Unity 확인.** 옆으로 밀리는 대상, 여러 칸의 연속 접촉, 한 칸의 복수 대상, 면역·착지 불가 후 사망 또는 재구성 생존을 확인한다. 막힌 칸 접촉도 보이고, 머리는 성공한 마지막 칸에 남으며, 회수 중 두 번째 밀림·피격이 없어야 한다.

**Phase 3 구현 기록 (2026-11-22)**

- 결과 시작에 접촉 원본을 기믹 ID별로 모아 그 뒤에 나오는 같은 ID의 첫 정산과 연결한다. 접촉과 정산은 기존 재생 표의 행동 경계로 등록했다. 따라서 같은 유닛이 다시 밀려도 직전 강제 이동이나 피해 묶음이 다음 접촉을 앞지르지 않는다.
- 각 접촉은 사슬 머리 메시의 끝에서 대상의 현재 표시 몸까지 기존 필드 XZ 접촉 계산을 사용한다. 외형과 궤적이 만나지 않거나 몸 조회가 실패하면 성공 칸의 중심, 막힌 칸은 직전 칸과 접촉 칸 사이 경계를 사용한다. 이는 화면에서 유닛 반응을 열 위치만 정한다.
- 접촉 조각이 그 위치를 그린 후 완료를 알린다. 유닛의 이동·피해·사망은 원래 사건이 맡는다. 같은 경로 번호의 여러 대상은 머리를 다시 뻗지 않는다. 정산은 마지막으로 그린 위치에서 이어 가고, 막혔으면 성공한 마지막 칸에 정착한 뒤 꼬리를 회수한다.
- 결과 끝, 재생 중 취소, 접촉 뒤 유닛 반응 중 취소 모두 결과 대응표와 유지 중인 몸통을 정리한다. 원본 사건 발행 순서·표시 등록·조각 완료·정리 호출을 정적으로 대조했다. 컴파일 미확인. 사용자 요청에 따라 Phase 1~3 Unity 확인은 마지막 통합 확인에 모은다.

## Phase 4 · 실제 전투에서 통합 확인하고 인계

**리뷰할 결과**　다른 기믹과 같은 턴 끝에 발동하거나 재생 도중 나갔다 돌아와도 화면과 다음 입력이 Core 결과에 맞는다.

- [ ] **복합 발동.** 같은 진영 종료에 메테오 → 용암 분출 → 사슬 순서를 확인한다. 분출이 옮긴 유닛과 사슬의 접촉, 이후 상태·체력·사망이 각 사건에 맞고, 백염이 함께 있으면 최종 점유 위치의 결과와 일치해야 한다.
- [ ] **중단·복구.** 전진 중과 회수 중 각각 취소·이탈한 뒤 다시 진입한다. 이전 몸통·화살표·재생 대기가 남지 않고, 기존 전투 스냅샷에 붙을 때 현재 머리와 경고만 복원되는지 확인한다.
- [ ] **완료 기록.** 각 Phase의 실제 확인 결과와 남은 Unity 확인을 이 계획에 적는다. 확인용 스테이지 설정과 운영 스테이지 활성화는 구분한다. 운영 활성화는 이번 계획의 산출물에 포함하지 않는다.

### Unity 수동 확인 순서

2026-11-22 작업 트리 기준. **컴파일 미확인 · 아래 항목은 전부 재생 확인 대기.**

1. Unity에서 스크립트 임포트가 끝나면 Console의 컴파일 오류를 확인한다. `ProjectL > Play From Boot 설정...`에서 `Play From Boot`와 `GameBootstrap 값 덮어쓰기 (이 PC만)`를 켠다.
2. `Start Life Cycle = Combat`, `Use Dev Progress` 켜기, `Dev Loadout Key = 1`, `Dev Node Id = 2`로 둔다. `Dev Battle Stage`에서 **지정 스테이지 데이터를 Dev Node Id 노드에 (Dev Stage Data)**를 선택하고, `Dev Stage Data`에 [Stage/Combat/Test.asset](../../../Assets/ProjectL/DataBaseSO/InGameGroup/Stage/Combat/Test.asset)을 넣고 Play한다.
3. 이 에셋은 사슬과 메테오가 켜져 있고 분출·백염은 꺼져 있다. 사슬은 (10, 1)에서 시작해 진영 종료 2회마다 발동하고 한 번 앞서 경고한다. 플레이어와 적의 종료를 각각 1회로 센다. 메테오도 같은 주기라 첫 재생에서 함께 볼 수 있다.

| 순서 | Unity에서 할 일 | 정상으로 보이는 모습 |
|---|---|---|
| 1. 진입 | 전투판이 나타나면 첫 턴을 끝내기 전에 (10, 1)을 본다. | 지정한 `HeadAnchor`가 칸 중심에 맞고 ① 머리 하나만 보인다. ②의 첫 고리도 보이지 않는다. |
| 2. 경고 | 첫 진영 종료 때 머리와 바로 옆 칸을 본다. 필요하면 에디터 Pause와 Step으로 본다. | 머리가 제자리에서 경고 방향을 향하고 주황색 화살표가 같은 쪽을 가리킨다. 대각선도 보드의 해당 대각선과 일치한다. 몸통은 계속 숨겨져 있다. |
| 3. 빈 경로 발동 | 경고선이 빈 회차에서 다음 진영 종료를 본다. 짧은 경로와 ② 한 묶음에 가깝거나 이를 넘는 긴 경로를 비교한다. | ①이 화살표 방향으로 먼저 가고 ②가 지나온 거리만큼 나온다. 고리 크기와 간격이 유지되고 긴 대각선의 반복 경계에서도 틈이나 두 번째 머리가 생기지 않는다. 벽·살아 있는 구조물 앞에서는 직전 칸까지 간다. |
| 4. 회수·다음 주기 | 전진 끝에 머리가 닿은 칸을 기억하고, 마지막 고리가 사라질 때까지 본다. | 머리는 그 칸에 고정되고 출발점 쪽 꼬리가 머리로 들어온다. 마지막에는 머리 하나만 남는다. 다음 조작 가능한 턴에 입력이 되고 다음 경고는 새 머리 칸에서 시작한다. |
| 5. 한 유닛 접촉 | 경고선에 일반 유닛이 있고 옆 착지 칸이 빈 회차를 만든다. 머리 끝과 유닛을 함께 보며 접촉 전후를 한 프레임씩 넘긴다. | 머리 끝이 유닛 몸에 닿으면 유닛이 진행 방향의 옆으로 한 칸 밀린다. 도착 지형의 효과가 있으면 그 뒤에 이어진다. 회수할 때 같은 접촉으로 다시 밀리거나 피해를 받지 않는다. |
| 6. 연속·막힌 접촉 | 같은 경고선에 유닛 둘을 둔다. 별도 회차에 강제 이동 면역 대상 또는 양쪽 착지가 막힌 대상을 둔다. 재구성으로 그 자리에 살아남는 경우도 확인한다. | 가까운 대상부터 접촉과 반응이 이어진다. 같은 경로 칸에 복수 대상이 잡히면 그 칸까지 한 번만 뻗는다. 밀림 실패 시 실제 체력·사망·재구성 결과가 보인다. 생존자가 칸을 계속 차지하면 머리는 접촉을 보인 뒤 직전 성공 칸에 남는다. |
| 7. 방향 없음 | 별도 확인 배치에서 초기 머리 칸은 비워 두고 주변 8방향의 첫 칸을 보드 경계나 벽으로 모두 막는다. 경고와 발동 경계를 차례로 넘긴다. | 화살표 없이 머리만 남는다. 발동 시 몸통이 나오지 않고 제자리에서 주기가 끝난 뒤 턴이 진행된다. |
| 8. 복합 발동 | Play를 끈 뒤 테스트 에셋에서만 용암 분출을 켜고 주기 2·경고 선행 1로 맞춰 새로 진입한다. 세 기믹의 유효한 발동이 겹치는 회차를 본다. 백염을 함께 켠 경우 최종 점유도 본다. | 메테오 → 용암 분출 → 용암 사슬 순서다. 분출로 날아간 유닛은 착지한 위치에서 사슬 경로에 들 때 접촉한다. 백염의 턴 끝 획득은 이동 정산 뒤 그 칸에 남은 유닛에 맞는다. |
| 9. 이탈·복귀 | 전진 중·회수 중 각각 Play를 끊고 재시작한다. 이어 Play를 유지한 채 게임 내 전투 이탈·재진입을 확인하고, 사슬이 꺼진 전투에도 들어간다. 진행 중 결과를 실제 취소하거나 같은 전투 상태에 다시 연결할 수 있는 경로가 있으면 별도로 확인한다. | 새 Test 전투는 (10, 1)의 머리 하나로 시작한다. 사슬 없는 전투에는 머리·몸통·화살표 잔상이 없고 입력이 된다. 기존 상태에 다시 연결하면 현재 머리 칸과 해당 경고가 복원된다. Play 재시작 결과만으로 게임 내 취소 항목을 통과 처리하지 않는다. |
| 10. DB 확인 | Play 종료 후 테스트용으로 임시 변경한 값만 되돌린다. Test Runner의 EditMode에서 기존 `DataBaseAssetTests`를 실행한다. | 해당 테스트가 통과하고 Console에 사슬 메시·재질·프리팹 참조 오류가 없다. |

확인 결과는 순서 번호별로 **통과 / 이상 / 미재현**으로 남긴다. 접촉이나 복합 발동 조건이 나오지 않은 회차는 미재현으로 둔다. 이상이 있으면 경고 방향, 대상 칸, 처음 어긋난 순간(전진·접촉·회수), Console 첫 오류를 함께 적는다.

**몸통 색상 수정 (2026-11-22)**　Unity 확인에서 발동 중 몸통만 프리팹과 다른 색으로 보였다. 몸통 메시의 UV0에 원본 FBX 색 텍스처 좌표를 복원하고 기존 길이 마스크 좌표를 UV1로 옮겼다. 몸통 재질은 머리와 같은 프리팹 재질에서 색·텍스처·표면 값을 받아 쓰고, 마스크는 보이는 길이만 제어한다. 3~4번 재확인 때 같은 전투 조명 아래 원본 프리팹의 고리와 색·무늬를 비교하고 회수 끝까지 유지되는지 본다. 컴파일 미확인.

**회수 연출 조정 (2026-11-22)**　Unity 확인에서 꼬리가 너무 빨리 머리로 들어간다는 의견이 있었다. 원인은 머리가 마지막 칸에 닿자마자 멈춤 없이 전진(10)보다 빠른 일정 속도 14로 회수한 것이다. 연출 SO에 `retractHoldSeconds`(기본 0.2초, 뻗은 채 멈춤)를 더하고, `retractSpeed`는 평균 속도(기본 7)로 바꿔 회수 시간을 정한 뒤 smoothstep 곡선(천천히 시작·중간 최고 1.5배·머리 앞 감속)을 입혔다. 몸통이 없는 제자리 정산은 멈춤 없이 닫는다. 막힌 접촉 뒤 머리가 성공 칸으로 물러나는 속도도 `retractSpeed`를 쓰므로 함께 느려진다. 바꾼 파일은 `CombatLavaChainVisualSettings.cs`·`CombatLavaChainMovePiece.cs`·`FieldLavaChainPresenter.cs`·기본 연출 SO 에셋. 컴파일 미확인, Unity 재생 확인 대기.

**View 사슬 최적화 1·2·5 (2026-11-22)**　정적 검토 뒤 사용자 지시로 적용했다. ① `FieldLavaChainBody`는 고리마다 마지막 컷오프를 기억해 값이 바뀐 고리만 재질 값 묶음을 다시 올리고, 이미 켜진 고리는 `enabled`를 다시 쓰지 않는다(전진 중에는 끝 고리 하나, 멈춤 중에는 0개). ② 몸통 메시 범위(`min.z`·`size.z`)는 첫 표시 때 한 번 읽어 둔다. 대기 머리만 쓰는 전투가 몸통 메시를 요구하지 않던 동작을 지키려고 생성자가 아니라 첫 `ShowTo`에서 읽는다. ⑤ `CombatLavaChainPaths.Begin`은 사건 목록을 색인으로 돈다. 첫 발동 끊김(고리 생성·셰이더 첫 사용)은 Profiler 측정 뒤 미리 만들기를 정한다. 보이는 동작 변화 없음, 컴파일 미확인.

**전용 View 표로 옮김 (2026-11-22)**　사용자 지시로 Phase 1 "설정 연결"의 결정(공용 전투 연출 설정 안의 `lavaChain` 칸)을 바꿔, 메테오·백염과 같은 설정형 View DB 표 `LavaChainVisual`로 옮겼다. 새 코드는 `DataBaseSystem/Data/View/Table/LavaChain/`(`LavaChainVisualDataTableSO`, `Item/LavaChainVisualDataSO` — 불변 `LavaChainVisualData` 포함)와 조회 `Queries/ViewDataBase/ViewTable/LavaChainVisualTable.cs`이고, 연결 줄은 `ViewTableKey.LavaChainVisual`·`IViewQuery`/`ViewDataBase`·`ViewDataBaseFactory`·`CombatDisplayTables.LavaChain` 넷이다(민형님 공유 대상). 에셋은 `DataBaseSO/ViewGroup/LavaChainVisual/`(표 + `Item/LavaChainVisual_Default`, 값은 옮기기 전과 같음)와 `ViewGroup.asset` 끝 한 줄이며 코드와 한 커밋이어야 한다. 공용 설정의 `lavaChain` 칸·`CombatLavaChainVisualSettings.cs`는 지웠고, 운영·특성 프리뷰 Factory는 `tables.LavaChain`을 넘긴다. 값 검사(원본 리그 구조·몸통 메시·수 조건)는 표가 DB를 만들 때 한 번 하므로, 이제 사슬이 없는 전투도 사슬 표 값이 틀리면 부트에서 멈춘다(다른 설정형 표와 같은 규칙). 몸통 메시 범위는 다시 생성자에서 읽는다. 보이는 동작 변화 없음, 컴파일 미확인, `DataBaseAssetTests` 확인 대기.

**경고를 화살표 → 경로 바닥 느낌표로 (2026-11-22)**　기획 의견("화살표가 아니라 메테오처럼 바닥 느낌표로 경로를 쭉")으로 설계의 "방향 있는 경고에만 화살표"를 바꿨다. 사용자 결정 A: 경로 칸은 Core가 게시한다.
- Core: `LavaChainGimmickState.WarningPath`(머리 제외, 머리 쪽부터, 생성자 끝 선택 인자, 머리에서 진행 방향으로 이어진 칸인지 생성자가 검사, `SameValues`에 길이 포함). 규칙 원본은 새 `LavaChainGimmickRule.ProjectedPath`(보드 끝까지, `HardBlockers` 직전까지, 유닛은 막지 않음) 하나이고 `Warn`(같은 막힘 집합으로 방향과 경로를 함께 정함)·`EnumerateForecast`(지금 막힘으로 다시 구함, 출력 같음)·증거 검증기 `ValidateWarning`(경로 길이 대조)이 부른다. 한계: 경고와 발동 사이에 구조물 파괴·잔해 벽 등으로 막힘이 바뀌면 그 한 턴 동안 예고와 실제 경로가 다를 수 있고, 접촉 뒤 살아남은 유닛 앞에서 멈추는 경우도 예고보다 짧다.
- View: `FieldLavaChainPresenter`가 경고 상태의 예고 경로 칸마다 `FieldCellMarkers`로 느낌표를 놓고, 사슬이 뻗기 시작하면 끈다. 머리는 경고 동안 방향을 바라본다. 화살표(`FieldArrowhead`)와 메시·색 서비스 인자를 걷어 생성자는 `(fieldRoot, settings)`가 됐다(운영·특성 프리뷰 Factory 두 줄). 정렬 순서 `FieldSortingOrders.LavaChainWarningMark = 93`. 칸 강조 층은 넣지 않았다(남은 비트 31 하나).
- 표: `LavaChainVisual`의 화살표 칸 다섯을 걷고 `warningMarkPrefab`(필수 — 경고의 유일한 표시)·`warningMarkSize`(0.9)·`warningMarkLift`(0.01)를 더했다. 기본 프리팹은 낙석·메테오와 같은 느낌표.
컴파일 미확인. Core 시험은 선택 인자라 컴파일은 그대로이며, 손으로 만든 경고 사건을 검증기에 통과시키는 시험이 있으면 예고 경로 길이 대조로 실패할 수 있다(Test Runner 확인 대기).

**예고 경로 칸 강조 층 추가 (2026-11-22)**　사용자 확인: 느낌표만 뜨고 메테오처럼 칸 테두리(점선)·채우기가 없었다. 앞 단계에서 남은 층 비트가 하나뿐이라 강조 층을 뺐던 것을, 사용자 요청으로 마지막 비트를 써서 넣었다. 강조 층 `FieldHighlightLayer.LavaChainWarning = 1u << 31`(층 표 한 줄 — 채움·평소에도 그림·덩어리, 백염 경로 바로 뒤), 색 종류 `FieldHighlightColor.LavaChainWarning = 33`·팔레트 한 줄, View DB 필드 색 `FieldColorsData.lavaChainWarningColor`(기본 = 옛 화살표 색 (1, 0.42, 0.08, 1), `StageFieldView_Default.asset` 한 줄 — 코드와 한 커밋). 채우기 종류가 26개가 되어 `FieldSortingOrders.OutlineBase` 24 → 25. 층 비트 32개를 모두 썼으므로 다음 강조 층은 열거 형식을 넓히거나 층을 나눠 써야 한다. `FieldLavaChainPresenter`는 생성자가 `(FieldView field, settings)`가 되어 예고 경로를 표지와 강조 층에 함께 그리고, 사슬이 뻗기 시작하거나 정리할 때 둘 다 끈다(Factory 두 줄). 컴파일 미확인.

**머리 생동감·드릴 회전과 점검 (2026-11-22)**　사용자 요청: 멈춘 머리가 숨 쉬듯 위아래로 오르내리고, 날아갈 때 드릴처럼 돌게. 머리 계층을 `Head`(몸통과 공유하는 머리 좌표, 렌더러 없음) → `HeadMesh`(외형)로 나눠, 새 프레임 콜백 컴포넌트 `Display/Map/FieldLavaChainHeadAnimator`(+ `.meta`, 마커에 붙고 마커와 함께 없어짐)가 외형만 움직인다. 몸통 고리는 `Head` 아래라 따라 돌지 않는다. 오르내림은 사인 곡선(필드 위 방향)이고 사슬이 움직이는 동안 잦아들었다가 멈추면 되살아난다. 드릴은 머리 메시 가운데를 지나는 진행 축(머리 좌표 Z)으로, 머리가 앞으로 나아간 프레임에만 돌고 멈추면 감속하며 한 바퀴 단위 원래 자세로 돌아와 선다(감속 하한 비율 0.25는 컴포넌트 상수). "앞으로 나아갔는지"는 `FieldLavaChainMotion.AdvancedFrame`(Pose가 머리 거리가 늘 때 프레임 번호를 남김)을 읽어, 접촉 사이 멈춤·뻗은 채 멈춤·회수 중에는 돌지 않는다 — 두 객체 사이의 프레임 번호 약속이다. 표 칸 넷: `idleBobHeight` 0.06·`idleBobSeconds` 2.4·`drillDegreesPerSecond` 900·`headMotionBlendSeconds` 0.15.
점검에서 고친 것: 앞 단계의 예고 경로 함수가 적 AI 예보(`EnumerateForecast`)에서도 목록을 만들어 할당이 늘었던 것을, 길이만 돌려주는 `ProjectedPathLength`로 바꿨다(예보·검증기는 길이만, 경고 게시만 배열을 만듦). 컴파일 미확인, Unity 재생 확인 대기.

**뻗기 전 제자리 회전 대기 (2026-11-22)**　사용자 요청: 이동 직전에 머리가 빠르게 돌기 시작하고 약 1초 뒤 빠르게 뻗게. 표 칸 `launchWindupSeconds`(기본 1초, 0이면 바로 뻗음)를 더했다. 발동마다 처음 앞으로 뻗는 조각만 이 시간 동안 머리를 출발 자리에 둔 채 돌리고(`CombatLavaChainMovePiece` 대기 단계 → `FieldLavaChainMotion.MarkDrilling`), 접촉 사이에 다시 뻗을 때는 기다리지 않는다(표시의 `_launchPending`). 회전 신호는 `AdvancedFrame` → `DrillFrame`(앞으로 나아갔거나 대기 회전 중인 프레임)으로 이름을 넓혔고, 회전 속도·가속은 기존 드릴 칸을 쓴다. 대기는 사건 재생 시간에 들어가 그만큼 다음 사건이 늦게 열린다. 예고 느낌표·강조는 대기 시작 때 꺼진다. 컴파일 미확인.

**몸통만 배율 (2026-11-22)**　사용자 요청: 머리는 두고 몸통만 키우게. 표 칸 `bodyScale`(머리 배율 위에 몸통에만 곱함, 기본 1 = 지금 화면)을 더했다. `FieldLavaChainBody`가 고리마다 이 배율을 곱하되 기준점을 몸통 메시의 머리 쪽 이음점(가운데 X·Y, 최소 Z)으로 잡아, 머리와 이어진 자리와 진행 축은 그대로다. 반복 간격도 같은 배율로 늘고, 노출 길이는 배율을 걷어낸 메시 단위로 계산해 꼬리 끝 잘림이 경로와 맞는다. 고리는 처음 만들 때 배율을 정하므로 값을 바꾸면 다음 전투(사슬 외형을 새로 만들 때)부터 반영된다. 컴파일 미확인.
- 같은 날 사용자 정정: 두 배율은 서로 독립이어야 한다. `headScale`은 머리만, `bodyScale`은 원본 리그 대비 몸통만 정한다(곱하지 않음). 고리가 머리 좌표 아래라 `FieldLavaChainBody`가 고리 배율을 `bodyScale / headScale`로 정한다. 이음점은 머리 좌표 위의 점이라 머리 배율을 따라간다. 기본 에셋 `bodyScale`은 지금 머리 배율과 같은 0.7(화면 그대로), 코드 기본값은 0.3(머리 기본값과 같음).

**회수를 '당겨 들어가는' 연출로 (2026-11-22)**　사용자 요청: 회수 때 사슬이 뒷부분부터 지워지는 대신, 사슬 자체가 당겨지듯 머리 쪽으로 움직이며 들어가게(설계 "회수" 줄의 "꼬리부터 고리가 사라짐"을 바꿈). 고리를 꼬리에 붙여, 꼬리가 출발점에서 당겨 온 길이만큼 모든 고리가 머리 쪽으로 미끄러지고 머리 이음점(몸통 메시의 머리 쪽 끝)을 넘어간 부분은 지운다. 뻗는 동안에는 꼬리가 출발점이라 미끄러짐이 0이어서 화면이 전과 같고, 회수 시작 순간 고리 자리가 튀지 않는다. 꼬리 쪽 잘림 값은 회수 중 변하지 않는다(고리와 함께 움직임).
- 셰이더 `LavaChain_Body.shadergraph`: 숨김 속성 `_HeadLimit`(기본 2 = 안 자름)과 Step·Subtract 노드를 더해 Alpha = 마스크 − Step(_HeadLimit, 마스크). 마스크(머리 쪽 1 ~ 꼬리 쪽 0)가 _HeadLimit 이상인 앞부분이 지워진다. 기존 노드·간선은 그대로 두고 Length Mask → Alpha 간선 하나만 새 노드를 거치게 바꿨다(스크립트로 편집, 참조 누락 0 확인 — Unity 가져오기·화면 미확인).
- `FieldLavaChainBody.ShowTo(tail, origin)`: 늘어놓은 길이(이음점 → 출발점)와 당겨 온 길이로 고리마다 자리·꼬리 쪽 컷오프·머리 쪽 한계를 정하고, 이음점을 완전히 넘어간 고리는 끈다. 자리·값·켜짐은 바뀐 때만 쓴다(고리 값 묶음 `Segment`). `FieldLavaChainMotion.Pose`가 출발점 `_points[0]`을 넘긴다.
- 그대로 둔 것: 회수 시간·곡선·멈춤(표 칸 그대로). 몸통이 머리보다 크면(`bodyScale` > `headScale`) 이음점에서 잘리는 단면이 머리 밖으로 보일 수 있다.
컴파일 미확인.

**회수 손맛 — 청소기 선처럼 (2026-11-22)**　앞 세 묶음(몸통만 배율·배율 독립·당겨 들어가는 회수, 셰이더 `_HeadLimit`)은 GitHub Desktop 병합 때 stash(`stash@{0}`)로 빠졌던 것을 그 파일들만 되살렸다(Test.asset·글꼴·FMOD는 stash에 그대로). 그 위에 사용자 요청: 회수가 스르륵 미끄러져 빈약함 → 청소기 선이 빠르게 감겨 들어가듯 좌우 탄성과 함께, 끝부분은 당기는 속도를 그대로 따르기보다 당기는 힘에 휘둘리듯.
- 표: 새 값 묶음 `LavaChainRetractFeel`(+ `.meta`) — `retractCurve`(AnimationCurve, 기본 처음 느리고 점점 빨라짐, 0~1로 자름)·`whipAmplitude` 0.35·`whipWaves` 1.5·`whipFrequency` 3·`whipTailBias` 1.8·`snapKickDistance` 0.15·`snapKickSeconds` 0.3. 표 생성자 인자 하나로 묶었다. `retractSpeed`는 평균 속도(회수 시간 결정) 그대로.
- 몸통(`FieldLavaChainBody`): 회수 중 고리마다 좌우(마커 수평 오른쪽) 물결 오프셋과 물결 기울기만큼의 회전. 머리 쪽 끝은 0이고 꼬리로 갈수록 u^tailBias로 커져 끝이 휘둘린다. 물결은 꼬리에서 머리로 흐르고, 사슬이 짧아질수록 √(보이는 길이/전체)로 잦아든다. 회전 중심은 고리 메시 가운데. 출렁임이 0이면 회전 없는 줄 위 자리(이전과 같음).
- 조각(`CombatLavaChainMovePiece`): 회수 진행 = 곡선, 출렁임은 회수 시간의 첫 12% 동안 붙음(상수 `WhipRampRatio`), 끝에 `FieldLavaChainMotion.Snap()`(닫은 뒤 스냅 알림, 취소로 닫힐 때는 알리지 않음).
- 머리(`FieldLavaChainHeadAnimator`): 회수 중에는 감아들이듯 드릴 반대 방향으로 돌고(`MarkWinding`·`WindFrame`), 멈추면 돌던 방향으로 원래 자세까지 감속해 선다. 스냅 순간 진행 방향으로 툭 튕겼다가 감쇠 흔들림으로 제자리(`Kick`, e^(-4x)·sin(3πx)).
컴파일 미확인, Unity 재생 확인 대기.

**몸통을 고리 하나하나로 — 통째로 휘둘리던 것 고침 + 연출 보강 (2026-11-22)**　사용자 확인: 회수 중 몸통이 고리별로 움직이지 않고 전체가 통째로(심하게) 휘둘려, 머리와 떨어져 허공을 나는 것처럼 보였다.
- 원인: 몸통 "고리" 하나가 실제로는 고리 46개가 든 메시 한 덩어리였다. 지금 배율(`bodyScale` 1.5)에서 한 덩어리가 약 42 월드 단위라 보이는 사슬 전체가 덩어리 하나이고, 앞 절의 채찍은 그 덩어리를 가운데(머리에서 약 21 떨어진, 꼬리보다 먼 곳)를 축으로 통째로 밀고 돌렸다. 15 길이 사슬이면 머리 이음점 쪽이 좌우로 약 ±12까지 벗어났다(계산값).
- 고침: 새 `Display/Map/FieldLavaChainLinkMeshes`(+ `.meta`)가 사슬 외형을 만들 때 몸통 메시를 고리 하나씩의 메시로 나눈다(자리가 같은 정점을 묶은 뒤 이어진 덩어리 = 고리, 기본 메시는 정확히 46개로 나뉨 — 스크립트로 확인). `FieldLavaChainBody`는 고리마다 렌더러를 두고, 머리 이음점에서 꼬리 쪽으로 줄을 따라가며 고리를 줄 위 제 자리에 놓고 줄이 기운 만큼 돌린다. 벗어남은 이음점에서 0이라 줄이 머리에 붙어 있고, 고리 사이 줄 길이는 그대로 두어(휜 만큼 축 방향으로 덜 나아감) 크게 출렁여도 고리가 벌어지지 않는다. 곧은 줄(뻗는 동안)의 고리 자리는 전과 같다.
- 자르기: 길이 마스크 UV는 고리 메시에 그대로 남아 셰이더·재질은 바꾸지 않았다. 줄 양 끝에 걸친 고리만 잘라 그리고, 온전히 보이는 고리는 자르지 않는 값이라 회수 중에도 양 끝 고리만 재질 값을 다시 올린다. 삼켜진 고리·아직 안 나온 고리는 끈다.
- 물결 규칙을 바꾼 것: 물결 하나의 길이는 회수를 시작할 때의 사슬 길이 ÷ `whipWaves`로 정해 회수 중 그대로다(전에는 보이는 길이 기준이라 짧아질수록 잘게 쪼개짐). 코드 상수 둘 — 물결 하나는 고리 6개 길이보다 짧아지지 않고(`MinLinksPerWave`, 더 짧으면 이웃 고리가 번갈아 꺾여 떨림으로 보임), 줄 기울기가 0.85(약 40도)를 넘지 않게 폭을 줄인다(`MaxWaveSlope`, 더 가파르면 고리가 접혀 겹침).
- 보강(표 `LavaChainRetractFeel` 새 칸 다섯, 기본 에셋에도 넣음):
  - `whipLift` 0.4 — 출렁이는 사슬이 좌우 가운데를 지날 때 바닥에서 튀어 오르는 높이(좌우 끝에서는 바닥).
  - `linkRattleDegrees` 12·`linkRattleFrequency` 9 — 떨거나 출렁이는 동안 고리마다 제 박자로 줄 축을 따라 달그락거림(이웃 고리 박자 차이는 코드 상수 황금각).
  - `twangAmplitude` 0.2·`twangFrequency` 7 — 머리가 박힌 뒤 뻗은 채 멈춘 동안(`retractHoldSeconds`) 팽팽한 사슬이 떨다가 잦아듦. 양 끝은 고정, 잔물결은 머리에서 꼬리로. 멈춤 시간의 첫 8% 동안 붙고(상수 `TwangAttackRatio`) 멈춤 끝에 0이 되어 곧은 줄에서 회수를 시작한다.
- 전달 값: 몸통에 넘기던 출렁임 세기·시간 둘을 값 `Display/Map/FieldLavaChainSway`(+ `.meta`, 채찍/떨림 세기와 시간)로 묶었다(`FieldLavaChainMotion.Pose(head, tail, sway)`·`FieldLavaChainBody.ShowTo(tail, origin, sway)`).
- 수명·검사: 나눈 고리 메시는 런타임에 만든 것이라 `FieldLavaChainPresenter.Clear`가 `FieldLavaChainBody.Release`로 지운다. 표 검사에 "몸통 메시는 Read/Write가 켜져 있어야 함"을 더했다(기본 메시는 켜져 있음).
- 바꾼 파일: `FieldLavaChainBody.cs`(다시 씀)·`FieldLavaChainMotion.cs`·`FieldLavaChainPresenter.cs`·`CombatLavaChainMovePiece.cs`·`LavaChainRetractFeel.cs`·`LavaChainVisualDataSO.cs`·`LavaChainVisual_Default.asset`, 새 파일 `FieldLavaChainLinkMeshes.cs`·`FieldLavaChainSway.cs`(+ `.meta`). 셰이더 그래프·머리 연출은 그대로.
- 수치 대조(배치 식을 스크립트로 옮겨 계산, Unity 아님): 15 길이 사슬에서 고리 17개, 회수 중 벗어남은 머리 쪽 0 → 꼬리 끝 약 ±0.66, 고리 기울기 최대 약 27도, 이웃 고리 간격은 곧은 줄 대비 0.96~1.02.
- 남는 것: 고리 수만큼 렌더러가 생긴다(지금 배율에서 고리 하나 약 0.92 월드 → 15 길이에 17개. `bodyScale`을 작게 하면 그만큼 늘어남). 고리는 뻗는 동안 처음 보일 때 만든다. 사슬 외형을 만들 때 메시를 나누는 비용이 한 번 든다(정점 약 1만 개). `bodyScale` > `headScale`일 때 이음점 단면이 머리 밖으로 보일 수 있는 것은 그대로다. `whipAmplitude` 0.7은 이제 꼬리 끝이 실제로 벗어나는 거리라 전보다 훨씬 얌전하게 보일 수 있다(더 키워도 기울기 상한 때문에 물결 길이 7.5에서 약 1.0까지만 커짐).
컴파일 미확인, Unity 재생 확인 대기.

**머리 박힘 — 마지막 칸에서 벽에 박히듯 (2026-11-22)**

- 요청: "사슬 머리가 벽에 박히는 것처럼, 머리 프리팹만 조금 더 앞으로(코어는 그대로)".
- 한 것: 머리가 마지막 칸에 닿으면 보이는 머리가 진행 방향으로 `impaleDepth`만큼 더 파고든다. 닿은 뒤 `impaleSeconds` 동안 빠르게 박히고(처음이 가장 빠름), 뻗은 채 멈춘 동안 박혀 있다가, 회수를 시작하며 `impaleReleaseSeconds` 동안 빠져나온다(버티다 확 뽑힘). 그 뒤 회수·스냅 튕김은 전과 같다.
- Core·접촉과의 관계: 옮기는 것은 머리 좌표(`Head`)의 보이는 자리뿐이다. `FieldLavaChainMotion.HeadDistance`·접촉 거리·머리 칸은 그대로다(`Pose`의 새 선택 인자 `thrust`). 몸통은 머리 좌표에 붙어 있어 그만큼 따라 늘어나 머리와 떨어지지 않는다. 접촉 조각(대상에 닿는 조각)에는 걸지 않고 마지막 정산 조각에만 건다. 몸통이 없는 제자리 정산에는 없다.
- 값(SO 새 묶음 "머리 박힘", 기본 에셋에도 넣음): `impaleDepth` 0.5(월드 단위, 0 = 끔)·`impaleSeconds` 0.06·`impaleReleaseSeconds` 0.15. 박힘·빠짐 곡선 모양(세제곱 감속·제곱 가속)은 코드 식이다 — 시간 두 칸으로 느낌이 충분히 바뀌어 칸으로 열지 않았다(`CombatLavaChainMovePiece.Impale` 주석).
- 바꾼 파일: `FieldLavaChainMotion.cs`·`CombatLavaChainMovePiece.cs`·`LavaChainRetractFeel.cs`·`LavaChainVisualDataSO.cs`·`LavaChainVisual_Default.asset`. 새 파일 없음.
- 남는 것: 마지막 칸 앞에 실제 벽이 없어도(맵 끝·유닛 앞 등) 똑같이 더 나아간다 — View는 막은 것이 무엇인지 보지 않는다. 박힌 자리의 파편·먼지 이펙트는 없다.

컴파일 미확인, Unity 재생 확인 대기.
