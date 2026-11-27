# 전투 메테오(운석) View 대응 Task 계획

- 날짜: 2026-11-19
- 설계: [meteor-view-design](../specs/2026-11-19-combat-meteor-view-design.md)(MT1~MT8, 결정 Q-MT1·Q-MT2·Q-MT4~Q-MT7 A, Q-MT3 C — 2026-11-19 사용자 "권장안대로")
- 상태: **계획 작성, 코드 착수 전.** 계획에서 정한 것 TP-1~TP-10 사용자 확인 대상.
- 진행 규칙(CLAUDE.md): Phase마다 멈추고 보고. 새 시험 없음, 전투 View라 MSBuild 없음 — 보고에 "컴파일 미확인". 검토 에이전트는 묶음 끝(MT-d)에 한 번.

## 0. 착수 조건

- **기둥·플랫폼 PP 묶음이 커밋 전이고 같은 파일 여덟을 고쳐 둠:** `FieldHighlightLayers`, `FieldColorsData`(+ `StageFieldView_Default.asset`), `CombatEventTypeTable`, `CombatEventHandlerTable`, `CombatSceneEventPresenter`, `CombatFieldEventPorts`, `CombatSceneDisplayFactory`, `CombatEnvironmentTokenBindings`. PP 묶음을 먼저 커밋한 뒤 MT-a를 권장(TP-1). 섞인 채 하면 커밋 때 hunk를 나눠야 한다.
- 확인용 데이터: 사용자가 `DataBaseSO/InGameGroup/Stage/Combat/Test.asset`의 `meteor.enabled`를 켬(커밋하지 않음). 짧게 보려면 `cycleControllerTurns` 2·`warningLeadControllerTurns` 1.

## 1. 계획에서 정한 것 (TP, 사용자 확인 대상)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-1 | PP 묶음 커밋 뒤 착수 | §0 |
| TP-2 | 떨어짐 조각은 낙석 `CombatRockfallDropPiece`를 공유. 조각이 받는 입구를 좁은 계약 `ICombatFallingBodies`(`RentStone`·`ReturnStone`)로 바꾸고 `ICombatRockfallField`가 상속, 메테오 계약도 상속 | 같은 동작 두 벌 안 만듦(SSOT). 낙석 동작 무변경, 바뀌는 줄은 조각 필드 형식 하나 + 계약 상속 한 줄 |
| TP-3 | 운석 출발 자리는 새 순수 함수 `CombatMeteorDrops.From(landing, up, settings)`(비스듬히 = 옆 방향·거리 값, 회전 없음 가능). 낙석 `CombatRockfallDrops`는 손대지 않음 | 낙석 자리 규칙은 능선·돌 크기 무작위 등 낙석 전용 값 |
| TP-4 | 운석 착지 자리 = 운석 칸들의 가운데(칸 표면 높이 최댓값), 크기 = 프리팹 × `한 변 칸 수 × 크기 배율` | 3×3을 덮는 큰 돌(Q-MT2 A) |
| TP-5 | 강조 층 둘: `MeteorWarning = 1 << 25`(채움·평소에도 그림, 낙석 경고 바로 위), `MeteorFlame = 1 << 26`(채움·평소에도 그림, 범위 층들보다 아래) | 낙석 RP-16·포효 예고와 같은 성격 |
| TP-6 | 색 둘은 `FieldColorsData` 칸(`meteorWarningColor` 주황빛 빨강·`meteorFlameColor` 주황, 반투명), 기본 에셋 두 줄 | 색 원본은 필드 색 묶음 하나(FC1) |
| TP-7 | 표지는 운석마다 하나 — `FieldCellMarkers`를 운석 가운데 칸 목록으로 부름(낙석과 같은 부품, 정렬 순서 새 상수 `MeteorWarningMark`) | 새 표지 부품 안 만듦 |
| TP-8 | 불길 이펙트는 칸마다 `CombatEffectWindow` 손잡이(하붑과 같은 꼴), 종류가 `Empty`면 손잡이 없이 층만 | Q-MT3 C·Q-MT7 A, 불 이펙트 미등록 |
| TP-9 | 앞 충돌에서 켠 불길 칸은 Resolved 때 다시 내지 않음(칸 → 손잡이 표에 있으면 유지). Expired는 빠진 칸만 거둠 | 이펙트가 튀지 않게 |
| TP-10 | 경고 소리·충돌 소리는 임시 `MineExplosion`·`FallStone`, 프리셋 칸 기본 -1 | 설계 MT6 |

