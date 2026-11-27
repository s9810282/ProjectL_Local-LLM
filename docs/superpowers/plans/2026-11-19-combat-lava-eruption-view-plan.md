# 전투 용암 분출 View 대응 Task 계획

- 날짜: 2026-11-19
- 설계: [lava-eruption-view-design](../specs/2026-11-19-combat-lava-eruption-view-design.md)(LE1~LE9, 결정 Q-LE1 B·Q-LE2~Q-LE6 A·Q-LE7 Core 사실대로 — 2026-11-19 사용자 "Q-LE1 : 피격 받는 유닛들 동시에 / Q-LE7는 어차피 코어 측 처리아님? / 나머지는 권장안대로")
- 상태: **LE-a~LE-c 코드·에셋 완료(2026-11-19 사용자 "LE-c 까지 진행해" = TP 그대로, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 Ua~Uc 대기 — §4.1).** 다음 LE-d(호버·문서·검토).
- 진행 규칙(CLAUDE.md): Phase마다 멈추고 보고. 새 시험 없음, 전투 View라 MSBuild 없음 — 보고에 "컴파일 미확인". 검토 에이전트는 묶음 끝(LE-d)에 한 번.

## 0. 착수 조건

- **메테오 MT 묶음(그리고 그 앞 기둥·플랫폼 PP 묶음 일부)이 커밋 전이고 같은 파일을 고쳐 둠:** `FieldHighlightLayers`·`FieldHighlightPalette`·`FieldSortingOrders`, `FieldColorsData`(+ `StageFieldView_Default.asset`), `CombatPresentationCueRules`, `ViewDataBase`·`ViewDataBaseFactory`·`ViewTableKey`·`ViewGroup.asset`, `CombatDisplayTables`, `CombatSceneDisplayFactory`·`CombatTraitPreviewFactory`·`CombatEnvironmentDescriptionFactory`, `CombatFieldDisplay`, `CombatFieldEventPorts`, `CombatEventTypeTable`·`CombatEventHandlerTable`·`CombatSceneEventPresenter`, `CombatEventSounds`, `CombatEnvironmentText`·`CombatEnvironmentTokenBindings`. **MT 묶음을 먼저 커밋한 뒤 LE-a를 권장(TP-1).** 섞인 채 하면 커밋 때 hunk를 나눠야 한다.
- 확인용 데이터: 사용자가 `DataBaseSO/InGameGroup/Stage/Combat/Test.asset`의 `lavaEruption.enabled`를 켬(커밋하지 않음). 짧게 보려면 주기 2·선행 1(경고 다음 진영 종료에 바로 분출).
- 아트: 용암·분출 이펙트가 Render 이펙트 표에 없다. 큐는 임시로 기존 종류(`Boom`·`FallingRocks` 등)나 비워 두고, 사용자가 에셋에서 바꾼다.

