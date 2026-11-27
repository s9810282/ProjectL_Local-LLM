# 스테이지 선택 비전투 팝업 접기·펴기 Task 계획 (2026-11-27)

- 설계: [stage-popup-minimize-design-Hojin](../specs/2026-11-27-stage-popup-minimize-design-Hojin.md) MN1~MN6, 결정 D1~D6.
- 결정(2026-11-27 호진 "권장안대로"): Q-MN1~Q-MN4 모두 A. 추가 지시: Codex를 쓸 수 없어 프리팹 버튼 배치도 Claude가 한다(설계 MN6 "Codex 몫"을 바꿈).
- 상시 규칙: 새 시험 없음, MSBuild 없음, 보고에 "컴파일 미확인", 커밋·push는 호진.

## 1. MN-0 확인 결과

| 번호 | 사실 | 계획 반영 |
|---|---|---|
| F1 | 두루마리 밖 전체 화면 투명 Raycast 그래픽이 있다: `StageOfferUI.prefab` 루트 Image(`2877232970449076393`, 알파 0), `TrainingUI.prefab` `Layout` Image(`9046837353911918647`, 알파 0). 두루마리가 숨어도 켜져 있어 접힌 동안 맵 입력(`ScreenUIPointerBlocker`)을 막는다. | 위젯이 접힌 동안 이 그래픽의 `raycastTarget`만 끄고 펼 때·초기화 때 되돌린다(TP-3). |
| F2 | 상점·훈련의 유닛 상세창(`NonCombatUnitInfoUI`)은 UISystem 자식이 아니라 별도 Parallel 화면이다. 자기 Canvas(정렬 80)에 전체 화면 어두운 Raycast 배경이 있고 입력 Layer를 독점(`OverrideLayer`)한다. 열린 동안에는 접기 버튼을 누를 수 없다. | Q-MN1 A는 "접을 때 그 팝업의 UISystem 자식 UI를 닫음"(`CloseChildUI`)으로 둔다. 상세창은 모달이라 겹치지 않는다(TP-4). |
| F3 | 맵 선택 입력 Layer 목록은 `StageSelectionInputFactory`가 입력 서비스에 등록한다(`Selection`·`Popup`). | 새 Layer `PopupMinimized`도 이 목록에 넣는다. |
| F4 | 상점·회복 화면 컴포넌트(`StageOfferUI`)는 StageSelect 두 씬에 직접 놓여 있고, 그 아래에 `StageOfferUI.prefab` 인스턴스(레이아웃 `StageOfferLayoutView`·두루마리)가 있다. 훈련은 `TrainingUI.prefab` 인스턴스(화면 컴포넌트가 프리팹 안). | 위젯과 참조는 두 프리팹 안에만 둔다(상점·회복은 레이아웃의 새 칸, 훈련은 `TrainingUI`의 새 칸). 씬은 고치지 않는다. 씬 인스턴스의 오버라이드는 Rect 값뿐이라 새 오브젝트와 겹치지 않는다. |
| F5 | 설정 창은 입력 Layer를 덮어쓴다(`OverrideLayer`). 그동안 `CurrentLayer`는 설정 Layer라 팝업 입력 세션이 자기 Layer를 소유하지 않은 것으로 본다. | Layer 바꾸기 입구는 소유할 때만 바꾼다. 설정 창이 열린 동안의 접기·펴기 요청은 무시된다(설정 창이 화면을 덮어 누를 수도 없음). 덮어쓰기가 풀리면 입력 서비스가 접힘 Layer로 돌아온다. |
| F6 | 같은 레이아웃이 보이는 동안 다시 그리기는 두루마리를 다시 열지 않는다(`SetVisible`은 꺼졌다 켜질 때만 `PlayOpen`). | 그래도 접힌 동안 두루마리가 다른 길로 열리면 수명 Tick이 "펴짐"으로 맞춘다(Layer·버튼 상태가 어긋나지 않게, TP-6). |
| F7 | 아이콘: 뒤로가기 `Sprites/DeckEdit/InfoPanel/1109/4.png` 조각 `4_0`(187×174, 왼쪽 화살표 + 테두리). 버튼 배경: `Sprites/DeckEdit/13.png` 조각 `13_0`(378×114, 덱 편집 버튼 바탕). | 접기 = 아이콘 z +90°(왼쪽 → 아래), 펴기 = z −90°(왼쪽 → 위). |
| F8 | 작성자: 바꿀 C#은 대부분 호진 줄. `StagePopupViewLifetime`에 민형님(JMH) 줄, `StageOfferScreenUI`·`StageOfferUI`·`StageOfferLayoutView`에 민형님·현강님 줄이 일부 있다. 두 프리팹 최근 이력은 호진·재령님. | 구현 뒤 실제로 바뀐 다른 사람 줄만 공유 메모로 정리한다(MN-d). |

## 2. 계획에서 정한 것 (TP)