## 2. Phase

### MT-a 값 (화면 변화 없음)

| Task | 내용 | 파일 |
|---|---|---|
| Ta.1 | `MeteorVisualData`(불변 값·검사)·`MeteorVisualDataSO`(입력)·`MeteorVisualDataTableSO`·조회 `MeteorVisualTable`·`IMeteorVisualTableQuery` | 새 `DataBaseSystem/Data/View/Table/Meteor/`(+ `.meta`), `DataBaseSystem/Queries/…` (낙석 표 꼴 그대로) |
| Ta.2 | 칸: 운석 프리팹(필수)·크기 배율·출발 높이·옆 거리·낙하 시간·운석 사이 간격(0 = 바로 이어서)·표지 프리팹(선택)·표지 크기·높이·경고 큐·충돌 큐·불길 이펙트 종류·보정·경고/충돌 소리 프리셋·이름·경고 설명 틀·불길 설명 틀 | 위 |
| Ta.3 | 연결 줄: `ViewTableKey.MeteorVisual`, `ViewDataBase` 조회 속성, `ViewDataBaseFactory` 한 줄, `CombatDisplayTables.Meteor`(없으면 예외) | 민형님 연결 줄 셋 |
| Ta.4 | 에셋: `DataBaseSO/ViewGroup/MeteorVisual/MeteorVisualDataTable.asset`·`Item/MeteorVisual_Default.asset`(+ `.meta`), `ViewGroup.asset` 한 줄. 운석 프리팹 = 낙석 돌 프리팹(`smallrock (3)`) 임시, 불길 이펙트 `Empty` | 코드와 한 커밋 |
| Ta.5 | 색 두 칸(TP-6)·기본 에셋 두 줄 | `FieldColorsData`·`StageFieldView_Default.asset` |

Ua: 컴파일, 부트 DB 생성, Combat 진입 화면 그대로.

### MT-b 표시 (결과 끝에 경고·불길이 나타남)

| Task | 내용 |
|---|---|
| Tb.1 | 층 둘(TP-5)·색 종류 둘·팔레트 두 줄·층 표 두 줄 |
| Tb.2 | 계약 `Display/Map/ICombatFallingBodies`(TP-2), `ICombatRockfallField`가 상속, `CombatRockfallDropPiece` 필드 형식 바꿈 |
| Tb.3 | 계약 `Display/Map/ICombatMeteorField : ICombatFallingBodies` — `Settings`, `ShowWarnings(footprints)`, `ClearWarning(footprint)`, `ClearWarnings()`, `ShowFlames(footprints)`(빠진 칸만 거둠·새 칸만 냄), `AddFlame(footprint)` |
| Tb.4 | 표시 `Display/Map/FieldMeteorPresenter` — 경고 층·표지, 불길 층·칸별 손잡이, 운석 풀(낙석 돌 풀 꼴), `Render(gimmicks, mapper)`(`MeteorGimmickState`가 없으면 모두 끔), `Clear`·`Release` |
| Tb.5 | 조립: `CombatSceneDisplayFactory` 생성 줄, `CombatFieldDisplay` 결과 끝 `Render`·정리 목록, `CombatFieldEventPorts.Meteor`, 특성 확인 씬 `CombatTraitPreviewFactory` 한 줄 |

Ub: 메테오를 켠 `Test`에서 경고 턴 뒤 경고 칸·표지가 결과 끝에 보이고, 충돌 턴 뒤 불길 칸, 수명 뒤 사라짐. 재진입해도 같은 칸.

### MT-c 재생 (사건 시점 연출)

| Task | 내용 |
|---|---|
| Tc.1 | 사건 형식 표 두 줄: `CombatMeteorEvent`·`CombatMeteorImpactEvent` → 처리기 칸 `Meteor`(주체 없음, 묶음 밖 장벽) |
| Tc.2 | 처리기 `Playback/Handlers/CombatMeteorEventHandler` — 사실: Warning = 경고 켬·경고 큐·소리, Resolved = 경고 끔·`ShowFlames(Final.Flames)`, Expired = `ShowFlames(Final.Flames)`, CycleSkipped = 없음. 충돌(취소 아님) = 조립: 떨어짐 조각(TP-3·TP-4) → 끝 신호에 충돌 큐·소리 조각·경고 끄기·불길 켜기 조각, 완료 = 착지. 취소 = 그 운석 경고만 끄고 false |
| Tc.3 | 착지 뒤 할 일 조각 하나 `CombatActionPiece`가 이미 있으면 그것, 없으면 시간 없는 작은 조각 `CombatMeteorLandPiece`(경고 끄기·불길 켜기) |
| Tc.4 | 처리기 표 칸·Presenter 생성 줄, 소리 표 함수 둘 |