## 1. 계획에서 정한 것 (TP, 사용자 확인 대상)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-1 | 메테오 MT 묶음 커밋 뒤 착수 | §0 |
| TP-2 | 이동 종류 판정: `CombatMovementKinds.Of(step)` 한 인자 판은 그대로 두고, 발사 해석을 받는 두 인자 판 `Of(step, launches)`를 더한다. 이동 표시 `CombatMovementPresentation.KindOf`만 두 인자 판을 부른다 | 착지 `Moved`는 Core 이동 원인이 Forced·특성 없음이라 걸음 사건만으로는 발사인지 모른다. 한 인자 판을 부르는 다섯 곳(적 행동 간격·넉백 피격 앞당김·배치 묶음·밀림과 함께 가는 피격·도약 계획)은 `IsSelfDriven`만 묻는데 `Launched`와 `Forced`가 같은 답(거짓)이라 바꿀 필요가 없다. 설계 LE4 "판정 원본이 해석을 받음"을 이렇게 좁힘 |
| TP-3 | `Launched` 성질: 스스로 이동 아님(돌지 않음·강조 안 지움·경로 끝 펴기 규칙), **넉백 젖힘(`CombatPushLean`)은 하지 않음** | 맞아서 밀린 것이 아니라 솟구쳐 날아감. 젖힘을 끄는 판정은 레인이 이미 종류로 가르는 자리(`CombatUnitMotionPlayback`) 한 곳에 둠(LE-c에서 그 자리 확인) |
| TP-4 | 발사 뛰기 높이·시간은 설계 LE2대로 `LavaEruptionVisual` 표 칸. 사건 Presenter 값 묶음 `CombatEventPresentationValues.From(settings, lavaEruption)`이 받아 모양 표 `CombatStepStyles.From`이 `Launched` → `CombatHopStepStyle(시간, 높이)`를 만듦. `From`을 부르는 Factory 두 줄(`CombatSceneDisplayFactory:135`·`CombatTraitPreviewFactory:110`)에 인자 하나 | 값 자리는 설계대로, 모양 표는 값 묶음 하나만 받는 지금 꼴 유지 |
| TP-5 | 강조 층 `LavaEruptionWarning = 1 << 27`(채움·평소에도 그림, 메테오 경고 바로 위, `joinsWhenOverlapped: true` — 겹쳐도 십자가 칸마다 쪼개지지 않게, 메테오 계획 §4.6과 같음) | 경고 층 규칙 하나 |
| TP-6 | 색 `FieldHighlightColor.LavaEruptionWarning = 29`, 필드 색 칸 `lavaEruptionWarningColor`(주황빛 노랑, 반투명), 기본 에셋 한 줄 | 색 원본은 필드 색 묶음(FC1). 채우기 종류가 하나 늘어도 `FieldSortingOrders.OutlineBase` 24 안(채우기 25개까지) — LE-b에서 수 다시 셈 |
| TP-7 | 십자 표지는 메테오 표지 부품 `FieldCellMarkers.ShowAt`(십자 가운데 칸 = Core `WarnedCenters`), 정렬 순서 새 상수 `LavaEruptionWarningMark = 92` | 새 표지 부품 안 만듦 |
| TP-8 | 큐 칸 셋: `CombatCueEvent.LavaEruptionWarning = 19`·`LavaEruptionBurst = 20`·`LavaEruptionLaunch = 21`(Start만, 이펙트 자리 EventCell·SubjectBody). 취소 큐는 새 큐 칸을 만들지 않고 표 칸 `cancelCues`가 분출과 같은 큐 칸 `LavaEruptionBurst`를 씀 | 큐 칸은 "언제·어디" 뜻이라 분출과 취소가 같음. 값(이펙트)만 다른 표 칸 둘 |
| TP-9 | 착지 큐는 **만들지 않음**(설계 LE5 "LE-c에서 판단"을 여기서 정함). 착지 순간 보이는 것은 지형 진입·도착 효과의 기존 연출(추락·지뢰 등)과 손실 피격 반응 | 착지 순간 큐를 내려면 이동 표시가 걸음 끝에 처리기 쪽 큐를 부르는 새 길이 필요(걸음 레인 계약 변경). 이득이 작음. 필요하면 다음 후보 |
| TP-10 | 결과 시작 해석 `Playback/Support/CombatLavaEruptionLaunches`: 각 `67`(착지 있음)마다 같은 대상의 다음 `Moved` 가운데 `Final` 앵커 = `LandingCell`이고 그 대상의 다음 `67`·그 분출 `66` Resolved 전인 첫 사건을 기억(`IsLaunch(step)`). 결과 시작·취소·결과 끝에 비움. 사건 Presenter가 결과 시작에 채움(플랫폼 프레임 `CombatPlatformFrames`와 같은 자리) | 플랫폼 해석과 같은 꼴 |
| TP-11 | 동시 묶음 규칙 `CombatConcurrentGroups.AttachLavaEruptionTargets`는 `AttachRockfallRecipients` 바로 뒤, `SplitInterruptedPaths` 앞. 분출(`68`)마다 새 번호 하나, 그 뒤부터 그 분출의 `66` Resolved 전까지: 묶음이 이미 있거나 근원이 있거나 주체가 그 분출 대상이 아닌 사건은 **건너뜀(continue)**, 대상 사건(`67`·캐릭터 사건·상태 사건)은 묶음에 넣음 | 설계 LE9(낙석은 다른 사건에서 멈춤 — 다른 점). 착지 `Moved`는 한 사건이라 끊긴 경로 규칙에 걸리지 않음 |
| TP-12 | 사건 형식 표 세 줄은 처리기 칸 `LavaEruption` 하나. `67`의 주체 = `RecipientId`(동시 묶음이 주체로 나눔), `66`·`68`은 주체 없음(묶음 밖 장벽) | 설계 LE5 |
| TP-13 | 상태 설명 갈래 `CombatStatusDescriptionFormatter`에 줄 셋(이 파일의 지금 꼴대로 문구는 코드): 상태 줄 `LavaEruptionAttackStatus value => value.IsActive ? $"공격력 {value.MultiplierPercent}%" : $"다음 자기 턴부터 공격력 {value.MultiplierPercent}%"`, 수명 줄 `NextOwnTurnWindow => $"자기 턴 종료 {n}회 남음"`, 출처 줄 `StageGimmick` + `LavaEruption` → `LavaEruptionVisual` 표시 이름(낙석 줄과 같은 꼴, 생성 인자 하나 — `CombatUnitStatusFactory:33`). 상태 외형 표에 새 칸은 없음 | **계획 중 찾음:** 설명 갈래의 상태·수명 줄이 모두 없어 지금은 버프 아이콘을 호버하면 `상태 세부 표시가 없습니다`·`출처 수명 표시가 없습니다`로 멈춤(설계 §1.3에 없던 것). 수명 줄 `NextOwnTurnWindow`는 백염(`WhiteFlameStatus`)도 같이 씀 — 백염 상태 줄·표시 변환은 이번 범위 밖 |
| TP-14 | 경고·분출 소리는 임시 `MineExplosion`·`FallStone`(표 칸 프리셋 기본 -1), 사운드 작업자 안내에 새 슬롯 요청 한 줄 | 설계 LE7 |

