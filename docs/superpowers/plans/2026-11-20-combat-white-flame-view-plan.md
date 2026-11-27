# 전투 백염(하얀 불꽃) View 대응 Task 계획

- 날짜: 2026-11-20
- 설계: [white-flame-view-design](../specs/2026-11-20-combat-white-flame-view-design.md)(WF1~WF10, 결정 Q-WF1~Q-WF7 A + WF10 불꽃 모습 창구 — 2026-11-20 사용자 "권장안대로 하되, 불꽃의 모습은 Effect일 수도 있음 창구 열어놔줘")
- 상태: **WF-a~WF-d 코드·에셋·문서 완료 + 묶음 끝 검토 반영(2026-11-20 사용자 "섞인 채 지금" → "WF-d 까지 다 진행해" — SW 커밋 전 변경 위에서, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 Ua~Ud 대기, §4.1~§4.5).** TP-1~TP-20 그대로(2026-11-20 사용자 "TP 그대로"). 착수 조건 확인(같은 날): LE 묶음은 사용자 커밋 `841604483`으로 풀림. **1장 보스 SW 코드가 작업 트리에 커밋 전으로 있음**(층 `SoundWaveWarning = 1 << 28`·`Stage1RoarWarning = 1 << 29`, 형식 표·처리기 표·동시 묶음·필드 창구·필드 색·Factory 등 같은 파일) → SW 커밋 뒤 WF-a. 번호는 SW 끝 다음으로 정해짐(층 `1 << 30` — 꼬리 보스 계획 TP-2도 이 값을 전제).
- 진행 규칙(CLAUDE.md): Phase마다 멈추고 보고. 새 시험 없음, 전투 View라 MSBuild 없음 — 보고에 "컴파일 미확인". 검토 에이전트는 묶음 끝(WF-d)에 한 번.

## 0. 착수 조건

- **용암 분출 LE 묶음이 커밋 전이고 같은 파일을 고쳐 둠:** `CombatUnitStatusFactory`·`CombatStatusDescriptionFormatter`, `CombatSceneDisplayFactory`·`CombatTraitPreviewFactory`, `CombatDisplayTables`, `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory`·`ViewGroup.asset`, `FieldHighlightLayers`·`FieldHighlightPalette`·`FieldSortingOrders`·`FieldColorsData`(+ `StageFieldView_Default.asset`), `CombatPresentationCueRules`, `CombatFieldDisplay`·`CombatFieldEventPorts`·`CombatEntryDeferredDisplay`, `CombatEventTypeTable`·`CombatEventHandlerTable`·`CombatSceneEventPresenter`·`CombatConcurrentGroups`, `CombatEventSounds`, `UnitStatusVisualDataTable.asset`. **LE 묶음을 먼저 커밋한 뒤 WF-a(TP-1).**
- **1장 보스 SW(계획 작성·착수 전)와 번호가 겹침:** 층 비트·색 번호·큐 칸 번호·처리기 칸·층 표 자리. 먼저 착수한 쪽이 커밋한 뒤 다른 쪽이 끝 번호 다음을 씀(TP-5).
- 확인용 데이터: 사용자가 `DataBaseSO/InGameGroup/Stage/Combat/Test.asset`의 `whiteFlame.enabled`를 켜고, 시작 칸 하나를 아군 배치 구역 안에 둠(커밋하지 않음, 설계 Q-WF7 A).
- 아트: 흰 불꽃 = 민형님 `Script/Render/Effect/EventEffect/WhiteFlame/WhiteFlame.prefab`(Render 이펙트 표 미등록이라 프리팹 길로 씀). 검은 불꽃 = 임시 변형(TP-16). 획득·화상 큐는 Render 이펙트 표의 기존 종류를 임시로 쓰거나 비움.

