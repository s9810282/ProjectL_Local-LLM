# 전투 모래지옥 View 대응 Task 계획

- 날짜: 2026-11-22
- 설계: [quicksand-view-design](../specs/2026-11-22-combat-quicksand-view-design.md) QS1~QS8, 결정 Q-QS1~Q-QS8 모두 A(2026-11-22 사용자 "권장안대로")
- 상태: **QS-0~QS-c 코드·에셋 완료(2026-11-22 사용자 "QS-c 까지 진행" = TP 그대로, 컴파일 미확인, Unity 확인 대기 — §4.1).** 남은 것 QS-d. TP-9 크기 값은 §4.1에서 고침.
- 진행 규칙: Phase가 끝나면 멈추고 보고합니다. 새 시험 없음(View 작업), 전투 View라 MSBuild도 돌리지 않습니다 — 보고에 "컴파일 미확인". Unity 확인은 Phase마다 사용자(Ua~Ud). 검토 에이전트는 묶음 끝에 한 번(QS-d).
- 시험 영향: `Assets/Tests`에서 고칠 API(처리기 표·이동 표시·값 묶음·지형 외형 Data·형식 표)를 부르는 시험은 0개입니다(2026-11-22 grep). 고칠 시험 없음 예상.

## 0. 착수 조건

- 같은 파일의 커밋 전 변경: `CombatEventTypeTable.cs`에 1장 보스 주석 hunk 하나(이 작업 아님). QS-a 커밋 때 hunk를 나누거나 그 변경을 먼저 커밋합니다.
- `TerrainVisual_WeakGround.asset`도 커밋 전(이 작업 아님, 고치지 않음).
- 그 밖에 고칠 파일은 HEAD `3ac14d377`과 같습니다.

## 1. Phase

### QS-0 확인용 데이터 (Q-QS7 A)

| Task | 내용 | 파일 |
|---|---|---|
| T0.1 | InGame 지형 정의 `Terrain_Quicksand` — `Terrain_WeakGround` 꼴, `kind: 12`, 진입 한도 0, 나머지는 SO 기본값(정의 검사 `TerrainDefinitionData.Validate`가 받는지 먼저 대조). 표 등록 없음(스테이지가 정의를 직접 참조) | 새 `DataBaseSO/InGameGroup/Terrain/Item/Terrain_Quicksand.asset` + `.meta` |
| T0.2 | 사용자 로컬 시험 배치 안내 문구 — 같은 전투 스테이지에 모래지옥 2~3칸, 그중 하나 옆에 지뢰, 아군·적이 한 칸씩 서게(커밋 안 함) | (보고에만) |

- U0(사용자): 정의를 고른 스테이지가 부트·전투 진입에서 멈추는지(QS-a 전이라 **모래지옥이 보이는 칸이면 F1이 정상**). 진입 확인은 QS-a 뒤에 합쳐도 됩니다.

### QS-a 안전망 (QS1)

| Task | 내용 | 파일 |
|---|---|---|
| Ta.1 | `TerrainKind`에 `StaticTerrainKind.Quicksand → TerrainContentKind.Quicksand` 한 줄 | `Display/Map/EnvironmentVisualKinds.cs`(현강님 파일, 새 줄만) |
| Ta.2 | 사건 형식 표 89·90 두 줄. 이 Phase에서는 둘 다 사실 처리기, 주체 없음, `endsStepContacts: true`(TP-8) | `Playback/Ordering/CombatEventTypeTable.cs` |
| Ta.3 | 지형 외형 `TerrainVisual_Quicksand` — `OnTile`, 프리팹 `SandHell.prefab`, 크기 1.07, 보정 y 0.01, 표면 높이 0, 이름·설명(설계 QS7 초안)(TP-9) | 새 `DataBaseSO/ViewGroup/TerrainVisual/Item/TerrainVisual_Quicksand.asset` + `.meta` |
| Ta.4 | 지형 외형 표에 한 줄 | `DataBaseSO/ViewGroup/TerrainVisual/TerrainVisualDataTable.asset` |