## 2. Phase

### LE-a 상태 HUD·값 (켜도 멈추지 않음, 화면에는 버프 아이콘만)

| Task | 내용 | 파일 |
|---|---|---|
| Ta.1 | 표시 변환 한 줄 `CombatEffectFormatter<LavaEruptionAttackEffectSnapshot>(StatusEffectKey.LavaEruptionAttack, s => s.Status.MultiplierPercent, s => s.Status.RemainingOwnTurnEnds)` | `Factory/Runtime/InGame/View/CombatUnitStatusFactory.cs`(민형님 연결 줄) |
| Ta.2 | 설명 갈래 줄 셋(TP-13), 생성 인자 `LavaEruptionVisualData`(출처 이름) | `Display/Unit/CombatStatusDescriptionFormatter.cs`, `CombatUnitStatusFactory`(생성 줄) |
| Ta.3 | 상태 외형 에셋 `UnitStatusVisual_LavaEruptionAttack.asset`(+ `.meta`, 구분 버프, 아이콘 임시 = 공격력 증가 아이콘, 이름 "용암의 힘"(초안), 설명 틀 "공격력 {0}% ({1}턴)") + 표 등록 | `DataBaseSO/ViewGroup/UnitStatusVisual/` |
| Ta.4 | `LavaEruptionVisualData`(불변 값·검사)·`…DataSO`·`…DataTableSO`·조회 `LavaEruptionVisualTable`·`ILavaEruptionVisualTableQuery` | 새 `DataBaseSystem/Data/View/Table/LavaEruption/`(+ `.meta`), `DataBaseSystem/Queries/…`(메테오 표 꼴) |
| Ta.5 | 칸: 표지 프리팹(선택)·표지 크기·높이, 경고 큐·분출 큐·취소 큐(`CombatVisualCueInput`), 발사 큐, 발사 뛰기 높이·시간, 경고/분출 소리 프리셋, 표시 이름·경고 설명 틀 | 위 |
| Ta.6 | 큐 칸 셋(TP-8)과 큐 규칙 줄 | `CombatPresentationCueRules.cs` |
| Ta.7 | 연결 줄: `ViewTableKey.LavaEruptionVisual`, `ViewDataBase` 조회 속성, `ViewDataBaseFactory` 한 줄, `CombatDisplayTables.LavaEruption`(없으면 예외) | 민형님 연결 줄 셋 |
| Ta.8 | 에셋: `DataBaseSO/ViewGroup/LavaEruptionVisual/LavaEruptionVisualDataTable.asset`·`Item/LavaEruptionVisual_Default.asset`(+ `.meta`), `ViewGroup.asset` 한 줄. 이펙트는 임시 기존 종류, 표지 프리팹은 낙석 느낌표 재사용 | 코드와 한 커밋 |