Uc: 경고 순간 경고·소리, 충돌 때 운석 하나씩 떨어져 착지와 동시에 그 칸 유닛이 맞음·화상 아이콘, 착지한 자리부터 불길, 취소된 운석은 경고만 꺼짐, 재생 취소·결과 끝 맞추기에 잔상 없음.

### MT-d 호버·문서·검토

| Task | 내용 |
|---|---|
| Td.1 | `CombatEnvironmentText`가 경고 칸·불길 칸 설명을 붙임, 토큰 `CombatEnvironmentTokenBindings.Meteor()`·설명 Factory 두 줄(`{피해}`·`{충돌까지}`·`{불길 남은}`·`{화상}`, 값은 `MeteorGimmickSpec`·상태) |
| Td.2 | 폴더 배치 안내(새 파일 자리·§2 규칙 "메테오"), 설계 §6 구현 메모 |
| Td.3 | 공유(미전달): 민형님 Factory 공유 새 절(연결 줄·불 이펙트 등록·운석 모델 요청), 호진님 View DB 표 메모(낙석 조각 계약 변경 포함), 사운드 작업자 안내 한 줄(새 슬롯 요청) |
| Td.4 | 묶음 끝 검토(새 에이전트 하나, 7기준) → 결과 보고 |
| Td.5 | 평가 아티팩트 '적용 기록'은 평가 목록 밖 기능이라 차수 없음(보고만) |

Ud: 경고·불길 칸 호버 설명, 숫자가 SO 값과 같음.

## 3. 커밋 묶음(사용자)

1. MT-a 코드 + 에셋 + `ViewGroup.asset` + 색 칸·에셋(없으면 DB 생성 실패).
2. MT-b·MT-c(낙석 조각 계약 변경 포함).
3. MT-d 코드·문서. `Test.asset` 메테오 켬은 넣지 않음.

## 4. 실행 기록

### 4.1 MT-a 완료 · MT-b 일부 (2026-11-19 사용자 "그대로, MT-a 진행" → "MT-c까지 진행", 사용량 한도로 MT-b 중간에 멈춤, 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 착수 조건 TP-1: 기둥·플랫폼 묶음은 커밋됨(`2164ebb89`·`5a9db1746`).
- **MT-a 완료:** 새 `DataBaseSystem/Data/View/Table/Meteor/MeteorVisualDataTableSO.cs`·`Item/MeteorVisualDataSO.cs`(Data + SO)·`Queries/ViewDataBase/ViewTable/MeteorVisualTable.cs`(+ `.meta`·폴더 `.meta` 직접), 큐 칸 `CombatCueEvent.MeteorWarning = 17`(Start·EventCell)·`MeteorImpact = 18`(End·EventCell), 연결 줄 `ViewTableKey.MeteorVisual`·`ViewDataBase`·`ViewDataBaseFactory`·`CombatDisplayTables.Meteor`, 에셋 `DataBaseSO/ViewGroup/MeteorVisual/`(표·`MeteorVisual_Default` — 임시 운석 = 낙석 돌, 표지 = 낙석 느낌표, 충돌 큐 = Boom + 흔들림, 불길 `Empty`)·`ViewGroup.asset` 한 줄, 색 `FieldColorsData.meteorWarningColor`·`meteorFlameColor` + 기본 에셋 두 줄.
- 계획과 다른 점: 소리 프리셋 칸은 넣지 않음(낙석 칸도 읽는 곳이 없어 같은 꼴, TP-10은 소리 표 함수만 남음). 운석 사이 간격 대신 충돌 사건 시작 뒤 출발 지연 `dropDelaySeconds`(Q-MT1 A — 운석은 사건마다 하나).
- **MT-b 한 것:** 강조 층 `MeteorWarning = 1 << 25`·`MeteorFlame = 1 << 26`, 색 종류 27·28, 팔레트 두 줄, 층 표 두 줄(불길 = 플랫폼 예보 다음, 경고 = 낙석 경고 다음), 정렬 순서 `MeteorWarningMark = 91`.
- 이어서(사용량 한도 뒤 재개) 사용자 보고 컴파일 오류 `FieldColorsData.cs(86,62) CS1003`: 메테오 색 툴팁 둘에 `
` 대신 실제 줄바꿈이 들어감(작성 스크립트 실수) → 고침.

