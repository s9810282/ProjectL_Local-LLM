# 전투 분기공 View 대응 Task 계획

- 날짜: 2026-11-22
- 설계: [fumarole-view-design](../specs/2026-11-22-combat-fumarole-view-design.md) FM1~FM9, 결정 Q-FM1~Q-FM9 모두 A(2026-11-22 사용자 "권장안대로")
- 상태: **FM-0~FM-c 코드·에셋 완료(2026-11-22 사용자 "FM-c 까지 진행" = TP 그대로, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 U0·Ua·Ub·Uc 대기 — §4.1).** 남은 것 FM-d.
- 진행 규칙: Phase가 끝나면 멈추고 보고합니다. 새 시험 없음(View 작업), 전투 View라 MSBuild도 돌리지 않습니다 — 보고에 "컴파일 미확인". Unity 확인은 Phase마다 사용자(U0·Ua~Uc). 검토 에이전트는 묶음 끝에 한 번(FM-d).
- 시험 영향: `Assets/Tests`에서 고칠 API(형식 표·처리기 표·값 묶음·지형 외형 Data·동시 묶음·상태 설명·토큰 표·지형 종류 대응)를 부르는 시험은 0개입니다(2026-11-22 grep). 고칠 시험 없음 예상.

## 0. 착수 조건

- 기준 판: HEAD `ceb7b99f9`(모래지옥 `94f8dd3b8` 커밋 뒤 develop 병합). 고칠 파일은 모두 HEAD와 같습니다. 커밋 전 파일 `TerrainVisual_WeakGround.asset`·`Tool/Editor/DemonEnemyAnimationSetup.cs`는 이 작업이 아니고 고치지 않습니다.
- **같은 파일을 고칠 다른 작업:** 2장 꼬리 보스 View([계획](2026-11-20-combat-tail-boss-view-plan.md) §4.2)가 새 파일만 둔 채(`#if PROJECTL_TAIL_BOSS_VIEW`) 연결 줄을 기다립니다. 겹치는 곳은 `CombatPresentationCueRules`·`CombatEventTypeTable`·`CombatEventHandlerTable`·`CombatSceneEventPresenter`·`CombatConcurrentGroups`·`CombatEventSounds`입니다. **먼저 착수한 쪽이 커밋한 뒤 다른 쪽**(꼬리 보스 계획 TP-1과 같은 규칙).
- 큐 칸 번호: 꼬리 보스 계획의 `TailBoss = 23`은 백염(23~25)이 이미 썼고, 모래지옥이 27을 썼습니다. 분기공은 **28**, 꼬리 보스는 연결 때 그 다음 번호를 씁니다(TP-1, 공유 메모에 적음).

## 1. Phase

### FM-0 확인용 데이터 (Q-FM9 A)

| Task | 내용 | 파일 |
|---|---|---|
| T0.1 | InGame 지형 정의 `Terrain_Fumarole` — `Terrain_Quicksand` 꼴, `kind: 10`, `fumaroleRolls` 세 쌍 = 기본값 (10, 15)·(20, 30)·(30, 45)를 YAML에 적음. 다른 칸은 SO 기본값(정의 `GetData`가 종류 밖 값을 0으로 거름). 표 등록 없음(TP-11) | 새 `DataBaseSO/InGameGroup/Terrain/Item/Terrain_Fumarole.asset` + `.meta` |
| T0.2 | 사용자 로컬 시험 배치 안내 — 같은 전투 스테이지에 분기공 2~3칸, 아군·적이 하나씩 서게. 가능하면 재구성 특성 적 하나·물 양동이를 든 유닛 하나(인계 문서 확인 목록)(커밋 안 함) | (보고에만) |

- U0(사용자): FM-a 전이라 **분기공이 보이는 칸이 있으면 F1이 정상**입니다. 진입 확인은 FM-a 뒤에 합쳐도 됩니다.

### FM-a 안전망 (FM1)

