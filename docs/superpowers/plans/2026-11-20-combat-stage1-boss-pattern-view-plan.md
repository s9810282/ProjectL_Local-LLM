# 전투 1장 보스 패턴(음파·발구르기·포효) View 대응 — Task 계획

- 날짜: 2026-11-20
- 설계: [stage1-boss-pattern-view-design](../specs/2026-11-19-combat-stage1-boss-pattern-view-design.md)(SW1~SW9, 결정 Q-SW1~Q-SW9 모두 A — 2026-11-20 사용자 "권장안대로")
- 상태: **계획 작성, 코드 착수 전.** 계획에서 정한 것 TP-1~TP-14는 사용자 확인 대상입니다(§1).
- 규칙: 새 시험은 쓰지 않습니다. 전투 View라 MSBuild도 돌리지 않습니다. 컴파일·재생은 사용자가 Unity에서 확인하고, 보고에는 "컴파일 미확인"을 적습니다. Phase마다 멈추고 보고합니다. 커밋은 사용자가 합니다.

## 0. 착수 조건

1. **용암 분출 LE 묶음을 먼저 커밋합니다.** 지금 작업 트리에 커밋 전으로 있고, 이 계획이 고칠 파일 열한 개와 겹칩니다: 형식 표, 처리기 표, 사건 Presenter, 필드 표시, 진입 보류, 필드 창구, 두 Factory, 층 표·팔레트·색 묶음, `CombatConcurrentGroups`, `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory`. 섞인 채 진행할지는 사용자가 정합니다.
2. SW-0(확인용 전투)은 사용자 작업이고 코드와 무관합니다. SW-a는 SW-0 없이도 착수할 수 있습니다(지금 운영 보스에서는 닿지 않는 코드라 화면 변화가 없음).

## 1. 계획에서 정한 것 (확인 대상)

| 번호 | 정한 것 | 이유 |
|---|---|---|
| TP-1 | 착수는 LE 묶음 커밋 뒤(§0-1) | 같은 파일이 많음 |
| TP-2 | **이름은 `Stage1Boss`로 합니다**(설계의 "BossPattern" 대신). 처리기 칸 `Stage1Boss`, 표시 `FieldStage1BossPresenter`, 창구 `ICombatStage1BossField`, 처리기 `CombatStage1BossEventHandler`, 값 표 `Stage1BossVisual` | Core에 2장 "꼬리 보스 패턴"(`TailBossPattern`)이 따로 있어서, "보스 패턴"이면 헷갈림. Core 이름(`Stage1Pattern`·`Stage1Roar`)과 맞춤 |
| TP-3 | SW-a의 형식 표 여덟 줄은 처음엔 사실 칸(`Facts`)에 두고, SW-b에서 `Stage1Boss` 칸으로 옮깁니다 | SW-a는 멈추지 않게만. 잔해·경고는 결과 끝에 Buffer로 맞춤 |
| TP-4 | 음파 열 칸 규칙은 새 정적 함수 `Display/Map/CombatStage1BossCells.WaveCells(reservation, boardHeight, bossCells)` 한 곳에 둡니다. 열마다 y = 0 ~ 높이−1, 보스가 차지한 칸은 뺌. 표시·공격 모양·호버가 같이 부름 | SSOT. 설계 Q-SW1 A |
| TP-5 | 층 `SoundWaveWarning = 1 << 28`, `Stage1RoarWarning = 1 << 29`. 층 표 자리는 `LavaEruptionWarning` 다음, 둘 다 `joinsWhenOverlapped`. 색 기본값: 음파 = 청록(0.2, 0.85, 0.9, 1), 포효 = 지금 `roarForecastColor` 기본값과 같은 값 | 다른 기믹 경고와 같은 자리. 포효 색은 옛 포효 예고와 같아 보이게 |
| TP-6 | 공격 모양 입구 `CombatAttackShape.ForStage1Pattern(CombatEvent source, EntityId bossId, Rotation4 bossRotation, ReadOnlyMemory<CellCoord> cells, CombatSpecialAttackKey? specialKey)`. 완료 = 첫 해제, `keepsFacing: true`, 가로채기 없음, `areaTargets: null` | `ForRoar`와 같은 꼴. 보스는 돌지 않음 |
| TP-7 | 충격 사건은 공격 출처가 아닙니다(형식 표 `attackSource` 칸 없음). 완료는 범위 조립의 첫 해제 신호로 알림 — 대상 없는 옛 포효와 같은 길 | 사건에 공격 그룹이 없음. 피해는 충격 완료 뒤 묶음 밖 장벽 규칙으로 이어짐 |
| TP-8 | 포효 카메라 덧붙임은 새 정적 도우미 `Playback/Support/CombatBossCameraPieces.Add(composition, points, camera, motion, zoom)` 하나. 옛 포효 처리기는 `zoom: true` + 재생 강조 끄기(그대로), 1장 포효는 `zoom: true`, 음파는 `zoom: false`(흔들림만) | 옛 포효 동작은 같게 유지. 값은 `CombatCameraMotionSettings`의 포효 값 |
| TP-9 | 밀림 묶음 규칙 `CombatConcurrentGroups.AttachStage1Pushes`: 80·85 뒤 같은 결과에서 짝 정산(81·86)까지 오는 걸음 중, 묶음 밖이고 이동 종류가 Forced인 것을 충격마다 새 묶음 하나로. 판정 원본은 같은 파일의 `IsStage1PushStep` 하나 | 포효 밀림 표지가 internal이라 차례로만 알아봄(설계 §1.3). 휩쓸기 `AttachSweepMoves` 꼴 |
| TP-10 | 표시 사실에 `CombatShownFacts.RemoveStructure(EntityId)`를 더합니다(없으면 아무것도 안 함). 발구르기는 `ApplyStructure` + `RenderUnits` | 83은 체력이 산 잔해를 빼는 사건이라, 지금 길(죽은 구조물 건너뜀)로는 사라지지 않음 |
| TP-11 | 진입 보류 `CombatEntryDeferredDisplay.Render`에 새 값 `Stage1BossWarnings`(음파 예약 + 포효 예약, 불변 참조 둘)를 넷째 인자로 더합니다. 읽기는 `CombatStateData.SoundWave`·`.Stage1Pattern.Roar` | 다른 기믹처럼 보드가 공개된 뒤 나타남 |
| TP-12 | 잔해 외형 임시 프리팹은 `Prefabs/Stage/MapProp/smallrock (3).prefab`(낙석 돌), 표 위치는 `UnitVisual/Item/Object/UnitVisual_Stage1Debris.asset`, 이름 "잔해", 설명 "보스가 떨어뜨린 잔해. 한 번 맞으면 부서집니다. 위에 서면 포효에 밀려도 여기서 멈춥니다." | 기둥 외형과 같은 꼴. 문구는 초안(기획 확인) |
| TP-13 | 음파 특성 외형 `TraitVisual_SoundWave`(550) 문구 초안: "적 턴이 끝날 때 예고한 열을 위에서 아래로 훑어 {피해} 피해를 주고 {밀치기거리}칸 밉니다. 벽과 잔해가 막아 주고, 헤비와 그 아래 아군은 버팁니다." 아이콘은 비움 | 토큰 두 개. 문구는 초안 |
| TP-14 | 새 값 표 `Stage1BossVisual`의 검사: 큐는 다른 표와 같은 큐 검사, 방향 표지 프리팹은 선택(비우면 표지 없음), 설명 틀 둘은 필수 | 메테오 Q-MT7과 같은 생각 |

## 2. Phase와 Task

### SW-0 확인용 전투 (사용자, 코드 변경 없음)

- U0.1 `Unit_Stage1Boss.asset`(로컬, 커밋 안 함): 포효 특성 → 음파 특성(피해 5·거리 2), `footprintWidth`·`footprintHeight` 3, `attackRange` 7, 넉백 4, 병종 = Boss(50), `ownerEligibility` = EnemyOnly. 조건은 Core `FixedBossBodyAdmission.IsSoundWaveBoss`.
- U0.2 보스 스테이지 데이터의 보스 고정 배치가 맨 윗줄 3×3에 맞는지 확인합니다(맞지 않으면 전투 진입이 거절됨).
- U0.3 Play From Boot에서 Dev Battle Stage = 보스 스테이지로 둡니다.
- **SW-a를 넣기 전에는 발구르기 뒤 결과 끝에서 멈춥니다**(잔해 외형 없음). SW-0만으로는 첫 음파까지만 확인할 수 있습니다.

### SW-a 안전망 (화면 변화: 멈추지 않고, 잔해가 결과 끝에 나타남)

- Ta.1 새 에셋 `DataBaseSO/ViewGroup/UnitVisual/Item/Object/UnitVisual_Stage1Debris.asset`(+ `.meta`, 키 30, TP-12)을 `UnitVisualDataTable.asset` 끝에 등록합니다.
- Ta.2 새 에셋 `DataBaseSO/ViewGroup/TraitVisual/Item/TraitVisual_SoundWave.asset`(+ `.meta`, 키 550, TP-13)을 `TraitVisualDataTable.asset` 끝에 등록합니다.
- Ta.3 `ViewSystem/Descriptions/Traits/TraitDescriptionBindings.cs`에 `[TraitKey.SoundWave]` 줄을 더합니다(`{피해}` = `SoundWaveTraitSpec.Damage`, `{밀치기거리}` = `DistanceCells`).
- Ta.4 `Playback/Ordering/CombatEventTypeTable.cs`에 79~86 여덟 줄을 `CombatEventHandlerSlot.Facts`로 넣습니다(TP-3). 주체·근원 없음 = 묶음 밖 장벽이고, 주석 한 줄을 답니다.
- 확인 Ua: 발구르기 뒤에도 멈추지 않음, 잔해가 결과 끝에 보임, 보스 정보 카드가 열림, 음파 특성 설명에 숫자가 나옴, 콘솔에 "모르는 사건" 경고가 없음.

### SW-b 경고 표시 (화면 변화: 예고 칸이 보임)

- Tb.1 층·색: `Display/Field/FieldHighlightLayers.cs`(층 둘 + 표 줄 둘, TP-5), `FieldHighlightPalette.cs`(색 종류 둘), `DataBaseSystem/Data/View/Table/StageField/Item/FieldColorsData.cs`(색 칸 둘 + 툴팁), `StageField…` 기본 에셋 `StageFieldView_Default.asset` 두 줄(코드와 한 커밋). 필요하면 `FieldSortingOrders.cs`도 고칩니다.
- Tb.2 새 `Display/Map/CombatStage1BossCells.cs`(TP-4)와 `Stage1BossWarnings`(값 둘, 같은 파일 안 또는 따로 — 착수 때 정함).
- Tb.3 새 `Display/Map/ICombatStage1BossField.cs`·`FieldStage1BossPresenter.cs`(+ `.meta`).
  - 입구: `Render(Stage1BossWarnings, mapper)`, `ShowWave(reservation)`·`ClearWave()`, `ShowRoar(reservation)`·`ClearRoar()`, `Clear`, `Release`.
  - 방향 표지는 SW-c 값 표 뒤에 붙입니다.
- Tb.4 연결:
  - `Display/Map/CombatFieldDisplay.cs` 생성 인자 하나 + 정리·해제 묶음
  - `Presentation/Entry/CombatEntryDeferredDisplay.cs`(TP-11)
  - `CombatFieldDisplay.RenderObjects`가 넷째 값을 넘김
  - `Playback/CombatFieldEventPorts.cs` 칸 하나
  - `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs`(생성 줄·`CreateFieldPorts` 인자)
  - `CombatTraitPreviewFactory.cs`(같은 두 줄)
- Tb.5 처리기 최소판: 새 `Playback/Handlers/CombatStage1BossEventHandler.cs`(+ `.meta`). 79 → `ShowWave`, 81 → `ClearWave`, 84 → `ShowRoar`, 86 → `ClearRoar`, 나머지(80·82·83·85)는 사실만. 처리기 칸 `Stage1Boss`, `CombatEventHandlerTable.Create` 인자 하나, `CombatSceneEventPresenter` 생성 줄 하나. 형식 표 여덟 줄을 새 칸으로 옮깁니다(TP-3).
- 확인 Ub: 첫 플레이어 턴 입력 전에 열 경고가 보임, 유닛을 옮겨도·마우스를 올려도·조준해도 그대로, 적 턴 끝 정산에 꺼짐, 다음 턴에 새 열, 포효 예고 부채꼴이 다음 턴 내내 고정, 재진입·다시 세우기 뒤에도 맞음, 보스 사망·포기 뒤 결과 끝에 사라짐.