### 4.2 MT-b 나머지 · MT-c 완료 (2026-11-19 사용자 "MT-c까지 진행", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 Ub·Uc 대기)

- **MT-b:** 새 `Display/Map/ICombatFallingBodies`(TP-2, 떨어지는 몸 빌리기) — `ICombatRockfallField`가 상속하고 낙석 계약에서 `RentStone`·`ReturnStone`을 옮김, `CombatRockfallDropPiece` 필드 형식 하나(낙석 동작 무변경, 호진님 낙석 줄 — 공유 대상). 새 `Display/Map/ICombatMeteorField`·`FieldMeteorPresenter`(경고 층 + 운석마다 가운데 칸 표지, 불길 층 + 칸마다 지속 이펙트, 운석 몸 풀, `Render`·`Clear`·`Release`, `LandingPose` = 칸 가운데 평균·가장 높은 칸 표면). 연결: 진입 보류 `CombatEntryDeferredDisplay`(Begin 비우기·RenderNow), `CombatFieldDisplay`(정리·해제 목록, 순서 흔적 → 토네이도 → 낙석 → 메테오 → 하붑), `CombatFieldEventPorts.Meteor`, `CombatSceneDisplayFactory`(생성·`CreateFieldPorts` 인자) — 민형님 Factory 줄, 특성 확인 씬 `CombatTraitPreviewFactory` 한 줄.
- **MT-c:** 사건 형식 표 처리기 칸 `Meteor`·줄 둘(`CombatMeteorEvent`·`CombatMeteorImpactEvent`, 주체 없음 = 묶음 밖 장벽), 처리기 표 갈래, 새 처리기 `Playback/Handlers/CombatMeteorEventHandler`(경고 = 경고 켬·큐·소리, 정산 = 경고 끔·불길 맞춤, 소멸 = 불길 맞춤, 취소 충돌 = 그 경고만 끔, 충돌 = 떨어짐 조각 → 끝 신호에 충돌 큐·소리·`CombatMeteorLandPiece`(경고 끄기·불길 켜기), 착지 = 사건 완료), 새 `Presentation/Pieces/CombatMeteorDrops`(필드 앞쪽에서 비스듬히, 크기 = 한 변 칸 수 × 배율)·`CombatMeteorLandPiece`, 사건 Presenter 생성 줄, 소리 표 `MeteorWarning`·`MeteorImpact`(임시 슬롯).
- 새 `.cs` 여섯의 `.meta`는 직접 만듦(GUID 새로).
- 계획과 다른 점: 떨어짐 조각은 낙석 돌 자리 규칙을 쓰지 않고 새 규칙 `CombatMeteorDrops`(TP-3 그대로)·같은 값 `CombatRockfallDrop`만 공유. 운석 날아오는 방향은 "필드 앞쪽(위쪽 줄 방향)" — SO 툴팁도 그에 맞게 고침.
- 정적 대조(빌드 없음): 쓰는 API 모두 있음(`SetLayerCells`·`ClearLayer`·`WorldUp`·`ForCell`·`ToCues`·`IsEmpty`·처리기 가상 함수), 시험 참조 0, 처리기 칸·큐 칸을 고르는 다른 switch 없음.
- **Unity 확인(사용자):** Ub — `Test.asset` 메테오 켜고 경고 턴 뒤 경고 칸(주황빛 빨강)·운석마다 표지 하나, 충돌 뒤 불길 칸(주황), 수명 뒤 사라짐, 재진입해도 같음. Uc — 경고 순간 소리, 충돌 때 운석 하나씩 떨어지고 착지와 동시에 Boom·흔들림·그 칸 유닛 피격·화상 아이콘, 착지한 자리부터 불길, 취소된 운석은 경고만 꺼짐, 재생 취소 뒤 잔상 없음. 운석 크기·속도는 `MeteorVisual_Default` 값으로 조정.
- 다음: MT-d(호버 설명·토큰, 폴더 배치 안내, 공유 메모, 묶음 끝 검토).