## 1. 계획에서 정한 것 (TP, 사용자 확인 대상)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-1 | LE 묶음 커밋 뒤 착수 | §0 |
| TP-2 | 이름: 값 표 `WhiteFlameVisual`, 표시 `Display/Map/FieldWhiteFlamePresenter`, 몸 부품 `Display/Map/FieldWhiteFlameBody`, 창구 `ICombatWhiteFlameField`, 처리기 `Playback/Handlers/CombatWhiteFlameEventHandler`, 처리기 칸 `WhiteFlame`, 이동 조각 `Presentation/Pieces/CombatWhiteFlameMovePiece`, 호버 사실 `Input/Assist/CombatWhiteFlameHoverFact` | Core 이름(`WhiteFlame`)을 따름. 다른 기믹과 같은 폴더 자리 |
| TP-3 | 모습 값(WF10): 입력 `WhiteFlameLookInput`(직렬화 — `GameObject prefab`, `EffectType effect`, `Vector3 positionOffset`, `Vector3 rotationOffset`) → 불변 `WhiteFlameLook`(`Prefab` 또는 `Effect`, `PositionOffset`, `RotationOffset`). 정확히 하나만 차야 하고 아니면 Data 생성자가 예외. 이펙트는 `CombatPresentationEffectRules.IsPlayable`로 검사. 같은 파일(`WhiteFlameVisualDataSO.cs`)에 둠 | 값 검사 한 곳. 흰·검이 같은 값 형식 |
| TP-4 | 몸 부품 `FieldWhiteFlameBody`: `Create(look, pose)`·`MoveTo(position)`·`IsLive`·`Recall()`. 프리팹 길 = 전용 루트 아래 `Instantiate`·`transform.position`·`Destroy`, 이펙트 길 = `CombatEffectWindow.Play(type, pose, CombatEffectPlacement.Stay.AsHeld())` 손잡이·`MoveTo`·`Recall`. 자리 = `CombatCuePoints.Apply(CombatCuePoints.CellPose(mapper, cell), offset, rotation)`(하붑 구름과 같은 식) | Presenter·처리기는 길을 모름(설계 WF10) |
| TP-5 | 강조 층 `WhiteFlamePath` = 끝 비트 다음(SW가 먼저 착수해 **`1 << 30`**으로 정해짐, 꼬리 보스는 `ulong`으로 넓혀 32번부터), 채움·평소에도 그림·`joinsWhenOverlapped: true`, 층 표 자리 = 마지막 기믹 경고 다음. 채우기 종류 수가 `FieldSortingOrders.OutlineBase`(24) 안인지 WF-b에서 다시 셈(넘으면 멈추고 보고) | 다른 기믹 경고와 같은 규칙. 남는 비트는 설계 §3.2 |
| TP-6 | 색 `FieldHighlightColor.WhiteFlamePath` = 끝 값 다음, 필드 색 칸 `whiteFlamePathColor`(연보라 반투명 (0.75, 0.6, 1, 0.45)), 기본 에셋 한 줄 | 색 원본은 필드 색 묶음 |
| TP-7 | 방향 화살표 = 토네이도와 같은 메시 화살촉 `FieldArrowhead`. 꼭지 = 도착 칸 가운데, 방향 = `Heading`. 재질·길이·너비·높이는 표 칸, 색은 표 칸 둘 `whiteArrowColor`·`blackArrowColor`(그 불꽃의 지금 색으로 고름). Presenter 생성 인자에 메시·색 서비스(토네이도 생성 줄과 같은 꼴) | 색을 바꿀 수 있는 화살표 부품이 이미 있음. 프리팹 화살표는 색을 못 바꿈 |
| TP-8 | 78 `EndOccupancy`: 처리기 `ApplyFacts`가 사건 순간 ① 화살표·경로 끔 ② 획득된 불꽃(`Expected` 흰 → `Final` 검) 몸을 검게 ③ 획득 큐(대상 몸) ④ 곁들임 실행(`CombatComposition.ForAccent()`) 하나에 이동 조각 + 쓸기 접촉 큐(시작 기준 `CombatPieceStart.AtStart(접촉 시각)`)를 넣어 시작. 사건은 바로 완료(`TryBegin…`은 false) | 설계 WF4. 유닛 채널을 빌리지 않는 실행이라 곁들임이 맞음 |
| TP-9 | 이동 조각은 시작에 창구 `BeginMove(expected, final, mapper)`, 진행에 `TickMove(progress)`, 끝에 `EndMove()` — 끝에서 쿨다운이 끝난 불꽃(`Expected` 검 → `Final` 흰)을 희게. 결과 끝 `Render`·취소 `Clear`가 진행 중 이동을 버림(그 뒤 `TickMove`·`EndMove`는 아무것도 안 함) | 결과 끝이 먼저 오면 몸이 되돌아가 튀는 것을 막음(하붑 이동은 이 규칙이 없음 — 다른 점) |
| TP-10 | 접촉 시각 = 이동 시간 × (가운데 0.5, 도착 1.0). 쓸기 접촉 칸이 그 불꽃(같은 ID)의 `Final.Cell`이면 도착, 아니면 가운데. 제자리 불꽃은 쓸기 접촉이 없음(Core) | Core 경로 식 `WhiteFlameMember.Path`는 internal(Contracts 어셈블리는 Application에만 열림)이라 못 부름. 2칸 규칙을 베끼지 않고 Core 사실(도착 칸)만으로 가름 |
| TP-11 | 대상별 기다림: 쓸기 접촉 대상마다(첫 접촉 시각 > 0) `CombatComposition.ForUnit(대상, false, General)`에 기다림 조각 하나, `_pieces.TryBegin(composition, null, version)`. 완료 콜백 없는 유닛 실행이 되는지 WF-c에서 확인(안 되면 멈추고 보고) | 분출 LE10 꼴. 같은 대상의 뒤 상태 사건이 그만큼 밀림 |
| TP-12 | 동시 묶음 규칙 `AttachWhiteFlameRecipients`는 `AttachLavaEruptionTargets` 바로 뒤. 78 `EndOccupancy`마다 새 번호 하나, 그 바로 뒤부터 **이어진** `CombatTraitStateEvent` 중 근원 없고 주체가 그 사건 `Contacts` 대상인 것을 묶음에 넣고, 다른 사건을 만나면 멈춤 | Core가 획득·화상 상태 사건을 78 바로 뒤에 이어서 냄. 뒤의 정리 단계 상태 사건(만료 등)이 끼지 않게 낙석처럼 멈춤(분출 규칙은 건너뜀 — 다른 점) |
| TP-13 | 78 `Warning`: 창구 `ShowHeadings(Final, mapper)`로 화살표·경로를 새 방향에 맞추고 바로 완료 | 설계 WF4 |
| TP-14 | 상태 설명 갈래 줄 둘: 상태 줄 `WhiteFlameStatus value => value.HasStartedOwnTurn ? "백염 보호" : "백염 보호(다음 자기 턴부터 셈)"`, 출처 줄 `StageGimmick` + `WhiteFlame` → 백염 표 표시 이름. 생성 인자 `WhiteFlameVisualData` 하나(`CombatUnitStatusFactory`) | 수명 줄 `NextOwnTurnWindow`는 LE-a가 이미 넣음 |
| TP-15 | 상태 외형 `UnitStatusVisual_WhiteFlame.asset`: 구분 버프, 아이콘 임시 = 방어력 증가 아이콘, 이름 "백염"(초안), 설명 틀 "적이 직접 노릴 수 없고 사거리가 짧아집니다. ({0}턴)"(초안 — Core 수치 없음) | 설계 WF1 |
| TP-16 | 임시 검은 불꽃: `Prefabs/Default/Environment/WhiteFlame/WhiteFlame_Black.prefab`(`WhiteFlame.prefab` 변형, 렌더러 셋의 재질만 바꿈) + 재질 사본 셋 `WhiteFlame_Black_Inner/Flame/Ember.mat`(같은 셰이더 `ProjectL/VFX/WavyFlame`, 색 `_CoreColor`·`_MidColor`·`_OuterColor`만 어둡게 — 예: 중심 (0.3, 0.25, 0.35), 중간 (0.12, 0.05, 0.2), 바깥 (0.03, 0, 0.06)). Render 원본 무변경. 셰이더가 `Blend One OneMinusSrcAlpha`라 어두운 색도 보임 | 설계 Q-WF2 A |
| TP-17 | 호버: 불꽃 칸(지금 `Cell`)에 설명 틀 둘(흰·검, 표 칸). 토큰 `{쿨다운}`(검일 때 `RemainingCooldown`), `{다음 이동}`("다음 진영 끝에 2칸 이동" / "이동 없음" — 방향 글자는 카메라 회전 때문에 쓰지 않음). 호버 사실은 Buffer 기믹 상태에서 칸으로 찾음. 묘사 Factory `CombatEnvironmentDescriptionFactory`에 틀 두 줄 | 메테오 호버와 같은 자리. 수치는 Core 상태만 |
| TP-18 | 소리: 표 칸 프리셋 둘(획득·화상, 기본 -1 = 소리 없음), 소리 표 함수 `WhiteFlamePickup`·`WhiteFlameBurn`. 임시 슬롯은 착수 때 사운드 작업자 안내 표에서 고르고 새 슬롯 요청 한 줄 | 분출 LE7과 같은 꼴 |
| TP-19 | 진입: `CombatEntryDeferredDisplay`가 시작에 `Clear`, 보드 공개 뒤 `Render(gimmicks, mapper)`(다른 기믹과 같은 자리) | 판이 올라온 뒤 보임 |
| TP-20 | 큐 칸 셋: `CombatCueEvent.WhiteFlamePickup`(자리 SubjectBody)·`WhiteFlameBurn`(EventCell)·`WhiteFlameTurn`(색 바뀜, EventCell) — 번호는 끝 값 다음, Start만 | 분출 TP-8과 같은 꼴 |