- 화면: 모래지옥 소용돌이가 보이고 호버에 이름·설명이 나옴, 전투가 멈추지 않음. 모래지옥 이동은 아직 밀림 걸음으로 미끄러짐(QS-c에서 고침).
- Ua(사용자):
  1. 진입 — 칸마다 소용돌이, 처음 약 3초 동안 드러남(P6), 밤 화면에서도 보임.
  2. 바닥 타일·격자 테두리와 겹쳐 깜빡이지 않음(보정 y 0.01).
  3. 호버 설명.
  4. 턴 끝 발동 — 경고 없이 넘어가고 끝 배치가 Buffer와 같음.

### QS-b 연출 값 (QS2)

| Task | 내용 | 파일 |
|---|---|---|
| Tb.1 | 큐 칸 `CombatCueEvent.Quicksand = 27` — 기준 시점 Start·End, 자리 주체 몸(`SubjectBody`)만, 지연 0(TP-4). 토네이도 지연 문구 `TornadoNoDelayRule`를 대여 끝 이동 공용 문구로 넓혀 두 칸이 같이 씀(토네이도 동작 같음) | `DataBaseSystem/Data/View/CombatPresentation/CombatPresentationCueRules.cs` |
| Tb.2 | 새 값 `QuicksandPresentationSettingsData`(가라앉기 시간·깊이, 숨음 시간, 올라오기 시간·바퀴 수, 큐 `CombatEventCues`, 소리 프리셋 둘)·SO(`CombatVisualCueInput`, 기본값 TP-11). 값 검사는 `CombatPresentationSettingsData.ValidateSeconds`·`ValidateFallDepth`·`ValidateRiseDepth`·`ValidateRiseTurns` 재사용, 큐는 `CombatPresentationCueRules.Require(cues, Quicksand, …)` | 새 `DataBaseSystem/Data/View/Table/Terrain/Item/QuicksandPresentationSettingsData.cs`·`QuicksandPresentationSettingsSO.cs` + `.meta` |
| Tb.3 | 지형 외형 칸 `quicksandPresentation` — 종류가 모래지옥이면 필수, 아니면 비워야 함(토네이도 칸 검사 바로 옆). Data 속성 `QuicksandPresentation`, 생성자 끝 선택 인자 | `DataBaseSystem/Data/View/Table/Terrain/Item/TerrainVisualDataSO.cs` |
| Tb.4 | 기본 에셋 `QuicksandPresentation_Default`(토네이도 기본 에셋 옆)와 `TerrainVisual_Quicksand` 연결 | 새 `DataBaseSO/ViewGroup/TerrainVisual/Item/QuicksandPresentation_Default.asset` + `.meta`, `TerrainVisual_Quicksand.asset` |

- 화면 변화 없음. 코드와 에셋은 한 커밋(지형 외형 검사가 연결을 요구하므로 코드만 있으면 부트 DB 생성이 멈춤).
- Ub(사용자): 컴파일, 부트 통과, 인스펙터 칸·툴팁, 연결을 비우면 부트가 멈추는지(검사 확인 뒤 되돌림).

### QS-c 재생 (QS3~QS6·QS8)