### 4.3 낙하를 Meteo 이펙트로 (2026-11-19 사용자 "Meteo.Prefab을 EffectTable에 등록해서 쓰는게 좋을듯" → "권장안대로", 컴파일 미확인, 새 시험 없음, 시험 변경 없음, 기록 설계 MT3 2판)

- 등록: `EffectType.Meteor = 29`, 새 `DataBaseSO/RenderGroup/EffectTable/Items/Meteor.asset`(+ `.meta`, 프리팹 = Meteo.prefab 루트)·`EffectDataTable.asset` 한 줄 — 민형님 Render DB, 공유 대상.
- `MeteorVisual` 칸 바꿈(SO 코드·`MeteorVisual_Default.asset` 한 커밋): `fallEffect`·`fallPositionOffset`·`fallRotationOffset`·`impactDelaySeconds`(1.0)·`dropDelaySeconds`, 코드 낙하 값 여섯 걷음.
- 새 `Presentation/Pieces/CombatMeteorFallPiece`(+ `.meta`, 이펙트를 내고 고정 지연 뒤 끝·거둠), 처리기가 떨어짐 조각 대신 이 조각을 씀, 표시의 운석 몸 풀·`ICombatMeteorField`의 몸 빌리기 상속 걷음.
- 지운 것(이 작업에서 만든 커밋 전 파일): `ICombatFallingBodies.cs`·`CombatMeteorDrops.cs`(+ `.meta`). 낙석 `ICombatRockfallField.cs`·`CombatRockfallDropPiece.cs`는 HEAD로 되돌림 → TP-2 철회, 호진님 낙석 줄 공유 불필요.
- Unity 확인 Uc 바뀜: 충돌 때 Meteo 이펙트(돌 + 불·연기 꼬리)가 떨어지고, 약 1초 뒤 착지와 동시에 Boom·흔들림·피격·불길. 착지 순간이 이펙트의 돌과 어긋나면 `impactDelaySeconds`, 자리가 어긋나면 보정 칸으로 맞춤. 크기가 3×3에 안 맞으면 프리팹 쪽.

### 4.4 경고 표지를 운석 가운데에 (2026-11-19 사용자 "warningMarkPrefab, FootPrint 기준 중심에 오게", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 옛 방식: 운석 칸 목록의 가운데 번호 칸(`Cells[Count / 2]`) 칸 가운데에 놓음 → 한 변이 짝수면 칸 하나만큼 치우침.
- 지금: 운석 칸들의 칸 표시 높이 자리 평균(높이는 가장 높은 칸)에 놓음(`FieldMeteorPresenter.MarkPoint`).
- 표지 부품 `Display/Field/FieldCellMarkers`(호진님 낙석 줄)에 입구 `ShowAt(월드 자리 목록, mapper)`를 더하고, 크기·회전·띄우기·남는 인스턴스 끄기는 `Show`와 같은 도우미 셋(`Begin`·`Place`·`End`)으로 나눔 — 낙석 `Show` 동작 무변경. 호진님 공유 대상(MT-d 메모).
- Unity 확인: 경고 표지가 3×3 운석 가운데에 하나씩, 크기는 `warningMarkSize`(칸 대비)로 조정.