## 2. Phase

### WF-a 상태 HUD·값 (켜도 멈추지 않음, 화면에는 백염 아이콘만)

| Task | 내용 | 파일 |
|---|---|---|
| Ta.1 | 표시 변환 한 줄 `CombatEffectFormatter<WhiteFlameEffectSnapshot>(StatusEffectKey.WhiteFlame, s => s.Status.RemainingOwnTurnEnds)` | `Factory/Runtime/InGame/View/CombatUnitStatusFactory.cs`(민형님 연결 줄) |
| Ta.2 | 설명 갈래 줄 둘(TP-14), 생성 인자 `WhiteFlameVisualData` | `Display/Unit/CombatStatusDescriptionFormatter.cs`, `CombatUnitStatusFactory` |
| Ta.3 | 상태 외형 에셋(TP-15, + `.meta`) + 표 등록 | `DataBaseSO/ViewGroup/UnitStatusVisual/` |
| Ta.4 | `WhiteFlameVisualData`(불변 값·검사)·`…DataSO`·`…DataTableSO`·모습 값(TP-3)·조회 `WhiteFlameVisualTable`·`IWhiteFlameVisualTableQuery` | 새 `DataBaseSystem/Data/View/Table/WhiteFlame/`(+ `.meta`), `DataBaseSystem/Queries/ViewDataBase/ViewTable/` |
| Ta.5 | 칸: 흰·검 모습(TP-3), 화살표 재질·길이·너비·높이·색 둘(TP-7), 이동 시간, 획득·화상·색 바뀜 큐, 소리 프리셋 둘(TP-18), 표시 이름, 설명 틀 둘(TP-17) | 위 |
| Ta.6 | 큐 칸 셋과 큐 규칙 줄(TP-20) | `CombatPresentationCueRules.cs` |
| Ta.7 | 연결 줄: `ViewTableKey.WhiteFlameVisual`, `ViewDataBase` 조회 속성, `ViewDataBaseFactory` 한 줄, `CombatDisplayTables.WhiteFlame`(없으면 예외), 표시 생성 줄 둘이 설명 갈래에 넘김 | 민형님 연결 줄 |
| Ta.8 | 임시 검은 불꽃 프리팹·재질 셋(TP-16, + `.meta`) | `Prefabs/Default/Environment/WhiteFlame/` |
| Ta.9 | 에셋: `DataBaseSO/ViewGroup/WhiteFlameVisual/WhiteFlameVisualDataTable.asset`·`Item/WhiteFlameVisual_Default.asset`(+ `.meta`, 흰 = `WhiteFlame.prefab`, 검 = Ta.8), `ViewGroup.asset` 한 줄 | 코드와 한 커밋 |

Ua: 컴파일, 부트 DB 생성, Combat 진입 화면 그대로. 백염을 켜고 유닛이 불꽃을 얻어도 HUD가 멈추지 않고 백염 아이콘이 나옴. 아이콘 호버(처음엔 "다음 자기 턴부터 셈", 출처 = 백염 표시 이름, 남은 횟수)와 백염 화상 아이콘 호버(출처 = 백염)도 멈추지 않음. 불꽃·이동은 아직 보이지 않음. 모습 칸 검사: 흰 모습의 프리팹과 이펙트를 둘 다 채우거나 둘 다 비우면 부트 DB 생성이 멈춤(확인 뒤 되돌림).