| Task | 내용 | 파일 |
|---|---|---|
| Ta.1 | 지형 종류 대응: 새 입구 `TerrainKind(StaticTerrainKind)` 하나를 두고, 사실 입구의 `StaticTerrainFact` 갈래들이 그것을 부름(동작 같음). 분기공 줄은 새 입구에(TP-12) | `Display/Map/EnvironmentVisualKinds.cs`(현강님 줄 바뀜 — 공유) |
| Ta.2 | 사건 형식 표 88 한 줄 — 이 Phase에서는 사실 처리기 칸, 주체 = `RecipientId`, `endsStepContacts: true`(TP-2·TP-15) | `Playback/Ordering/CombatEventTypeTable.cs` |
| Ta.3 | 환경 설명 토큰 표에 분기공 줄 — 토큰 여섯 `체력1`~`체력3`·`보호막1`~`보호막3` = `EndOccupancy.FumaroleRolls[i]`의 비율(TP-13) | `Input/Assist/CombatEnvironmentTokenBindings.cs` |
| Ta.4 | 임시 바닥 판 — 프리팹(루트 + 자식 Quad X 90°, 충돌체 없음, 그림자 끔, 레이어 Default)·재질(URP Unlit, Transparent, 기본 맵 `Resources/VFX/Textures/Crack.png`, 어두운 회갈색)(TP-10) | 새 `Prefabs/Default/Environment/Terrain_Fumarole.prefab`·`Prefabs/Default/Environment/Fumarole/FumaroleVent.mat` + `.meta`(폴더 포함) |
| Ta.5 | 지형 외형 `TerrainVisual_Fumarole`(키 10) — `OnTile`, 프리팹 Ta.4, 크기 1.6(칸의 약 80%), 보정 y 0.01, 표면 높이 0, 이름 "분기공"·설명(설계 FM7 초안, 토큰 여섯)(TP-10) | 새 `DataBaseSO/ViewGroup/TerrainVisual/Item/TerrainVisual_Fumarole.asset` + `.meta` |
| Ta.6 | 지형 외형 표에 한 줄 | `DataBaseSO/ViewGroup/TerrainVisual/TerrainVisualDataTable.asset` |

- 화면: 분기공 바닥 판이 보이고 호버에 이름·비율 설명이 나옴, 전투가 멈추지 않음. 턴 끝 체력·보호막은 지금처럼(한 명씩 보통 피격).
- Ua(사용자):
  1. 진입 — 분기공 칸마다 바닥 판, 밤 화면에서도 보임. **분기공이 없는 전투도 진입이 되는지**(토큰 줄).
  2. 바닥 타일·격자 테두리와 겹쳐 깜빡이지 않음(보정 y 0.01).
  3. 호버 설명의 비율 숫자가 지형 정의 값과 같음.
  4. 턴 끝 발동 — 경고 없이 넘어가고 끝 체력·보호막이 Buffer와 같음.
  5. 모래지옥이 있는 전투가 전과 같음(Ta.1 대응 입구를 바꿈).

### FM-b 연출 값 (FM2)

| Task | 내용 | 파일 |
|---|---|---|
| Tb.1 | 큐 칸 `CombatCueEvent.Fumarole = 28` — 기준 시점 Start만, 자리 EventCell·SubjectBody, 지연 허용, 흔들림 허용(TP-1·TP-7). `AllowsAnchor`·`AllowsPoint`에 한 줄씩 | `DataBaseSystem/Data/View/CombatPresentation/CombatPresentationCueRules.cs` |
| Tb.2 | 새 값 `FumarolePresentationSettingsData`(피격까지 시간, 분출 소리 프리셋, 분출 큐 `CombatEventCues`)·SO(`CombatVisualCueInput`, 기본값 TP-9). 검사는 `CombatPresentationSettingsData.ValidateSeconds`·`ValidateSoundPreset`, 큐는 `CombatPresentationCueRules.Require(cues, Fumarole, …)` | 새 `DataBaseSystem/Data/View/Table/Terrain/Item/FumarolePresentationSettingsData.cs`·`FumarolePresentationSettingsSO.cs` + `.meta` |
| Tb.3 | 지형 외형 칸 `fumarolePresentation` — 종류가 분기공이면 필수, 아니면 비워야 함(모래지옥 칸 검사 바로 옆). Data 속성 `FumarolePresentation`, 생성자 끝 선택 인자 | `DataBaseSystem/Data/View/Table/Terrain/Item/TerrainVisualDataSO.cs` |
| Tb.4 | 기본 에셋 `FumarolePresentation_Default`(모래지옥 기본 에셋 옆)와 `TerrainVisual_Fumarole` 연결 | 새 `DataBaseSO/ViewGroup/TerrainVisual/Item/FumarolePresentation_Default.asset` + `.meta`, `TerrainVisual_Fumarole.asset` |

- 화면 변화 없음. 코드와 에셋은 한 커밋(지형 외형 검사가 연결을 요구하므로 코드만 있으면 부트 DB 생성이 멈춤).
- Ub(사용자): 컴파일, 부트 통과, 인스펙터 칸·툴팁, 연결을 비우면 부트가 멈추는지(확인 뒤 되돌림).

### FM-c 재생 (FM3·FM6·FM8·FM9)