Ua: 컴파일, 부트 DB 생성, Combat 진입 화면 그대로. 분출을 켜고 살아남은 대상이 생겨도 HUD가 멈추지 않고 버프 아이콘이 나오고, 아이콘 호버 설명(대기면 "다음 자기 턴부터", 출처 = 분출 표시 이름, 남은 횟수)도 멈추지 않음. 착지는 아직 밀림 미끄러짐, 경고 십자는 아직 없음.

### LE-b 표시 (결과 끝에 경고 십자가 나타남)

| Task | 내용 | 파일 |
|---|---|---|
| Tb.1 | 강조 층(TP-5)·색 값(TP-6)·팔레트 한 줄·층 표 한 줄·채우기 종류 수 다시 셈 | `FieldHighlightLayers`·`FieldHighlightPalette`·`FieldColorsData`·`StageFieldView_Default.asset` |
| Tb.2 | 정렬 상수 `LavaEruptionWarningMark = 92`(TP-7) | `FieldSortingOrders` |
| Tb.3 | `Display/Map/FieldLavaEruptionPresenter`(+ `.meta`): `ShowWarnings(state)`·`ClearWarnings()`·`Render(gimmicks, mapper)` — 층은 Core `WarningCells`, 표지는 `WarnedCenters` | 새 파일 |
| Tb.4 | 좁은 계약 `ICombatLavaEruptionField`(+ `.meta`), 필드 창구 칸 하나 | `CombatFieldEventPorts` |
| Tb.5 | 표시 생성·결과 끝 `Render`·정리 목록·진입 보류(메테오와 같은 자리) | `CombatSceneDisplayFactory`·`CombatTraitPreviewFactory`(민형님 생성 줄), `CombatFieldDisplay`, `CombatEntryDeferredDisplay` |

Ub: 경고가 걸린 진영 종료 결과 끝에 십자(층 + 가운데 표지)가 보이고, 분출 결과 끝에 사라짐(아직 사건 순간 연출 없음). 다른 기믹 경고와 겹쳐도 십자 칸이 쪼개지지 않음.

### LE-c 재생 (사건 시점 연출·발사·동시)