### WF-b 표시 (결과 끝에 불꽃·방향이 나타남)

| Task | 내용 | 파일 |
|---|---|---|
| Tb.1 | 강조 층(TP-5)·색 값(TP-6)·팔레트 한 줄·층 표 한 줄·채우기 종류 수 다시 셈 | `FieldHighlightLayers`·`FieldHighlightPalette`·`FieldColorsData`·`StageFieldView_Default.asset` |
| Tb.2 | 몸 부품 `FieldWhiteFlameBody`(+ `.meta`, TP-4) | 새 파일 |
| Tb.3 | `FieldWhiteFlamePresenter`(+ `.meta`): 불꽃마다 몸·화살촉, `Render(gimmicks, mapper)`(살아 있지 않은 몸은 새로), `ShowHeadings`·`SetLook`·`BeginMove`·`TickMove`·`EndMove`·`Clear`·`Release`, 경로 층 칸 = 방향 있는 불꽃의 가운데·도착 칸 | 새 파일 |
| Tb.4 | 좁은 계약 `ICombatWhiteFlameField`(+ `.meta`), 필드 창구 칸 하나 | `CombatFieldEventPorts` |
| Tb.5 | 표시 생성(이펙트 창구·메시·색 서비스 넘김)·결과 끝 `Render`·정리 목록·진입 보류(TP-19) | `CombatSceneDisplayFactory`·`CombatTraitPreviewFactory`(민형님 생성 줄), `CombatFieldDisplay`, `CombatEntryDeferredDisplay` |

Ub: 전투 진입(판이 올라온 뒤) 흰 불꽃이 시작 칸에 보이고, 첫 방향의 화살촉·경로 두 칸이 보임. 진영 끝 결과 끝에 불꽃이 새 자리·색(획득되면 검게)·새 방향으로 바뀜(아직 사건 순간 연출 없음). 모습 칸을 이펙트 길로 바꿔도(확인용 — 기존 이펙트 종류 하나) 같은 자리에 보이고 결과 끝에 옮겨짐. 재생 취소 뒤에도 불꽃이 남음.

### WF-c 재생 (사건 순간 획득·이동·접촉)

| Task | 내용 | 파일 |
|---|---|---|
| Tc.1 | 형식 표 한 줄 `Row<CombatWhiteFlameEvent>`(처리기 칸 `WhiteFlame`, 주체 없음) | `CombatEventTypeTable`·`CombatEventHandlerTable` |
| Tc.2 | 이동 조각 `CombatWhiteFlameMovePiece`(+ `.meta`, TP-9) | 새 파일 |
| Tc.3 | 처리기 `CombatWhiteFlameEventHandler`(+ `.meta`): `EndOccupancy`(TP-8·TP-10·TP-11) / `Warning`(TP-13) | 새 파일, `CombatSceneEventPresenter` 생성 줄 |
| Tc.4 | 동시 묶음 규칙 `AttachWhiteFlameRecipients`(TP-12) | `CombatConcurrentGroups` |
| Tc.5 | 소리 함수 둘(TP-18) | `CombatEventSounds` |

Uc: 진영 끝 순간 화살표가 꺼지고, 흰 불꽃 칸의 유닛에게 획득 큐 → 불꽃이 검게 → 2칸 미끄러짐. 쓸린 유닛은 불꽃이 그 칸에 닿는 순간 화상 큐·화상 아이콘(가운데 칸이 도착 칸보다 먼저), 획득 유닛의 백염 아이콘은 바로. 여러 대상이 서로 기다리지 않음. 3번째 끝에 이동 뒤 흰색. 이어서 `Warning`에 새 화살표. 막힌 이동은 제자리. 검은 불꽃 칸으로 걸어 들어가면 걸음 뒤 화상 아이콘(지금 길). 보호된 유닛 칸이 적 공격 범위에서 빠지고, 만료 뒤 돌아옴(Core 답 그대로).

### WF-d 호버·문서·검토

| Task | 내용 | 파일 |
|---|---|---|
| Td.1 | 호버 사실·토큰·틀 두 줄(TP-17) | `CombatWhiteFlameHoverFact`(+ `.meta`), `CombatEnvironmentDescriptions`·`CombatEnvironmentTokenBindings`, `CombatEnvironmentDescriptionFactory` |
| Td.2 | 폴더 배치 안내(새 파일 자리·"모습 = 프리팹 또는 이펙트" 규칙 한 줄), 설계 구현 메모 | `viewDocs/combat-view-folder-guide.md`, 설계 |
| Td.3 | 공유(미전달): 민형님 Factory 공유 새 절(연결 줄 + 검은 불꽃 정식 아트 + 이펙트 등록 시 표 값만 바꾸면 됨), 호진님 View DB 표 메모, 사운드 작업자 안내 새 슬롯 줄 | `handoffs/` |
| Td.4 | 묶음 끝 검토(새 에이전트 하나, 7기준) | 계획 §4에 기록 |

Ud: 불꽃 칸 호버에 흰/검 설명·쿨다운·다음 이동, 다른 기믹 호버와 겹쳐도 멈추지 않음.

## 3. 커밋 묶음

- WF-a: 표 코드·에셋·`ViewGroup.asset` 한 줄·상태 외형·임시 검은 프리팹·재질(+ `.meta`) 한 커밋(코드만이면 DB 생성 실패, 에셋만이면 형식 없음).
- WF-b~WF-d: 새 `.cs`(+ `.meta`)와 바꾼 파일. 필드 색 코드와 `StageFieldView_Default.asset`은 한 커밋.
- `Test.asset` 확인용 변경은 넣지 않음.