| Task | 내용 | 파일 |
|---|---|---|
| Tc.1 | 큐 자리 새 입구 `CombatCuePoints.ForSubjectOnCell(subject, body, cell)` — 주체 몸(SubjectBody)과 사건 칸(EventCell) 둘(TP-6) | `Presentation/Pieces/CombatCuePoints.cs` |
| Tc.2 | 소리 슬롯 `FumaroleEruptionSlot`(연결 대기 null)·함수 `FumaroleEruption(preset)`(TP-14) | `Playback/Support/CombatEventSounds.cs`(현강님 줄 섞인 파일, 새 줄만) |
| Tc.3 | 값 경로 — `CombatEventPresentationValues`에 속성 `Fumarole`(생성자 끝 선택 인자), `From`이 지형 외형 표의 분기공 줄 설정을 실음(없으면 null)(TP-3). Factory 무변경 | `Playback/Support/CombatEventPresentationValues.cs` |
| Tc.4 | 처리기 `CombatFumaroleEventHandler` — `TryBeginBeforeFacts`: 유닛 실행 `ForUnit(대상, false, General)` 하나에 기다림 조각(`HitDelaySeconds`, 완료 대상)·분출 큐(Start)·분출 소리(Start). 설정 없음·분기공 숨음·대상을 연출할 수 없음이면 false(TP-4·TP-5). `ApplyFacts`는 할 일 없음(88은 사실을 바꾸지 않음) | 새 `Playback/Handlers/CombatFumaroleEventHandler.cs` + `.meta` |
| Tc.5 | 처리기 칸 `CombatEventHandlerSlot.Fumarole`, 88 줄을 그 칸으로, 처리기 표 인자 하나·갈래 한 줄 | `CombatEventTypeTable.cs`, `Playback/Handlers/CombatEventHandlerTable.cs` |
| Tc.6 | 사건 Presenter — 처리기 생성 줄 하나(`values.Fumarole`, 모래지옥 생성 줄 옆) | `Playback/CombatSceneEventPresenter.cs` |
| Tc.7 | 동시 묶음 `AttachFumaroleRecipients` — 88이 이어지는 구간 하나 = 묶음 하나. 88마다 그 대상의 바로 뒤 사건을 88 값으로 정해진 차례만큼 넣음(TP-8). `Begin`에서 `AttachItemEvents` 앞에 부름 | `Playback/Ordering/CombatConcurrentGroups.cs` |
| Tc.8 | 상태 설명 출처 이름 — `EffectOwnerKind.Terrain`이면 그 지형 종류(Ta.1 입구)의 지형 외형 이름. 분기공 특수 갈래 삭제(TP-12) | `Display/Unit/CombatStatusDescriptionFormatter.cs`(천명님 줄 — 공유) |
| Tc.9 | 상태 묶음 생성에 지형 외형 표 인자 — `CombatUnitStatusFactory.Create(…, terrains)`·`CombatDisplayTables.cs:85`이 `Terrains`를 넘김 | `Factory/Runtime/InGame/View/CombatUnitStatusFactory.cs`(우리 줄, 민형님 Factory 공유 대상), `CombatDisplayTables.cs` |

- 화면: 턴 끝에 분기공 위 유닛들이 함께 분출하고, 수증기가 솟는 순간(0.15초 뒤) 맞음. 그 뒤 보호막 아이콘·유지 이펙트. 소리는 슬롯이 생길 때까지 없음.
- Uc(사용자):
  1. 한 명 — 분출 이펙트가 그 분기공 칸에 나고 0.15초 뒤 피격·피해 숫자, 그 뒤 보호막 HUD·유지 이펙트.
  2. 여러 명(아군·적 섞임) — 함께 분출·함께 맞음, 끝 체력·보호막이 Buffer와 같음.
  3. 치명 — 사망 반응, 보호막 없음. 재구성 적 — 재구성 연출 뒤 보호막.
  4. 물 양동이를 든 유닛 — 맞은 뒤 HUD 아이템 아이콘이 사라짐.
  5. 비용 0 추첨(최대 체력이 작은 유닛) — 분출만, 피격 없이 보호막.
  6. 숨은 분기공(플레이어에게 공개 안 됨) — 분출 없이 피격·보호막만(P1).
  7. 보호막 아이콘 호버 — 출처 "분기공"(외형 이름).
  8. 턴 끝 바로 뒤 상태 만료·아이템 정산이 분기공 묶음과 겹치지 않고 그 뒤에 나옴(TP-8).
  9. 모래지옥 전투·낙석·용암 분출·백염이 전과 같음(동시 묶음 규칙 추가).

### FM-d 문서·공유·검토