### SW-c 충격·잔해 (화면 변화: 보스 공격, 함께 밀림, 잔해 등장·부서짐)

- Tc.1 값 표 `Stage1BossVisual`:
  - 새 `DataBaseSystem/Data/View/Table/Stage1Boss/`: SO·Data·표 SO, 메테오 꼴. 칸은 큐 다섯(음파 예고·포효 예고·발구르기·잔해 착지·잔해 부서짐), 방향 표지 프리팹·크기·높이, 설명 틀 둘(SW-d용).
  - 조회 `Queries/ViewDataBase/ViewTable/Stage1BossVisualTable.cs`
  - 연결 줄: `ViewTableKey`, `ViewDataBase`(두 곳), `ViewDataBaseFactory`, `CombatDisplayTables.Stage1Boss`
  - 에셋 `DataBaseSO/ViewGroup/Stage1BossVisual/`, `ViewGroup.asset` 한 줄
  - 임시 큐: 착지 `FallingRocksSmall`, 부서짐 `BoomSmall`, 발구르기 흔들림. 코드와 에셋은 한 커밋에 넣습니다.
- Tc.2 공격 모양 `CombatAttackShape.ForStage1Pattern`(TP-6).
- Tc.3 카메라 도우미 `Playback/Support/CombatBossCameraPieces.cs`(+ `.meta`, TP-8). `CombatRoarEventHandler.AddRoarPieces`는 이 도우미 + 강조 끄기로 바뀝니다(동작 같음).
- Tc.4 처리기 완성:
  - 80: 모양 = `WaveCells`, 특수 열쇠 `Trait(SoundWave)`. 85: 모양 = `Roar.Cells`, 특수 열쇠 없음.
  - 둘 다 `TryComposeArea` → 카메라 도우미 → `TryBegin`. 시작하지 못하면 false.
  - 82: `Created`마다 `ApplyStructure` → `RenderUnits` → 착지 큐, 보스 칸에 발구르기 큐.
  - 83: `Removed`마다 부서짐 큐 → `RemoveStructure` → `RenderUnits`(TP-10).
  - 79·84: 예고 큐. 생성 인자는 조각 실행·공격 시작·표시 사실·카메라·순간 큐·격자·소리.
- Tc.5 `Playback/Support/CombatShownFacts.cs` `RemoveStructure`(TP-10).
- Tc.6 `Playback/Ordering/CombatConcurrentGroups.cs` `AttachStage1Pushes`(TP-9). 부르는 자리는 `AttachSweepMoves` 뒤, `SplitInterruptedPaths` 앞입니다.
- Tc.7 표시: 포효 방향 표지(값 표 프리팹, 부채꼴 맨 윗줄 가운데, 회전 = 방향 + 아래쪽). 비우면 표지 없음.
- Tc.8 소리: `Playback/Support/CombatEventSounds.cs` 함수 셋(`Stage1Stomp`·`Stage1DebrisLand`·`Stage1DebrisBreak`, 임시 `FallStone`). 처리기가 큐와 같은 순간에 냅니다.
- 확인 Uc:
  - 음파 충격 때 보스 공격 클립이 재생되고 맞는 순간에 피해 숫자가 모두 함께 남(특수 줄이 없으면 포효 클립)
  - 밀리는 유닛이 함께 걷고, 헤비와 그 아래 아군은 그대로 있음
  - 잔해가 음파를 막으면 정산 뒤 사라짐
  - 발구르기 흔들림과 잔해 착지 이펙트가 남(0·1·2개)
  - 플레이어 공격 한 번에 잔해가 부서짐
  - 일반 적 범위 공격에는 잔해가 남음
  - 포효 때 줌·흔들림이 나고, 버틴 유닛이 잔해 위에서 멈춘 뒤 잔해가 깨짐
  - 부채꼴 밖 잔해는 남음
  - 옛 포효 보스 스테이지가 전과 같음

### SW-d 마무리

- Td.1 호버(설계 SW7): `Input/Assist/CombatEnvironmentText.cs`에 예약 칸 설명 둘을 더합니다(음파 열 칸·포효 칸, `WaveCells`·`Roar.Cells`로 판정).
  - 토큰: 음파는 `SoundWaveTraitSpec`의 `{피해}`·`{밀치기거리}`, 포효는 `KnockbackTraitSpec`의 `{밀치기거리}`. 값은 `CombatStateData.TraitSettings.For(보스)`에서 읽습니다.
  - 설명 틀은 `Stage1BossVisual`에서 오고, `CombatEnvironmentDescriptionFactory`·`CombatEnvironmentTokenBindings` 한 줄씩, `CombatSceneInputFactory` 생성 인자 하나를 고칩니다.
- Td.2 미리 만들기(설계 SW8): `Display/Unit/CombatPrewarmPlan.cs`가 셀 캐릭터 중 `SoundWaveTraitStatusSnapshot`이 있으면 키 30을 2개로 셉니다.
- Td.3 문서:
  - 폴더 배치 안내(새 파일, §2 규칙 "1장 보스 패턴")
  - 설계 §7 구현 메모
  - 사운드 작업자 안내 한 줄(새 슬롯 요청)
  - 이펙트·소리 창구 안내에 `Stage1BossVisual` 큐 칸
- Td.4 공유(모두 미전달):
  - 민형님 Factory 공유 새 절: 두 Factory 생성 줄, `CreateFieldPorts` 인자, `ViewTableKey`, `ViewDataBase`, `ViewDataBaseFactory` 한 줄
  - 호진님 View DB 표 메모 새 절: 새 표 `Stage1BossVisual`, 외형 둘
  - 현강님 사건 소리 메모 새 절: 소리 함수 셋
  - 천명님 Core 전달 문서 새 절(제목 갱신): 설계 §5 질문 둘
- Td.5 묶음 끝 검토: 새 에이전트 하나, 7기준. 컴파일 오류 후보는 높음으로 봅니다.
- 확인 Ud: 경고 칸 호버 설명과 숫자, 첫 발구르기에 끊김이 없음, 인계 문서 확인 다섯 줄 전체.

## 3. 바꾸는 파일 요약

| 묶음 | 새 파일(+ `.meta`) | 고치는 파일 |
|---|---|---|
| SW-a | 에셋 둘 | 표 에셋 둘, `TraitDescriptionBindings`, `CombatEventTypeTable` |
| SW-b | `CombatStage1BossCells`, `ICombatStage1BossField`, `FieldStage1BossPresenter`, `CombatStage1BossEventHandler` | 층 표·팔레트·색 묶음·기본 필드 에셋, `CombatFieldDisplay`, 진입 보류, 필드 창구, 두 Factory, 처리기 표, 사건 Presenter, 형식 표 |
| SW-c | 값 표 코드 셋 + 조회 + 에셋, `CombatBossCameraPieces` | `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory`·`CombatDisplayTables`·`ViewGroup.asset`, `CombatAttackShape`, `CombatRoarEventHandler`, `CombatShownFacts`, `CombatConcurrentGroups`, `CombatEventSounds`, 처리기, 표시 |
| SW-d | — | `CombatEnvironmentText`·설명 Factory·토큰 표·입력 Factory, `CombatPrewarmPlan`, 문서 |

다른 작업자 줄: Factory·`ViewTableKey`(민형님, 연결 줄만), `FieldCellMarkers`를 표지에 쓰면 호진님 줄, `CombatEventSounds`(현강님 줄). 바꾼 줄은 Td.4에서 넘깁니다.

## 4. 커밋 묶음(권장)

1. SW-a: 외형 에셋 둘 + 표 둘 + 토큰 줄 + 형식 표(에셋과 코드 한 커밋 — 외형만 있고 형식 표가 없어도 되지만 함께 넣음)
2. SW-b: 색 칸 코드와 기본 필드 에셋은 한 커밋, 새 `.cs` 넷 + `.meta`
3. SW-c: 값 표 코드와 에셋·`ViewGroup.asset`은 한 커밋(없으면 부트 DB 생성 실패)
4. SW-d: 호버·미리 만들기·문서
5. 커밋하지 않음: SW-0 로컬 보스 정의, 보스 스테이지 로컬 변경

## 4.1 확성기 Task 계획 (설계 §7, 2026-11-21 사용자 "A로, SP-a부터" = Q-SP1·Q-SP3 A, Q-SP2 결정, P1~P8 그대로)

Phase마다 멈추고 보고한다. 새 시험 없음, MSBuild 없음(컴파일·재생은 사용자). 실행 기록은 §5.10부터.

#### SP-a 에셋 (화면 변화 없음)

- Ta.1 클립 넷을 FBX 테이크에서 원래 경로·시각으로 다시 복사, 공격 표식 셋(쏘는 순간 0.75초), 나옴 클립 새로 — 도구(§5.9에서 함).
- Ta.2 같은 도구에 확성기 프리팹 만들기(처음 한 번, 있으면 그대로): `Prefabs/Characters/New/Enemy/Stage1Boss/Stage1BossSpeaker.prefab` = 스피커 FBX 인스턴스가 루트, 레이어 Entity(6) 전체, 크기 1(보스 안에서 보스 루트 2 × 스피커 0.5와 같은 월드 크기, P4), 충돌체 없음(P5), FBX가 붙인 Animator는 그대로(컨트롤러 없음 — 재생은 코드).
- Ua: 사용자가 메뉴를 돌림 → 클립 넷 경로가 `StandSpeaker_Rig/…`(보스 접두 없음), 공격 클립 길이 1.92초·표식 셋, 나옴 클립 생김, 확성기 프리팹 생김. 프리팹을 씬에 놓고 애니메이션 창에서 네 클립이 붙는지(노란 경로 없음).

#### SP-b 표시 (화면 변화: 확성기가 보임, 아직 움직이지 않음)

- Tb.1 값 표 `Stage1BossVisual` 칸(SO·Data·기본 에셋): `speakerPrefab`(필수, P8), `speakerIdleClip`·`speakerAttackClip`(필수, 공격은 클립 표식에서 쏘는 시각을 읽음)·`speakerSpawnClip`(비우면 바로 나타남), `speakerRowOffset` 0.5 [0, 1], `speakerInitialCount` 2 [1, 3], `speakerMoveSeconds` 0.6(≥ 0), 이동 부드럽게 켬(P2).
- Tb.2 확성기 하나 `Display/Map/FieldStage1BossSpeaker`: 인스턴스, Idle 반복, 한 번 클립(나옴·공격) 뒤 Idle, 자리 보간. 클립 시각은 직접 넣음(`SampleAnimation`, 기둥 붕괴와 같은 꼴 — 재생에서 안 붙으면 Playables로 바꿈).
- Tb.3 확성기 묶음 `Display/Map/FieldStage1BossSpeakers`: 자리 규칙 한 곳(보스 칸 가장 아래 줄 − 1 + 보스 쪽 보정, 음파 방향을 봄), 무작위 열, 수 맞추기, x 순 짝 짓기. `FieldStage1BossPresenter`가 갖고 필드 창구 `ICombatStage1BossField`로 냄.
- Tb.4 처음 나오기: 음파 보스가 필드에 처음 보이는 그리기(진입 보류 뒤)에 처음 수만큼, 나옴 클립.
- Tb.5 더 나오기(Q-SP1 A): 음파 예고(79) 때 예약 열 수가 확성기보다 많으면 모자란 만큼, 결과 끝 다시 맞추기도 같은 규칙.
- Tb.6 사라지기(Q-SP3 A): 보스가 필드에 없거나 죽은 그리기에서 모두 숨김.
- Tb.7 연결: Factory 한 줄 이상이면 민형님 공유 대상.

#### SP-c 재생 (화면 변화: 음파 때 보스는 가만히, 확성기가 이동 → 쏨 → 피격)