| Task | 내용 | 파일 |
|---|---|---|
| Tc.1 | 형식 표 세 줄 `Row<CombatLavaEruptionEvent>`·`Row<CombatLavaEruptionActivationEvent>`·`Row<CombatLavaEruptionLaunchEvent>`(TP-12), 처리기 칸 `LavaEruption` | `CombatEventTypeTable`·`CombatEventHandlerTable` |
| Tc.2 | 처리기 `Playback/Handlers/CombatLavaEruptionEventHandler`(+ `.meta`): 66 Warning = 경고 켜기·큐·소리 / CycleSkipped = 없음 / Resolved = `Final`로 맞춤, 68 = 남은 십자 분출 큐·취소 십자 취소 큐·경고 끄기·소리, 67 = 발사 큐(대상 몸)·바로 완료(착지 없음도 같음) | 새 파일, `CombatSceneEventPresenter` 생성 줄 |
| Tc.3 | 발사 해석 `Playback/Support/CombatLavaEruptionLaunches`(+ `.meta`, TP-10), Presenter가 결과 시작에 채우고 취소·끝에 비움 | 새 파일, `CombatSceneEventPresenter`, `CombatMovementPresentation`(생성 인자) |
| Tc.4 | 이동 종류 `Launched`(열거 끝), `IsSelfDriven` 한 줄, 두 인자 `Of`(TP-2), 젖힘 끄기(TP-3) | `CombatMovementKind`·`CombatMovementKinds`·`CombatMovementPresentation`·`CombatUnitMotionPlayback` |
| Tc.5 | 모양 표 `Launched` 줄·값 묶음 인자(TP-4) | `CombatStepStyles`·`CombatEventPresentationValues`, Factory 두 줄 |
| Tc.6 | 동시 묶음 규칙 `AttachLavaEruptionTargets`(TP-11) | `CombatConcurrentGroups` |
| Tc.7 | 소리 함수 둘(TP-14) | `CombatEventSounds` |

Uc: 경고 사건 순간에 십자·큐·소리, 분출 순간에 십자가 꺼지며 분출 큐, 대상들이 **함께** 높은 호로 날아 함께 착지, 각자 진입 효과(지뢰·낭떠러지 등) → 손실 숫자·피격 → 버프 아이콘. 착지 자리 없는 대상은 발사 큐만. 분출 중 다른 근원 사건이 끼면 그 지점만 차례로. 확인 대상: 근원 없는 환경 손실이 피격 반응·숫자로 나오는지(설계 LE5).

### LE-d 호버·문서·검토

| Task | 내용 | 파일 |
|---|---|---|
| Td.1 | 경고 칸 호버 설명(메테오 경고와 같은 자리), 호버 값 `CombatLavaEruptionHoverFact`(+ `.meta`, spec + 남은 진영 종료 수), 토큰 다섯 `{분출까지}`·`{피해율}`·`{반경}`·`{배율}`·`{유지}` | `CombatEnvironmentText`·`CombatEnvironmentDescriptions`·`CombatEnvironmentTokenBindings`·`CombatEnvironmentDescriptionFactory` |
| Td.2 | 폴더 배치 안내(새 파일·§2 규칙 "용암 분출"), 설계 §6 구현 메모 | `viewDocs/combat-view-folder-guide.md`, 설계 |
| Td.3 | 공유(미전달): 민형님 Factory 공유 새 절(표시 변환·생성 줄·값 묶음 인자·ViewTableKey), 호진님 View DB 표 메모(새 표·상태 외형 칸), 사운드 작업자 안내 한 줄(새 슬롯 요청), 현강님 없음(Q-LE5 A) | `docs/superpowers/handoffs/` |
| Td.4 | 묶음 끝 검토(새 에이전트 하나, 7기준), 결과는 §4에 | — |

Ud: 경고 칸 호버에 남은 진영 종료 수·수치가 Core 값과 같음.

## 3. 커밋 묶음(사용자)

- LE-a: `LavaEruptionVisual` 코드 + 에셋 + `ViewGroup.asset` 한 줄은 한 커밋(없으면 DB 생성 실패). 상태 설명 갈래가 그 표를 받으므로 표시 변환·설명 줄·상태 외형 에셋도 같은 커밋.
- LE-b: 층·색 코드와 `StageFieldView_Default.asset` 한 커밋, 새 Presenter·계약(+ `.meta`).
- LE-c: 새 처리기·해석(+ `.meta`), 이동 종류·모양 표·값 묶음·Factory 두 줄은 한 커밋(값 묶음 서명이 바뀜).
- `Test.asset`의 `lavaEruption` 켜기는 커밋하지 않음.