## 4. 실행 기록

### 4.1 WF-a 코드·에셋 완료 (2026-11-20 사용자 "섞인 채 지금", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Ua 대기)

SW(1장 보스) 커밋 전 변경 위에서 함께 고쳤다(사용자 결정). 같은 파일에 SW 줄이 섞인 곳: `CombatPresentationCueRules`(SW `Stage1Boss = 22` 뒤에 붙임)·`ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory`·`CombatDisplayTables`(모두 SW `Stage1BossVisual` 줄 바로 뒤)·`ViewGroup.asset`(SW 표 줄 뒤 한 줄). 커밋 때 SW 줄과 hunk를 나눠야 한다.

- **Ta.1·Ta.2 상태 HUD:** `CombatUnitStatusFactory`에 표시 변환 한 줄(`WhiteFlameEffectSnapshot` → 남은 자기 턴 끝)·생성 인자 `WhiteFlameVisualData`, `CombatStatusDescriptionFormatter`에 상태 줄(`HasStartedOwnTurn`으로 "백염 보호" / "백염 보호(다음 자기 턴부터 셈)")·출처 줄(`StageGimmick` 80 → 백염 표시 이름)·생성 인자.
- **Ta.3 상태 외형:** `DataBaseSO/ViewGroup/UnitStatusVisual/Item/UnitStatusVisual_WhiteFlame.asset`(+ `.meta`, 키 22, 이름 "백염", 설명 틀 "적이 직접 노릴 수 없고 사거리가 짧아집니다. (자기 턴 종료 {0}번)"), 표 한 줄.
- **Ta.4·Ta.5 값 표:** 새 `DataBaseSystem/Data/View/Table/WhiteFlame/WhiteFlameVisualDataTableSO.cs`·`Item/WhiteFlameVisualDataSO.cs`(모습 입력 `WhiteFlameLookInput`·값 `WhiteFlameLook`·`WhiteFlameVisualData`·SO), `Queries/ViewDataBase/ViewTable/WhiteFlameVisualTable.cs`(+ `IWhiteFlameVisualTableQuery`), `.meta`·폴더 `.meta` 직접 만듦(에셋이 스크립트 GUID를 참조하므로). 모습 규칙(프리팹·이펙트 정확히 하나, 이펙트는 낼 수 있는 종류, 보정 유한)은 `WhiteFlameLook` 생성자 한 곳.
- **Ta.6 큐 칸:** `WhiteFlamePickup = 23`(SubjectBody)·`WhiteFlameBurn = 24`·`WhiteFlameTurn = 25`(EventCell), 모두 Start만.
- **Ta.7 연결 줄:** `ViewTableKey.WhiteFlameVisual`, `IViewQuery`·`ViewDataBase` 조회 속성, `ViewDataBaseFactory` 한 줄, `CombatDisplayTables.WhiteFlame`(없으면 예외)·상태 줄 표 생성 인자.
- **Ta.8 임시 검은 불꽃:** `Prefabs/Default/Environment/WhiteFlame/WhiteFlame_Black.prefab` + 재질 셋 `WhiteFlame_Black_Inner/Flame/Ember.mat`(+ `.meta`·폴더 `.meta`). 셰이더·값은 원본 그대로, `_CoreColor`·`_MidColor`·`_OuterColor`만 어둡게. Render 원본 무변경.
- **Ta.9 표 에셋:** `DataBaseSO/ViewGroup/WhiteFlameVisual/WhiteFlameVisualDataTable.asset`·`Item/WhiteFlameVisual_Default.asset`(+ `.meta`·폴더 `.meta`), `ViewGroup.asset` 한 줄. 흰 = `WhiteFlame.prefab`, 검 = Ta.8, 화살촉 재질 = 넉백 화살표 `Prefabs/Combat/Materials/Knockback.mat`(`_BaseColor` 있음), 큐 셋은 비움(사용자가 에셋에서 고름), 호버 설명 초안 둘(기획 확인).
- 줄 끝: `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory`를 sed로 고치며 LF 줄이 섞였던 것을 CRLF로 맞춤(작업 트리 = CRLF).

계획과 다른 점:

1. **TP-16 변형 → 사본:** 검은 불꽃은 프리팹 변형이 아니라 원본 사본(재질 GUID만 바꿈, 루트 fileID 720001 그대로). 변형은 루트 GameObject fileID를 손으로 계산해 표 에셋이 참조해야 해서, 틀리면 부트 DB 생성이 깨진다. 대신 원본을 고쳐도 검은 쪽은 따라가지 않는다(임시 에셋이라 받아들임).
2. **TP-15 아이콘:** 방어력 증가 외형은 아이콘이 비어 있어 보호막 아이콘을 임시로 씀.
3. **TP-18 소리 프리셋 칸 없음:** 표에 소리 칸을 두지 않음. 분출·메테오 실제 구현처럼 WF-c에서 소리 표 함수가 임시 슬롯을 고정으로 냄.
4. **Ta.7 Factory 생성 줄 둘 무변경:** 상태 줄 표는 `CombatDisplayTables`가 만들어서, 설명 갈래 인자는 그 한 곳에서 넘김(`CombatSceneDisplayFactory`·`CombatTraitPreviewFactory` 무변경).

정적 대조: 상태 외형이 없으면 `CombatEffectFormatters`가 진입 때 멈추므로 에셋과 표시 변환은 같은 커밋. 설명 틀 인자 1개 = 표시 변환 값 1개. `IViewQuery` 구현은 `ViewDataBase` 하나(시험 가짜 없음). `CombatDisplayTables` 생성자를 직접 부르는 곳은 `From` 하나.