| Task | 내용 | 파일 |
|---|---|---|
| Tc.1 | 이미 보인 이동 표지 `CombatClaimedMoves`(Q-QS5 A, TP-5) — `Claim`·`IsClaimed`·`Clear`. 사건 Presenter가 만들어 결과 시작·취소·끝에 비움 | 새 `Playback/Support/CombatClaimedMoves.cs` + `.meta` |
| Tc.2 | 플랫폼 프레임이 자기 표지 대신 공용 표지를 채움(`MovesOf`는 그대로). 생성자 인자 하나, `IsClaimed` 삭제. 동작 같음 | `Playback/Support/CombatPlatformFrames.cs` |
| Tc.3 | 이동 표시가 공용 표지만 물음(`BeginStep`·`EndMovement`의 플랫폼 줄 둘 → 표지 줄 둘). 생성자 인자 `platformFrames` → `claimedMoves` | `Playback/Support/CombatMovementPresentation.cs` |
| Tc.4 | 결과 시작 해석 `CombatQuicksandActivations` — 89마다 `InitiatorMove`·`PartnerMove`를 표지에 넣고, 89 → 참가자 둘(이동 사건·떠나는/도착 모래지옥) 대응을 기억 | 새 `Playback/Support/CombatQuicksandActivations.cs` + `.meta` |
| Tc.5 | 올라오기 식 원본 꺼내기 — `CombatRisePiece`의 ease-out·돌기 식을 정적 함수로(소환 등장 동작 같음), 가라앉기는 `CombatSinkPiece.SinkDistance` 그대로(TP-3) | `Presentation/Pieces/CombatRisePiece.cs` |
| Tc.6 | 이동 조각 `CombatQuicksandTransportPiece` — 자세 하나, 가라앉기 → 숨음(착지 자세 아래) → 올라오기, 끝 자세 = 착지 서 있는 자세(TP-15) | 새 `Presentation/Pieces/CombatQuicksandTransportPiece.cs` + `.meta` |
| Tc.7 | 값 경로 — `CombatEventPresentationValues.From(settings, lavaEruption, terrains)`가 지형 외형 표의 모래지옥 줄 설정을 실음(없으면 null)(TP-1). 호출 두 줄 | `Playback/Support/CombatEventPresentationValues.cs`, `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs:136`·`CombatTraitPreviewFactory.cs:119`(우리 줄, 민형님 Factory 공유) |
| Tc.8 | 처리기 칸 `CombatEventHandlerSlot.Quicksand`, 89 줄을 그 칸으로, 처리기 표 인자 하나 | `CombatEventTypeTable.cs`, `Playback/Handlers/CombatEventHandlerTable.cs` |
| Tc.9 | 처리기 `CombatQuicksandEventHandler` — `TryBeginBeforeFacts`: 행동 실행 하나에 참가자마다 자세 대여 + 이동 조각(함께 시작), 큐(Start·End)·소리(가라앉기 시작·올라오기 시작), 완료 때 두 `Final` 반영 → 그리기 → 완료. 그릴 수 없으면 false(틀이 `ApplyFacts`로 두 `Final`만 반영)(TP-2·TP-6·TP-12) | 새 `Playback/Handlers/CombatQuicksandEventHandler.cs` + `.meta` |
| Tc.10 | 사건 Presenter 연결 — 표지·해석 생성, 결과 시작(`BeginPresentation`)·취소·끝에 채우고 비움, 처리기 표에 처리기 | `Playback/CombatSceneEventPresenter.cs` |
| Tc.11 | 소리 슬롯 둘(연결 대기 null)·함수 둘(TP-7) | `Playback/Support/CombatEventSounds.cs`(현강님 줄 섞인 파일, 새 줄만) |

- 화면: 입구에서 가라앉고 출구에서 올라옴, 교환은 함께, 착지 효과(지뢰 등)는 그 뒤. 소리는 슬롯이 생길 때까지 없음.
- Uc(사용자): 설계 §9의 1~6 + 이동 플랫폼 탑승자 이동이 전과 같음(Tc.2·Tc.3) + 소환 등장이 전과 같음(Tc.5).

### QS-d 문서·공유·검토

| Task | 내용 |
|---|---|
| Td.1 | 폴더 배치 안내(새 파일 넷 + 공용 표지, §2 규칙 줄 "앞 사건이 보인 이동은 공용 표지"), 이펙트·소리 창구 안내(모래지옥 칸), 사운드 작업자 안내(슬롯 둘) |
| Td.2 | 공유 메모(미전달): 민형님 Factory 공유 다음 절(Tc.7 두 줄), 현강님(`EnvironmentVisualKinds` 한 줄·`CombatEventSounds` 슬롯 둘), 호진님(지형 외형 새 칸·토네이도 지연 문구 넓힘), 천명님(Core 전달 문서 다음 절 — 요청 없음, 질문 둘: 숨은 모래지옥 발동 뒤 공개, 플레이어 시점 출구 조회) |
| Td.3 | 설계 구현 메모·이 계획 실행 기록 |
| Td.4 | 묶음 끝 검토(새 에이전트 하나, 7기준) → 결과 보고, 반영은 사용자 결정 |
| Td.5 | 평가 아티팩트 적용 기록 — 이 작업은 평가 목록 밖 기능이라 차수를 더하지 않음(앞 기믹 작업과 같음) |

