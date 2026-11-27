# 전투 이펙트·소리 창구 안내 (2026-10-29, 2026-11-01 이펙트 구조 2판·2026-11-12 소리 프리셋 원본·2026-11-17 새 클립 연결·클립 칸 다시 짜기·유닛 소리·2026-11-18 특수 공격 동작·Event4·5 반영·2026-11-18 포효 = 보스 공격·코드 모션 걷기 반영·2026-11-22 1장 보스 패턴·모래지옥·분기공 반영·2026-11-23 근접 베기 이펙트·2026-11-24 본진 파괴 이펙트 반영, 미전달)

> 보내는 사람: 용근(전투 View). 받는 사람: 전투 연출(이펙트·흔들림)을 넣는 사람, 사운드 작업자.
> 기준: 사용자 커밋 `efa5e7d7`(이펙트 창구 확장 + 소리 창구 2차) 위에 [클립 칸 다시 짜기](../specs/2026-11-17-combat-unit-clip-slot-redesign-design.md)(시점 이름·접촉 고르기·이벤트 지점)와 [유닛 소리를 유닛마다](../specs/2026-11-17-combat-unit-sound-per-unit-design.md)(공격·피격·사망 소리 = 유닛 외형 줄)를 반영했습니다(2026-11-17).
> 이 문서는 **어느 사건의 연출을 어느 에셋의 어느 칸에 넣는지**(§1)와 **이펙트·흔들림을 넣는 규칙**(§2~§3)을 모은 안내입니다.
> **소리**의 슬롯·프리셋 번호·시점 값은 [사운드 작업자 안내](2026-10-28-combat-sound-guide-for-sound-worker.md)가 원본입니다. 이 문서는 소리 칸의 위치만 적고 그쪽 절을 가리킵니다.

## 1. 한눈에: 사건마다 넣는 칸

에셋 경로는 모두 `Assets/ProjectL/DataBaseSO/ViewGroup/` 아래입니다. "시점"·"자리"는 그 칸에서 고를 수 있는 값입니다(뜻은 §2.3·§2.4). 표에 없는 값을 넣으면 Play 시작 때 멈춥니다(§2.10).

### 1.1 공격·피격·사망(유닛 연출)

| 사건 | 이펙트·흔들림 칸 | 시점 | 이펙트 자리 | 소리(무엇 + 언제 한 줄) |
|---|---|---|---|---|
| 근접 공격 | 공격 묶음 `CombatPresentation/AttackSetting/CombatAttack_*`의 `cues`(effects·shakes) | Start · Event1~5 · Contact(Every·FirstHit) · End | ActorEventPoint · ActorBody, Contact·Every면 Contact(맞은 대상 몸 가운데) | 유닛 외형 `UnitVisual/Item/**/UnitVisual_*`의 `attackSounds` |
| 원거리 공격 | 같은 칸 | 같음(Contact = 투사체가 닿는 순간) | ActorEventPoint · ActorBody, Contact·Every면 Contact(닿은 점) | 같음 |
| 투사체 비행·착탄 | 착탄 이펙트는 위 원거리 공격의 Contact 이펙트 | — | — | 투사체 부품 `CombatPresentation/Projectile/CombatProjectile_*`의 `flightSoundPreset`·`impactSoundPreset`(슬롯 대기) + `flightSoundDelay`·`impactSoundDelay` |
| 피격(죽지 않을 때) | 반응 묶음 `CombatPresentation/HitSetting/CombatUnitReaction_Default`의 `hitCues`(effects·shakes·flash) | Start · Event1~5(피격 클립 표식 필요) · End | SubjectBody | 맞은 유닛 외형의 `hitSounds`(슬롯 대기) |
| 사망 | 같은 반응 묶음의 `deathCues`(effects·shakes) | Start · End | SubjectBody | 죽는 유닛 외형의 `deathSounds` |

- 공격 묶음은 여러 유닛이 같이 씁니다(어느 유닛이 어느 묶음인지는 §2.5 표, 또는 [사운드 안내](2026-10-28-combat-sound-guide-for-sound-worker.md) §5.2). 묶음을 고치면 그 유닛 모두에 적용됩니다.
- 반응 묶음은 지금 모든 캐릭터가 하나를 같이 씁니다.
- **소리는 공유 묶음에 없습니다(2026-11-17).** 공격·피격·사망 소리는 유닛 외형 맨 끝 "전투 소리" 줄(번호 · 시점 · 지연)에서 유닛마다 정합니다. 시점 규칙은 위 표와 같습니다(소리는 Contact·Every를 쓸 수 없음). 자세한 값은 사운드 안내 §5.
- 낭떠러지 추락 사망은 사망 칸(`deathCues`)을 쓰지 않습니다. 가라앉기·작아지기 연출과 사망 소리 줄(시작 순간)만 납니다.

### 1.2 필드 사건(사실 사건)

이 칸들은 모두 **이펙트·흔들림만** 받고, **시점은 Start(사건 순간)만** 됩니다. 소리는 소리 표가 사건 순간에 냅니다(시점 칸 없음).