Ua 확인 목록(계획 §2 WF-a 그대로): 컴파일, 부트 DB 생성, Combat 진입 화면 그대로 / `Test`에서 `whiteFlame` 켜고 유닛이 흰 불꽃 칸에서 진영 끝을 맞으면 HUD에 백염 아이콘(보호막 아이콘), 호버 = "백염 보호(다음 자기 턴부터 셈) · 백염 · 출처 #n / 자기 턴 종료 2회 남음" / 검은 불꽃 화상 아이콘 호버 출처 = "백염" / 모습 칸 검사(흰 모습에 이펙트도 채우면 부트가 "정확히 하나" 문구로 멈춤 — 확인 뒤 되돌림). 불꽃·이동은 아직 화면에 없음(사건 78은 경고 뒤 건너뜀).

### 4.2 WF-b 표시 코드·에셋 완료 (2026-11-20 사용자 "WF-d 까지 다 진행해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Ub 대기)

WF-a에 이어 같은 작업 트리(SW 커밋 전 변경 위)에서 고쳤다. Ua 결과는 받지 않은 채 이어 했다(사용자 지시).

- **Tb.1 층·색:** 강조 층 `WhiteFlamePath = 1 << 30`·색 `WhiteFlamePath = 32`·층 표 한 줄(Stage1Roar 경고 뒤, 채움·평소에도 그림·`joinsWhenOverlapped`), 팔레트 두 줄, 필드 색 `whiteFlamePathColor`(0.75, 0.6, 1, 0.45)·검사·`StageFieldView_Default.asset` 한 줄. 채우기 종류 = 구역 1 + 채우는 층 23 + 호버 1 = **25 — `FieldSortingOrders.OutlineBase`(24)의 한도에 닿음**(가장 깊은 채우기 정렬 23 < 24, 넘지는 않음). 정렬 순서 표 주석에 "다음 채우는 층은 이 값을 먼저 올림"을 적음(꼬리 보스 TB-b가 걸림 — 공유 §1).
- **Tb.2 몸 부품** 새 `Display/Map/FieldWhiteFlameBody.cs`(+ `.meta`): `Create(look, 칸 표면, 필드 회전, 루트, 창구, 이름)`·`MoveTo(칸 표면)`·`IsLive`·`Recall`. 프리팹 길 = 루트 아래 인스턴스(자리 = 표면 + 보정, 회전 = 필드 × 보정 × 프리팹 루트 회전), 이펙트 길 = `CombatEffectWindow.Play(…, Stay.AsHeld())` 손잡이, 옮길 때 받침에 보정 자리 아래 표면(`SurfaceOf`)을 넘김.
- **Tb.3 표시** 새 `Display/Map/FieldWhiteFlamePresenter.cs`(+ `.meta`): 불꽃마다 몸·`FieldArrowhead`(전용 루트 `FieldWhiteFlames` 아래), `Render`(진행 중 이동·미뤄 둔 예고를 버리고 Core 값으로 다시 맞춤, 모습이 같고 살아 있는 몸은 옮기기만)·`HideHeadings`·`ShowHeadings`·`SetLook`·`BeginMove`·`TickMove`·`EndMove`·`CellPose`·`Clear`·`Release`. 경로 칸 = 방향 있는 불꽃의 `Cell + Heading`·`Cell + 2 × Heading`(Core `Path`와 같은 2칸 — 상태 칸 `Heading`은 공개).
- **Tb.4 창구** 새 `Display/Map/ICombatWhiteFlameField.cs`(+ `.meta`), `CombatFieldEventPorts` 칸 `WhiteFlame`.
- **Tb.5 연결:** `CombatSceneDisplayFactory`(생성·`CreateFieldPorts`·진입 보류·필드 표시 인자), `CombatTraitPreviewFactory`(생성·`Own`·창구 인자), `CombatFieldDisplay`(정리·해제 목록), `CombatEntryDeferredDisplay`(시작에 `Clear`, 보드 공개 뒤 `Render`).

계획과 다른 점:

1. **예고는 이동이 끝난 뒤 켬:** Core는 같은 진영 끝 경계에서 이동(`EndOccupancy`) 바로 뒤 정리(`AfterCleanup`)·예고(`Warning`)를 내고 이동 조각은 다음 사건을 막지 않아, 그대로 켜면 불꽃보다 화살표가 먼저 도착 칸에 보인다. `ShowHeadings`가 이동 중이면 미루고 `EndMove`가 켬(규칙은 표시 한 곳).
2. **`BeginMove`는 처리기가 부름(TP-9):** 하붑과 같은 꼴. 옮길 불꽃이 있는지 보고 조립을 만들어야 해서. 조각은 진행·끝(`EndMove`)만.
3. **프리팹 몸은 칸 크기 배율을 곱하지 않음:** 이펙트 길과 같은 크기 규칙(토네이도처럼 지형 외형 배율을 쓰지 않음). 크기는 프리팹으로 맞춤(공유 §1).

### 4.3 WF-c 재생 코드 완료 (같은 날, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Uc 대기)