## 2. 계획에서 정한 것 (확인 대상)

- **TP-1** 연출 값 경로: 값 묶음 `From`에 지형 외형 표를 넘겨 모래지옥 줄의 설정을 실음. 표에 모래지옥 줄이 없으면 null. Factory 생성 줄 둘이 바뀜(우리 줄, 연결 줄 규칙대로 민형님 공유). 필드 창구(`CombatFieldEventPorts`)에 칸을 더하는 길보다 바뀌는 곳이 적음.
- **TP-2** 연출할 수 없는 경우(설정 null·참가자 표시 없음·자세 대여 실패)는 하나의 길 — 그 참가자는 사실만 바로 반영(설계 P5를 넓힘). 둘 다 못 하면 처리기가 false를 돌려 틀의 사실 반영으로.
- **TP-3** 곡선 식: 가라앉기는 `CombatSinkPiece.SinkDistance`(추락·약한 지반 붕괴와 같은 원본), 올라오기는 `CombatRisePiece`에서 정적 함수로 꺼낸 것 하나를 소환 등장과 이동 조각이 같이 부름.
- **TP-4** 큐 칸: `Quicksand = 27`, 시점 Start(가라앉기 시작)·End(올라오기 끝), 자리 = 참가자 몸(시작 = 떠나는 몸, 끝 = 도착 몸). 칸 자리(`EventCell`)는 쓰지 않음(큰 유닛은 모서리로 닿아 칸보다 몸이 맞음). 지연 0 — 토네이도와 같은 이유(완료 때 도착 사실을 그려 남은 큐가 있으면 되돌아가 보임)라 문구를 공용으로 넓힘.
- **TP-5** 공용 표지 `CombatClaimedMoves`: 사건 Presenter가 소유, 결과 시작에 먼저 비우고 플랫폼 프레임·모래지옥 해석이 채움. 이동 표시는 표지 하나만 봄.
- **TP-6** 숨은 모래지옥: 시작 큐·가라앉기 소리는 그 참가자가 떠나는 모래지옥(발동자 = 입구, 상대 = 출구)이 보일 때만, 끝 큐·올라오기 소리는 도착 모래지옥이 보일 때만(`CombatEnvironmentFacts.IsShown`). 움직임은 늘 보임.
- **TP-7** 소리 슬롯 `QuicksandSink`·`QuicksandRise` = null(AudioSystem 슬롯 대기), 프리셋은 설정 값. 가라앉기 소리는 시작, 올라오기 소리는 올라오기 시작(시작 + 가라앉기 + 숨음 시간).
- **TP-8** 89·90은 주체 없는 묶음 밖 장벽, `endsStepContacts: true`. QS-a에서는 89도 사실 처리기, QS-c에서 `Quicksand` 칸으로 옮김.
- **TP-9** 지형 외형 값: 크기 1.07(칸 간격 1.5 ÷ 표면 1.4), 보정 y 0.01(바닥과 겹침 막기, 낭떠러지 바닥 메시와 같은 높이), 표면 높이 0(유닛을 올리지 않음). 값은 사용자가 조정.
- **TP-10** InGame 정의는 표 등록 없이 에셋만(지금 지형 정의 표는 비어 있고 스테이지가 직접 참조).
- **TP-11** 설정 기본값: 가라앉기 0.5초·깊이 1.5, 숨음 0.15초, 올라오기 0.5초·바퀴 0, 소리 프리셋 −1, 큐 비움.
- **TP-12** 실행 종류: 행동 실행(`ForAction`, 일반 완료) — 진행 중 다른 사건을 모두 막음. 89가 이미 장벽이라 차이 없음. 재생 강조·카메라는 없음.
- **TP-13** 교환에서 한쪽만 연출할 수 있으면(표시 없음·필드 밖·죽음) 그쪽만 움직이고 다른 쪽은 사실만(TP-2와 같은 길). 다만 연출할 수 있다고 본 참가자의 자세를 그 순간 빌리지 못하면 실행이 대여를 한 번에 빌려 전체가 시작하지 못하고 둘 다 사실만입니다 — 받아들임(묶음 끝 검토 L3, 89가 묶음 밖 장벽이라 거의 닿지 않음).
- **TP-14** 90은 연출 없음(가리키는 사건은 목록에서 이미 재생). 89 처리기는 `Arrivals`를 읽지 않음.
- **TP-15** 이동 조각 시작 자세 = 대여 때 자세(지금 보이는 자리), 끝 자세 = `CombatShownFacts.StandingPoseOf(move.Final)`. 회전은 시작 자세 그대로이고 끝에서 착지 자세 회전(같은 값 — Core가 회전을 안 바꿈).
- **TP-16** 바닥 아래로 숨는 동안 바닥 타일이 없는 칸(구멍·낭떠러지 옆)에서는 몸이 보일 수 있음 — 받아들임.