### 4.5 MT-d 완료 (2026-11-19 사용자 "MT-d 진행", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- Td.1 호버: 새 `Input/Assist/CombatMeteorHoverFact`(+ `.meta`), 토큰 `MeteorWarning()`(`{피해율}`·`{충돌까지}`·`{화상}`)·`MeteorFlame()`(`{불길남은}`·`{화상}`), 설명 틀 둘(`CombatEnvironmentDescriptions`·Factory), `CombatEnvironmentText.AppendMeteor`(경고 칸·불길 칸, 겹친 불길은 Core `FlameAt` 하나), 입력 Factory 인자 `tables.Meteor`, 기본 에셋 문구를 토큰으로(Unity가 여러 줄로 다시 저장해 둔 것을 줄 단위로 바꿈), SO 툴팁에 토큰 목록.
- Td.2 폴더 배치 안내(새 파일 자리·§2 "위에서 떨어지는 기믹" 규칙), 설계 §6 구현 메모.
- Td.3 공유(미전달) [메테오 공유](../handoffs/2026-11-19-combat-meteor-view-share.md) — 민형님(Render 이펙트 등록·Factory 줄·착지 시간·크기·불 이펙트), 호진님(`FieldCellMarkers.ShowAt`·View DB 표·SO 모드 메테오 칸 없음), 사운드(슬롯 둘), 천명님(Core 무변경·사건 순서 확인).
- Td.4 묶음 끝 검토(새 에이전트 하나, 정적): **컴파일 오류 후보 0, 높음·중간 0, 낮음 9, 7기준 약 9.6**(SSOT 9.5·SOLID 9.75·FW 10·독립성 9.5·캡슐화 9.75·C#/Unity 9.5·If/Tick 9.75).
  - L1 `LandingPose`·`MarkPoint`가 같은 식 사본(기준 점만 다름) → 고지대에서 경고 큐 이펙트(칸 표면)와 표지(칸 표시 높이) 높이가 다름. 권장: 공용 함수 하나에 점 함수 인자.
  - L2 `Render`는 첫 메테오 상태만, 처리기는 목록 통째 → 메테오 기믹이 둘이면 덮어씀(지금 Core는 하나만 넣어 닿지 않음). 권장: 가정 주석 또는 기믹 ID별.
  - L3(추정) 착지 전 재생 취소면 그 경고가 결과 끝 맞추기까지 남음(낙석과 같은 꼴). L4(추정) 경고 큐·소리가 사실 시점이라 따라잡기 길에도 남(낙석과 같음). L5 호버마다 `new[] { cell }`·Core LINQ(칸 바뀔 때만). L6 임시 소리 슬롯. L7 낙하 조각 깃발 둘. L8 처리기에 설정 전체 노출(낙석과 같음). L9 생성자 일곱 군데(기존 한계 C2-01).
  - 확인 필요: 호버 `{충돌까지}`가 하나 어긋나지 않는지(Unity, 추정).
- 평가 아티팩트 적용 기록: 평가 목록 밖 기능이라 차수 없음.

### 4.6 경고 칸 쪼개짐 고침 (2026-11-19 사용자 보고 "최초에는 2x2 정상, 2번째에는 1x1 4개로 호버 색" → "경고 층만 덩어리", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- 원인(코드 대조): 첫 운석의 불길 층(4턴)이 경고 층보다 아래 그리기 순서라, 두 번째 경고가 불길(또는 다른 아래 채우기 층)과 한 칸이라도 겹치면 `FieldCellFillStack`이 경고 층 전체를 깊이 1로 올리고, `StageFieldView_Default.asset`의 `overlapCellOutlineStyle` = 1(칸마다)이라 깊이 1 이상이 칸마다 줄인 판으로 그려졌음. 낙석 경고도 같았음.
- 고친 것: 층 표 새 칸 `joinsWhenOverlapped`(질문 `FieldHighlightLayers.JoinsWhenOverlapped`) — 메테오·낙석 경고 줄만 켬. 칸 채우기(`FieldCellFillStack.JoinsAt` — 판 `_JoinCells`, 구멍 이웃 비트, 호버 덩어리 테두리, 겹침 한계 경고)와 칸 테두리(`FieldOutlineRenderer` `eachCell`)가 같은 답을 씀. 구멍의 이음은 이제 구멍 지도 이웃 비트가 위 종류마다 정하고 재질 `_HoleJoinCells`는 늘 1(잇지 않는 종류는 비트 0이라 옛 결과와 같음). 에셋·셰이더·다른 층 무변경.
- 확인: 불길 위에 겹친 두 번째 경고가 줄어든 덩어리 하나(+ 덩어리 둘레 테두리)로 보이는지, 공격 범위가 이동 범위 위에 겹칠 때 등 다른 겹침은 지금처럼 칸마다인지.

### 4.7 불길 이름 따로 (2026-11-19 사용자 "DisplayName에 FlameDisplayName으로 불길은 구분", 컴파일 미확인, 새 시험 없음)

- `MeteorVisual` 칸 `flameDisplayName`·`FlameDisplayName`(기본 에셋 "불길"), 불길 칸 호버 제목이 이것을 씀. `displayName`은 경고 칸 이름(툴팁 고침). 코드와 에셋은 한 커밋.

