# 2장 분기공 전투 View 대응 — 공유 메모 (2026-11-22, 미전달)

> 보내는 사람: 용근(전투 View). 받는 사람: 천명님(Core), 민형님(Factory·이펙트·아트), 현강님(환경 설명·소리), 호진님(지형 외형 표·SO 모드 도구), 꼬리 보스 View 작업 세션, 사운드 작업자.
> 근거: [분기공 View 설계](../specs/2026-11-22-combat-fumarole-view-design.md) FM1~FM9, [Task 계획](../plans/2026-11-22-combat-fumarole-view-plan.md) §4.1. 컴파일·Unity 재생은 아직 확인하지 않았습니다.

## 요약

천명님 Core(`f42a0a587`·`12e84e4f6`)의 분기공을 전투 View가 받습니다.

- 분기공 칸은 지형 외형 `TerrainVisual_Fumarole`(임시 균열 바닥 판)로 보입니다. 호버에 이름과 세 쌍의 비율(Core 사실 값)이 나옵니다.
- 턴 끝에 사건 88이 오면 그 분기공 칸에 분출 이펙트(민형님 `Fumarole`)가 나고, 0.15초 뒤 그 유닛이 맞습니다. 같은 턴 끝의 분기공은 함께 분출합니다.
- 맞는 모습·사망·재구성·보호막(HUD 아이콘과 유지 이펙트)·물 양동이는 지금 길 그대로입니다.
- 보호막 아이콘 설명의 출처 이름은 이제 분기공 지형 외형 이름에서 읽습니다.
- 운영 스테이지 배치는 아직 없습니다. 확인은 로컬 시험 배치로 합니다.

## 1. 천명님 (Core)

요청은 없습니다. View가 Core 계약을 읽는 방식과, 바꾼 천명님 줄 하나입니다.

**View가 읽는 것**
- 88의 `RecipientId`(주체), `Terrain`(분출 자리 = `Terrain.Cell`, 공개 여부 = `KnownTo`), `ActualHealthLoss`·`ShieldGranted`(뒤따르는 사건을 어디까지 함께 묶을지)만 읽습니다. 추첨·비율·난수는 다시 계산하지 않습니다.
- 차례는 `FumaroleSettlement.Resolve`대로 받습니다: 88 → 체력(또는 재구성 + 재구성 발동) → 보호막 상태 사건 → 물 양동이 버림(`CombatItemEvent.DiscardedByDamage`). 이 차례가 바뀌면 동시 묶음 규칙(`CombatConcurrentGroups.AttachFumaroleRecipients`)도 맞춰야 합니다.
- 호버 비율은 지형 사실의 `EndOccupancy.FumaroleRolls`(늘 세 쌍)에서 읽습니다.

**바꾼 천명님 줄** — `ViewSystem/Combat/Display/Unit/CombatStatusDescriptionFormatter.cs`의 지형 출처 이름 줄(`9fcd30f4d`)
- 전: `EffectOwnerKind.Terrain when value.DefinitionKey == (int)StaticTerrainKind.Fumarole => "분기공"`
- 후: `EffectOwnerKind.Terrain => 그 정적 지형 종류의 지형 외형 이름`(`EnvironmentVisualKinds.TerrainKind(StaticTerrainKind)` → 지형 외형 표). 이름 원본이 외형 한 곳이 됩니다. 분기공이 아닌 지형 출처는 전처럼 예외입니다(외형이 없거나 종류를 모르면).
- 출처 인스턴스 0이면 이름만 쓰는 규칙("분기공 보호막은 여러 칸에서 받은 잔량을 하나의 출처로 집계")은 그대로입니다.
- 생성자 끝에 인자 `terrains`가 늘었습니다(상태 묶음 생성 `CombatUnitStatusFactory.Create`가 넘김).

**데이터:** InGame 지형 정의 `DataBaseSO/InGameGroup/Terrain/Item/Terrain_Fumarole.asset`(종류 10, 기본 비율 세 쌍)을 만들었습니다. 스테이지 배치는 하지 않았습니다.

**확인 부탁:** 플레이어에게 숨은 분기공이 발동해도 공개 범위는 바뀌지 않는 것으로 읽었습니다. 맞으면 View는 지금처럼 숨은 분기공에서는 분출 이펙트·소리를 내지 않고 맞는 것·보호막만 보입니다.

## 2. 민형님 (Factory·이펙트·아트)

**Factory 연결 줄 하나**(우리 줄) — 상태 묶음 생성에 지형 외형 표를 넘겼습니다.
- `Factory/Runtime/InGame/View/CombatUnitStatusFactory.cs` — `Create(…, whiteFlame, terrains)` → `new CombatStatusDescriptionFormatter(…, terrains)`
- 부르는 곳 `ViewSystem/Combat/CombatDisplayTables.cs:86`이 `Terrains`를 넘깁니다.
- 사건 연출 값 묶음은 모래지옥 때 더한 지형 외형 표 인자를 그대로 써서 Factory 생성 줄은 바뀌지 않았습니다.

**`Fumarole` 이펙트 사용**
- 분기공 연출 설정 `TerrainVisual/Item/FumarolePresentation_Default`의 큐 하나로 씁니다: 이펙트 `Fumarole`(35), 시점 Start, 자리 = 그 분기공 칸(EventCell), 보정 0.
- 한 번 재생(4초)이라 기다리지 않고 스스로 끝납니다. 프리팹은 고치지 않았습니다.
- 맞는 순간은 분출 시작 + 0.15초입니다(README의 압력 기둥 0.105초·수증기 0.12초 뒤). 값은 같은 설정의 `hitDelaySeconds`입니다.