## 3. 커밋 묶음 (사용자)

| 묶음 | 내용 | 조건 |
|---|---|---|
| QS-0·QS-a | `Terrain_Quicksand.asset`·`TerrainVisual_Quicksand.asset`(+ `.meta`), 표 한 줄, `EnvironmentVisualKinds.cs`, `CombatEventTypeTable.cs`의 89·90 hunk | 1장 보스 주석 hunk는 따로 |
| QS-b | 새 `.cs` 둘(+ `.meta`), `TerrainVisualDataSO.cs`, `CombatPresentationCueRules.cs`, 기본 설정 에셋(+ `.meta`), 외형 에셋 연결 | 코드와 에셋 한 커밋 |
| QS-c | 새 `.cs` 넷(+ `.meta`), 바뀐 파일(형식 표·처리기 표·Presenter·이동 표시·플랫폼 프레임·값 묶음·올라오기 조각·소리 표), Factory 두 줄 | 한 커밋 |
| QS-d | 문서 | |

## 4. 실행 기록

### 4.1 QS-0~QS-c 코드·에셋 완료 (2026-11-22, 사용자 "QS-c 까지 진행" = TP 그대로, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 U0·Ua·Ub·Uc 대기)

사용자 지시로 QS-0~QS-c를 이어서 했습니다(Phase마다 멈추지 않음). MSBuild·Unity 실행 없음.

**바꾼 것**