- **Tc.1 형식 표:** 처리기 칸 `WhiteFlame`, `Row<CombatWhiteFlameEvent>(WhiteFlame)`(주체·근원 없음 = 묶음 밖 장벽), 처리기 표 인자·갈래, `CombatSceneEventPresenter` 생성 줄.
- **Tc.2 이동 조각** 새 `Presentation/Pieces/CombatWhiteFlameMovePiece.cs`(+ `.meta`): `SmoothStep` 진행(하붑과 같은 곡선 — 대칭이라 절반에 가운데 칸), 끝·취소에 `EndMove`.
- **Tc.3 처리기** 새 `Playback/Handlers/CombatWhiteFlameEventHandler.cs`(+ `.meta`):
  - `ApplyFacts`: 진영 끝이면 `HideHeadings` → 획득 접촉마다 획득 큐(대상 몸) → 획득된 불꽃(흰 → 검)을 `SetLook`·색 바뀜 큐(이동 전 칸) → 획득 소리 한 번. 예고면 `ShowHeadings(Final)`.
  - `TryBeginAfterFacts`(진영 끝만): `BeginMove` → 곁들임 실행 하나에 이동 조각(기다림) + 쓸기 접촉 칸마다 화상 큐(시작 기준 `AtStart(접촉 시각)`) + 화상 소리 조각(첫 접촉 시각) + 흰색으로 돌아오는 불꽃의 색 바뀜 큐(이동 끝 뒤) → 대상마다 첫 접촉 시각만큼 기다리는 유닛 실행. 옮길 불꽃이 없으면 `EndMove`·색 바뀜 큐를 바로. 늘 false(사건은 바로 끝남).
  - 접촉 시각 = 이동 시간 × (접촉 칸 = 그 불꽃 `Final.Cell`이면 1, 아니면 0.5)(TP-10).
- **Tc.4 동시 묶음** `CombatConcurrentGroups.AttachWhiteFlameRecipients`(분출 규칙 바로 뒤): 진영 끝 사건마다 새 묶음, 바로 뒤 **이어진** 근원 없는 `CombatTraitStateEvent` 중 주체가 접촉 대상인 것, 다른 사건에서 멈춤(TP-12).
- **Tc.5 소리** `CombatEventSounds.WhiteFlamePickup`(임시 `Haboob`)·`WhiteFlameBurn`(임시 `MineExplosion`).

정적 확인: 완료 통지 없는 유닛 실행(TP-11)은 `CombatPieceRunPlayer.TryBegin(composition, null, version)`이 받고(`TryBeginCore`가 null 완료를 허용, 실행 끝 `_completed?.Invoke()`), 그 대상의 사건은 `ICombatSubjectActivity.IsPlayingFor`(= 그 유닛 실행 있음)로 막힘. 결과 끝 사실 그리기는 실행이 남아 있으면 기다림(`BlocksFinalFacts`)이라, 곁들임 이동이 끝난 뒤 `Render`가 온다.

계획과 다른 점:

1. **이동·기다림은 `TryBeginAfterFacts`에서:** 실행 시작에 판 번호(version)가 필요해서. 사실 시점 표시(화살표·획득·검게)는 `ApplyFacts`.
2. **다른 불꽃을 얻은 대상은 화상 기다림 없음:** 가운데 칸이 다른 불꽃 칸을 지나가면(Core `Board.Allows`는 가운데 칸 예약을 보지 않음) 그 칸의 획득 대상이 쓸릴 수 있다. 기다리면 먼저 오는 그 대상의 획득 상태 사건까지 늦어져, 그 대상은 획득·화상을 함께 바로 보인다.
3. **그 대상이 이미 다른 유닛 실행 중이면 기다림 없음:** 같은 유닛 실행 둘은 재생기가 예외로 막아서. 그 실행이 끝나면 아이콘이 나옴.
4. **소리:** 표 칸 없이 소리 표 함수 둘(WF-a 다른 점 3 그대로). 화상 소리는 사건 하나에 한 번, 첫 접촉 순간.

### 4.4 WF-d 호버·문서 완료 (같은 날, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Ud 대기)

- **Td.1 호버:** 새 `Input/Assist/CombatWhiteFlameHoverFact.cs`(+ `.meta`, 쿨다운·이동칸), 토큰 `CombatEnvironmentTokenBindings.WhiteFlame()`, 설명 `CombatEnvironmentDescriptions.WhiteFlame(member)`(흰·검 틀 = 그 불꽃의 지금 색), 묘사 Factory 틀 두 줄, `CombatEnvironmentText`의 기믹 갈래(지금 칸의 불꽃 하나)·생성 인자, `CombatSceneInputFactory` 인자.
- **Td.2:** 폴더 배치 안내(갱신 줄·표 넷·§2 "모습이 프리팹 또는 이펙트" 규칙), 설계 §6 구현 메모.
- **Td.3 공유(미전달):** [백염 공유](../handoffs/2026-11-20-combat-white-flame-view-share.md)(민형님 연결 줄·검은 불꽃 아트·이펙트로 바꾸는 법·정렬 순서 한도, 호진님 표·필드 색·SO 모드 도구, 사운드 작업자, 천명님 기대 순서), [사운드 작업자 안내](../handoffs/2026-10-28-combat-sound-guide-for-sound-worker.md) §3 두 줄·§6 한 줄. Core 전달 문서는 고치지 않음(요청 없음, 기대 순서는 공유 §4).

계획과 다른 점:

1. **TP-17 `{다음 이동}` → 숫자 토큰 `{이동칸}`:** 설명 틀 해석기(`DescriptionTemplate`)는 숫자 토큰만 받는다(`DescriptionToken<T>`의 읽기가 `decimal`). 그래서 "다음 진영 끝에 움직일 칸 수"(방향 있으면 2, 막혔으면 0)로 바꾸고, 표 에셋 초안 문구 둘과 SO 툴팁 둘을 고침. 흰 틀도 `{쿨다운}`을 쓸 수 있음(흰 불꽃 0). 초안 문구는 기획 확인.

### 4.5 묶음 끝 검토 (같은 날, 새 에이전트 하나, 7기준) → 권장 반영 (컴파일 미확인)