| Task | 내용 |
|---|---|
| Td.1 | 폴더 배치 안내(새 파일 셋), 이펙트·소리 창구 안내(분기공 칸·피격까지 시간), 사운드 작업자 안내(슬롯 하나) |
| Td.2 | 공유 메모(미전달): 새 분기공 공유 한 곳에 받는 사람마다 절 — 천명님(상태 설명 출처 줄, 요청 없음), 민형님(Factory 한 줄·바닥 아트 요청 — 분출 이펙트와 어울리는 분기공 바닥, 반복 수증기 여부), 현강님(`EnvironmentVisualKinds` 입구 정리·`CombatEventSounds` 슬롯), 호진님(지형 외형 새 칸), 꼬리 보스 세션(큐 칸 28 사용 — 그쪽은 다음 번호) |
| Td.3 | 설계 구현 메모·이 계획 실행 기록 |
| Td.4 | 묶음 끝 검토(새 에이전트 하나, 7기준) → 결과 보고, 반영은 사용자 결정 |
| Td.5 | 평가 아티팩트 적용 기록 — 평가 목록 밖 기능이라 차수를 더하지 않음(모래지옥과 같음) |

## 2. 계획에서 정한 것 (확인 대상)

- **TP-1** 큐 칸 번호 `Fumarole = 28`. 꼬리 보스 계획의 예약 번호(23)는 이미 백염이 써서, 꼬리 보스는 연결 때 29 이후를 씁니다. 공유 메모에 적습니다.
- **TP-2** 88 줄: 주체 = `RecipientId`, 근원 없음, 행동 시작 아님(적 행동 간격 없음), `endsStepContacts: true`. 주체가 있어서 대상의 다음 사건(체력)이 88 완료를 기다립니다(주체 막기) — 맞는 순간을 맞추는 장치는 이것 하나입니다.
- **TP-3** 연출 값 경로: 값 묶음 `From`이 이미 받는 지형 외형 표에서 분기공 줄 설정을 꺼냄(모래지옥 TP-1과 같은 길). 줄이 없으면 null. Factory 무변경.
- **TP-4** 연출하지 않는 경우는 한 길 — 설정 null, 그 분기공이 플레이어에게 숨음(`CombatEnvironmentFacts.IsShown`), 대상이 보인 사실에 없음·필드 밖·죽음·표시 없음이면 처리기가 false → 틀이 바로 넘어감. 88은 사실을 바꾸지 않아 반영할 것이 없습니다.
- **TP-5** 실행 종류: 유닛 실행(`ForUnit`, 일반 완료). 완료 = 기다림 조각 끝. 분출 이펙트는 기다리지 않고 스스로 끝납니다(약 4초). 재생 강조·카메라는 없음(흔들림은 큐로 넣을 수 있음).
- **TP-6** 큐 자리: 새 입구 `ForSubjectOnCell` — 칸 = `CombatCuePoints.CellPose(mapper, vent.Terrain.Cell)`, 몸 = `CombatShownFacts.StandingBodyOf(대상)`. 몸 자리를 고른 큐는 대상을 따라갑니다(기존 `stayInPlace` 규칙 그대로).
- **TP-7** 큐 칸 규칙: Start만(분출 시작), 자리 EventCell·SubjectBody, 지연 허용(완료 콜백이 위치를 그리지 않아 토네이도·모래지옥의 지연 금지 이유가 없음), 흔들림 허용.
- **TP-8** 동시 묶음 경계: 88을 만나면 새 묶음을 열고, 88마다 그 대상의 바로 뒤 사건을 **88 값으로 정해진 것만** 차례로 넣습니다 — ① 체력 사건 하나(`BeforeLoss`와 `FinalHealth`가 다를 때: `HealthChanged`·`Died`·`Reconstructed`), ② 재구성이면 바로 뒤 재구성 발동(`CombatEffectsEvent`, 근원 없음) 하나, ③ `ShieldGranted > 0`이면 상태 사건 하나, ④ 그 대상이 소지자인 피해 버림 아이템 사건 하나(물 양동이 — Core `CombatItemEvent.DiscardedByDamage`, 착수 때 사건 값의 단계·종류로 가림). 그 뒤가 88이면 같은 묶음에서 계속, 아니면 묶음을 닫습니다. 예상과 다른 사건(사망 연쇄 등)을 만나면 그 자리에서 닫고, 뒤에 88이 또 오면 새 묶음입니다. 이렇게 하면 턴 정리 단계의 상태 사건(만료 등)이 마지막 대상의 묶음에 끼지 않습니다. 이 규칙은 기존 아이템 규칙(`AttachItemEvents`)보다 먼저 돕니다.
- **TP-9** 설정 기본값: 피격까지 0.15초, 소리 프리셋 −1, 큐 하나(이펙트 `Fumarole`(35)·Start·EventCell·지연 0·보정 0).
- **TP-10** 임시 바닥 판: 프리팹 루트(회전 0) + 자식 Quad(X 90°, 크기 1, 위치 0), 재질 URP Unlit Transparent(`Crack.png`, 색 어두운 회갈색·알파 약 0.85). 외형 크기 1.6(한 칸 = 2 기준이라 칸의 80%), 보정 y 0.01(모래지옥·낭떠러지 바닥과 같은 높이). 값은 사용자가 조정, 아트는 민형님 요청(Td.2).
- **TP-11** InGame 정의는 표 등록 없이 에셋만(모래지옥 TP-10과 같음 — 스테이지가 정의를 직접 참조).
- **TP-12** 지형 종류 이름 원본: `EnvironmentVisualKinds.TerrainKind(StaticTerrainKind)` 새 입구 하나를 사실 입구와 상태 설명이 함께 부름(정적 지형 → View 종류 대응이 두 벌이 되지 않게). 상태 설명은 지형 출처면 늘 그 지형 외형의 이름이고, 외형이 없으면 지금처럼 예외(낙석·용암 분출 외형 이름과 같은 규칙). 출처 인스턴스 0이면 이름만 쓰는 지금 규칙은 그대로.
- **TP-13** 호버 토큰 이름 `체력1`~`체력3`·`보호막1`~`보호막3`, 값 = 비율(%) 정수. 쌍은 Core 계약상 늘 3개라 색인 0~2.
- **TP-14** 소리: 슬롯 `FumaroleEruption` = null(AudioSystem 슬롯 대기), 프리셋은 설정 값, 분출 시작 순간. 숨은 분기공이면 내지 않음.
- **TP-15** FM-a에서 88은 사실 처리기 칸(사실 처리기는 이 형식을 모르고 지나감 — 모래지옥 90과 같음), FM-c에서 칸 `Fumarole`로 옮김.
- **TP-16** 몸이 여러 칸인 대상도 분출 자리는 Core가 고른 분기공 칸 하나(`Terrain.Cell`)입니다(설계 P3).