| 사건 | 이펙트·흔들림 칸 | 이펙트 자리 | 소리 번호 칸 |
|---|---|---|---|
| 오브젝트 발동(지뢰)·습득(깃발·보안관 배지) | 오브젝트 외형 `ObjectVisual/Item/ObjectVisual_*`의 `activationCues` | EventCell | 같은 외형의 `objectSoundPreset`(슬롯 대기) |
| 오브젝트 생성 | 칸 없음 | — | 같은 `objectSoundPreset`(슬롯 대기, Core가 이 사건을 아직 내지 않음) |
| 장애물 피해(화약통·보급품) | 장애물 외형 `UnitVisual/Item/Object/UnitVisual_*`의 `obstacleHitCues` | EventCell | 같은 외형의 `unitSoundPreset`(-1이면 프리셋 없이, 나옴) |
| 장애물 파괴 | 같은 외형의 `obstacleDestroyedCues` | EventCell | 같음 |
| 적 구조물(본진 등) 피격 | 구조물 외형 `UnitVisual/Item/Stage1/Enemy/UnitVisual_Headquarters` 등의 `structureHitCues`(흔들림 없음·지연 0) | SubjectBody | 소리 칸 없음 |
| 적 구조물(본진 등) 파괴(2026-11-24) | 같은 외형의 `structureDestroyedCues`. 파괴하는 피격의 `structureHitCues`와 함께 납니다. 몸 표시가 그 순간 사라지므로 **Stay In Place를 켜야** 합니다(끄면 Play 시작 때 멈춤) | SubjectBody(본진은 몸 상자가 없어 발밑 = 2×2 가운데 바닥) | 소리 칸 없음 |
| 낭떠러지 추락(유닛·구조물) | 설정 표 `CombatPresentationSettings/Item/CombatPresentationSettings_Default`의 `fallCues` | EventCell | 같은 설정 표의 `fallSoundPreset`(유닛만, -1이면 프리셋을 바꾸지 않고 냄, 나옴) |
| 약한 지반 붕괴 | 같은 설정 표의 `weakGroundCollapseCues` | EventCell | 같은 설정 표의 `weakGroundCollapseSoundPreset`(나옴). 진입 소리는 같은 표의 `weakGroundEntrySoundPresets`(큐 칸 없음) |
| 아이템 발동 | 아이템 외형 `ConsumableItemVisual/Item/ConsumableItemVisual_*`의 `activationCues` | SubjectBody(소지자) | 같은 외형의 `itemSoundPreset`(슬롯 대기) |

- 장애물 큐 칸은 유닛 외형 SO에 있지만 **장애물 외형만** 받습니다. 캐릭터 외형에 넣으면 Play 시작 때 멈춥니다.

### 1.3 토네이도·기차·카메라