- TP-1 접기 조건: 열려 있고, 닫는 중이 아니고, 두루마리가 다 펴졌을 때(`IsFullyOpen`). 결과 대기 중에도 접을 수 있다 — 접힌 채 구매 결과가 오면 내용만 다시 그리고(두루마리는 그대로 숨음), 완료 결과로 닫히면 펴지 않고 바로 닫는다(TP-6). 맵 둘러보기는 결과가 올 때까지 잠깐 멈춘다(TP-7).
- TP-2 펴기 조건: 접힌 상태이고 두루마리가 다 숨었을 때(펴기 버튼이 보일 때와 같음). Layer를 먼저 `Popup`으로 되돌리고 성공하면 `PlayOpen`.
- TP-3 위젯 `ScrollPopupMinimizeControl`: 접기 버튼(두루마리 `ContentRoot` 아래 필수), 펴기 버튼(두루마리 밖 필수), 화면 가림 그래픽 목록(선택, 비우면 없음). 입력은 `UIInputBinding` 슬롯 0·1. 표시 갱신은 상태가 바뀔 때만(매 프레임 쓰기 없음).
- TP-4 접을 때 `IUISystemService.CloseChildUI(팝업 화면 ID)`로 그 팝업의 UISystem 자식 UI를 닫는다(Q-MN1 A). 지금 세 화면에는 등록된 자식이 없어 실제 동작은 없다.
- TP-5 입력 Layer `StageSelectionInputLayers.PopupMinimized` = 이름 `StageMapPopupMinimized`, 공용 맵 + 맵 선택 맵. `PopupInputSession.ChangeLayer(token, layer)`가 수명을 쥔 채 허용 Layer만 바꾼다(소유자·소유 Layer 확인, 실패면 false). 닫을 때 복귀는 그대로 `Selection`.
- TP-6 수명 Tick 맞추기: 접힌 채 팝업이 닫히거나(외부 Hide·폐기·오류) 두루마리가 다른 길로 열리면 접힘을 지운다. 접기 말림이 끝나면(두루마리 `Closed`) 펴기 버튼을 보인다. 말림 중 알림을 놓쳐도(부모 꺼짐 등) Tick이 "다 숨음"을 보고 같은 처리를 한다.
- TP-7 맵 판정 `StageMapViewScope.CanBrowseMap()` = `IsMapIdle()` 또는 (팝업 하나가 접혀 있고 접히지 않은 열린 팝업·결과 대기가 없고 + 맵 문맥 안정 + 맵 상호작용 가능 + Layer = `PopupMinimized`). 맵 입력의 `canInteractWithMap`·호버 Tick·호버 지우기가 쓴다. 노드 진입(`CanEnterNode`)·덱·증강·개발 도구·비전투 복원은 그대로 `IsMapIdle()`.
- TP-8 `IStageMapViewPopup.IsMinimized`를 더한다(팝업 여섯 모두 수명 부품의 값을 그대로 냄). 목록 판정 `StageMapViewPopups.IsOnlyMinimizedOpen`.
- TP-9 화면 계약: 새 인터페이스 `IMinimizableScrollPopup.MinimizeControl`(Common/ScrollPanel). `StageOfferScreenUI`는 레이아웃의 칸을 내고, `StageOfferUI`만 필수(`RequiresMinimizeControl`), 증강(`TraitGrowthUI`)·스킬 강화는 비움. `TrainingUI`는 필수 칸. 덱 편집은 구현하지 않음(접기 없음).
- TP-10 화면이 숨을 때(`OnUIHidden`·`Hide`·레이아웃 끔) 위젯 상태를 처음으로 되돌린다(가림 그래픽 Raycast 복원·펴기 버튼 숨김). 수명 부품도 같은 순간 접힘을 지운다(TP-6).
- TP-11 프리팹 배치: 접기 버튼은 종이 오른쪽 위(상점·회복 `ScrollContentFrame` 기준 (1030, 590), 훈련 상단 기준 (1030, −60), 90×90), 펴기 버튼은 화면 아래 가운데에서 110 올림(배경 260×78 + 아이콘 70×65). 펴기 버튼 오브젝트는 꺼 둔 채 저장한다.

## 3. Phase

| Phase | 내용 | 파일 |
|---|---|---|
| MN-a | Layer·입력 세션·Scope 입구·수명 부품 접힘 상태 | `StageSelectionInputLayers`, `StageSelectionInputFactory`, `PopupInputSession`, `PopupViewScope`, `StagePopupViewLifetime` |
| MN-b | 맵 둘러보기 판정 | `IStageMapViewPopup` + 컨트롤러 여섯, `StageMapViewPopups`, `StageMapViewScope`, `StageMapViewInput` |
| MN-c | 위젯·화면 연결·프리팹 | 새 `ScrollPopupMinimizeControl`·`IMinimizableScrollPopup`·`IScrollPopupMinimizeReceiver`, `StageOfferLayoutBase`·`StageOfferLayoutView`·`StageOfferScreenUI`·`StageOfferUI`·`TrainingUI`·`StageOfferPopupViewScreen`, 두 프리팹 |
| MN-d | 검토 에이전트(Codex 대신)·문서·공유 메모 | 이 문서 §4, 설계 구현 메모, 공유 메모 |

## 4. 실행 기록

(구현 뒤 적음)

## 5. Unity 확인

설계 §7의 1~7과 같다. 추가:

8. 접은 채 맵 빈 곳을 끌고 휠을 돌려도 펴기 버튼 위에서는 맵이 움직이지 않는다(버튼이 가림).
9. 떠나기를 누르고 바로 접으면 결과가 온 순간 펴기 버튼이 사라지고 선택 화면으로 돌아온다.
10. 접힌 동안 개발 단축키(다음 챕터·보스 이동)는 동작하지 않는다.