- Tc.1 조각 둘: 확성기 이동(실행 시작 → 끝 = 도착), 확성기 클립(시작 = ClipStart, 쏘는 순간 = ClipEvent, 끝 = 클립 끝).
- Tc.2 음파 충격 조립 새로(SW14): 행동 실행 + 출처 = 충격 사건·완료 = 첫 해제, 보스 채널은 빌리지 않음. 확성기마다 이동 → 공격, 해제 하나 = 첫 확성기 쏘는 순간 + `waveHitDelay`. 해제 입구는 공격 시작(`CombatAttackStart`)이 냄(출처 해제는 공격 재생이 주인).
- Tc.3 카메라 덧붙임 자리(첫 확성기 공격 클립·해제 항목), 보스 공격 소리 줄을 첫 확성기 공격 클립 기준으로(P6).
- Tc.4 충격 큐 `waveImpactCues`를 해제 순간 확성기마다 그 자리에서(SW15, 옛 열 맨 위 칸 자리 걷음).
- Tc.5 취소·결과 끝: 이동 끝 자리로 바로, Idle.

#### SP-d 마무리

- 폴더 배치 안내, 설계 구현 메모, 공유(민형님 Factory, 호진님 View DB 표 칸), 묶음 끝 검토, Unity 확인 목록.

## 5. 실행 기록

### 5.1 SW-a~SW-c 코드·에셋 완료 (2026-11-20, 사용자 "SW-c 까지 진행")

- 상태: **컴파일 미확인**(전투 View라 MSBuild 안 돌림), 새 시험 없음, 시험 변경 없음(`Assets/Tests`가 바뀐 서명을 부르는 곳 0), Unity 확인 Ua·Ub·Uc 대기.
- 착수 조건: LE 묶음은 사용자 커밋 `841604483`으로 풀림(TP-1). TP-2~TP-14는 그대로 진행함(사용자가 따로 바꾸지 않음).

**SW-a**
- 새 에셋 `UnitVisual/Item/Object/UnitVisual_Stage1Debris.asset`(키 30, 낙석 돌 프리팹)과 `TraitVisual/Item/TraitVisual_SoundWave.asset`(550)을 만들고, 각 표 끝에 등록했습니다.
- `TraitDescriptionBindings`에 음파 줄(`{피해}`·`{밀치기거리}`)을 더했습니다.
- 형식 표에 79~86 여덟 줄을 넣었습니다(SW-b에서 `Stage1Boss` 칸으로 옮김).

**SW-b**
- 층 `SoundWaveWarning`(1 << 28)·`Stage1RoarWarning`(1 << 29), 색 종류 30·31, 팔레트 두 줄, `FieldColorsData` 색 칸 둘(+ 검사), 기본 필드 에셋 두 줄을 더했습니다. 채우기 종류는 21 → 23으로, 테두리 시작 24보다 아래입니다.
- 새 `.cs` 셋(+ `.meta` 직접 만듦):
  - `Display/Map/CombatStage1BossCells.cs`: 칸 규칙과 값 `Stage1BossWarnings`
  - `ICombatStage1BossField.cs`
  - `FieldStage1BossPresenter.cs`: 층 둘 + 방향 표지
- 연결: `CombatFieldDisplay` 생성 인자·정리·해제와 `RenderObjects(state, characters, stageKey)`, `CombatSceneDisplay` 한 줄, 진입 보류 생성 인자·`Render` 넷째 값·보류 값, 필드 창구 칸, 두 Factory(생성 줄·`CreateFieldPorts` 인자).

**SW-c**
- 값 표 `Stage1BossVisual`:
  - 새 코드 셋 + 조회, `.meta`·폴더 `.meta` 직접 만듦
  - 연결 줄: `ViewTableKey`, `ViewDataBase` 셋, `ViewDataBaseFactory`, `CombatDisplayTables`
  - 에셋 `DataBaseSO/ViewGroup/Stage1BossVisual/`(표 + `Stage1BossVisual_Default`), `ViewGroup.asset` 한 줄
- 새 큐 칸 `CombatCueEvent.Stage1Boss = 22`(Start·EventCell만).
- 공격 모양 `CombatAttackShape.ForStage1Pattern`.
- 카메라 도우미 `Playback/Support/CombatBossCameraPieces.cs`. 옛 포효 `AddRoarPieces`도 이 도우미를 부르고, 항목 차례는 같습니다.
- 처리기 `Playback/Handlers/CombatStage1BossEventHandler.cs`를 처리기 칸 `Stage1Boss`·처리기 표 인자·사건 Presenter 생성 줄로 연결했습니다.
- 그 밖에:
  - 표시 사실 `RemoveStructure`
  - 밀림 묶음 `AttachStage1Pushes`·`IsStage1PushStep`(휩쓸기 묶음 뒤)
  - 소리 함수 셋(임시 `FallStone`)

**계획과 다른 점**
1. 처리기는 SW-b 최소판을 거치지 않고 한 번에 완성판으로 썼습니다(SW-c까지 이어서 해서).
2. 값 표를 SW-b 표시보다 먼저 만들었습니다. 표시가 방향 표지 값을 생성 인자로 받기 때문입니다.
3. 큐 칸 `CombatCueEvent.Stage1Boss` 하나를 새로 두었습니다(계획에 없었음). 다섯 큐가 함께 씁니다.
4. **충격 80·85에 행위자 칸(= 보스)을 두고, 소리 표 `UnitSoundsOf`의 공격 갈래에 두 사건을 더했습니다**(계획에 없었음). 이것이 없으면 보스 공격 소리 줄이 나지 않습니다(범위 조립의 소리 = 출처 사건의 유닛 소리). 간격 종류가 없어 적 연출 간격은 그대로입니다.
5. `RenderObjects`에 캐릭터 인자를 더했습니다(음파 열에서 보스 칸을 빼려고).
6. 밀림 묶음은 충격 ~ 정산 사이의 강제 걸음이면 다른 규칙이 붙인 묶음도 이 묶음으로 옮깁니다. 그 사이 사건은 모두 패턴의 효과라서입니다(Core 계약).
7. 예고(79·84)에는 소리가 없습니다(큐만).

**작업 중 주의**
- CRLF 에셋 하나(`StageFieldView_Default.asset`)를 `sed -i`가 LF로 바꿔서, perl로 CRLF로 되돌리고 두 줄을 넣었습니다(내용 변경은 두 줄뿐, git diff 확인).
- 같은 시각 다른 세션에서 꼬리 보스·백염 View 설계·계획(`docs/…/2026-11-20-combat-tail-boss-view-*`·`…-white-flame-view-*`)이 생겼습니다. 같은 파일(형식 표·처리기 표·사건 Presenter·필드 창구)을 고칠 수 있어, 커밋 순서를 맞춰야 합니다.

**Unity 확인(사용자):** §2의 Ua·Ub·Uc. SW-0(로컬 보스 정의)이 먼저 필요합니다.

**SW-d에 남은 것:** 호버·미리 만들기·문서·공유·묶음 끝 검토.

### 5.2 보스 무기(스탠드 스피커) 클립 연결 도구 (2026-11-21, 사용자 "보스 무기랑 애니메이션 클립 추가했는데 세팅 좀")

> **대신함(2026-11-21 사용자 "무기로 추가했던거 무기 아님, 롤백"):** 보스 쪽 연결은 §5.8에서 되돌림, 스피커는 확성기(설계 §7)가 됨. 몸 클립의 고정 배치 곡선 삭제만 남음.

- 사용자가 한 것: `Stage1Boss.prefab`에 스피커 FBX(`Resources/Characters/New/Enemy/Stage2Boss/Stage1_StandSpeaker.fbx`)를 보스 루트 자식으로 넣고, 클립 셋 `StandSpeaker_Idle_Groove`·`_Attack_SonicBlast`·`_Hit_Startled`(`Prefabs/Characters/New/Enemy/Stage1Boss/Animation/`)을 더함.
- 찾은 것:
  - 스피커 클립 곡선 경로가 스피커 FBX 루트 기준(`StandSpeaker_Rig/…`)이라, Animator가 있는 보스 루트 기준(`Stage1_StandSpeaker/StandSpeaker_Rig/…`)으로는 붙지 않음. 한 유닛은 Animator 하나로 몸·부속을 함께 돌림(클립 칸 설계 CS1).
  - 스피커 오브젝트 레이어는 Default(0), 보스 오브젝트는 모두 6.
  - `StandSpeaker_Idle_Groove`의 반복(Loop Time)이 꺼져 있음.
  - 클립 묶음 `CombatUnitAnimation_Stage1Boss`의 부속 칸·Controller의 무기 Idle 층이 비어 있음.
- 한 것: 새 에디터 도구 `Tool/Editor/Stage1BossSpeakerSetup.cs`(+ `.meta`는 Unity가 만듦, 메뉴 `ProjectL > Animation > 1장 보스 스피커 클립 연결 (경로·Idle 층·묶음 SO·고정 배치 곡선)`, 다시 돌려도 됨).
  - 스피커 클립 셋의 곡선 경로를 보스 Animator 기준으로 옮김(이미 붙는 곡선은 그대로). 모든 곡선이 붙는지 검사.
  - 스피커 아래 오브젝트 레이어를 보스 루트와 같게(프리팹 저장).
  - 스피커 Idle 반복 켬, Attack·Hit 반복 끔, 세 클립 이벤트 비움(부속 규칙 `RequireCompanionClips`).
  - `UndeadBoss.controller`에 층 `ClipIdle_StandSpeaker_Idle_Groove`(가중치 1, Override) — 무기 Idle은 Controller 층(설계 CS5).
  - 묶음 SO 공격 칸 부속 = `StandSpeaker_Attack_SonicBlast`, 피격 칸 부속 = `StandSpeaker_Hit_Startled`(몸·탑승물 칸은 그대로).
  - (같은 날 사용자 보고 "보스를 프리팹에서 뒤로 밀었는데 적용 안 됨"으로 더함) 몸 클립 셋(Idle·Attack·Hit)이 뼈대 루트 `BaseHumanBone` 위치를 (0, 0, 0)으로 고정하는 곡선을 갖고 있어(FBX 테이크 복사 때 함께 옴), 게임에서 Animator가 프리팹의 z −0.61을 매 프레임 0으로 덮어씀(프리팹 편집 화면은 Animator가 돌지 않아 밀린 위치로 보임). 도구가 여섯 클립에서 Animator 루트 바로 아래 오브젝트(뼈대 루트·스피커 루트 등 배치용)의 위치·회전·크기 곡선 중 모든 성분이 상수인 셋을 지움(이어서 사용자 "회전·크기도 같이 빼 줘" — 세 몸 클립의 `BaseHumanBone` 회전 X −90°·크기 100도 고정값). 더 깊은 뼈(자세 곡선)는 건드리지 않고, 움직이는 곡선은 경고만 남김. 지운 값이 프리팹 값과 달랐으면 콘솔에 그 값을 남김. `CharacterAnimationSetup`으로 FBX에서 클립을 다시 복사하면 곡선이 돌아오므로 이 메뉴를 다시 돌림.
- 상태: **컴파일 미확인**, 사용자가 메뉴를 돌려야 적용됨. 새 시험 없음, 시험 변경 없음.
- 길이: 공격 몸 3.08초(맞는 순간 이벤트 1.875초) / 스피커 1.92초, 피격 몸 1.25초 / 스피커 1.33초. 부속은 몸과 같은 시각에 시작하고, 짧으면 마지막 자세로 멈췄다가 몸이 끝날 때 함께 Idle로 돌아감, 길면 몸 끝에서 잘림.
- 커밋: 도구 `.cs` + `.meta`, 스피커 클립 셋(+ `.meta`), `Stage1Boss.prefab`, `UndeadBoss.controller`, `CombatUnitAnimation_Stage1Boss.asset`을 한 커밋(클립 경로를 옮기지 않은 채 묶음에 넣으면 스피커가 움직이지 않음).

### 5.3 음파·포효 피격과 밀림을 동시에 · 스피커 공격 싱크 (2026-11-21, 사용자 보고 "무기랑 보스 Attack 싱크 안 맞음, 음파 피격과 밀림이 동시가 아님")