## 3. 커밋 묶음 (사용자)

| 묶음 | 내용 | 조건 |
|---|---|---|
| FM-0·FM-a | `Terrain_Fumarole.asset`·`TerrainVisual_Fumarole.asset`·임시 프리팹·재질(+ `.meta`, 새 폴더 `.meta`), 표 한 줄, `EnvironmentVisualKinds.cs`, `CombatEventTypeTable.cs`의 88 줄, `CombatEnvironmentTokenBindings.cs` | 외형·토큰 줄은 한 커밋(외형만 있으면 진입이 멈춤) |
| FM-b | 새 `.cs` 둘(+ `.meta`), `TerrainVisualDataSO.cs`, `CombatPresentationCueRules.cs`, 기본 설정 에셋(+ `.meta`), 외형 에셋 연결 | 코드와 에셋 한 커밋 |
| FM-c | 새 `.cs` 하나(+ `.meta`), 바뀐 파일(형식 표·처리기 표·Presenter·값 묶음·동시 묶음·큐 자리·소리 표·상태 설명·상태 묶음 생성·표시 표 묶음) | 한 커밋 |
| FM-d | 문서 | |

## 4. 실행 기록

### 4.1 FM-0~FM-c 코드·에셋 완료 (2026-11-22, 사용자 "FM-c 까지 진행" = TP 그대로, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, Unity 확인 U0·Ua·Ub·Uc 대기)

사용자 지시로 FM-0~FM-c를 이어서 했습니다(Phase마다 멈추지 않음). MSBuild·Unity 실행 없음. 착수 때 다른 세션이 2장 보스 에셋(`UnitVisual_Chapter2TailBoss.asset`·`Stage2Boss/` 등)을 만들고 있었지만 이번에 고칠 코드 파일은 HEAD와 같았습니다 — **꼬리 보스 연결 줄은 이 묶음 위에서 해야 합니다**(§0, 큐 칸은 29 이후·처리기 표 인자는 `fumarole` 뒤).

**바꾼 것**