## 4. 실행 기록

### 4.1 LE-a~LE-c 완료 (2026-11-19 사용자 "LE-c 까지 진행해", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 착수 조건 TP-1: 사용자가 메테오 묶음을 커밋함(`10c3adf81`·`034d1e9f2`) — 이 작업 파일은 다른 작업과 섞이지 않음.
- **LE-a:** 새 `DataBaseSystem/Data/View/Table/LavaEruption/`(표 SO·`Item/LavaEruptionVisualDataSO`(Data + SO)) + 조회 `Queries/ViewDataBase/ViewTable/LavaEruptionVisualTable`(+ `.meta`, SO 스크립트 둘은 GUID를 직접 만듦), 연결 줄 넷(`ViewTableKey.LavaEruptionVisual`·`ViewDataBase`·`ViewDataBaseFactory`·`CombatDisplayTables.LavaEruption`), 큐 칸 셋 `LavaEruptionWarning = 19`·`LavaEruptionBurst = 20`·`LavaEruptionLaunch = 21`과 규칙 줄, 에셋 `DataBaseSO/ViewGroup/LavaEruptionVisual/`(표·`LavaEruptionVisual_Default`, 표지 = 메테오 표지 프리팹, 분출 큐 = Boom + 흔들림 0.6·0.3, 호 1.5·0.6초, 이름·경고 설명 초안) + `ViewGroup.asset` 한 줄. 상태: 표시 변환 한 줄(`CombatUnitStatusFactory`, 생성 인자 `lavaEruption`), 설명 갈래 줄 셋(TP-13: 상태 대기/켜짐 문구·수명 `NextOwnTurnWindow`·출처 이름), 상태 외형 에셋 `UnitStatusVisual_LavaEruptionAttack`(키 21, 아이콘 = 공격력 증가, 틀 "공격력 {0}% (자기 턴 종료 {1}번)") + 표 등록.
- **LE-b:** 층 `LavaEruptionWarning = 1 << 27`(채움·평소에도 그림·`joinsWhenOverlapped`, 메테오 경고 바로 위), 색 29·팔레트 줄·필드 색 칸 `lavaEruptionWarningColor`(1, 0.75, 0.1)·기본 에셋 한 줄, 정렬 `LavaEruptionWarningMark = 92`, 새 `Display/Map/FieldLavaEruptionPresenter`·`ICombatLavaEruptionField`(+ `.meta`), 필드 창구 칸, 연결(표시 Factory·특성 미리보기 Factory 생성 줄·`CreateFieldPorts` 인자·`CombatFieldDisplay` 정리·해제 목록·`CombatEntryDeferredDisplay` 그리기·비우기).
- **LE-c:** 형식 표 세 줄·처리기 칸 `LavaEruption`, 새 `Playback/Handlers/CombatLavaEruptionEventHandler`·`Playback/Support/CombatLavaEruptionLaunches`(+ `.meta`), Presenter(결과 시작 `Begin`·취소·결과 끝 `Clear`·이동 표시 인자·처리기 줄), 이동 종류 `Launched = 3`·두 인자 `Of(step, launches)`·`IsSelfDriven` 줄·새 성질 `LeansWhilePushed`(레인 `_leans`, TP-3), 모양 표 넷째 인자·`CombatHopStepStyle(LaunchHopSeconds, LaunchHopHeight)`, 값 묶음 `From(settings, lavaEruption)`·끝 선택 인자 둘(Factory 두 줄), 동시 묶음 `AttachLavaEruptionTargets`, 소리 함수 둘.
- **계획과 다른 점:**
  - TP-11 자리: 동시 묶음 규칙을 낙석 규칙 뒤가 아니라 **약한 지반 진입 기록 규칙 앞**에 둠 — 착지 걸음이 먼저 묶음에 들어가야 그 뒤 진입 기록이 같은 묶음에 붙음(아니면 진입 기록이 장벽이 되어 함께 착지가 끊김).
  - TP-14·Ta.5: 소리 프리셋 칸을 표에 두지 않음 — 메테오와 같이 소리는 사건 소리 표가 프리셋 없이 냄.
  - 분출(68)에는 터지는 십자 목록이 없어(Core는 취소 목록만 실음), 처리기가 표시가 지금 보이는 경고 십자에서 취소된 것을 빼서 고름(창구 `ShownCenters`).
