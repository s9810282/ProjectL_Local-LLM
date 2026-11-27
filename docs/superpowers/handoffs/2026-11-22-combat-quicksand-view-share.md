# 1장 모래지옥 전투 View 대응 — 공유 메모 (2026-11-22, 미전달)

> 보내는 사람: 용근(전투 View). 받는 사람: 천명님(Core), 민형님(Factory·이펙트), 현강님(소리·환경 설명), 호진님(지형 외형 표·SO 모드 도구), 사운드 작업자.
> 근거: [모래지옥 View 설계](../specs/2026-11-22-combat-quicksand-view-design.md) QS1~QS8, [Task 계획](../plans/2026-11-22-combat-quicksand-view-plan.md) §4.1. 컴파일·Unity 재생은 아직 확인하지 않았습니다.

## 요약

천명님 Core(`f42a0a587`·`12e84e4f6`)의 모래지옥을 전투 View가 받습니다.

- 모래지옥 칸은 지형 외형 `TerrainVisual_Quicksand`(민형님 `SandHell.prefab`)로 보입니다. 호버에 이름·설명이 나옵니다.
- 턴 끝에 사건 89가 오면 옮겨지는 유닛이 입구에서 가라앉고 출구에서 올라옵니다. 교환이면 둘이 함께 움직입니다.
- 뒤따르는 두 `Moved`는 걸음을 다시 재생하지 않고 사실만 맞춥니다. 착지 효과(지뢰 등)는 올라온 뒤 Core 순서대로 나옵니다.
- 사건 90은 사실만 반영합니다(연출 없음).
- 운영 스테이지 배치는 아직 없습니다. 확인은 로컬 시험 배치로 합니다.

## 1. 천명님 (Core)

요청은 없습니다. 확인 부탁 둘과 View가 Core 계약을 읽는 방식입니다.

**View가 읽는 것**
- 89의 `InitiatorMove`·`PartnerMove` 사건 참조로 모래지옥 이동을 알아봅니다. 이동 원인의 `QuicksandEntry`는 계약 어셈블리 안쪽이라 View에서 읽을 수 없습니다.
- 89의 `Entry`·`Exit` 지형 사실로 각 참가자가 떠나는 모래지옥과 닿는 모래지옥을 구합니다(발동자 = 입구 → 출구, 상대 = 출구 → 입구).
- 90(`QuicksandArrival`)은 표지로만 받습니다. 가리키는 사건은 결과 목록에서 그대로 재생합니다.
- 합법 출구·차례·난수는 다시 계산하지 않습니다.

**확인 부탁**
1. 플레이어에게 숨은 모래지옥이 발동하면 공개 범위가 바뀌나요? 지금 View는 숨은 쪽에서는 이펙트·소리를 내지 않고 유닛 움직임만 보입니다. 코드로는 Core가 공개 범위를 바꾸지 않는 것으로 읽혔습니다.
2. 플레이어에게 출구 후보를 미리 보여 줄 일이 생기면, 플레이어 시점 출구 조회(지금 `QuicksandSettlement.LegalExits`는 internal)를 부탁드릴 수 있을까요? 이번 범위에서는 하지 않았습니다(설계 Q-QS6).

**데이터:** InGame 지형 정의 `DataBaseSO/InGameGroup/Terrain/Item/Terrain_Quicksand.asset`(종류 12)을 만들었습니다. 스테이지 배치는 하지 않았습니다.

## 2. 민형님 (Factory·이펙트)

**Factory 연결 줄 둘** — 사건 연출 값 묶음이 지형 외형 표에서 모래지옥 연출 설정을 읽게 인자를 하나 더했습니다.
- `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs:136` — `CombatEventPresentationValues.From(presentation, tables.LavaEruption, tables.Terrains)`
- `Factory/Runtime/InGame/View/CombatTraitPreviewFactory.cs:119` — 같은 인자

**`SandHell.prefab` 사용**
- 지형 외형의 프리팹으로 그대로 씁니다. 타일 위 방식이고, 크기 1.4285715(한 칸 = 2 기준, 칸 간격 1.5에 맞춰 약 1.5로 그려짐), 위치 보정 y 0.01입니다.
- Prewarm이 꺼져 있어 전투 진입·풀 재사용 때 약 3초 동안 표면이 드러납니다. 그대로 받아들였습니다. 프리팹은 고치지 않았습니다.
- 유닛이 빨려 드는 연출은 프리팹이 아니라 View 이동 조각이 맡습니다(README의 "추후 View 이동 연출"이 이것).

## 3. 현강님 (소리·환경 설명)

현강님 줄이 있는 파일 셋에 새 줄만 더했습니다.
- `ViewSystem/Combat/Display/Map/EnvironmentVisualKinds.cs` — `StaticTerrainKind.Quicksand → TerrainContentKind.Quicksand` 한 줄. 없으면 보이는 모래지옥 하나로 지형 표시가 멈췄습니다.
- `ViewSystem/Combat/Input/Assist/CombatEnvironmentTokenBindings.cs` — 지형 설명 토큰 표의 고정 문구 줄에 `Quicksand`. 전투 진입 때 등록된 지형 외형마다 이 표를 묻기 때문에, 외형을 등록하면 이 줄이 필요합니다.
- `ViewSystem/Combat/Playback/Support/CombatEventSounds.cs` — 슬롯 둘 `QuicksandSinkSlot`·`QuicksandRiseSlot`(연결 대기 null)과 함수 `QuicksandSink(preset)`·`QuicksandRise(preset)`.

## 4. 호진님 (지형 외형 표·SO 모드 도구)

- 지형 외형 SO `TerrainVisualDataSO`에 칸 `quicksandPresentation`(새 SO `QuicksandPresentationSettingsSO`)을 더했습니다. 토네이도 칸과 같은 규칙입니다(모래지옥이면 필수, 아니면 비워야 함). `GetData`의 생성 줄에 인자가 하나 늘었습니다.
- Data `TerrainVisualData.QuicksandPresentation`은 기본 모습에만 있고, 챕터 모습은 null입니다(읽는 곳은 사건 연출 값 묶음 하나).
- 큐 규칙의 토네이도 지연 문구 `TornadoNoDelayRule`을 토네이도·모래지옥 공용 `RelocationNoDelayRule`로 넓혔습니다. 토네이도 검사 동작과 토네이도 설정 툴팁은 그대로입니다.
- SO 모드 도구: 새 지형 정의 `Terrain_Quicksand`가 지형 목록에 나올 것입니다. 3D 미리보기는 외형 프리팹(파티클)만 놓으므로 영향이 없을 것으로 봅니다(확인 대상).

## 5. 사운드 작업자

[사운드 작업자 안내](2026-10-28-combat-sound-guide-for-sound-worker.md) §3(목록)·§4.3(프리셋 칸)·§6(만들어 주실 슬롯)에 줄을 더했습니다.

| 소리 | 칸 | 언제 | 프리셋 |
|---|---|---|---|
| 모래지옥 가라앉기 | (대기) `QuicksandSink` | 입구에서 가라앉기 시작(교환이면 둘 다, 보이는 모래지옥만) | 모래지옥 연출 설정 `sinkSoundPreset` |
| 모래지옥 올라오기 | (대기) `QuicksandRise` | 출구에서 올라오기 시작 | 같은 설정 `riseSoundPreset` |

슬롯이 생기면 `CombatEventSounds.cs`의 두 슬롯 줄만 채우면 됩니다.