- 사용자 확인: 메뉴 실행 뒤 보스·스피커 위치 맞음.
- **피격·밀림 원인(SW-c 결함):** `CombatConcurrentGroups.AttachStage1Pushes`가 밀림 걸음을 피해 묶음 **뒤의 새 묶음**으로 두었음(옛 문서 주석 "피해 묶음이 끝난 뒤 이 묶음이 시작"). 묶음 뒤 사건은 앞 묶음 전체가 끝나야 시작하므로(Q-C2 A), 밀리지 않는 대상(Heavy·그 아래 아군 등)의 보통 피격까지 끝나야 밀림이 시작해 피격과 밀림이 따로 놀았음. 넉백·충격 볼트·작렬은 밀림이 공격 출처의 이동 후속이라 Core 연결(`CombatHitFollowUps`)로 피해 묶음에 들어가는데, 음파·포효의 밀림은 공격 출처가 아니라 그 길을 못 타고, 이 규칙이 그 자리를 잘못 채웠음.
  - 고친 것: 밀림 걸음을 **그 충격의 피해 묶음**(근원 열쇠 묶음)에 넣음. 피해 사건이 없는 충격만 새 묶음. 피격은 밀림 앞 피격(`CombatKnockbackLeadIns`)이라 바로 완료되고, 대상마다 자기 피격만 기다려 맞는 순간 함께 밀림(넉백과 같은 모양).
- **스피커 싱크 원인:** 부속 클립은 몸과 같은 시각에 시작하는데, 스피커 공격 클립(1.92초)은 쏘는 순간(뒤로 젖혔다 앞으로 꺾임)이 0.75초, 몸 공격 클립(3.08초)의 맞는 순간 이벤트는 1.875초라 1.125초 어긋남.
  - 고친 것: 도구가 스피커 공격 클립을 1.125초(24fps 27프레임) 뒤로 밀고 앞부분은 첫 자세로 둠(`AlignAttackSnap`, 메뉴 이름 끝에 "공격 싱크"). 원본 길이일 때만 밀고 민 길이면 건너뜀. 몸 이벤트 시각을 바꾸면 클립을 원본으로 되돌린 뒤 다시 돌려야 함. 피격 스피커 클립은 그대로.
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. 사용자가 메뉴를 한 번 더 돌려야 싱크가 적용됨.
- 반복 원인 정리(사용자 질문 "왜 자꾸 이런 현상인가"): "같은 순간" 묶음은 Core 피해 근원으로 정하고, 근원이 없는 밀림 걸음은 출처마다 따로 붙여 왔음 — 넉백류는 Core 이동 후속 연결로 자동, 죽음의 손 휩쓸기·용암 분출·낙석·백염·1장 보스는 사건 모양이 달라 기믹마다 붙이는 규칙을 하나씩 더함. "밀림 걸음은 그 유닛을 바로 앞에 때린 피해와 같은 묶음" 규칙이 한 곳에 없어, 새 기믹마다 다시 짜다 틀릴 수 있음(이번이 그 경우).

### 5.4 음파 충격 큐 창구 (2026-11-21, 사용자 "열 따라 이펙트 창구만 열어놔봐")

- 지금까지 음파 충격 때 나오는 이펙트는 보스 공격 표시(`CombatAttack_Stage1Boss` Event1 = `Stage1Boss1`, 보스 몸 가운데) 하나뿐이고, 포효와 같았음.
- 한 것: 값 표 `Stage1BossVisual`에 칸 `waveImpactCues`(Data `WaveImpactCues`, 큐 검사는 다른 칸과 같은 `CombatCueEvent.Stage1Boss` — 시점 Start·자리 EventCell). 처리기 `CombatStage1BossEventHandler`가 음파 충격 조립에 열마다 이 큐를 붙임 — 시점 = 보스 공격 조립의 맞는 순간(첫 해제 신호, 피해·밀림과 같은 때, 카메라 흔들림과 같은 기준), 자리 = 열마다 보스 바로 아래 칸, 앞(+Z) = 보드 아래쪽(음파가 내려가는 방향). 처리기 생성 인자에 이펙트 창구(사건 Presenter 한 줄).
- 비워 둠(창구만): 기본 에셋 `Stage1BossVisual_Default`에는 큐 줄이 없음(칸이 없으면 빈 큐). 열을 따라 내려가는 모양은 이펙트 프리팹이 맡음 — Core 사건이 열이 어디서 멈췄는지(벽·잔해)는 주지 않아 칸마다 내기는 하지 않음.
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. 바뀐 파일 셋(`Stage1BossVisualDataSO.cs`·`CombatStage1BossEventHandler.cs`·`CombatSceneEventPresenter.cs`), 새 파일 없음.

### 5.5 발구르기 잔해 낙하를 낙석과 같은 창구로 (2026-11-21, 사용자 "잔해 떨어지는 연출 창구는 낙석이랑 똑같이")

- 전에는 잔해가 발구르기 순간 그 칸에 바로 나타나고 착지 큐만 났음(떨어지는 움직임 없음).
- 한 것:
  - 낙석의 돌 출발 자리 고르기(맵 능선 있으면 능선에서, 없으면 칸 위에서 곧게)를 공용 함수 `CombatRockfallDrops.For(field, landing, up)` 하나로 꺼냄. 낙석 충돌 처리기(`CombatRockfallEventHandler.AddDrop`, 호진님 줄)는 이 함수를 부르는 한 줄로 바뀜(동작 같음).
  - 발구르기(82): 사건 순간에는 발구르기 큐·소리만. 사실 반영 뒤(`TryBeginAfterFacts`) 잔해마다 낙석과 같은 낙하 조각(`CombatRockfallDropPiece`, 돌·낙하 시간·간격·크기·회전은 낙석 표현 설정 `RockfallVisual`)을 조립하고, 돌이 칸에 닿는 순간 잔해를 표시 사실에 더해 다시 그림(새 시간 없는 조각 `Presentation/Pieces/CombatInvokePiece.cs` + `.meta`는 Unity가 만듦) + 착지 큐(값 표 `debrisLandCues`)·착지 소리. 모두 닿으면 사건 완료. 시작하지 못하면 바로 보임.
  - 처리기 생성 인자에 낙석 표시 입구(사건 Presenter 한 줄 `ports.Rockfall`).
- 알아 둘 것: 떨어지는 것은 낙석 돌 프리팹이고, 닿는 순간 잔해 외형(`UnitVisual_Stage1Debris`)으로 바뀜(지금 둘 다 `smallrock (3)`, 크기는 낙석 돌 크기 범위라 조금 다를 수 있음). 능선이 없는 보스 맵에서는 낙석과 같이 "능선 없음" 경고가 한 번 남고 칸 위에서 곧게 떨어짐.
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. 공유: 호진님 낙석 줄 한 줄(미전달).
- **이어서 (같은 날, 사용자 "발구르기 → 낙석 발동 트리거"):** 닿는 순간까지 낙석 충돌과 같게 함.
  - 낙석의 "돌 하나 떨어뜨리기" 조립(낙하 조각 + 닿는 순간 충돌 큐 `RockfallVisual.ImpactCues` + 충돌 소리 `RockfallImpact`)을 새 `Playback/Support/CombatRockfallDropComposer.cs`(+ `.meta`는 Unity가 만듦) 한 곳으로 옮김. 낙석 처리기 `AddDrop`은 이것을 부르는 한 줄(호진님 줄, 동작 같음). 발구르기도 잔해마다 이것을 부르고, 낙하 조각 끝에 잔해를 표시 사실에 더함. 간격도 낙석 `DropIntervalSeconds`.
  - 걷은 것: 값 표 칸 `debrisLandCues`(Data·SO·기본 에셋 블록)와 소리 함수 `CombatEventSounds.Stage1DebrisLand`(계획 Tc.8의 소리 셋 중 하나). 잔해 착지 모습은 이제 낙석 표현 설정이 원본.
  - 발구르기 큐(`stompCues`)·발구르기 소리·잔해 부서짐(`debrisBreakCues`·소리)은 그대로 보스 값.

### 5.6 음파·포효 피격·밀림 타이밍 창구 (2026-11-21, 사용자 "음파 및 포효 공격에 대한 피격, 넉백 타이밍 조절 창구 열어줘")

- 전에는: 피격 = 보스 공격 클립의 맞는 순간(클립 이벤트 + 클립 묶음 이벤트 줄 지연, 음파·포효 공유), 밀림 = 맞는 순간 바로(밀림 앞 피격이 바로 완료).
- 한 것: 값 표 `Stage1BossVisual`에 칸 넷 "피격·밀림 타이밍 (초)" — `waveHitDelay`·`wavePushDelay`·`roarHitDelay`·`roarPushDelay`(모두 0 이상, 기본 0 = 지금과 같음).
  - 피격 지연: 공격 모양 `CombatAttackShape.HitDelay`(새 칸, `ForStage1Pattern`만 채움)를 근접 클립 조립의 맞는 순간(`CombatClipAttack.StrikeStart`)에 더함 → 해제·타격 신호가 늦어져 피해 숫자·피격·카메라 흔들림·음파 충격 큐가 함께 늦어짐. 보스 공격 표시의 Event1 이펙트는 클립 이벤트 그대로. 다른 공격은 0이라 그대로.
  - 밀림 지연: 새 `Playback/Support/CombatStage1PushHolds.cs`(+ `.meta`는 Unity가 만듦)가 결과 시작에 충격 ~ 짝 정산 사이 캐릭터 사건마다 그 패턴의 밀림 지연을 적어 두고, 밀림과 함께 가는 피격(`CombatHitStart.BeginPushHit`)이 그만큼 뒤에 사건을 완료 → 그 대상의 밀림이 그만큼 늦게 시작(대상마다 자기 피격 기준, 다른 대상은 안 기다림). 정산 판정 `CombatConcurrentGroups.IsStage1Settlement`를 internal로.
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. 기본 에셋은 고치지 않음(칸이 없으면 0).

### 5.7 패턴 동작 줄(발구르기 클립 창구) (2026-11-21, 사용자 "발구르기 애니메이션 창구 — 클립 묶음에")

- 특수 공격 줄은 스킬·특성 공격 전용(맞는 순간 해제·공격 표시·공격 소리)이라 쓰지 않고, 클립 묶음(`CombatUnitAnimationSO`)에 새 줄 목록 `motions`를 둠.
  - 새 `DataBaseSystem/Data/View/CombatPresentation/CombatUnitMotion.cs`(+ `.meta`는 Unity가 만듦): 열거 `CombatUnitMotionKey`(None 0·`Stage1Stomp` 1, 끝에만 더함), 입력 `CombatUnitMotionInput`(열쇠 + 공격 칸과 같은 모양의 동작), 값 `CombatUnitMotionData`.
  - 묶음 값 `CombatUnitAnimationData.Motions`·`TryGetMotion(key)`(같은 열쇠 두 줄 거절). 묶음 검사: 공격·피격·패턴 동작이 모두 비면 거절(전엔 공격·피격만 봄). 부트 규칙: 패턴 동작 이벤트 줄 겹침 검사(지연 허용).
  - 유닛 표시 창구 `TryGetMotionClip(id, key)`.
- 발구르기(82): 보스에게 `Stage1Stomp` 줄이 있으면 클립 채널을 빌려 그 동작을 재생하고, 첫 이벤트(+ 지연) = 발이 땅에 닿는 순간에 발구르기 큐(`stompCues`)·발구르기 소리·잔해 낙하(낙석 간격)를 시작. 줄이 없으면 사건 순간(지금과 같음). 발구르기 큐·소리는 사실 반영(`ApplyFacts`)에서 조립(`TryBeginAfterFacts`)으로 옮김 — 시작하지 못하면 바로 냄. 처리기 생성 인자에 유닛 표시 창구(사건 Presenter 한 줄).
  - 낙석 조립 `CombatRockfallDropComposer.Add`가 시작 시점을 `CombatPieceStart`로 받게 바꿈(낙석 = 조립 시작 + 간격, 발구르기 = 발 닿는 순간 + 간격). 낙석 처리기 한 줄(호진님 줄).
  - 음파 공격 실행(행동 실행)이 끝나야 다음 사건이 시작하므로 발구르기 동작은 음파 공격 클립이 끝난 뒤 이어서 재생됨.
- 에셋: 보스 묶음에는 아직 줄 없음(클립이 오면 `CombatUnitAnimation_Stage1Boss`의 Motions에 Stage1Stomp 줄 + 몸 클립·스피커 부속 클립·ClipStart/ClipEvent/ClipEnd 표식).
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음.

### 5.8 스피커 무기 롤백 (2026-11-21, 사용자 "무기로 추가했던거 무기 아님. 롤백. StageBoss1.Prefab 위치 0,0,0 맞추기")