- **확인:** 시험 쪽 참조 0(`Assets/Tests`). Unity 에디터 로그: 처리기 파일만 생기고 소리 함수를 넣기 전의 중간 컴파일에서 `CombatEventSounds.LavaEruptionWarning`·`LavaEruptionBurst` 없음 오류 둘(지금 파일에는 있음). 그 뒤 판(형식 표·Presenter·값 묶음·Factory)은 아직 Unity가 다시 컴파일하지 않음 — **컴파일 미확인**.
- 공유(LE-d 몫, 미작성): 민형님 연결 줄(`ViewTableKey`·`ViewDataBaseFactory`·`CombatUnitStatusFactory` 표시 변환·생성 인자·표시 Factory 생성 줄·`CreateFieldPorts`·값 묶음 `From` 두 줄), 호진님 View DB 새 표, 사운드 작업자 새 슬롯.
- Unity 확인(사용자, `Test.asset` `lavaEruption.enabled` 켬): Ua(부트·진입·버프 아이콘·호버 문구), Ub(결과 끝 십자), Uc(사건 순간 경고·분출, 함께 날기·착지, 진입 효과 → 손실 → 버프, 근원 없는 환경 손실이 피격 반응·숫자로 나오는지).

### 4.2 칸 순차 분출 (2026-11-19 사용자 "용암 분출 연출, 중앙칸 -> 주변 4칸 식으로 순차 실행. 피격 처리도 이 순차에 맞춰줘", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, 기록 설계 LE10)

- 값: `LavaEruptionVisualData.ArmDelaySeconds`·SO 칸 `armDelaySeconds`(기본 0.25, 0 이상)·기본 에셋 한 줄. 분출 큐 툴팁을 "칸마다"로 고침.
- 분출(68): 터지는 십자마다 가운데 칸 분출 큐 바로 + 주변 4칸 분출 큐를 간격 뒤에(새 입구 `CombatMomentCuePlayback.PlayAccentAfter`). 취소 큐·소리는 그대로.
- 발사(67): 사실 반영 단계 대신 `TryBeginAfterFacts`에서 — 지금 보인 몸 칸에 출발 십자 가운데가 있으면 발사 큐 바로·바로 완료(지금과 같음), 없으면 그 대상의 유닛 실행(`CombatWaitPiece` 간격 + 시작을 그 끝으로 미룬 발사 큐)으로 기다린 뒤 완료. 처리기 생성 인자에 조각 실행 재생기·이펙트·카메라 창구(Presenter 한 줄).
- 창구 이름 `CenterPose` → `CellPose`(주변 칸에도 씀).
- 화면 차이: 분출 흔들림 큐가 칸 수만큼 남(창구가 진행 중이면 더 센 것만 남김 — 겹치면 사실상 한 번), 주변 칸 대상의 착지·피격이 간격만큼 늦음.
- Uc 더함: 가운데 칸 → 주변 4칸 순서로 이펙트, 가운데 칸 대상이 먼저 날고 주변 칸 대상이 간격 뒤에 날며, 각자 착지 뒤 피격이 그 순서를 따름.