| Phase | 파일 | 내용 |
|---|---|---|
| FM-0 | 새 `DataBaseSO/InGameGroup/Terrain/Item/Terrain_Fumarole.asset` + `.meta` | 종류 10, `fumaroleRolls` 세 쌍 = (10, 15)·(20, 30)·(30, 45). 다른 칸은 SO 기본값 |
| FM-a | `Display/Map/EnvironmentVisualKinds.cs` | 새 입구 `TerrainKind(StaticTerrainKind)`(분기공 줄 포함), 사실 입구의 정적 지형 갈래 일곱이 그것을 부름. 동작 같음(지원하지 않는 정적 종류의 예외 문구만 바뀜). 현강님 줄 바뀜 — 공유 |
| FM-a | `Playback/Ordering/CombatEventTypeTable.cs` | 88 줄(주체 `RecipientId`·`endsStepContacts`), FM-c에서 칸 `Fumarole`로 |
| FM-a | `Input/Assist/CombatEnvironmentTokenBindings.cs` | 분기공 줄 — 토큰 여섯(`체력1`~`체력3`·`보호막1`~`보호막3`), 도우미 `FumaroleCost`·`FumaroleShield` |
| FM-a | 새 `Prefabs/Default/Environment/Terrain_Fumarole.prefab`·`Fumarole/FumaroleVent.mat` + `.meta`(폴더 `Fumarole.meta` 포함) | 루트 + 자식 Quad(X 90°), 그림자 끔, 레이어 Default, 정렬 순서 −2. 재질 URP Unlit Transparent, 기본 맵 `Resources/VFX/Textures/Crack.png`, 색 (0.38, 0.27, 0.2, 0.85) |
| FM-a | 새 `DataBaseSO/ViewGroup/TerrainVisual/Item/TerrainVisual_Fumarole.asset` + `.meta`, `TerrainVisualDataTable.asset` 한 줄 | `OnTile`·임시 바닥 판·보정 y 0.01·크기 1.6·표면 높이 0·이름 "분기공"·설명(토큰 여섯) |
| FM-b | `DataBaseSystem/Data/View/CombatPresentation/CombatPresentationCueRules.cs` | 큐 칸 `Fumarole = 28`(시점 Start, 자리 EventCell·SubjectBody, 지연·흔들림 허용) |
| FM-b | 새 `DataBaseSystem/Data/View/Table/Terrain/Item/FumarolePresentationSettingsData.cs`·`FumarolePresentationSettingsSO.cs` + `.meta` | 값(피격까지 시간·분출 소리 프리셋·분출 큐)·검사·툴팁 |
| FM-b | `DataBaseSystem/Data/View/Table/Terrain/Item/TerrainVisualDataSO.cs` | Data 속성 `FumarolePresentation`(생성자 끝 선택 인자), SO 칸 `fumarolePresentation`, 모래지옥 칸 옆 검사 |
| FM-b | 새 `DataBaseSO/ViewGroup/TerrainVisual/Item/FumarolePresentation_Default.asset` + `.meta`, 외형 에셋 연결 | 피격까지 0.15초, 소리 −1, 큐 하나(이펙트 35·Start·EventCell·지연 0) |
| FM-c | `Presentation/Pieces/CombatCuePoints.cs` | 새 입구 `ForSubjectOnCell` |
| FM-c | `Playback/Support/CombatEventSounds.cs` | 슬롯 `FumaroleEruptionSlot`(null)·함수 `FumaroleEruption`(현강님 줄 섞인 파일, 새 줄만) |
| FM-c | `Playback/Support/CombatEventPresentationValues.cs` | 속성 `Fumarole`(생성자 끝 선택 인자), `From`이 지형 외형 표의 분기공 줄 설정을 실음. Factory 무변경 |
| FM-c | 새 `Playback/Handlers/CombatFumaroleEventHandler.cs` + `.meta` | 처리기 |
| FM-c | `Playback/Ordering/CombatEventTypeTable.cs`·`Playback/Handlers/CombatEventHandlerTable.cs`·`Playback/CombatSceneEventPresenter.cs` | 처리기 칸 `Fumarole`·표 인자·갈래·생성 줄 |
| FM-c | `Playback/Ordering/CombatConcurrentGroups.cs` | `AttachFumaroleRecipients`·`AttachFumaroleChain`·`TryJoinFumarole`, `Begin`에서 아이템 규칙 앞 |
| FM-c | `Display/Unit/CombatStatusDescriptionFormatter.cs` | 생성자 끝 인자 `terrains`, 지형 출처 이름 = 그 종류의 지형 외형 이름(분기공 특수 갈래 삭제). 천명님 줄 바뀜 — 공유 |
| FM-c | `Factory/Runtime/InGame/View/CombatUnitStatusFactory.cs`·`CombatDisplayTables.cs:86` | `Create(…, terrains)`·`Terrains` 넘김(우리 줄, 민형님 Factory 공유 대상) |

**계획과 다른 점**