- `Stage1Boss.prefab`: 스피커 FBX 인스턴스·그 stripped Transform·보스 루트의 붙인 오브젝트 항목·부모로만 쓰던 보스 루트 stripped Transform을 지움. 몸을 뒤로 민 두 줄(`BaseHumanBone`·몸 메시 z −0.61)을 지워 FBX 값 (0, 0, 0)으로(FBX 파일에서 두 오브젝트의 Lcl Translation 확인). 무기 전 판(`c4f79f2c5`)과 다른 점은 보스 모델 루트 위치 (0, 0, 0)(그 커밋에서 이미 바뀜)·이벤트 지점 칸 직렬화뿐.
- `UndeadBoss.controller`: 스피커 Idle 층·상태·상태 기계를 지움(무기 전 판과 같음).
- `CombatUnitAnimation_Stage1Boss.asset`: 공격·피격 칸 부속 클립을 비움.
- 남긴 것: 몸 클립 셋의 고정 배치 곡선 삭제(프리팹 값이 (0, 0, 0)이라 화면은 같음, 프리팹이 원본). 스피커 `.anim` 셋은 참조 0이 됨(지우지 않음, 경로가 보스 기준·공격 클립 1.125초 밀림 — 확성기 SP-a가 FBX에서 다시 복사). 도구 `Stage1BossSpeakerSetup`은 스피커를 찾지 못해 돌리면 바로 예외로 멈춤(바꾸는 것 없음) — 확성기 SP-a에서 다시 씀.
- 상태: **컴파일 무관(에셋만), Unity 확인 대기**, 새 시험 없음, 시험 변경 없음.
- 다음: 확성기 설계(설계 §7) 결정 Q-SP1~Q-SP3.

### 5.9 스피커 클립 시각 롤백 · 발구르기 줄 고침 (2026-11-21, 사용자 "Q-SP2: 음파 공격 시에 보스 본체는 공격 모션 X. 보스 공격 모션에 맞춘다고 미룬 속도도 롤백 / 발구르기는 AngryStomp, 내가 세팅했음")

- 도구 `Tool/Editor/Stage1BossSpeakerSetup.cs`를 다시 씀: 메뉴 `ProjectL > Animation > 1장 보스 확성기 준비 (클립 다시 복사·이벤트·프리팹)`(§5.10에서 이름 바꿈).
  - 스피커 FBX(`Resources/Characters/New/Enemy/Stage2Boss/Stage1_StandSpeaker.fbx`) 테이크 넷을 `CharacterClipCopier.Copy`로 같은 `.anim`에 덮어씀(GUID 유지). 보스 기준 경로(`Stage1_StandSpeaker/…`)와 1.125초 밀림이 FBX 원래대로 돌아감.
  - 새 파일 `StandSpeaker_Spawn_FromGround.anim`(나옴, 확성기 설계 SW11).
  - Idle 반복 켬·이벤트 없음, 공격 이벤트 셋(시작 0·쏘는 순간 0.75초·끝), 피격·나옴 이벤트 없음. 늘 덮어씀(시각은 도구 상수).
  - 옛 단계(보스 기준 경로 옮기기·레이어·Controller 층·묶음 부속·고정 배치 곡선·공격 밀기)는 걷음.
- 발구르기 줄(사용자가 넣음, `CombatUnitAnimation_Stage1Boss` `motions` 키 1 = `Stage1Boss_AngryStomp.anim`)에서 부트가 멈출 두 곳을 고침:
  - 줄 `animSpeed` 0 → 1(새 배열 줄은 직렬화 기본값 0으로 들어옴, `CombatClipMotion`이 양수만 받음).
  - `Stage1Boss_AngryStomp.anim`에 클립 표식이 없음 → 시작 0·`ClipEvent` 0.9583333초·끝 1.8333334초. 맞는 순간은 왼발 IK가 땅으로 돌아오는 프레임(23/24초) — 확인 대상(애니메이션 창에서 옮겨도 됨).
- 확성기 설계 §7 Q-SP2 결정 반영(SW14: 음파 때 보스 동작 없음, 맞는 순간 = 확성기 쏘는 순간, 충격 조립 새로).
- 상태: **컴파일 미확인**(도구 하나), 사용자가 메뉴를 돌려야 클립이 바뀜. 새 시험 없음, 시험 변경 없음. 커밋: 도구 `.cs`, 스피커 `.anim` 넷(+ 새 `.meta`), `Stage1Boss_AngryStomp.anim`(+ `.meta`), 묶음 에셋은 한 커밋.
- 다음: 확성기 Q-SP1·Q-SP3, P1~P8 → SP-a 나머지(확성기 프리팹) → SP-b → SP-c.

### 5.10 확성기 SP-a 에셋 (2026-11-21, 사용자 "A로, SP-a부터")

- 결정 기록: 설계 §7.3 Q-SP1 A·Q-SP3 A, Task 계획 §4.1.
- Ta.2 도구에 확성기 프리팹 만들기를 더함(`EnsurePrefab`, 처음 한 번만, 있으면 그대로): `Stage1Boss/Stage1BossSpeaker.prefab` = 스피커 FBX 인스턴스 루트, 위치·회전 0, 크기 1, 모든 오브젝트 레이어 6(Entity), FBX에 충돌체가 있으면 경고만. Animator는 FBX 그대로(컨트롤러 없음).
- 메뉴 이름을 `ProjectL > Animation > 1장 보스 확성기 준비 (클립 다시 복사·이벤트·프리팹)`로 바꿈. 이벤트를 넣은 클립은 dirty 표시.
- 상태: **컴파일 미확인**(도구 하나), 사용자가 메뉴를 돌려야 클립·프리팹이 생김(Ua, §4.1). 새 시험 없음, 시험 변경 없음. 화면 변화 없음(아직 아무도 확성기를 쓰지 않음).
- 커밋: 도구 `.cs`, 스피커 `.anim` 넷(+ 나옴 `.meta`), 확성기 프리팹(+ `.meta`)은 한 커밋. 발구르기 고침(§5.9)과 같은 커밋이어도 됨.
- 다음: Ua 확인 → SP-b.

### 5.11 확성기 SP-b 표시 (2026-11-22, 사용자 "Ua 문제 없음, SP-b")

- Tb.1 값 표 `Stage1BossVisual` 칸 여덟(SO·Data·기본 에셋): `speakerPrefab`(필수)·`speakerIdleClip`·`speakerAttackClip`(필수, 쏘는 순간은 클립 표식을 `CombatClipEvents.ReadTimings`로 읽어 `SpeakerAttackTimings`)·`speakerSpawnClip`(비우면 바로 나타남)·`speakerRowOffset` 0.5·`speakerInitialCount` 2(1~3, 최대 `MaxSpeakers` = Core 음파 최대 열 수)·`speakerMoveSeconds` 0.6·`speakerMoveSmooth` 켬. 기본 에셋은 확성기 프리팹(루트 fileID는 변형 프리팹 규칙 `원본 ID ^ 인스턴스 ID`로 구함 — 인스펙터에서 비어 보이면 끌어 넣기)·클립 셋을 가리킴.
- Tb.2 새 `Display/Map/FieldStage1BossSpeaker.cs`(MonoBehaviour, 모델 루트에 붙임): Idle 반복, 한 번 클립(나옴) 뒤 Idle 처음, `SampleAnimation`, 맡은 열 `Column`.
- Tb.3 새 `Display/Map/FieldStage1BossSpeakers.cs`: 자리 규칙 `PoseAt` 한 곳(보스 칸 가장 아래 줄 − 1 칸 표면 + 보스 쪽 보정 칸, 보드 아래쪽을 봄, 보스가 맨 아랫줄이면 그 칸 가운데), 수 맞추기 `Sync`(처음 수와 음파 열 수 중 큰 것, 최대 3·보드 열 수, 줄지 않음), 빈 열 중 무작위, 필드 루트 아래 월드 크기 그대로(`Instantiate(…, true)`), 지워진 모델은 목록에서 뺌.
- Tb.4·Tb.5: `FieldStage1BossPresenter.ShowWave`(진입·결과 끝 `Render`와 음파 예고 사건 79가 부름) 끝에서 `Sync` — 예고가 확성기보다 많은 열을 고르면 그 순간 나옴(Q-SP1 A). 첫 예고 전에도 보스를 알도록 `Stage1BossWarnings.From`이 예약이 없으면 음파 특성(`SoundWaveTraitStatusSnapshot`)을 가진 필드의 산 적을 보스로 찾음(포효 예보가 포효 특성으로 찾는 것과 같은 꼴, Core 자격 규칙은 베끼지 않음). 예약이 있으면 지금처럼 예약의 보스 ID이고, 그 보스가 필드에 없거나 죽었으면 보스 칸이 빔.
- 계획과 다른 점: 진입 연출이 있으면 경고 기믹은 보드 완성 때(`RevealBoard`) 보이지만 확성기는 유닛 등장 끝(`RevealUnits`)에 나오게 붙잡음 — `CombatEntryDeferredDisplay.Begin`이 `HoldSpeakers`, `RevealUnits`·`Cancel`이 `RevealSpeakers`(붙잡은 동안의 `Sync`는 마지막 값만 기억). 그렇지 않으면 보스보다 먼저 땅에서 나옴.
- Tb.6(Q-SP3 A): 보스 칸이 비는 그리기에서 모두 숨김. 전투가 바뀌면(`Clear`) 모두 지우고 다음에 다시 무작위.
- Tb.7: Factory 무변경(확성기는 1장 보스 표시가 값 표로 만듦).
- 화면: 1장 보스 전투에서 보스가 올라온 뒤 보스 바로 앞 줄 테두리에 확성기 둘이 땅에서 나와 Idle. 체력 절반 이하 뒤 음파 예고가 3열이면 하나 더 나옴. 음파 충격은 아직 보스 공격 클립 그대로(SP-c 전).
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. Unity 확인 Ub 대기.
- Ub 확인 목록: ① 부트 DB 생성 통과(값 표 칸·공격 클립 표식) ② 1장 보스 전투 진입 — 보스 등장이 끝난 뒤 확성기 둘이 나옴 연출과 함께 나오는지, 자리가 보스 바로 앞 줄과 보스 칸 사이 테두리인지, 보드 아래쪽을 보는지, 크기가 맞는지 ③ Idle이 반복되는지 ④ 확성기 위에 마우스를 올려도 아무것도 안 잡히는지 ⑤ 보스 체력 절반 이하에서 다음 음파 예고가 3열이면 하나 더 나오는지 ⑥ 보스를 쓰러뜨리면 사라지는지 ⑦ 1장 보스가 아닌 전투에는 안 나오는지.
- 커밋: 새 `.cs` 둘(+ `.meta`, Unity가 만듦), 바꾼 `.cs` 넷(`Stage1BossVisualDataSO`·`FieldStage1BossPresenter`·`CombatStage1BossCells`·`CombatEntryDeferredDisplay`), `Stage1BossVisual_Default.asset`은 한 커밋(값 표 코드와 에셋이 같이 가야 DB 생성 통과). SP-a 묶음(§5.9·§5.10)이 커밋 전이면 함께.
- 다음: Ub 확인 → SP-c(이동·공격·맞는 순간).

### 5.12 확성기 SP-c 재생 (2026-11-22, 사용자 "Ub 문제 없음, SP-c")

- Tc.1 새 조각 둘(`Presentation/Pieces/`): `CombatSpeakerMovePiece`(지금 자리 → 맡은 열 자리, 시작에 확성기 열을 도착 열로 바꿈, 부드럽게/일정 속도, 취소 = 도착 자리로 바로), `CombatSpeakerClipPiece`(공격 클립을 조각 시계로 — 신호 ClipStart·쏘는 순간(기준 이벤트 신호), 끝 = 클립 끝 표식, 끝·취소 = Idle). 확성기 부품에 바깥 시계 입구 셋(`BeginDriven`·`SetDrivenTime`·`EndDriven`).
- Tc.2 음파 충격(80)을 새 조립으로(`CombatStage1BossEventHandler.TryBeginWaveImpact`):
  - 틀 = 공격 시작의 새 입구 `CombatAttackStart.BeginStillArea`(행동 실행 + 출처 = 충격 사건, 완료 = 첫 해제, 보스 자세·클립 채널은 빌리지 않음 → 보스 Idle 그대로) + 해제 입구(출처 모두 해제).
  - 짝 짓기 `FieldStage1BossSpeakers.Pair`(필드 창구 `PairSpeakers`): 확성기·열을 x 순으로, 순서를 지키는 짝 중 가로 칸 합이 가장 작은 것. 남는 확성기는 Idle.
  - 확성기마다 이동(실행 시작) → 공격 클립(이동 끝), 해제 하나 = 첫 확성기 쏘는 순간 + `waveHitDelay`(피해·피격·밀림·밀림 지연은 지금 규칙 그대로).
  - 맡을 확성기가 없으면 경고 한 번 + 사건 시작 + 피격 지연에 해제.