| Phase | 파일 | 내용 |
|---|---|---|
| QS-0 | 새 `DataBaseSO/InGameGroup/Terrain/Item/Terrain_Quicksand.asset` + `.meta` | 종류 12. 다른 칸은 SO 기본값(정의 `GetData`가 종류 밖 값을 0으로 거름) |
| QS-a | `Display/Map/EnvironmentVisualKinds.cs` | `Quicksand` 한 줄(현강님 파일, 새 줄만) |
| QS-a | `Playback/Ordering/CombatEventTypeTable.cs` | 89·90 줄(`endsStepContacts`), QS-c에서 89를 칸 `Quicksand`로 |
| QS-a | `Input/Assist/CombatEnvironmentTokenBindings.cs` | **계획에 없던 것** — 지형 설명 토큰 표의 고정 문구 줄에 `Quicksand`. 전투 진입 때 등록된 지형 외형마다 이 표를 묻기 때문에(`CombatEnvironmentDescriptionFactory.cs:29`), 빠지면 외형을 등록하는 순간 모래지옥이 없는 전투도 진입에서 멈춤 |
| QS-a | 새 `DataBaseSO/ViewGroup/TerrainVisual/Item/TerrainVisual_Quicksand.asset` + `.meta`, `TerrainVisualDataTable.asset` 한 줄 | `OnTile`·`SandHell.prefab`·보정 y 0.01·크기 1.4285715·표면 높이 0·이름·설명. **TP-9 고침:** 타일 위 외형의 크기·보정은 "한 칸 = 2 기준"이고 표시가 칸 간격 배율(1.5 ÷ 2)을 곱하므로 크기 = 2 ÷ 1.4(계획의 1.07은 틀림, 화면 크기는 같은 약 1.5) |
| QS-b | `DataBaseSystem/Data/View/CombatPresentation/CombatPresentationCueRules.cs` | 큐 칸 `Quicksand = 27`(시점 Start·End, 자리 주체 몸), 토네이도 지연 문구 → 공용 `RelocationNoDelayRule`·판정 `DrawsLandingAtEnd`(토네이도 동작 같음) |
| QS-b | 새 `DataBaseSystem/Data/View/Table/Terrain/Item/QuicksandPresentationSettingsData.cs`·`QuicksandPresentationSettingsSO.cs` + `.meta` | 값·검사·큐 규칙 |
| QS-b | `DataBaseSystem/Data/View/Table/Terrain/Item/TerrainVisualDataSO.cs` | Data 속성 `QuicksandPresentation`(생성자 끝 선택 인자), SO 칸 `quicksandPresentation`, 토네이도 칸 옆 검사 |
| QS-b | 새 `DataBaseSO/ViewGroup/TerrainVisual/Item/QuicksandPresentation_Default.asset` + `.meta` | 기본값 TP-11, 외형에 연결 |
| QS-c | 새 `Playback/Support/CombatClaimedMoves.cs` + `.meta` | 공용 표지 |
| QS-c | `Playback/Support/CombatPlatformFrames.cs` | 생성자 인자 `claimed`, 자기 표지·`IsClaimed` 삭제, `Clear`는 프레임 목록만 |
| QS-c | `Playback/Support/CombatMovementPresentation.cs` | 인자 `platformFrames` → `claimedMoves`, 확인 줄 둘 |
| QS-c | 새 `Playback/Support/CombatQuicksandActivations.cs` + `.meta` | `Claim`·`ParticipantsOf`·`CuesAt` |
| QS-c | `Presentation/Pieces/CombatRisePiece.cs` | 식 원본 `RisePose`(정적) — 소환 등장 동작 같음 |
| QS-c | 새 `Presentation/Pieces/CombatQuicksandTransportPiece.cs` + `.meta` | 이동 조각 |
| QS-c | `Playback/Support/CombatEventPresentationValues.cs` | 속성 `Quicksand`(생성자 끝 선택 인자), `From(settings, lavaEruption, terrains)` |
| QS-c | `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs:136`·`CombatTraitPreviewFactory.cs:119` | `From`에 `tables.Terrains`(우리 줄, 민형님 Factory 공유 대상) |
| QS-c | `Playback/Handlers/CombatEventHandlerTable.cs` | 인자 `quicksand`·갈래 한 줄 |
| QS-c | 새 `Playback/Handlers/CombatQuicksandEventHandler.cs` + `.meta` | 처리기 |
| QS-c | `Playback/CombatSceneEventPresenter.cs` | 표지 소유·결과 시작(비움 → 플랫폼 → 모래지옥)·취소·결과 끝 비움, 처리기 생성 |
| QS-c | `Playback/Support/CombatEventSounds.cs` | 슬롯 둘(null)·함수 둘(현강님 줄 섞인 파일, 새 줄만) |

**계획과 다른 점**

1. `CombatQuicksandActivations`는 결과 시작 상태를 갖는 클래스가 아니라 정적 도우미입니다. 89가 참가자 이동을 직접 가리켜 따로 기억할 것이 없고, 표지는 사건 Presenter가 소유합니다(TP-5 그대로).
2. 숨은 모래지옥(TP-6)은 큐를 시작·끝으로 나눠 붙여 지킵니다(`CuesAt`). 큐 자리가 없을 때 이펙트는 빠지지만 흔들림은 자리와 무관하게 나기 때문입니다.
3. 환경 설명 토큰 표 한 줄(위 표 QS-a)은 계획에 없던 필수 변경입니다.
4. TP-9 크기 값(위 표).
5. 이동 조각은 시간이 다 되면 착지 자세를 그대로 둡니다(바퀴 수가 정수가 아니어도 끝 회전 = 착지 회전).

**같은 파일의 다른 작업(커밋 때 나눔):** `CombatEventTypeTable.cs`(1장 보스 줄)·`CombatEnvironmentTokenBindings.cs`(1장 보스 호버 토큰)·`Factory/.../CombatEnvironmentDescriptionFactory.cs`·`CombatSceneInputFactory.cs`(이 작업 아님, 고치지 않음)에 다른 세션의 커밋 전 변경이 있습니다.