1. 임시 바닥 판의 정렬 순서를 −2로 뒀습니다(계획에 없음). 약한 지반 바닥 판과 같은 값이라 강조 칸 채우기(−1)·테두리(0부터) 아래에 그려집니다.
2. 처리기는 사실 전 시작(`TryBeginBeforeFacts`)에서 엽니다. 88은 사실을 바꾸지 않아 전·후 차이가 없습니다.
3. 동시 묶음의 체력 사건 조건은 `ActualHealthLoss > 0`입니다(Core가 비용 0이면 체력 사건을 내지 않음 — `EnvironmentalHealthLoss.Apply`). 물 양동이는 `ItemEventReason.DamageTaken`으로 가립니다(Core `CombatItemEvent.DiscardedByDamage`).
4. 지원하지 않는 정적 지형 종류의 예외 문구가 "지원하지 않는 Terrain 원본입니다" → "지원하지 않는 정적 지형 종류입니다"로 바뀝니다(Ta.1).

**정적 대조**

- 새 GUID 아홉 저장소 안에서 겹침 없음. 참조: 외형 → 프리팹·연출 설정, 프리팹 → 재질, 표 → 외형.
- 바뀐 생성자·`Create`·`From`의 호출처는 모두 고침(처리기 표·상태 묶음·상태 설명 각 하나, 지형 외형 Data는 끝 선택 인자). `Assets/Tests` 참조 0(큐 규칙 시험은 `StructureHit` 칸만 봄).
- 줄 끝 문자는 파일마다 원래 꼴 그대로(CRLF 파일은 CRLF, LF 파일은 LF).

**Unity 확인(사용자)**

- U0·Ua·Ub·Uc: §1 각 Phase 목록. 특히 **분기공이 없는 전투도 진입이 되는지**(토큰 줄), 모래지옥 전투가 전과 같은지(지형 종류 입구), 부트 DB 생성(연출 설정 연결), 턴 끝 정리 사건이 분기공 묶음에 끼지 않는지(Uc 8).
- 시험 배치(사용자 로컬): 같은 전투 스테이지 지형 목록에 `Terrain_Fumarole`을 2~3칸, 아군·적이 한 칸씩 서게.

**남은 것:** FM-d(문서·공유·묶음 끝 검토), Unity 확인, 커밋(§3 묶음).

### 4.2 FM-d 문서·공유 (2026-11-22, 사용자 "FM-d 진행", 코드 변경 없음)

- Td.1 안내: 폴더 배치 안내(`Handlers/` 줄에 `CombatFumaroleEventHandler`, §2 규칙 줄 둘 — "근원 없는 환경 피해가 같은 순간 여러 대상에" · "정적 지형 종류 → View 종류 대응"), 이펙트·소리 창구 안내 §1.3(분기공 분출 줄·바닥 판은 외형 프리팹), 사운드 작업자 안내 §3·§4.3·§6(슬롯 하나·프리셋 칸). 세 문서 제목에 분기공을 더했습니다.
- Td.2 공유(미전달): 새 [분기공 공유](../handoffs/2026-11-22-combat-fumarole-view-share.md) 한 곳에 받는 사람마다 절 — 천명님(요청 없음, 상태 설명 출처 줄 바꿈·확인 부탁 하나), 민형님(Factory 한 줄·`Fumarole` 이펙트 사용·바닥 아트 요청), 현강님(파일 셋, `EnvironmentVisualKinds` 기존 줄 바뀜), 호진님(지형 외형 칸·큐 칸 28), 꼬리 보스 세션(큐 칸 29 이후·처리기 표 인자 순서), 사운드 작업자(슬롯 하나). Core 전달 문서는 고치지 않았습니다(요청 없음).
- Td.3 설계 §9 구현 메모, 이 기록.
- Td.5 평가 아티팩트: 평가 목록 밖 기능이라 차수를 더하지 않습니다.
- Td.4 묶음 끝 검토: §4.3.

### 4.3 묶음 끝 검토 (2026-11-22, 새 에이전트 하나, 읽기 전용 — 컴파일·Unity 실행 없음)