- Tc.3 카메라 흔들림 = 해제 순간(`CombatBossCameraPieces`, 줌 없음). 보스 공격 소리 줄 = 첫 확성기 공격 클립 기준(공격 시작 새 입구 `AddAttackerSounds` — 시작 = 클립 시작, Event1 = 쏘는 순간, 접촉 첫 피격 = 해제, 끝 = 클립 끝, 공격 칸 큐 이펙트·흔들림은 붙이지 않음).
- Tc.4 음파 충격 큐 `waveImpactCues` = 해제 순간 공격한 확성기마다 그 확성기 자리(옛 열 맨 위 칸 자리 걷음). 값 표 설명·툴팁(충격 큐·피격 지연)을 확성기 기준으로 고침.
- Tc.5 취소·결과 끝: 조각 취소가 도착 자리·Idle로, 결과 끝 다시 맞추기는 바뀐 열의 자리(같은 자리).
- 포효(85)는 그대로(보스 범위 공격 조립, `TryBeginRoarImpact`로 이름만 나눔). 보스 클립 묶음의 음파 특수 줄은 이제 음파 동작에 쓰이지 않음(소리 줄 고르기의 열쇠로만).
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. Unity 확인 Uc 대기.
- Uc 확인 목록: ① 음파 충격 때 보스가 공격 동작 없이 Idle인지 ② 확성기가 맡은 열로 함께 미끄러져 가서(0.6초) 함께 쏘는지, 엇갈려 지나가지 않는지 ③ 쏘는 순간(0.75초) 대상 피해 숫자·피격·밀림이 나오는지, 밀림이 피격과 함께인지(`wavePushDelay` 0) ④ `waveHitDelay`를 올리면 그만큼 늦게 맞는지 ⑤ 카메라 흔들림·음파 소리가 쏘는 순간 근처인지 ⑥ `waveImpactCues`에 이펙트를 넣으면 확성기 자리에서 나오는지 ⑦ 쏜 뒤 확성기가 그 열에 남고 다음 음파 때 거기서 출발하는지 ⑧ 열이 확성기보다 적으면 남는 확성기가 가만히 있는지 ⑨ 포효는 지금처럼 보스 공격인지.
- 커밋: 새 `.cs` 둘(+ `.meta`), 바꾼 `.cs` 일곱(`FieldStage1BossSpeaker`·`FieldStage1BossSpeakers`·`ICombatStage1BossField`·`FieldStage1BossPresenter`·`CombatAttackStart`·`CombatStage1BossEventHandler`·`Stage1BossVisualDataSO`). SP-b와 같은 커밋이어도 됨.
- 고침(2026-11-22 사용자 보고 `InvalidOperationException: [CombatComposition] 출처 완료 조립의 항목은 기다리지 않습니다`): 확성기 이동·클립 항목에 기다림 표시(`waits: true`)를 단 것이 원인 — 출처 완료(Gate) 조립은 항목 기다림을 받지 않음. 표시를 뺌(보스 공격 조립의 클립 항목과 같음, 실행은 모든 항목이 끝날 때까지 돎). 컴파일 미확인.
- 다음: Uc 확인 → SP-d(폴더 배치 안내·설계 구현 메모·공유·묶음 끝 검토).

### 5.13 음파·포효 피격·밀림을 맞는 순간에 (2026-11-22, 사용자 "ClipEvent 2프레임으로 했는데 기존이랑 같은거 보면 어디선가 고정" → "고쳐")

- 원인(코드 대조): 충격(80·85)은 공격 그룹이 없어 후속 대응(`CombatHitFollowUps`)이 출처를 열지 않았음 → ① 충격 조립의 모두 해제(`CombatHitGate.ReleaseAll`)가 풀 대상이 없어 "첫 유효 해제"로 세지 않고, 사건 완료가 출처 전체 종료(확성기 ClipEnd 1.9167초·보스 클립 끝)까지 밀림 → 피해 사건도 그때 시작 ② 밀림 걸음은 Gate 규칙 1(대응되지 않은 이동)로 같은 때까지 기다림. 그래서 ClipEvent·`waveHitDelay`를 바꿔도 피격·밀림이 늘 클립 끝에 났음. SW-c 문서의 "맞는 순간(첫 해제)이 사건 완료"(TP-7)·§5.3 "밀림을 피해 묶음에 넣어 피격과 동시에"는 이 때문에 지켜지지 않았음(포효도 같음).
- 고침:
  - `CombatHitFollowUps.Begin`: 충격부터 그 정산(81·86, `CombatConcurrentGroups.IsStage1Settlement`) 전까지의 캐릭터 사건(피해·사망·밀림 걸음)을 그 충격의 후속으로 대응(`AddStage1FollowUp`, 늘 히트로 풀림, 보스 자신은 해제 대상 아님). 모두 해제가 대상을 풀어 사건 완료 = 맞는 순간, 피격·밀림이 Gate 규칙 2로 그 순간 시작.
  - `CombatHitGate.CanBegin` 규칙 1: 활성 충격의 정산은 출처 전체 종료까지 기다림. 정산은 묶음 밖 장벽이라 그 뒤 사건(잔해 제거·발구르기 = 새 행동 실행 등)도 충격 연출 꼬리와 겹치지 않음(겹치면 "이전 행동 실행이 아직 끝나지 않았습니다" 예외).
  - `CombatEventTypeTable` 1장 보스 줄 주석.
- 바뀌는 화면: 음파 = 첫 확성기 ClipEvent + `waveHitDelay`에 피해 숫자·피격·밀림(밀림 지연은 그 뒤), 포효 = 보스 클립 ClipEvent + `roarHitDelay`. 정산(경고 끄기)·잔해 제거·발구르기는 지금처럼 클립 끝 뒤.
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. 바꾼 `.cs` 셋(`CombatHitFollowUps`·`CombatHitGate`·`CombatEventTypeTable`, 우리 줄). Unity 확인 대기.
- 확인 목록: ① 음파 — 확성기 ClipEvent를 옮기면 피해 숫자·피격·밀림이 같이 움직이는지 ② `wavePushDelay`를 올리면 밀림만 늦는지 ③ 포효 — 보스 클립 ClipEvent에 맞고 밀리는지 ④ 음파 뒤 경고가 확성기 공격이 끝난 뒤 꺼지는지, 발구르기가 이어 나올 때 예외 없이 확성기 공격 뒤에 시작하는지 ⑤ 맞을 유닛이 없는 음파도 멈추지 않는지.

### 5.14 확성기 SP-d 마무리 (2026-11-22, 사용자 "Uc 문제 없음, SP-d 진행해")