**바닥 아트 요청** — 분기공 칸에 늘 보이는 바닥이 없어 임시 판을 만들었습니다.
- 지금: `Prefabs/Default/Environment/Terrain_Fumarole.prefab`(Quad + 재질 `Fumarole/FumaroleVent.mat` = URP Unlit Transparent, 텍스처 `Resources/VFX/Textures/Crack.png`, 어두운 회갈색, 그림자 끔, 정렬 순서 −2). 외형 크기 1.6(한 칸 = 2 기준 → 칸의 약 80%), 보정 y 0.01.
- 부탁: 분출 이펙트와 어울리는 분기공 바닥(구멍·균열 모양). 평소에 작은 수증기를 반복할지도 정해 주시면 좋겠습니다(지금은 없음). 프리팹이 오면 지형 외형의 프리팹 칸만 바꿉니다.

## 3. 현강님 (환경 설명·소리)

현강님 줄이 있는 파일 셋을 고쳤습니다.
- `ViewSystem/Combat/Display/Map/EnvironmentVisualKinds.cs` — **기존 줄이 바뀌었습니다.** 정적 지형 종류 → View 종류 대응을 새 입구 `TerrainKind(StaticTerrainKind)` 하나로 옮기고, 사실 입구의 `StaticTerrainFact { Kind: … }` 갈래 일곱을 `StaticTerrainFact terrain => TerrainKind(terrain.Kind)` 한 줄로 바꿨습니다. 분기공 줄은 새 입구에 있습니다. 동작은 같고, 지원하지 않는 정적 종류의 예외 문구만 "지원하지 않는 정적 지형 종류입니다: …"로 바뀝니다. 상태 설명도 같은 입구를 부릅니다(대응이 두 벌이 되지 않게).
- `ViewSystem/Combat/Input/Assist/CombatEnvironmentTokenBindings.cs` — 분기공 줄(토큰 여섯 `체력1`~`체력3`·`보호막1`~`보호막3`, 값은 비율 %)과 도우미 `FumaroleCost`·`FumaroleShield`. 전투 진입 때 등록된 지형 외형마다 이 표를 묻기 때문에, 외형을 등록하면 이 줄이 필요합니다.
- `ViewSystem/Combat/Playback/Support/CombatEventSounds.cs` — 슬롯 `FumaroleEruptionSlot`(연결 대기 null)과 함수 `FumaroleEruption(preset)`. 새 줄만입니다.

## 4. 호진님 (지형 외형 표·SO 모드 도구)

- 지형 외형 SO `TerrainVisualDataSO`에 칸 `fumarolePresentation`(새 SO `FumarolePresentationSettingsSO`)을 더했습니다. 토네이도·모래지옥 칸과 같은 규칙입니다(분기공이면 필수, 아니면 비워야 함). `GetData`의 생성 줄에 인자가 하나 늘었습니다.
- Data `TerrainVisualData.FumarolePresentation`은 기본 모습에만 있고, 챕터 모습은 null입니다(읽는 곳은 사건 연출 값 묶음 하나).
- 큐 칸 `CombatCueEvent.Fumarole = 28`을 더했습니다(시점 Start, 자리 EventCell·SubjectBody, 지연·흔들림 허용).
- SO 모드 도구: 새 지형 정의 `Terrain_Fumarole`이 지형 목록에 나올 것입니다. 3D 미리보기는 외형 프리팹(평면 판)을 놓으므로 영향이 없을 것으로 봅니다(확인 대상).

## 5. 꼬리 보스 View 작업 세션

[꼬리 보스 계획](../plans/2026-11-20-combat-tail-boss-view-plan.md) §4.2의 연결 줄이 이 묶음과 같은 파일 여섯(`CombatPresentationCueRules`·`CombatEventTypeTable`·`CombatEventHandlerTable`·`CombatSceneEventPresenter`·`CombatConcurrentGroups`·`CombatEventSounds`)을 고칩니다. 이 묶음 위에서 해 주세요.
- **큐 칸 번호:** 계획의 `TailBoss = 23`은 백염(23~25)이 이미 썼고, 모래지옥 27·분기공 28입니다. 꼬리 보스는 29 이후를 써야 합니다.
- **처리기 표:** `CombatEventHandlerTable.Create`의 끝 인자가 `quicksand, fumarole`입니다. 꼬리 보스 인자는 그 뒤에 둡니다.
- **동시 묶음:** `Begin`에 분기공 규칙이 아이템 규칙 앞에 들어갔고, 아이템 규칙의 소지자 묶음 찾기(`ScanHolderGroup`)는 분기공 묶음(`_fumaroleGroups`)을 건너뜁니다. 77 붙이기 규칙의 자리는 그 뒤 순서를 보고 정해 주세요.

## 6. 사운드 작업자

[사운드 작업자 안내](2026-10-28-combat-sound-guide-for-sound-worker.md) §3(목록)·§4.3(프리셋 칸)·§6(만들어 주실 슬롯)에 줄을 더했습니다.

| 소리 | 칸 | 언제 | 프리셋 |
|---|---|---|---|
| 분기공 분출 | (대기) `FumaroleEruption` | 턴 끝, 분기공 위 유닛마다 분출이 시작하는 순간(같은 턴 끝은 함께, 보이는 분기공만) | 분기공 연출 설정 `eruptionSoundPreset` |

맞는 소리는 그 유닛 외형의 피격 소리 줄 그대로입니다. 슬롯이 생기면 `CombatEventSounds.cs`의 슬롯 줄 하나만 채우면 됩니다.