**약 8.8**(SSOT 8.5·SOLID 8.5·FW 9.5·독립성 8.0·캡슐화 9.0·C#/Unity 9.0·If/Tick 9.0). 컴파일 오류 후보 0(오버로드 모호성·서명·using·호출처·패턴 구문·에셋 GUID·YAML 값·설명 토큰 확인), 높음 0, 중간 2, 낮음 4. 중간 둘은 코드로 다시 확인했습니다(맞음).

- **M1(결함) 진영 끝 아이템 사건이 분기공 묶음에 붙음** — `CombatConcurrentGroups.ScanHolderGroup`은 같은 행동 구간에서 같은 소지자의 묶음을 장벽 너머까지 찾습니다. 분기공 대상 A가 진영 끝 아이템(`FactionTurnEnd`, 뒤쪽부터 찾음)을 들고 있으면 그 사건(과 바로 뒤 회복 체력 사건)이 A의 분기공 묶음에 붙어, 사이에 장벽이 없으면 뒤 대상 B의 분출·피격과 함께 재생됩니다. `AttachFumaroleRecipients` 주석의 "진영 끝 아이템 사건은 끼지 않습니다"가 틀렸습니다(TP-8·Uc 8과 어긋남). 권장: 아이템 규칙이 분기공 묶음을 소지자 묶음으로 보지 않게(그 묶음은 건너뜀 — 분기공이 없을 때와 같은 결과). 물 양동이 버림은 분기공 규칙이 먼저 넣어 영향 없음.
- **M2(잠복 결함) 88에 주체를 주어 생긴 F1 길** — 밀림과 함께 가는 피격 실행의 통과 규칙(`CombatPushAlongsidePass.Passes`)은 캐릭터 사건이 아닌 사건을 모두 통과시킵니다. 대상 A의 그 실행이 남아 있을 때 88(A)이 오면 막히지 않고, 처리기가 같은 유닛의 유닛 실행을 열다 `CombatPieceRunPlayer.TryBeginCore`가 예외("같은 유닛의 실행이 아직 끝나지 않았습니다")를 냅니다. 지금 턴 끝 경로는 사이에 주체 없는 장벽이 끼어 닿지 않을 것으로 보이나(추정), 턴 끝에 미는 기믹이 생기면 닿습니다. 권장: 처리기가 `_pieces.HasUnitRun(대상)`이면 연출 없이 지나감(특성 처리기의 "바쁘면 건너뜀"과 같은 꼴 — 체력 사건은 지금처럼 주체 막기로 기다림).
- L1 분출 큐에 지연을 주면 그 큐가 시작할 때까지 유닛 실행이 남아, 실제 피격 시각이 max(`hitDelaySeconds`, 큐 지연)이 됩니다. 권장: 툴팁에 적음.
- L2 물 양동이 갈래에 잃은 체력 조건이 없습니다(Core는 잃었을 때만 버림). 권장: `ActualHealthLoss > 0`을 같이 검.
- L3 "연출할 수 있는 대상" 식이 분기공·모래지옥 처리기·사건 Presenter의 유닛 행동 판정 세 곳에 있습니다(SSOT 사본). 권장: 이번에는 그대로, 다음 후보(모래지옥 줄까지 함께 옮겨야 함).
- L4 상태 설명 출처 이름 — 문제 아님(지형 출처는 Core에서 분기공 하나, 예외 조건은 전과 같음).

반영 여부는 사용자 결정 대기.

### 4.4 검토 권장 반영 (2026-11-22, 사용자 "권장대로 반영", 컴파일 미확인, 새 시험 없음, 시험 변경 없음)

| 항목 | 파일 | 바꾼 것 |
|---|---|---|
| M1 | `Playback/Ordering/CombatConcurrentGroups.cs` | 분기공 규칙이 만든 묶음 번호를 `_fumaroleGroups`에 남기고(`Clear`에서 비움), 아이템 규칙의 소지자 묶음 찾기(`ScanHolderGroup`)가 그 묶음을 건너뜀. 턴 끝 아이템은 분기공이 없을 때와 같은 묶음(보통 묶음 밖 = 분기공 묶음이 다 끝난 뒤)으로 갑니다. 규칙 주석 고침 |
| M2 | `Playback/Handlers/CombatFumaroleEventHandler.cs` | 대상에게 끝나지 않은 유닛 실행이 있으면(`_pieces.HasUnitRun`) 분출 연출 없이 지나감. 체력 사건은 지금처럼 그 실행 끝을 기다림 |
| L1 | `DataBaseSystem/Data/View/Table/Terrain/Item/FumarolePresentationSettingsSO.cs` | 큐 툴팁에 "지연이 Hit Delay Seconds보다 길면 맞는 것도 늦어짐(둘 중 긴 쪽)" |
| L2 | `CombatConcurrentGroups.cs` | 물 양동이 갈래에 `ActualHealthLoss > 0` 조건 |

그대로: L3(연출할 수 있는 대상 식 세 곳 — 다음 후보), L4(문제 아님). Uc 8(턴 끝 아이템·상태 만료가 분기공 묶음 뒤에 나옴)이 M1 확인 항목입니다.