결과: **컴파일 오류 후보 0**(서명·using·접근 수준·에셋 GUID 모두 대조), 높음 0·중간 1·낮음 10. 7기준 SSOT 7.5·SOLID 8·FW 9·독립성 6.5·캡슐화 8.5·C#/Unity 8.5·If/Tick 8.5 = **약 8.1**. 동작 확인(층 비트·채우기 한도·대상 기다림·예고 미룸)은 문제 없음.

반영한 것(모두 이번 작업 파일, 동작 같음 — L4만 드문 경우의 동작이 바뀜):

- **M1 경로 식 사본 둘 → 하나:** 새 `Display/Map/CombatWhiteFlamePath.cs`(+ `.meta`, `StepCells`·`Middle`·`Destination`)를 경로 칸 표시와 호버 값이 함께 부름. Core `WhiteFlameMember.Path`가 공개되면 이 식을 바꿈(공유 §4). Core 전달 문서에는 요청으로 적지 않음(지금 결과가 같음).
- **L1 접촉 시각을 조각 한 곳에:** `CombatWhiteFlameMovePiece.ContactSeconds`(진행 곡선 `Progress`와 같은 파일), 처리기 상수 둘 삭제. SO 요약·툴팁의 "직선 등속"을 실제 곡선(천천히 출발·멈춤)으로 고침.
- **L2 획득 판정 = Core 획득 접촉:** 쿨다운 변화 추론을 걷고 `Contacts`의 `IsPickup`·`FlameId`·`Cell`로(한 불꽃에 대상이 여럿이어도 색 바뀜 한 번).
- **L4 이동 번호:** `BeginMove(…, out int move)`·`TickMove(move, …)`·`EndMove(move)`. 앞 이동이 남아 있으면 `BeginMove`가 그 끝으로 먼저 맞추고, 지난 이동 조각의 진행·끝은 무시.
- **L6 화살촉 단위 문구:** 길이·너비는 "칸 대비 비율"이 아니라 필드 로컬 단위(토네이도와 같음)로 고침.
- **L8 죽은 갈래:** 늘 참인 접촉 시각 검사 삭제, `IsDestination`의 닿지 않는 `return true`를 계약 예외로. `Body = null` 한 줄은 만들기 실패 때를 위한 것이라 주석만.

그대로 둔 것:

- **L3** 화상이 새로 걸리지 않는 대상(같은 출처·수명)도 기다림을 엶 — 처리기는 결과의 뒤 사건을 모름, 그 대상 뒤 사건이 최대 이동 시간만큼 늦을 뿐(주석).
- **L5** 재생 취소 뒤 이펙트 길 불꽃이 다음 결과 끝까지 사라짐 — 오류 길만.
- **L7 경로 색:** 알파 0.45 × 채우기 불투명도라 매우 옅고 1장 보스 포효 경고 색과 같은 보라 계열 — TP-6 값 그대로, Ub에서 보고 에셋 값으로 고를 것(결정 대기).
- **L9** 창구의 `CellPose` — 용암 분출 창구와 같은 꼴이라 그대로.
- **L10** 계획과 다른 점 기록 — §4.2~§4.4에 이미 적음.

Ub·Uc·Ud 확인 목록은 §2 그대로(경로 색 L7 포함).

### 4.6 불꽃 모습을 이펙트로 (2026-11-20 사용자 "Effect로 등록해서 쓸거야" → "표도 이펙트로", 컴파일·Unity 미확인, 새 시험 없음, 시험 변경 없음)

- 민형님 `WhiteFlame` 이펙트를 그대로 복사해 머티리얼 색만 바꾼 `BlackFlame`·`RedFlame`(`Script/Render/Effect/EventEffect/` 새 폴더 둘, 새 GUID)을 만들고 Render 이펙트로 등록 — `EffectType` 끝 `BlackFlame = 47`·`RedFlame = 48`, 이펙트 표 항목 `BlackFlame.asset`·`RedFlame.asset`·표 줄 둘. 민형님 공유는 [백염 공유](../handoffs/2026-11-20-combat-white-flame-view-share.md) §1.
- 표 `WhiteFlameVisual_Default`: 흰 모습 = 이펙트 `WhiteFlame`(32), 검은 모습 = 이펙트 `BlackFlame`(47), 프리팹 칸 비움(모습 값 검사 "정확히 하나" 통과). 코드 무변경(WF10 길 그대로).
- 바뀌는 화면: 모습이 바뀔 때 옛 불꽃은 방출만 멈추고 남은 입자가 사라지며 새 불꽃이 켜져 겹쳐 바뀜(전엔 프리팹을 바로 지움). 이동은 받침(`CombatEffectFollower`)을 옮기고, 파티클이 Local 시뮬레이션이라 함께 움직임. 원본 프리팹 루트 위치(z −0.94, 커밋 전 작업 트리 값)는 이펙트 시스템이 낼 때 덮어써 화면과 상관없음(덧붙는 자리는 `EffectPrefabOriginOffset` 컴포넌트만, 이 프리팹엔 없음).
- 참조 없어진 에셋(지우지 않음, 보고): 임시 검은 불꽃 `Prefabs/Default/Environment/WhiteFlame/WhiteFlame_Black.prefab`·재질 셋(WF-a에서 만든 것).
- 커밋: `EffectType.cs`·이펙트 항목·표·새 이펙트 폴더(+ 폴더 `.meta`)·백염 표 에셋은 한 커밋(에셋만이면 47이 정의 안 된 값이라 DB 생성 때 백염 표 검사가 멈춤).
- Ub·Uc 확인에 더함: 불꽃이 칸 가운데·바닥에 맞게 나오는지(이펙트 크기 그대로), 흰 → 검·검 → 흰 겹침이 어색하지 않은지, 불꽃이 2칸 미끄러질 때 입자가 따라가는지.