**정적 대조:** 새 GUID 아홉 저장소 안에서 겹침 없음, 바뀐 생성자·`Create`·`From`의 호출처는 모두 고침(시험 참조 0), 사실 처리기·사건 소리 표는 모르는 형식(90)에 예외 없이 지나감, 걸음 접촉 Gate는 레인 걸음에서만 켜져 표지가 붙은 이동 뒤 착지 효과가 막히지 않음.

**Unity 확인(사용자)**

- U0·Ua: 계획 §1 QS-0·QS-a 목록. 특히 **모래지옥이 없는 전투도 진입이 되는지**(설명 토큰 줄).
- Ub: 컴파일, 부트 통과, 모래지옥 외형의 연출 설정 칸을 비우면 부트가 멈추는지(확인 뒤 되돌림).
- Uc: 설계 §9의 1~6, 이동 플랫폼 탑승자 이동이 전과 같음, 소환 등장이 전과 같음, 토네이도 착지 큐가 전과 같음.

**남은 것:** QS-d(문서·공유·묶음 끝 검토), Unity 확인, 커밋(§3 묶음 — QS-a 묶음에 `CombatEnvironmentTokenBindings.cs` 한 줄 추가).

### 4.2 QS-d 문서·공유 (2026-11-22, 사용자 "QS-d 진행", 코드 변경 없음)

- Td.1 안내: 폴더 배치 안내(§1.1 `Handlers/`·`Support/`·`Pieces/` 줄에 새 파일 넷 + 공용 표지, §2에 "앞 사건이 이미 보인 이동은 공용 표지" 규칙 줄), 이펙트·소리 창구 안내 §1.3(모래지옥 이동 줄·지연 0 이유·소용돌이는 외형 프리팹), 사운드 작업자 안내 §3·§4.3·§6(슬롯 둘·프리셋 칸). 세 문서 모두 같은 날 다른 세션(1장 보스)의 변경이 함께 있습니다.
- Td.2 공유(미전달): 새 [모래지옥 공유](../handoffs/2026-11-22-combat-quicksand-view-share.md) 한 곳에 받는 사람마다 절(천명님 요청 없음·질문 둘, 민형님 Factory 두 줄·`SandHell.prefab`, 현강님 파일 셋, 호진님 지형 외형 칸·지연 문구, 사운드 슬롯 둘). Core 전달 문서는 고치지 않았습니다(요청 없음).
- Td.3 설계 §11 구현 메모, 이 기록.
- Td.5 평가 아티팩트: 평가 목록 밖 기능이라 차수를 더하지 않습니다.
- Td.4 묶음 끝 검토: §4.3.

### 4.3 묶음 끝 검토 (2026-11-22, 새 에이전트 하나, 읽기 전용)