| 사건 | 칸 | 시점·자리 | 소리 |
|---|---|---|---|
| 토네이도 휩쓸림·착지 | 토네이도 연출 설정 `TerrainVisual/Item/TornadoPresentation_Default`의 `cues`(effects·shakes) | Start = 휩쓸리는 순간, End = 내려앉은 순간. 자리는 SubjectBody(그 순간 서 있는 몸). **지연은 0만** | 같은 설정의 `liftSoundPreset`·`landSoundPreset`(슬롯 대기). 발동 소리는 `Tornado` 슬롯(프리셋 없이, 나옴) |
| 모래지옥 이동(2026-11-22) | 모래지옥 연출 설정 `TerrainVisual/Item/QuicksandPresentation_Default`의 `cues`(effects·shakes). 가라앉기·숨음·올라오기 시간·깊이도 같은 설정 | 옮겨지는 유닛마다(교환이면 둘 다). Start = 입구에서 가라앉기 시작, End = 출구에서 올라오기 끝. 자리는 SubjectBody(시작 = 떠나는 몸, 끝 = 도착 몸). **지연은 0만**(토네이도와 같은 이유). 그 쪽 모래지옥이 플레이어에게 숨어 있으면 내지 않음 | 같은 설정의 `sinkSoundPreset`·`riseSoundPreset`(슬롯 대기) |
| 분기공 분출(2026-11-22) | 분기공 연출 설정 `TerrainVisual/Item/FumarolePresentation_Default`의 `cues`(effects·shakes). 분출 시작부터 맞기까지 `hitDelaySeconds`(기본 0.15초)도 같은 설정 | 턴 끝, 분기공에 서 있던 유닛마다(같은 턴 끝의 분기공은 함께). Start = 분출 시작만. 자리는 EventCell(그 유닛이 받은 분기공 칸) 또는 SubjectBody(그 유닛 몸). 지연·흔들림 됨. 기본값 = 이펙트 `Fumarole`(35)·EventCell 하나. 그 분기공이 플레이어에게 숨어 있으면 내지 않고 기다리지도 않음(맞는 것·보호막은 보임) | 같은 설정의 `eruptionSoundPreset`(슬롯 대기) |
| 낙석 경고·착지 | 낙석 설정 `RockfallVisual/Item/RockfallVisual_Default`의 `warningCues`·`impactCues` | 경고 = Start, 자리는 맵 프리팹의 `RockfallTunnelBoom`(없으면 안 나옴). 착지 = End, 자리는 그 칸. 둘 다 EventCell | 같은 설정의 `warningSoundPreset`·`impactSoundPreset`(슬롯 대기) |
| 하붑 구름 | 하붑 설정 `HaboobVisual/HaboobVisual_Default`의 `cloudEffect`·`cloudPositionOffset`·`cloudRotationOffset` | 구름 칸마다 켜 둡니다. 큐가 아니라 시점·지연·끝 칸이 없습니다. 칸 표면이 기준이고, 빠진 칸은 방출을 멈춰 서서히 사라집니다 | 하붑 설정 `relocationSoundPreset`(슬롯 대기) |
| 기차 통과 | 레일 외형 `RailwayVisual/Item/RailwayVisual_Default`의 `effect` 하나 | 통과를 시작할 때 열차마다 하나. 열차를 따라 움직입니다 | `TrainCall`(프리셋 없이, 나옴) |
| 보스 포효(2026-11-18부터 보스 공격 클립) | 이펙트·흔들림 = 보스 공격 묶음 `CombatPresentation/AttackSetting/CombatAttack_Stage1Boss`의 `cues`(근접 공격 칸과 같은 규칙). 카메라 = 설정 표 "카메라 연출" `roarZoomRatio`·`roarZoomSeconds`·`roarShake*` | 큐는 근접 공격과 같음. 카메라는 코드 고정: 줌인 = 공격 시작, 흔들림 = 맞는 순간, 줌 복귀 = 클립 끝 뒤(줌인·복귀 각 `roarZoomSeconds`) | 보스 외형의 `attackSounds` 줄을 그 시점·지연대로(보스 공격 클립 기준) |
| 1장 보스 패턴(2026-11-22) | 값 표 `Stage1BossVisual/Item/Stage1BossVisual_Default`의 `waveWarningCues`·`waveImpactCues`·`roarWarningCues`·`stompCues`·`debrisBreakCues`(이펙트·흔들림). 잔해가 떨어질 때는 낙석 설정의 `impactCues`(낙석과 같은 조립) | 모두 EventCell(칸 표면, 보정은 큐 항목 칸). 음파 예고 = 예고 순간, 열마다 보스가 차지하지 않은 가장 위 칸. 음파 충격 = 떠나는 순간(확성기가 쏘는 순간 + `waveHitDelay`), 공격한 확성기마다 그 확성기 자리(앞 = 보드 아래쪽, 지금 비어 있음). 열을 따라 날아가는 음파 바람은 큐가 아니라 값 표 칸 `waveWindEffect`·`waveWindOffset`·`waveWindRotation`·`waveWindSpeed`(지금 민형님 `SoundWind`(49)·보정 (0, 1.8, 2)·회전 (−90, 0, 0)·12)이고, 대상은 바람이 닿을 때 맞음(계획 §5.19). 포효 예고 = 예고 순간, 부채꼴 맨 윗줄 가운데 칸. 발구르기 = 발이 닿는 순간(보스 클립 묶음 발구르기 줄 첫 이벤트), 보스 칸. 잔해 부서짐 = 잔해가 치워지는 순간, 그 잔해 칸 | [사운드 안내 §3](2026-10-28-combat-sound-guide-for-sound-worker.md#3-전투-소리-목록) "1장 보스" 줄. 충격 소리는 보스 외형 `attackSounds` 줄 |
| 기차 카메라 | 설정 표 "카메라 연출" `trainShake*`·`trainZoom*` | 시점은 코드 고정(앞면이 필드에 들어올 때·나갈 때) | 위와 같음 |

- 토네이도·모래지옥의 지연이 0이어야 하는 이유: 도착 칸은 옮기기가 끝나는 순간 그립니다. 그 뒤에 남는 큐가 있으면 유닛이 옮기기 전 칸으로 되돌아가 보입니다(문구 원본 `CombatPresentationCueRules.RelocationNoDelayRule`).
- 모래지옥 칸 자체의 소용돌이는 큐가 아니라 지형 외형 `TerrainVisual/Item/TerrainVisual_Quicksand`의 프리팹(`SandHell.prefab`, 반복 재생)입니다.
- 분기공 칸의 바닥 판은 큐가 아니라 지형 외형 `TerrainVisual/Item/TerrainVisual_Fumarole`의 프리팹(임시 균열 판 `Prefabs/Default/Environment/Terrain_Fumarole.prefab`)입니다. 분출 이펙트(`Fumarole`)는 한 번 재생(약 4초)이라 기다리지 않고 스스로 끝납니다.
- 기차 이펙트 칸은 큐 형식이 아니라 종류 하나만 고릅니다(시점·보정 없음). 지금 값은 Empty(없음)입니다.

### 1.4 이 안내에 없는 소리

집기·취소·걸음·배경음·승리·UI 소리는 이펙트 칸이 없고 시점도 코드에 고정돼 있습니다. 목록과 번호는 [사운드 안내 §3](2026-10-28-combat-sound-guide-for-sound-worker.md#3-전투-소리-목록)에 있습니다.

## 2. 이펙트·흔들림 넣는 법

### 2.1 이펙트 종류(Render DB)

| 값 | 이름 | 상태 |
|---|---|---|
| 0 | `Empty` | 이펙트 없음. 큐 항목에는 넣을 수 없습니다(항목을 지우세요) |
| 1 | `TestFire` | **Render 표에 등록돼 있지 않습니다.** 넣으면 Play 시작은 지나가고, 그 이펙트를 처음 낼 때 오류로 멈춥니다 |
| 2 | `Boom` | 곡사 착탄·지뢰·화약통이 씁니다 |
| 3 | `GunFire` | 머즐 플래시. 에블린·와이엇의 총구 섬광이 씁니다(§3) |
| 4 | `Hit` | 피격·사망이 씁니다 |
| 16 | `Smoke` | 풀 최대 32. 하붑 구름이 씁니다. **프리팹 레이어는 메인 카메라가 그리는 값이어야 보입니다**(레이어 18 `Blending`은 그리지 않아 0으로 바꿨습니다) |
| 17 | `ArrowBoom` | 셰인 화살 착탄이 씁니다 |
| 18 | `BoomSmall` | 해머 맞는 순간이 씁니다 |
| 52 | `MeleeAttack` | 근접 베기(민형님 `MeleeAttack.prefab`, 2026-11-23 등록, 풀 최대 16). `CombatAttack_MeleeEffect`가 씁니다(§3, 무기 끝 지점에 붙음). Ring Buffer라 스스로 멈추지 않아 큐 끝을 Seconds로 둡니다 |
| 53 | `Stage2BossTailEruption` | 2장 꼬리 보스 지형 분쇄의 중앙 칸 분출(`Render/Effect/AttackEffect/Stage2BossTailEruption/`, 2026-11-23 등록, 풀 최대 4, 반복 없음 1.9초). `TailBossVisual_Default.shatterCues`가 씁니다(시점 = 보스 꼬리 찌르기 ClipEvent + 동작 줄 지연, 자리 EventCell = 중앙 칸, 끝 Natural). 중앙 칸 타일이 사라지는 순간은 같은 기준의 `TailBossVisual.shatterTileVanishSeconds`라(2026-11-23), 타일을 가리는 이펙트(Falling Rocks 등)의 큐 지연과 함께 맞춥니다. |
| 54 | `EnemyNexusBurst` | 적 본진 파괴(민형님 `Render/Effect/BackGroundEffect/EnemyNexusBurst/`, 2026-11-24 등록, 풀 처음 0·최대 2, 반복 없음 1.8초, 루트 `ParticleStopNotifier`는 자식까지 기다림). `UnitVisual_Headquarters.structureDestroyedCues`가 씁니다(Start · SubjectBody · Stay In Place · 끝 Natural). 위치·회전은 큐 보정, 크기는 프리팹 루트 배율(파티클 크기 방식 Hierarchy)로 맞춥니다 |

그 밖의 값(5~15·19~)은 특성 발동·상태·노드 연출용입니다. 목록 원본은 `DataBaseSystem/Data/Render/Table/Effect/Enum/EffectType.cs`입니다.

**새 이펙트를 쓰려면** Render DB에 먼저 등록해야 합니다(Render DB는 민형님 영역이라 요청).

1. `EffectType.cs`의 **맨 끝**에 값을 더합니다(에셋이 정수로 저장하므로 가운데에 끼우면 다른 값이 밀립니다).
2. `DataBaseSO/RenderGroup/EffectTable/Items/`에 이펙트 항목 에셋을 만들고 그 값과 프리팹을 넣습니다.
3. `EffectDataTable.asset`의 목록에 그 항목을 넣습니다.
4. 그 뒤 위 §1의 칸에서 고릅니다.

**프리팹 조건**

- **프리팹 루트**에 ParticleSystem과 `ParticleStopNotifier`가 있어야 합니다(자식에만 있으면 안 됨). 없으면 부트의 이펙트 표 생성에서 멈춥니다.
- 끝은 파티클이 스스로 멈출 때 풀로 돌아갑니다. **반복(Loop) 파티클은 스스로 멈추지 않으므로** 결과 재생이 취소되거나 전투가 끝날 때까지 남습니다. 큐에는 반복하지 않는 파티클을 쓰세요.

### 2.2 이펙트 큐 항목의 칸

| 칸 | 뜻 |
|---|---|
| `effect` | 낼 이펙트 종류(§2.1) |
| `anchor` | 기준 시점(§2.3) |
| `contactFilter` | 시점이 Contact일 때 어느 접촉에 낼지(§2.3). 다른 시점에서는 보지 않습니다 |
| `delay` | 기준 시점 뒤 몇 초에 낼지(0 이상). Contact·Every와 토네이도 칸은 0만 됩니다 |
| `point` | 낼 자리(§2.4) |
| `eventPoint` | `point`가 ActorEventPoint일 때 쓸 이벤트 지점 번호(프리팹 `CombatAnimationEvents`의 Event Points 목록 칸, 기본 0). 클립 이벤트 번호와 별개입니다. 다른 자리는 0만 됩니다 |
| `eventPointRotation` | ActorEventPoint의 회전: Point = 그 지점 Transform의 회전, Actor = 공격자가 보는 방향(지점은 위치만). None은 "고르지 않음"이라 ActorEventPoint에서 거절됩니다 |
| `positionOffset` | 자리 기준 위치 보정입니다. x = 오른쪽, y = 위, z = 그 자리의 앞(§2.4의 "앞"). **월드 단위**이고 필드 배율을 따르지 않습니다 |
| `riderYOffset` | 그 자리의 유닛이 기병(Rider)일 때 위치 보정에 더할 월드 Y입니다. 양수면 위로 |
| `rotationOffset` | 자리 회전 뒤에 더하는 회전(오일러 각, 도)입니다. 예: 위로 뿜는 이펙트를 바닥에 눕히려면 (-90, 0, 0) |
| `stayInPlace` | 켜면 몸 자리 이펙트도 낸 자리에 머뭅니다. 끄면(기본) 몸 자리(ActorBody·SubjectBody) 이펙트가 그 유닛의 위치를 따라갑니다(2026-10-31) |
| `end` | 언제 끝나나(2026-11-01): Natural(기본, 프리팹이 스스로 멈춤) · Seconds(`endSeconds` 뒤 거둠) · UnitAction(그 발동이 연 유닛 행동이 끝나면 거둠 — 유닛 행동이 있는 특성 발동 줄만, 대신 맞기 `DamageRedirected` 줄은 안 됨) |
| `endSeconds` | `end`가 Seconds일 때 거둘 초(0보다 큼) |

- 끝나지 않는 파티클(Looping·Ring Buffer)을 Natural로 내면 종류마다 한 번 콘솔 경고가 납니다. 그때는 Seconds를 고르거나, 오래 보일 이펙트면 §2.9의 자리에 넣습니다.
- 목록에 항목을 여럿 넣으면 모두 냅니다. 인스펙터에서 목록 항목 사이에 여백·구분선이 보입니다(2026-11-17).

### 2.3 기준 시점(`anchor`)

| 시점 | 뜻 |
|---|---|
| `Start` | 그 연출이 시작하는 순간. 필드 사건 칸은 사건 순간, 토네이도는 휩쓸리는 순간 |
| `Event1` | 동작의 기준 순간. 본 단계 몸 클립의 `ClipEvent` 표식(공격 표시가 있는 유닛은 공격 클립이 필수라 늘 있음 — 코드 모션 공격은 2026-11-18에 걷음). 공격 소리 줄의 기본값과 같은 순간입니다 |
| `Event2`~`Event5` | 본 단계 몸 클립의 `ClipEvent2`~`ClipEvent5` 표식(Event4·5는 2026-11-18). **그 표식이 있는 클립을 가진 유닛만** 됩니다. 클립 묶음의 이벤트 줄 목록에 적지 않아도 표식만 있으면 됩니다. 스킬·특성 전용 동작(클립 묶음의 특수 공격 줄)을 쓰는 공격은 **그 줄의 클립** 표식을 봅니다 |
| `Contact` | 맞는 순간입니다. 원거리 = 투사체가 닿는 순간(곡사 = 착지, 직선 = 몸에 닿는 순간), 근접 = 이벤트 줄마다 맞는 순간. `contactFilter`로 고릅니다: **Every** = 접촉마다(앞 탄·앞 줄 포함, 이펙트만·자리 Contact·지연 0), **FirstHit** = 공격당 한 번 첫 실제 피격(옛 `Hit` 시점, 지연 가능) |
| `End` | 동작이 끝나는 순간(본 단계 클립 끝·반응 끝·토네이도 착지) |

- 옛 이름: `Cue` → `Event1`, `Cue2`·`Cue3` → `Event2`·`Event3`, `Hit` → `Contact`·`FirstHit`(2026-11-17, 에셋은 옮겨 둠).
- 앞 단계(예: 카우보이 PullBack)·뒤 단계가 있는 동작에서도 Start·Event·End는 **본 단계** 클립 기준입니다.
- **특수 공격 줄(2026-11-18, [특수 공격 동작 설계](../specs/2026-11-18-combat-special-attack-motion-design.md)):** 클립 묶음 `CombatUnitAnimation_*`의 `specialAttacks`에 스킬 키·특성 키 줄이 있으면 그 스킬·특성 공격은 그 줄의 클립으로 돕니다. 큐 시점은 그 클립의 표식으로 봅니다 — 스킬 줄은 스킬 외형 `PlayerSkillVisual_*`의 공격 표시 큐를 전투 진입 때, 특성 줄은 줄이 고른 공격 표시(비우면 유닛 자신의 공격 표시) 큐를 Play 시작 때 검사합니다. 특수 줄에는 소리 칸이 없습니다(스킬 공격은 유닛의 공격 소리 줄을 그 클립에 맞춰 냄, 특성 추가 공격은 소리 없음 — 특성 사운드 창구는 추후).
- **범위 스킬의 투사체(2026-11-18):** 화약꽃처럼 경로 없는 범위 스킬도 공격 표시가 투사체 묶음이면 이벤트 줄마다 맞은 대상마다 한 발씩 날아갑니다. `Contact`·Every 이펙트는 대상마다 그 탄이 닿을 때 납니다.
- 소리 줄도 같은 이름을 씁니다(소리는 Contact·Every를 쓸 수 없음).

### 2.4 자리(`point`)

| 자리 | 위치 | 앞(z) 방향 | 쓰는 칸 |
|---|---|---|---|
| `ActorEventPoint` | 공격자 프리팹의 이벤트 지점(`CombatAnimationEvents`의 Event Points 중 `eventPoint`번) | `eventPointRotation`이 정함 | 공격(조건 §2.5) |
| `ActorBody` | 공격자 몸 상자 가운데 | 공격자 모델 방향 | 공격 |
| `SubjectBody` | 그 사건 주체의 몸 상자 가운데 | 피격·사망 = 맞은 방향, 아이템 = 소지자가 서 있는 방향, 토네이도 = 그 순간 서 있는 방향 | 피격·사망·아이템·토네이도 |
| `Contact` | 원거리 = 투사체가 닿은 점, 근접 = 맞은 대상 몸 가운데 | 날아온 방향·맞은 방향(수평) | 공격의 Contact·Every 시점만 |
| `EventCell` | 사건 칸의 바닥 표면 가운데(고지대·타일이면 그 높이) | 필드 방향 | 오브젝트·장애물·추락·약한 지반 |

- 옛 `ActorEffectPoint`·`ActorMuzzle`은 `ActorEventPoint` 하나로 합쳤습니다. 옛 이펙트 지점 = 회전 Point, 옛 발사 지점 = 회전 Actor입니다.
- y(위)는 모든 자리에서 필드 위쪽입니다. 앞 방향이 수평이기 때문입니다(`ActorEventPoint`·Point 회전만 지점의 회전을 그대로 따름).

### 2.5 공격자 지점 자리를 쓸 수 있는 유닛

`ActorEventPoint`는 **공격 클립이 있고**, 프리팹의 `CombatAnimationEvents` Event Points에 그 번호의 지점이 있는 유닛만 씁니다. 공격 묶음은 여러 유닛이 같이 쓰므로 **그 묶음을 쓰는 유닛이 모두** 조건을 갖춰야 합니다. 하나라도 못 갖추면 Play 시작 때 멈춥니다.

Event Points 번호 규칙(옮기기 때 정함): 0 = 옛 발사 지점(총구), 1 = 옛 이펙트 지점, 에블린은 2·3 = 둘째 총의 발사·이펙트 지점. 원거리 이벤트 줄의 지점(발사 지점)도 이 번호입니다.

| 공격 묶음 | 쓰는 유닛(공격 클립 / Event Points) | 지점 자리 |
|---|---|---|
| `CombatAttack_Akimbo` | 에블린(있음 / 0~3) | 됨 |
| `CombatAttack_Ballista` | 셰인(있음 / 0·1) | 됨 |
| `CombatAttack_UndeadCannon` | 언데드 포병 25·84·85·86(있음 / 0·1) | 됨 |
| `CombatAttack_DemonCannon`(2026-11-23) | 악마 대포 34(있음 / 0 = `EffectPoint`, 등 대포 뼈 끝) | 됨 |
| `CombatAttack_Linear` | MainCharacter·로즈(있음 / 0·1) | 됨 |
| `CombatAttack_Shotgun` | 와이엇(있음 / 0·1) | 됨 |
| `CombatAttack_CactusCannon` | 조세핀(있음 / 0·1) | 됨 |
| `CombatAttack_Hammer` | 찰리(클립 있음, 지점 없음) | 안 됨 |
| `CombatAttack_Melee` | 언데드 광부·무덤지기·방패병·웨이드와 특성 변형(클립 있음, 지점 없음), 소울이터(임시, 지점 있음), 아이비(외형 표 미등록, 클립 없음 — 등록하면 공격 클립 필수 규칙에서 멈춤) | 안 됨 |
| `CombatAttack_Stage1Boss`(2026-11-18) | 보스(클립 있음, 지점 없음 — 포효 이펙트는 ActorBody) | 안 됨 |

- 안 되는 묶음에서는 `ActorBody`나 Contact를 쓰거나, 프로그래머가 묶음을 나눠야 합니다.
- **피격 클립:** 반응 묶음을 쓰는 유닛 중 피격 클립이 없는 것은 아이비(23)·소울이터(임시, 27) 둘뿐입니다. 반응 묶음 `CombatUnitReaction_Default`를 모든 유닛이 같이 쓰므로, 그 묶음의 피격 칸에서 Event1~3 시점은 아직 쓸 수 없습니다(피격 클립 없는 유닛 때문에 Play 시작 때 멈춤). 유닛마다 정하는 피격 **소리** 줄은 그 유닛의 피격 클립만 봅니다.

### 2.6 흔들림 큐 항목의 칸

| 칸 | 뜻 |
|---|---|
| `strength` | 세기(0이면 흔들림 없음) |
| `seconds` | 시간(초) |
| `shape` | 모양: 0 Custom · 1 Recoil · 2 Bump · 3 Explosion · 4 Rumble |
| `anchor`·`contactFilter`·`delay` | 이펙트와 같음. Contact는 FirstHit만 됩니다(Every는 이펙트만) |

- 흔들림은 맵 카메라의 Impulse Listener가 받아야 보입니다. 전투 맵 프리팹(`Prefabs/Stage/MapProp/Stage`·`Stage_Test`·`Test/StageTest`)에는 붙어 있습니다.
- 같은 때 여러 흔들림이 겹치면 진행 중인 것보다 센 것만 새로 시작합니다.

### 2.7 피격 플래시(`hitCues.flash`)

- 모델이 `color`로 바뀌었다가 `seconds` 동안 원래 색으로 돌아옵니다. `seconds` 0이면 없습니다. `outlineColor`·`outlineWidth`는 같은 동안 외곽선 색·폭입니다.
- 시점은 Start·Event1만 됩니다. 반응보다 길면 그 유닛의 다음 사건이 늦어집니다(플래시만 끝을 기다림).

### 2.8 지연과 기다림

- **유닛 연출 칸(공격·피격·사망)의 이펙트·흔들림과 유닛 소리 줄**은 그 연출의 항목입니다. 사건 진행은 막지 않지만, 연출은 모든 항목이 끝날 때까지 그 유닛을 쥐고 있습니다. 그래서 지연을 길게 주면 그 유닛의 다음 사건(과 주체 없는 사건)이 그만큼 늦게 시작할 수 있습니다. 플래시는 사건 진행도 기다립니다.
- **필드 사건 칸(§1.2)과 토네이도 칸**은 곁들임으로 냅니다. 사건 순서·시간을 막지 않습니다. 남은 지연이 있으면 기차 사건과 결과 끝만 그만큼 기다립니다.

### 2.9 오래 보이는 이펙트(조건이 맞는 동안, 2026-11-01)

큐가 아니라 아래 칸에 넣습니다. 끝은 조건이 정하고(켜지면 내고 꺼지면 거둠), HUD 아이콘과 같은 순간에 켜지고 꺼집니다. 반복(Loop)·링 버퍼 파티클이 맞습니다.

| 언제 | 넣는 곳 | 자리 |
|---|---|---|
| 상태(버프·디버프)가 걸려 있는 동안 | 상태 외형 `whileEffect`(+ 다시 내기 발동 `restartOn`) | 그 상태가 걸린 유닛 몸 |
| 특성을 가진 유닛이 필드에 있는 동안 | 특성 외형 `alwaysEffects` · 조건 WhileOwned | 보유 유닛 몸 |
| 보유 유닛의 공격 모드 동안, 조건을 채운 적마다(지금은 마무리 사격) | 특성 외형 `alwaysEffects` · 조건 AttackModeTarget | 그 적 몸 |

### 2.10 잘못 넣었을 때 언제 멈추나

| 무엇 | 언제 |
|---|---|
| 그 칸에서 못 쓰는 시점·자리, Contact·Every나 토네이도의 지연이 0이 아님, 큐 항목의 이펙트가 Empty | Play 시작(Boot의 DB 생성) |
| ActorEventPoint인데 묶음을 쓰는 유닛이 조건을 못 갖춤(§2.5), 회전 None, Event2·3인데 그 표식이 없는 클립 | Play 시작 |
| 유닛 소리 줄의 시점이 그 유닛 공격 종류·클립에 맞지 않음, 반응 묶음 없는 유닛에 피격 소리 줄 | Play 시작 |
| 캐릭터 외형에 장애물 큐를 넣음 | Play 시작 |
| Render 표에 없는 이펙트 종류(지금 `TestFire`), 파티클 없는 프리팹 | 그 이펙트를 처음 낼 때 |

Play 시작 때 멈추면 콘솔의 예외 문구에 에셋 이름(또는 키)과 이유가 나옵니다. 에셋을 Play 중에 고치면 다음 전투 진입이나 다음 Play부터 보입니다. 확실히 하려면 Play를 다시 시작하세요.

## 3. 지금 들어 있는 값

| 에셋 | 칸 | 값 |
|---|---|---|
| `CombatAttack_Akimbo` | `cues` | 이펙트 GunFire · Event1 · ActorEventPoint 0 · 회전 Actor, GunFire · Event2 · ActorEventPoint 2 · 회전 Actor(두 총 섬광) |
| `CombatAttack_Shotgun` | `cues` | 이펙트 GunFire · Event1 · ActorEventPoint 0 · 회전 Actor |
| `CombatAttack_Ballista` | `cues` | 이펙트 ArrowBoom · Contact · Every · Contact |
| `CombatAttack_CactusCannon`·`CombatAttack_UndeadCannon` | `cues` | 이펙트 Boom · Contact · Every · Contact |
| `CombatAttack_DemonCannon`(2026-11-23) | `cues` | 이펙트 Boom · Contact · Every · Contact · 끝 Seconds 2초(BOOM 자식 Smoke·Fire가 반복이라 자연 끝이면 남음) |
| `CombatAttack_Hammer` | `cues` | 이펙트 BoomSmall · Contact · FirstHit · ActorBody · 위치 보정 (0, 0, 0.8) · 회전 보정 (-90, 0, 0) |
| `CombatAttack_Linear` | `cues` | 이펙트·흔들림 없음 |
| `CombatAttack_Melee` | `cues` | 이펙트·흔들림 없음(2026-11-23 근접 베기 큐를 시험했다가 비움) |
| `CombatAttack_MeleeEffect`(2026-11-23, 사용자가 `CombatAttack_Melee`를 복사) | `cues` | 이펙트 MeleeAttack · Event2(휘두름 시작 표식) · ActorEventPoint 0 · 회전 Point · **무기 지점에 붙음**(`Attach To Event Point`) · 회전 보정 (-90, 0, 0) · 끝 Seconds 1초. 쓰는 외형 = `UnitVisual_Demon`(광부)·`UnitVisual_Gravekeeper`(무덤지기)·`UnitVisual_Heavy`(헤비) — 프리팹마다 Event Points 0번 = 무기 아래 `EffectPoint`, 공격 클립마다 `ClipEvent2`가 있어야 함(없으면 부트 멈춤) |
| `CombatAttack_Stage1Boss`(2026-11-18) | `cues` | 이펙트 Stage1Boss1 · Event1 · ActorBody(포효 이펙트, 옛 `TraitVisual_Roar` 360 줄에서 옮김) |
| `CombatUnitReaction_Default` | `hitCues` | 이펙트 Hit · Start · SubjectBody. 흔들림 세기 0.15 · 0.15초 · Bump · Start. 플래시 빨강 0.4초 · Start |
| 같음 | `deathCues` | 이펙트 Hit · Start · SubjectBody. 흔들림 세기 0.3 · 0.3초 · Explosion · Start |
| `ObjectVisual_Mine` | `activationCues` | 이펙트 Boom · Start · EventCell · 회전 보정 (-90, 0, 0) |
| `UnitVisual_PowderBarrel` | `obstacleDestroyedCues` | 이펙트 Boom · Start · EventCell · 회전 보정 (-90, 0, 0). `obstacleHitCues`는 비어 있음 |
| `UnitVisual_Headquarters`(적 본진) | `structureHitCues` | 이펙트 Hit · Start · SubjectBody · Stay In Place |
| 같음(2026-11-24) | `structureDestroyedCues` | 이펙트 EnemyNexusBurst · Start · SubjectBody · Stay In Place · 끝 Natural · 보정 0(위치·회전·크기는 Unity에서 맞출 값) |
| 그 밖의 큐 칸 | — | 모두 비어 있습니다(깃발·배지·보급품·아이템 넷·추락·약한 지반·토네이도) |
| 특성 외형 발동 줄(2026-11-01) | `cues` | 정리표 순간 줄 15(모두 끝 Natural), 위치 교환 440 = 9 · SubjectBody · 끝 UnitAction. 값 목록은 [호진님 View DB 칸 메모](2026-11-01-combat-effect-structure-hojin-share.md) §2 |
| 상태 외형·특성 상시(2026-11-01) | `whileEffect`·`alwaysEffects` | 보호막 8(`restartOn` 240), 약점 노출 12, 희생 11·굳건한 의지 10(보유 동안) |
| `RailwayVisual_Default` | `effect` | Empty |
| `Stage1BossVisual_Default`(2026-11-22) | 큐 칸 다섯 | 모두 비어 있습니다 |
| 설정 표 "카메라 연출" | 포효·기차 | 포효 줌 0.85 · 줌 시간 0.5초 · 흔들림 세기 1 · 1초 · Bump, 기차 흔들림 세기 1.01 · 1.5초 · Explosion · 줌 0.95(다가감 0.5초 · 돌아옴 0.4초) |

유닛 소리 줄(공격·피격·사망)의 지금 값은 [사운드 안내 §5](2026-10-28-combat-sound-guide-for-sound-worker.md)에 있습니다.

## 4. 확인 부탁(데이터에서 본 것)

- **`TestFire`는 열거에만 있고 Render 표에 없습니다**(§2.1). 고르지 않도록 주의하세요.
- 셰인 착탄 위치 보정은 이제 0입니다(예전 안내의 y = 10은 고쳐짐).

## 5. 범위 밖(칸이 없는 것)

- 특성 연출(소환·가시·재생·끌어오기·넉백·표식 — 포효의 크기 변화는 2026-11-18에 걷음), 진행·결과 화면, 걸음(뛰기) 착지에는 이펙트 칸이 없습니다.
- 소리는 위치 없이 납니다(유닛 소리 줄에도 자리 칸이 없음).
- 칸이 더 필요하면 전투 View에 요청해 주세요.

## 6. 프로그래머용 위치(참고)

| 무엇 | 파일(`Script/Systems/` 아래) |
|---|---|
| 큐 칸·값 | `DataBaseSystem/Data/View/CombatPresentation/CombatEventCues.cs`·`CombatCueEntries.cs` |
| 시점·자리·고르기 열거 | 같은 폴더 `CombatCueAnchor.cs`(접촉 고르기 `CombatContactFilter`도 이 파일)·`CombatCuePoint.cs`, 지점 회전 `CombatEventPointRotation`은 `CombatCueEntries.cs` 안 |
| 칸마다 고를 수 있는 시점·자리(규칙 원본) | 같은 폴더 `CombatPresentationCueRules.cs` |
| 유닛 소리 줄(형식·검사) | 같은 폴더 `CombatUnitSounds.cs`, 검사 `CombatPresentationCueRules.FindUnitSoundError` |
| 유닛 조건 검사 | 같은 폴더 `CombatUnitAnimationRules.cs` |
| 보정 적용·자리 해석 | `RuntimeSystem/InGameSystem/ViewSystem/Combat/Presentation/Pieces/CombatCuePoints.cs` |
| 유닛 연출 칸 → 조립 항목 | 같은 폴더 `CombatCueComposer.cs` |
| 유닛 소리 줄 → 소리(누구의 어느 줄·무엇) | `…/Combat/Playback/Support/CombatEventSounds.cs`(`UnitSoundsOf`·`UnitSound`)·`CombatEventAudio.cs`·`CombatSoundPresets.UnitSounds` |
| 필드 사건 칸(순간 큐) | `…/Combat/Playback/Ordering/CombatEventTypeTable.cs`(순간 칸), `…/Playback/Support/CombatCueSources.cs`(값)·`CombatMomentCuePlayback.cs`(냄) |
| 이펙트·카메라 창구 | `…/Combat/Presentation/Effects/CombatEffectWindow.cs`, `…/Presentation/Cameras/CombatCameraWindow.cs` |
| 오래 보이는 이펙트(§2.9) | `…/Combat/Presentation/Effects/CombatPersistentEffects.cs`(맞춤)·출처 셋 `CombatStatusEffectSource`·`CombatOwnedTraitEffectSource`·`CombatAttackModeEffectSource` |
| 행동 끝 이펙트 묶음 | `…/Combat/Presentation/Effects/CombatEffectActionGroup.cs` |
| 기차 이펙트 | `…/Combat/Display/Map/FieldRailwayPresenter.cs` |
| 새 필드 사건 칸을 더할 때 고칠 곳 | [폴더 배치 안내](../viewDocs/combat-view-folder-guide.md)의 사건 형식 지식 줄(여섯 곳) |
| 관련 설계 | [이펙트 창구 확장](../specs/2026-10-28-combat-effect-cue-expansion-design.md) · [범용 연출 구조](../specs/2026-10-27-combat-presentation-generic-structure-design.md) · [클립 칸 다시 짜기](../specs/2026-11-17-combat-unit-clip-slot-redesign-design.md) · [유닛 소리를 유닛마다](../specs/2026-11-17-combat-unit-sound-per-unit-design.md) |