- Uc 문제 없음(사용자, §5.12 목록 + §5.13 고침).
- 문서: 폴더 배치 안내(갱신 줄, `Display/Map/`·`Playback/Handlers/`·`Playback/Support/`·`Presentation/Pieces/` 예시 — SW 파일도 함께, §2 규칙 줄 둘: View 전용 필드 물체·공격 그룹 없는 패턴 충격의 맞는 순간), 설계 §7.7 구현 메모, 공유(미전달) 새 [1장 보스 공유](../handoffs/2026-11-22-combat-stage1-boss-pattern-view-share.md)(민형님 = SW 연결 줄, SP는 Factory 무변경 / 호진님 = 새 표 `Stage1BossVisual` 칸 전체·필드 색 둘·외형 둘·클립 묶음 `motions`·낙석 줄 둘). SW-d의 현강님·천명님 공유와 호버·미리 만들기 코드는 남음.
- 묶음 끝 검토(새 에이전트 하나, 정적, SP-a~SP-c + §5.13): 컴파일 오류 후보 0, 높음 0, 중간 3, 낮음 11, 약 7.9(SSOT 7.0·SOLID 7.5·FW 9.0·독립성 7.5·캡슐화 7.5·C#/Unity 8.5·If/Tick 8.5). 교착 없음·아무도 안 맞는 충격·행동 실행 배타(정산 붙잡기가 발구르기 예외 길을 막음)·`Pair`·진입 보류 순서는 맞음으로 확인.
  - M1(숨은 멈춤): 음파 충격의 보스 공격 소리 줄은 보스 음파 클립 동작으로 줄을 맞추는데(`AddAttackerSounds` → `AttackSoundsFor`), 시점 표에는 확성기 클립의 Start·Event1·FirstHit·End만 있음 → 소리 줄이 Event2를 쓰면 부트는 통과하고 충격 때 "없는 기준 시점" 예외. 지금 에셋은 Event1이라 안 드러남.
  - M2: "충격 ~ 정산" 구간 판정이 셋(`AttachStage1Pushes`·`CombatStage1PushHolds.Begin`·`CombatHitFollowUps.Begin`)이고 후속 대응만 행동 시작에서도 끊음 → 하나만 바뀌면 §5.13 증상이 돌아옴.
  - M3: 범용 Gate·후속 대응 안에 1장 보스 형식 판정(꼬리 보스 같은 꼴이 생길 때마다 갈래가 늘어남) → 사건 형식 표 열(패턴 출처를 엶·그 출처를 닫는 정산)로.
  - 낮음: L1 구간 안 추가 공격 피해가 충격에 맺힘, L2 `MaxSpeakers` 3이 Core 상한 사본, L3 쏘는 순간 도구 상수 0.75 ≠ 에셋 0.5417(메뉴를 다시 돌리면 덮임), L4 진입 취소가 기억한 값으로 확성기를 세움(문서와 어긋남, 코드 확인), L5 확성기 열을 조각이 직접 바꿈·경고 창구가 MonoBehaviour를 냄, L6 처리기 음파 조립 약 50줄·작업 목록 공유, L7 `Release`의 중복 지우기·쓰지 않는 `Speakers`·`IsPlayingOnce`·`SpeakerPoseAt`만 해제 검사 없음, L8 클래스 문서가 구조체 위에, L9 전역 난수, L10 확성기가 없으면 소리·흔들림도 빠짐(문서에 없음), L11 예약 전 보스 찾기가 첫 적.
- 상태: 문서만 바뀜, 코드 변경 없음. 검토 반영은 사용자 결정 대기.

### 5.15 묶음 끝 검토 권장 반영 (2026-11-22, 사용자 "권장대로 반영")

- M2·M3·L1 패턴 충격 구간을 형식 표와 판정 하나로:
  - 사건 형식 표 새 칸 둘: `opensPatternSource`(80·85)·`closesPatternSource: e => e.Impact`(81·86), 질문 `OpensPatternSource`·`ClosesPatternSource(e, source)`.
  - 구간 판정 하나 `CombatConcurrentGroups.PatternWindowEnd`(충격 뒤 ~ 그 정산·다음 행동 시작·결과 끝 중 먼저 오는 곳 앞). 밀림 묶음(`AttachStage1Pushes` → `AttachPatternPushes`, `IsStage1PushStep` → `IsPatternPushStep`)·밀림 지연 `CombatStage1PushHolds`·후속 대응 `CombatHitFollowUps`(`AddStage1FollowUp` → `AddPatternFollowUp`)가 함께 부름. `IsStage1Settlement` 삭제, Gate 규칙 1은 `ClosesPatternSource(item, _source)`.
  - L1: 후속 대응은 충격에서 출처 목록을 비우고, 구간 안에서 연 하위 출처(추가 공격 시작)의 근원이 있는 사건은 그 하위 출처에 맺음(`BelongsToOpenSource`).
  - 계획과 다른 점: 밀림 묶음·밀림 지연의 구간도 이제 다음 행동 시작에서 끊김(전에는 정산까지만 봄 — Core 계약상 그 사이에 행동 시작이 없어 화면은 같음).
- M1: 음파 충격의 보스 공격 소리 줄(`CombatAttackStart.AddAttackerSounds`)을 보스 클립 동작 없이 맞춤 → Event1~5 줄이 모두 Event1(확성기 쏘는 순간)로 옮겨져, 시점 표에 없는 기준 시점 예외가 나지 않음. 특수 줄은 공격 표시 고르기에만.
- L3: 확성기 준비 도구가 공격 클립에 이미 있는 `ClipEvent` 시각을 지킴(없을 때만 0.75초) — 메뉴를 다시 돌려도 옮긴 값이 덮이지 않음. 쏘는 순간의 원본 = 클립 표식.
- L4: 진입 취소는 확성기 붙잡음만 풂(`FieldStage1BossSpeakers.Unhold`·`FieldStage1BossPresenter.DropSpeakerHold`), 새로 세우지 않고 다음 그리기가 맞춤.
- L7: `FieldStage1BossPresenter.Release`의 중복 지우기·`FieldStage1BossSpeakers.Release`·`Speakers`·`FieldStage1BossSpeaker.IsPlayingOnce` 삭제, `SpeakerPoseAt`에 해제 검사.
- L8: `FieldStage1BossSpeakers` 클래스 문서를 클래스 위로(구조체 위에 붙어 있었음). L10: 확성기가 없을 때 소리·흔들림·충격 큐도 없음을 처리기 문서에.
- 그대로: L2(`MaxSpeakers` 3)·L5(열 배정·경고 창구)·L6(처리기 길이)·L9(전역 난수)·L11(예약 전 보스 찾기).
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. 바꾼 `.cs`: `CombatEventTypeTable`·`CombatConcurrentGroups`·`CombatStage1PushHolds`·`CombatHitFollowUps`·`CombatHitGate`·`CombatAttackStart`·`FieldStage1BossSpeakers`·`FieldStage1BossSpeaker`·`FieldStage1BossPresenter`·`CombatEntryDeferredDisplay`·`CombatStage1BossEventHandler`·도구 `Stage1BossSpeakerSetup`(모두 우리 줄).
- Unity 확인: ① 부트·1장 보스 전투 진입 ② 음파·포효 피격·밀림이 지금처럼 맞는 순간(Uc ③④ 다시) ③ 음파 소리가 쏘는 순간 ④ 메뉴를 다시 돌려도 공격 클립 ClipEvent가 그대로인지 ⑤ 진입 연출 중 다시 들어가거나 진입을 건너뛸 때 확성기가 두 번 나오지 않는지.

### 5.16 SW-d 마무리 (2026-11-22, 사용자 "SW-d 진행")

- Td.1 호버(설계 SW7): 음파 열 칸·포효 칸에 설명. 칸 판정은 경고 표시와 같은 `CombatStage1BossCells.IsWaveCell`·`IsRoarCell`(보스 칸은 뺌), 수치는 보스의 Core 특성 설정 `CombatStateData.TraitSettings.For(보스)` — 음파 `SoundWaveTraitSpec.Damage`·`DistanceCells`, 포효 `KnockbackTraitSpec.DistanceCells`(없으면 0, Core `Stage1Roar`와 같음). 새 `Input/Assist/CombatStage1BossHoverFact.cs`(`.meta`는 Unity가 만듦), `CombatEnvironmentText`(생성 인자 `stage1Boss`·`characters`, 보스가 필드에 없거나 죽으면 설명 없음, 한 칸이 둘에 들면 둘 다), `CombatEnvironmentDescriptions` 틀 둘, `CombatEnvironmentTokenBindings.Stage1Wave`·`Stage1Roar`, Factory 연결 줄(`CombatEnvironmentDescriptionFactory` 틀 둘, `CombatSceneInputFactory.CreateEnvironmentHover` 인자 `characters`). 틀 = 값 표 `waveWarningDescription`·`roarWarningDescription`(에셋에 이미 있음, 토큰 맞음), 이름 = `waveDisplayName`·`roarDisplayName`.
  - 계획과 다른 점: 계획은 "`CombatSceneInputFactory` 생성 인자 하나"였는데, 보스 칸·특성 설정을 읽으려 캐릭터 읽기(`sources.Characters`)도 넘김(인자 둘).
- Td.2 미리 만들기(설계 SW8): 셀 캐릭터 중 음파 특성(`CombatStage1BossCells.HasSoundWave` — 예약 전 보스 찾기와 공유)이 있으면 잔해(키 30) 2개. 잔해는 구조물이라 구조물 HUD 자리로 만들어야 해서 `CombatPrewarmPlan.StructureCounts`·`FieldUnitPresenter.Prewarm(counts, structureCounts)`(`PrewarmKeys(…, isStructure)`), `CombatSceneDisplay` 한 줄. 계획과 다른 점: 구조물 칸을 따로 둠(유닛 자리로 만들면 HUD 자리가 어긋남).
- Td.3 문서: 폴더 배치 안내(SP-d에서 함께 + `CombatStage1BossHoverFact`), 사운드 작업자 안내(§3 1장 보스 줄 다섯·§6 새 슬롯 요청 `Stage1Stomp`·`Stage1DebrisBreak`·낙석 착지 설명 정정 — 돌마다 남, 제목), 이펙트·소리 창구 안내(§1.3 1장 보스 줄·§3 지금 값, 제목).
- Td.4 공유(모두 미전달): 현강님 사건 소리 메모 §11, 천명님 Core 전달 문서 §79(제목 갱신, 요청 없음, 설계 §5 확인 둘), 1장 보스 공유 메모(Factory 줄 보강). 민형님·호진님은 SP-d 공유 메모에 있음.
- Td.5 묶음 끝 검토(새 에이전트, 정적, SW-d + §5.15 반영분): 컴파일 오류 후보 0, 높음·중간 0, 낮음 9, 약 8.4(SSOT 8.5·SOLID 8.0·FW 9.0·독립성 8.5·캡슐화 8.0·C#/Unity 8.5·If/Tick 8.5). 설명 틀 토큰·수치 출처·호버 경계·미리 만들기 HUD 자리·패턴 없는 결과의 동작·교착 없음·취소 뒤 확성기가 빠지지 않음은 맞음으로 확인.
  - 낮음: ① 설명 함수의 `RequiresValues ? fact ?? throw : null` 갈래가 의미 없음(사실을 늘 먼저 만듦)·`wave.IsActive` 겹침 ② "필드에 산 보스" 판정 세 곳(`TryGetBoss`·`Stage1BossWarnings.From`·`IsWaveBoss`) ③ 토큰 이름 → 특성 칸 대응이 특성 설명과 두 벌(파일 규칙상 받아들임) ④ 밀림 지연이 패턴별 형식 switch(새 패턴을 더할 곳이 하나 더) ⑤ 구간 안 하위 출처의 넉백 걸음(근원 없음)이 충격에 맺힘 ⑥ `PatternWindowEnd`가 다음 패턴 충격에서 끊지 않음 ⑦ 도구 설명이 ClipEvent 지키기 전 문구 ⑧ `FieldUnitPresenter.Prewarm` XML에 `structureCounts` 줄 없음 ⑨ 미리 만들기 판정 범위가 설계 문구(필드)보다 넓음(해 없음).
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. 검토 반영은 사용자 결정 대기.
- Ud 확인: ① 부트·1장 보스 전투 진입(설명 틀 조립 통과) ② 음파 경고 열 칸 호버 — 이름 "음파 예고", 피해·밀치기거리 숫자가 보스 특성 값과 같은지, 보스 칸에는 안 나오는지 ③ 포효 칸 호버 — 밀치기거리 ④ 음파 열과 포효 칸이 겹친 칸은 설명 둘 ⑤ 보스를 쓰러뜨린 뒤 경고 칸 설명이 사라지는지 ⑥ 첫 발구르기 때 잔해가 나타나며 끊김이 없는지, 잔해 HUD 자리가 맞는지 ⑦ 인계 문서 확인 다섯 줄 전체.

### 5.17 SW-d 검토 낮음 권장 반영 (2026-11-22, 사용자 "권장대로 반영")

- ① 경고 칸 설명 함수 `Stage1Wave`·`Stage1Roar`의 의미 없는 갈래(`RequiresValues ? fact : null`)를 지우고 `Format(fact)` 하나로. 환경 설명의 음파 `IsActive` 검사(판정 함수 안과 겹침)를 지움.
- ② "필드에 살아 있는 보스" 판정 원본 `CombatStage1BossCells.IsOnFieldAlive` 하나 — 경고 표시(`Stage1BossWarnings.From`·`IsWaveBoss`)와 호버(`CombatEnvironmentText.TryGetBoss`)가 부름.
- ⑥ `PatternWindowEnd`가 다음 패턴 충격에서도 끊음(정산이 빠져도 앞 구간이 다음 충격을 삼키지 않게).
- ⑦ 확성기 준비 도구 설명을 ClipEvent 지키기에 맞춤(예전 밀린 표식이 남은 클립은 손으로 옮겨야 함을 적음). ⑧ `FieldUnitPresenter.Prewarm` XML에 `structureCounts`.
- ④ 문서: 지연 값이 있는 새 패턴은 밀림 지연(`CombatStage1PushHolds`) 값 고르기에도 한 줄(형식 표 `OpensPatternSource` 설명·그 switch 주석·폴더 배치 안내 규칙 줄). ⑨ 문서: 잔해 미리 만들기는 셀 캐릭터 전체를 봄(설계 문구 "필드"와 결과 같음, `CombatPrewarmPlan` 설명).
- 그대로: ③(토큰 연결 두 벌 — 파일 규칙에 맞음)·⑤(구간 안 하위 출처의 넉백 걸음이 충격에 맺힘 — 지금 조합에선 생기지 않음, 기록만).
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. Ud 확인 목록은 §5.16 그대로.
- 커밋 묶음(사용자): SP-a~SP-d·§5.13·§5.15~§5.17 코드는 한 묶음으로 커밋 가능(새 `.cs` 다섯 — `FieldStage1BossSpeaker`·`FieldStage1BossSpeakers`·`CombatSpeakerMovePiece`·`CombatSpeakerClipPiece`·`CombatStage1BossHoverFact` + `.meta`, 확성기 프리팹·`StandSpeaker_Spawn_FromGround.anim`·`Stage1Boss_AngryStomp.anim`(+ `.meta`), 값 표 코드와 `Stage1BossVisual_Default.asset` 한 커밋). 로컬 시험용 `Unit_Stage1Boss.asset`·`Combat_LD_P35.asset` 변경은 빼기. 같은 파일에 다른 세션(꼬리 보스)의 변경이 섞였는지 커밋 때 hunk로 확인.
- Ud 문제 없음(2026-11-22 사용자, §5.16 목록 + §5.17 반영분) — 1장 보스 패턴 View 계획(SW-a~SW-d·SP-a~SP-d) 끝. 남은 것: 사용자 커밋, 공유 메모 전달(1장 보스 공유·현강님 §11·Core 전달 문서 §79).

### 5.18 음파 충격 이펙트 — 민형님 `SoundWindEffect` 등록·연결 (2026-11-22, 사용자 "SoundWindEffect EffectTable 등록해주고 이거")

- Render 이펙트 등록(민형님 영역, 사용자 지시): `EffectType` 끝 `SoundWind = 49`, 표 항목 `RenderGroup/EffectTable/Items/SoundWind.asset`(+ `.meta`, 풀 처음 0·최대 32), `EffectDataTable` 한 줄.
- 프리팹 `Script/Render/Effect/AttackEffect/Stage1BossSpikerAttack/SoundWindEffect.prefab`(민형님 `2026210a4`) 루트에 `ParticleStopNotifier`(Wait For Children 켬)를 더함 — 이펙트 시스템이 등록된 프리팹마다 루트에 이것을 요구해(`EffectSystem.ValidateEffectData`) 없으면 부트가 멈춤. 자식 파티클 셋이 루트(수명 0.5초)보다 늦게 끝날 수 있어 기다림을 켬.
- 음파 충격 큐(`Stage1BossVisual_Default.waveImpactCues`) 한 줄: `SoundWind`·Start·EventCell·위치 보정 (0, 1.69, 0)·회전 보정 (−90, 180, 0)·끝 = 시간 1.375초.
  - 회전: 프리팹은 루트 (−90, 0, 0)으로 저작돼 바람이 로컬 +Y(저작 장면의 월드 −Z)로 감. 창구는 프리팹 루트 회전을 큐 자리 회전으로 덮으므로, 큐 자리 +Z(음파가 내려가는 쪽)로 가면서 위아래는 저작 그대로이게 (−90, 180, 0).
  - 높이 1.69: 저작 루트 높이를 그대로 옮긴 **임시 값** — 확성기 입 높이에 맞춰 사용자가 고침(앞뒤는 z).
  - 끝 1.375초 = 쏘는 순간(0.5417초)부터 확성기 공격 클립 끝(1.9167초)까지. 프리팹 파티클이 모두 반복이라 자연 끝은 쓰지 않음(쓰면 끝나지 않는 이펙트 경고가 남고 다음 음파까지 계속 남).
- 코드 변경: `EffectType.cs` 한 줄뿐. **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. Unity 확인: 부트 통과(이펙트 검사), 음파 때 확성기마다 바람이 열을 따라 아래로 가는지, 높이·앞뒤, 클립 끝쯤 사라지는지.
- 커밋 묶음: `EffectType.cs`·표 항목(+ `.meta`)·`EffectDataTable`·프리팹은 한 커밋(값만 있고 항목이 없으면 첫 재생 때 멈춤, 항목만 있고 알림 컴포넌트가 없으면 부트가 멈춤). `Stage1BossVisual_Default.asset`은 그 커밋과 같거나 뒤.

### 5.19 음파 바람을 투사체로 (2026-11-23, 사용자 "스피커 이펙트, 180도 돌려야하고 투사체라는데?" → 결정: 이펙트를 열 따라 옮김 · 바람이 닿을 때 피격)

- 회전 보정 (−90, 180, 0) → (−90, 0, 0)(사용자 확인 — 프리팹 루트 저작 회전과 같음). 프리팹은 파티클 몸을 그리지 않고(Render Mode None) 월드 공간 꼬리만 그려, 받침이 움직여야 바람 자국이 남는 투사체 꼴.
- 값 표 `Stage1BossVisual` 새 칸 넷 — `waveWindEffect`(Empty = 옛 길: 쏘는 순간 모두 함께 맞음)·`waveWindOffset`(확성기 기준, +Z = 음파 쪽)·`waveWindRotation`·`waveWindSpeed`(월드 단위/초, 기본 12). 에셋: 음파 충격 큐의 `SoundWind` 줄을 이 칸으로 옮김(보정 (0, 1.8, 2)은 사용자 값, 회전 (−90, 0, 0)), `waveImpactCues`는 비움.
- 새 조각 `Presentation/Pieces/CombatSoundWindPiece`(+ `.meta`) — 시작에 확성기 자리(+ 보정)에서 이펙트(따라가지 않는 받침, 부르는 쪽이 거둠)를 내고 `Hit` 신호(떠나는 순간), 일정 빠르기로 열 끝(줄 0 칸의 바깥 테두리, 출발 높이)까지 손잡이 `MoveTo`, 지나가는 접촉 진행률마다 그 대상 해제, 끝에 남은 접촉 해제 뒤 방출만 멈춤(꼬리는 수명대로 사라짐). 취소면 해제 없이 거둠.
- 음파 처리기 `CombatStage1BossEventHandler.TryBeginWaveImpact` — 확성기마다 바람 조각을 그 공격 클립의 쏘는 순간 + `waveHitDelay`에 넣음, 접촉 = 그 열의 음파 칸(`CombatStage1BossCells.IsWaveCell`)에 선 필드 유닛(보스 제외)마다 칸 가운데까지 간 비율(출발 자리보다 뒤면 0). 바람이 닿지 못한 대상은 가장 긴 바람이 끝날 때 모두 해제(안전망). 카메라 흔들림·보스 공격 소리 FirstHit = 첫 바람 시작(떠나는 순간). 음파 충격 큐는 확성기마다 그 클립의 쏘는 순간 + 지연(옛 "첫 해제 순간"과 같은 때). 바람 없으면 옛 길 그대로.
- `CombatAttackStart.BeginStillArea`에 대상 하나 해제 입구 `out Action<EntityId> releaseTarget`(Gate `Release(source, target)` — 첫 해제가 사건 완료라 사건 완료 = 첫 접촉).
- 정한 것(확인 대상): 바람 끝 = 보드 끝(벽·잔해가 음파를 막는 자리는 Core 규칙이라 베끼지 않음 — 막힌 뒤로도 날아감), 접촉 = 칸 가운데, 빠르기는 일정(완급 곡선 없음), `waveHitDelay`의 뜻 = 쏘는 순간 → 바람 출발. 정산(81)은 Gate가 충격 연출 끝까지 붙잡아 발구르기는 가장 긴 바람이 끝난 뒤.
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음. Unity 확인: 바람이 확성기 입에서 나와 열을 따라 보드 아래쪽으로 가는지(방향·높이), 대상이 바람이 닿는 순간 맞고 밀리는지(가까운 대상 먼저), 끝에서 꼬리가 자연스럽게 사라지는지, 확성기가 여럿이면 열마다 따로 가는지, 발구르기가 바람 뒤에 오는지, `waveWindEffect`를 Empty로 하면 옛 동작인지.
- 커밋: 값 표 코드(`Stage1BossVisualDataSO.cs`)와 `Stage1BossVisual_Default.asset`은 한 커밋, 새 `.cs` + `.meta`, `CombatAttackStart.cs`·처리기와 함께.

### 5.20 확성기는 예고 때 예고 열로 (2026-11-23, 사용자 보고 "확성기 생성 위치가 초기에 이상하고, 다음 음파 예고 위치에는 이동하지 않음" → "예고 때 이동으로 고쳐", 설계 §7.8 SW17)

- 원인: 설계 SW11(처음 열 = 무작위)·SW13(충격 때만 이동)대로였다. 예고·결과 끝의 `Sync`는 확성기 수만 예고 열 수에 맞추고 위치는 각자 옛 열에 다시 세웠다.
- 바꾼 것(모두 우리 줄):
  - `Display/Map/FieldStage1BossSpeaker` — 예고 이동 `MoveTo(pose, seconds, smooth)`(Update에서 프레임 시간으로, 이미 그 자리면 바로 세움)·`Place`(가는 중이면 도착 자리만 바꿈)·`StopMove`·`IsMoving`.
  - `Display/Map/FieldStage1BossSpeakers.Sync(bossCells, waveColumns, mapper, move)` — 열 수 대신 열 목록. 지금 확성기를 `Pair`로 예고 열과 짝짓고(바뀐 열은 `move`면 걸어감), 모자란 만큼 맡을 확성기가 없는 예고 열(x 순) → 빈 열 무작위 순으로 나옴(`Spawn(column, pose)`·`PickFreeColumn`이 기다리는 예고 열을 뺌), 짝 없는 확성기는 제자리. 진입 보류는 열 목록을 기억하고 `Reveal`은 걷지 않음.
  - `ICombatStage1BossField.ShowWave`·`FieldStage1BossPresenter.ShowWave` 끝 인자 `moveSpeakers` — 결과 끝 `Render`는 false, 처리기 예고(`ShowWaveWarning`)는 true.
  - `Playback/Handlers/CombatStage1BossEventHandler.TryBeginWaveImpact` — 모든 확성기가 맡은 열에 서 있으면 이동 조각 시간 0(바로 쏨), 아니면 옛 길(모두 `speakerMoveSeconds`).
  - `Presentation/Pieces/CombatSpeakerMovePiece.Begin` — 남은 예고 이동을 `StopMove`로 넘겨받음.
- 정한 것(확인 대상): 처음 나올 때 예고 열은 x 순으로 채움, 예고 이동은 충격 이동과 같은 값(`speakerMoveSeconds`·`speakerMoveSmooth`), 예고가 열을 줄이면(후보 부족) 남는 확성기는 제자리.
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음, Factory 무변경. Unity 확인: ① 보스전 진입 직후 확성기가 첫 예고 열에 나오는지 ② 음파 뒤 다음 플레이어 턴 예고 때 확성기가 새 예고 열로 걸어가는지(열이 같으면 그대로) ③ 충격 때 걷지 않고 바로 쏘는지 ④ 보스 체력 절반 뒤 3열 예고에서 셋째 확성기가 남은 예고 열에 나오는지 ⑤ 예고 이동 도중 결과가 끝나도 이동이 끊기지 않는지.

### 5.21 처음 확성기 열 지정 (2026-11-23, 사용자 "보스 컷씬에서 무작위 처음 위치가 보스 얼굴을 가리는 등 연출이 망가짐 → 초기 위치 지정", 설계 §7.9 SW18)

- 원인: 보스 등장(진입 연출·컷씬) 때는 음파 예고가 아직 없어(예고는 플레이어 턴 시작) SW17 뒤에도 처음 확성기는 무작위 열이었다.
- 바꾼 것(모두 우리 줄):
  - `Stage1BossVisualDataSO.cs` — 칸 `speakerInitialCount` → `speakerInitialColumns`(`int[]`, 보스 가운데 열 기준 칸 차이, 기본 {−2, 2}), Data `SpeakerInitialColumns`(1 ~ 3개·중복 금지 검사 `CopyInitialColumns`), `speakerMoveSeconds` 툴팁(SW17 뜻으로).
  - `Stage1BossVisual_Default.asset` — `speakerInitialCount: 2` → `speakerInitialColumns: feffffff02000000`(= [−2, 2]). **코드와 한 커밋**(코드만이면 칸이 비어 부트 DB 생성이 멈춤).
  - `FieldStage1BossSpeakers.Sync` — 처음 수 = 목록 개수, 나오는 차례 = 맡을 확성기 없는 예고 열 → 처음 열(`NextInitialColumn`, 보드 밖이면 경고 한 번) → 빈 열 무작위, 보스 가운데 열 `CenterColumnOf`.
- 정한 것(확인 대상): 열은 보드 절대 열이 아니라 보스 기준 칸 차이, 보드 밖은 멈추지 않고 경고 뒤 무작위, 예고가 이미 있으면 예고 열이 먼저.
- 상태: **컴파일 미확인**, 새 시험 없음, 시험 변경 없음(옛 칸을 읽는 시험 없음). Unity 확인: 보스 등장 컷씬에서 확성기가 보스 양옆 두 칸 밖에 나와 얼굴을 가리지 않는지, 첫 예고 때 예고 열로 걸어가는지, 값 표에서 열을 바꾸면 그 자리에 나오는지.

### 5.22 음파 바람은 벽·잔해에서 멈춤 (2026-11-23, 사용자 "이펙트도 벽에 가로막히게" → A안, 설계 §7.10 SW19)

- 원인: Core는 열마다 벽·잔해에서 훑기를 멈춰 그 너머를 맞히지 않지만 멈춘 칸을 결과에 싣지 않았고, View 바람은 늘 보드 끝까지 갔다(§5.19 결정).
- 바꾼 것:
  - Core `Contracts/Combat/CombatSoundWaveImpactEvent.cs` — `BlockedCells`·`TryGetBlockedCell`, 생성자 끝 선택 인자 `blockedCells`(예약 열 밖·한 열에 둘이면 예외).
  - Core `Application/Combat/SoundWaveImpact.cs` — `Capture`가 멈춘 칸을 `blocked`로 내고 `Resolve`가 충격 사건에 실음(훑기를 사건 만들기 앞으로), `ValidateEvidence`가 다시 훑어 대조.
  - View `CombatStage1BossEventHandler.ComposeWind` — 충격 사건을 받아 바람 끝을 멈춘 칸 앞쪽 테두리로, 멈춘 칸과 그 너머 접촉 제외.
  - 값 표 툴팁·문서 한 줄(`Stage1BossVisualDataSO.cs`, 에셋 무변경).
- Core 시험(`SoundWaveImpactTests`): 열린 열 = 빈 목록, 벽 열·잔해 열의 멈춘 칸 단언 둘 더함, 새 사례 `BlockedCellIsTheFirstWallOrDebrisPerColumnAndOpenColumnsReachTheEnd`. 기존 사례의 확인 내용은 그대로.
- 상태: **컴파일 미확인**, Unity 재생 미확인. 확인: 벽 열에서 바람이 벽 앞에서 멈추는지, 잔해 열에서 잔해 앞에서 멈추고 그 뒤 잔해가 부서지는지, 막히지 않은 열은 보드 끝까지 가는지, 벽 앞 유닛은 맞고 뒤 유닛은 안 맞는지, Core 시험 `SoundWaveImpactTests` 통과.