7기준 약 8.6(SSOT 8.0·SOLID 8.5·FW 9.5·독립성 8.5·캡슐화 8.5·C#/Unity 8.0·If/Tick 9.0). 컴파일 오류 후보 0, 높음 0, 중간 1, 낮음 여럿. 반영은 사용자 결정 대기.

- **M1(코드로 확인):** 처리기 조립이 일반 완료(`General`)라, 기다리지 않는 지연 항목(올라오기 소리 `AtStart(RiseStartSeconds)`)이 남은 채 이동 조각이 끝나면 `CombatPieceRun.CompleteIfDone`이 완료를 먼저 알리고 대여 반환(`Finish` → `RestorePose`)은 나중에 합니다. 완료 콜백이 도착 칸을 그린 뒤 대여가 돌아가며 유닛이 입구로 되돌아가 보이고, 뒤 Moved 둘은 그리지 않아 90까지 그대로입니다. 기본값(올라오기 0.5초)에서는 소리가 먼저 끝나 안 나고, `riseSeconds` 0·시간 모두 0·올라오기보다 긴 프레임 끊김에서 납니다(도착 모래지옥이 보일 때만). 권장: 완료 방식 `CombatPieceCompletion.AllItems`(자폭 깜빡임과 같은 해법 — 모든 항목이 끝나 대여를 돌려준 뒤 알림).
- **L1:** 처리기 `:87` 주석 "자세 대여가 돌아가기 전이라"는 반대(정상 경로는 반환 뒤 같은 호출 안에서 그림). M1과 함께 고칠 것.
- **L2:** 시작(Start) 이펙트가 몸 자리라 `stayInPlace`가 꺼져 있으면 몸을 따라가, 입구 이펙트가 땅속을 지나 출구로 옮겨 감. 권장: 설정 SO 툴팁에 "Start 이펙트는 stayInPlace 권장"(지금 큐는 비어 있음).
- **L3:** 교환에서 한쪽 자세를 빌리지 못하면 조립 전체가 시작하지 못해 둘 다 사실만(TP-13 "한쪽만"과 다름). 89가 장벽이라 거의 닿지 않음 — 권장: 받아들이고 TP-13 문구만 고침.
- **L4(SSOT):** 처리기 `CanShow`가 사건 Presenter의 유닛 행동 판정 식을 그대로 복사, 발동자·상대 나열이 `Claim`·`ParticipantsOf`·`ApplyMoves` 세 곳, 설정 Data가 기존 검사 함수 대신 직접 검사. 권장: 나열은 `ParticipantsOf` 하나로(작음), 나머지는 그대로.
- **L5(SRP):** 큐 고르기 `CuesAt`가 모래지옥 해석 안에 있음(`CombatEventCues` 쪽 후보). 권장: 그대로(쓰는 곳 하나).
- **확인 대상(에셋, Unity에서 바뀐 값 — 되돌리지 않음):** `TerrainVisual_Quicksand` 보정 y −0.5(계획 0.01), 기본 설정 `riseTurns` 1(TP-11은 0). 그리고 `SandHell.prefab` 루트 크기가 2라 표시 크기 = 2 × 1.4285715 × 0.75 ≈ 2.14배(코드 `FieldTerrainPresenter.Instance.ScaleAt`가 프리팹 루트 크기를 곱함, 확인함). README의 "표면 1.4 단위"가 루트 크기 1 기준이면 소용돌이가 약 두 칸 크기 — 그렇다면 외형 크기 0.7142857(Ua에서 화면으로 판단).
- 문제없던 것: 묶음 밖 장벽, 한 결과의 발동 여럿, 공용 표지 비우기 순서·플랫폼 동작, 위치 교환 쌍 계획과 섞이지 않음, 걸음 접촉, 소환 등장 식·토네이도 지연 규칙 그대로, 외형 SO 필수/금지 검사, 숨은 모래지옥 판정, 에셋 GUID·fileID.

### 4.4 검토 권장 반영 (2026-11-22, 사용자 "권장대로 반영", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

- M1: 처리기 조립 완료 방식 `General` → `CombatPieceCompletion.AllItems`(모든 항목이 끝나 대여를 돌려준 뒤 알림). 곁들임 조각(이펙트·흔들림·소리)은 모두 시작 즉시 끝나 완료가 늦어지지 않습니다(확인함).
- L1: 처리기 완료 콜백 주석을 실제 차례(대여 반환 → 같은 호출 안에서 도착 칸 그리기)로 고침.
- L2: 설정 SO 큐 툴팁에 "Start 이펙트는 Stay In Place 권장" 한 줄.
- L3: 받아들임 — TP-13 문구·처리기 요약 주석만 고침.
- L4: 참가자 나열을 `CombatQuicksandActivations.ParticipantsOf` 하나로(표지 채우기 `Claim`·처리기 사실 반영 `ApplyMoves`가 부름).
- 그대로: `CanShow` 판정 사본(사건 Presenter의 유닛 행동 판정 식과 같음), 설정 Data의 직접 검사(기존 검사 함수의 문구가 소환·추락용이라), `CuesAt` 자리(쓰는 곳 하나).
- 에셋 값(보정 y −0.5·`riseTurns` 1)과 외형 크기(루트 크기 2가 곱해짐)는 손대지 않음 — Ua에서 화면으로 판단.
