# 전투 메테오(운석) View 대응 설계 (초안)

- 날짜: 2026-11-19
- 상태: **결정 완료(2026-11-19 사용자 "권장안대로" = Q-MT1·Q-MT2·Q-MT4~Q-MT7 A, Q-MT3 C), 코드·에셋 변경 없음.** Task 계획 [meteor-view-plan](../plans/2026-11-19-combat-meteor-view-plan.md)
- 요청: 사용자 "지금 Core 상에서만 구현되어 있는 기믹 정리" → 메테오·용암 사슬·용암 분출·꼬리 보스 → "메테오부터"
- Core 원본: 천명님 [새 스테이지 기믹 Core 설계](2026-11-17-new-stage-gimmicks-core-design.md) §5.5·§8.5, 코드 `Application/Combat/StageGimmicks/MeteorGimmickRule.cs`, 계약 `Contracts/Combat/MeteorGimmickEvents.cs`·`MeteorGimmickState.cs`
- 기준 구조: 낙석([rockfall-view-plan](../plans/2026-11-01-combat-rockfall-view-plan-Hojin.md), 경고 → 떨어짐)과 하붑([haboob-view-plan](../plans/2026-11-01-combat-haboob-view-plan-Hojin.md), 칸마다 지속 이펙트)

## 1. 확인한 사실 (코드 대조)

### 1.1 Core 규칙

| 항목 | 값·규칙 | 원본 |
|---|---|---|
| 주기 | 진영 종료 `cycleControllerTurns`(기본 4)마다, 충돌 `warningLeadControllerTurns`(기본 2) 전에 경고 | `MeteorGimmickRule.Initialize`·`Warn` |
| 개수·크기 | 2~4개, 한 변 `footprintSideLength`(기본 3) 정사각형, 서로 안 겹침 | `Plan` |
| 막힌 칸 | 살아 있는 구조물, 일반 진입이 막힌 지형(벽·낭떠러지 등), 기믹 점유(사슬 머리 등). 유닛은 막지 않음(피해 대상) | `BlockedCells` |
| 자리가 모자람 | 최소 개수를 못 놓으면 그 주기는 건너뜀(`CycleSkipped`) | `Plan` → 빈 목록 |
| 충돌 | 경고한 운석마다 다시 검사. 막힌 칸이 생겼으면 **그 운석 전체 취소**(`Cancelled`), 아니면 필드 생존 유닛에 최대 체력 `maximumHealthDamagePercent`%(기본 60) 피해 + 화상 | `Impact` |
| 불길 | 충돌한 자리에 `flameControllerTurns`(기본 4) 동안 남음. 들어온 유닛·자기 진영 턴을 그 안에서 끝낸 유닛에 화상을 걸거나 갱신 | `Impact`·`ApplyEntry`·`RefreshOccupants` |
| 진영 | 아군·적 모두 맞음 | Core 설계 §3 |

### 1.2 사건·상태 계약

- `CombatMeteorEvent`(종류 59 `MeteorAdvanced`) — `Step`(Warning·CycleSkipped·Resolved·Expired), `Expected`·`Final` 상태(`MeteorGimmickState`).
  - Warning: `Final.Warnings`가 새 경고 운석들(`MeteorFootprint` = 충돌 경계·순번 `Ordinal`·칸 목록).
  - Resolved: 모든 충돌 **뒤**에 한 번. `Final.Warnings`는 비고 `Final.Flames`에 이번 불길이 더해짐.
  - Expired: 수명이 끝난 불길이 `Final.Flames`에서 빠짐.
- `CombatMeteorImpactEvent`(종류 60) — 운석 하나마다. `Footprint`·`Cancelled`·`RecipientIds`(맞는 유닛, 취소면 빈 목록).
- 한 충돌 경계의 사건 차례(코드 `Impact`):
  `Impact(운석 1)` → 운석 1 피해 사건들·화상 상태 사건 → `Impact(운석 2)` → … → `CombatMeteorEvent(Resolved)`.
  - 피해 근원은 운석마다 새 공격 그룹(`NextAttackGroup()`)이고 가해자가 없다(행위자 귀속 안 함). 지금 동시 묶음 규칙(근원 열쇠 = 공격 그룹 + 가해자)으로 **한 운석의 피해는 한 묶음**이 된다.
  - 화상은 `CombatTraitStateEvent`(상태 사건)로 와서 지금 HUD 길이 받는다. `FireStatus` 표시 변환·`UnitStatusVisual_Fire`는 이미 있다.
- Buffer 읽기: `CombatStateData.Gimmicks`(= Core 상태)에 `MeteorGimmickState`가 있어, 결과 끝 맞추기를 낙석·하붑처럼 상태로 할 수 있다.
- 예보: Core `EnumerateForecast`(위험 칸 사실)는 적 AI·미리보기용이다. View는 지금 어떤 기믹도 이것을 읽지 않는다.

### 1.3 지금 켜면 생기는 일

- 두 사건 모두 `CombatEventTypeTable`에 없어 경고 뒤 건너뛴다. 경고·떨어짐·불길이 화면에 아무것도 없고, 유닛만 아무 이유 없이 체력이 깎이고 화상이 걸린다.
- 호버 설명에 경고·불길 칸이 없다.
- 데이터: `CombatStageData.meteor` 칸은 있으나 `Test`·`Combat_LD_P35` 모두 `enabled: 0`. 확인하려면 사용자가 켜야 한다.
- 아트: Render 이펙트 표에 불(Fire) 이펙트가 없다(`TestFire`는 종류만 있고 미등록 — 쓰면 첫 재생 때 예외). 운석 모델도 없다.

## 2. 설계 (MT1~MT8)

### MT1 값: 새 View DB 표 `MeteorVisual`(설정 하나)

낙석 `RockfallVisual`과 같은 꼴(설정 하나·스테이지 무관). 칸:

| 묶음 | 칸 |
|---|---|
| 운석 | `meteorPrefab`(필수), 크기 배율(운석 한 변 칸 수에 곱함), 출발 높이·옆 거리(비스듬히), 낙하 시간, 운석 사이 간격 |
| 경고 | 표지 프리팹(운석마다 하나, Q-MT4), 표지 크기·높이, 경고 큐(`CombatVisualCueInput`) |
| 충돌 | 충돌 큐(이펙트·흔들림, 자리 = 운석 가운데), 취소 큐(Q-MT5) |
| 불길 | 칸마다 지속 이펙트 종류(`EffectType`, Q-MT3), 위치·회전 보정 |
| 소리 | 경고·충돌 소리 프리셋(-1 = 프리셋 없이, 기존 칸 규칙) |
| 호버 | 표시 이름, 경고 설명 틀·불길 설명 틀(토큰 MT5) |

값 검사는 Data 생성자 한 곳(낙석과 같음), 부트 DB 생성에서 실패. 코드와 에셋(`DataBaseSO/ViewGroup/MeteorVisual/`·`ViewGroup.asset` 한 줄)은 한 커밋.

### MT2 표시: `Display/Map/FieldMeteorPresenter`

- 경고: 강조 층 `MeteorWarning`(새 층, 테두리·채우기·평소에도 그림) + 운석마다 표지 하나. 칸은 Core `Warnings`가 원본.
- 불길: 칸마다 지속 이펙트 손잡이(하붑 `FieldHaboobPresenter`의 칸 → 손잡이 표 꼴), 강조 층 `MeteorFlame`(Q-MT3).
- 결과 끝 `Render(gimmicks, mapper)`가 `MeteorGimmickState`로 경고·불길을 다시 맞춘다(재연결·재시작 포함). 사건 재생은 사건 순간에 맞추고, 끝에서 Buffer 값이 이긴다(낙석 RF2와 같은 규칙).
- 운석 몸은 풀(낙석 돌 풀과 같은 대여·반환), 해제 때 모두 지움.
- 필드 창구 `CombatFieldEventPorts`에 좁은 계약 `ICombatMeteorField` 한 칸.

### MT3 재생: 사건 형식 표 두 줄 + 처리기 `CombatMeteorEventHandler`

| 사건 | 처리 |
|---|---|
| `CombatMeteorEvent` Warning | 사실 시점에 경고 켜기(`Final.Warnings`), 경고 큐·소리. 다음 사건을 막지 않음 |
| … CycleSkipped | 아무것도 안 함(경고가 없음) |
| … Resolved | 경고 끄기, 불길을 `Final.Flames`로 맞춤(앞 충돌에서 이미 켠 칸은 그대로) |
| … Expired | 불길을 `Final.Flames`로 맞춤(빠진 칸만 거둠) |
| `CombatMeteorImpactEvent` 취소 아님 | 조립: 운석 떨어짐 조각 → 착지 신호에 충돌 큐·소리·그 운석의 경고 끄기·불길 켜기. **착지가 사건 완료** → 그 운석의 피해 묶음이 맞는 순간과 같음(낙석 RP-6과 같은 생각) |
| … 취소 | 그 운석의 경고만 끄고(Q-MT5) 바로 완료 |

- 운석 사건은 주체가 없어 지금 규칙대로 묶음 밖 장벽이다. 운석 1의 피해 반응이 끝나야 운석 2가 떨어진다(Q-MT1 A). 
- 떨어짐 조각은 낙석 `CombatRockfallDropPiece`·자리 규칙 `CombatRockfallDrops`를 그대로 쓸 수 있는지 먼저 본다. 쓸 수 있으면 운석 전용 값만 넘기고 새 조각을 만들지 않는다(SSOT).

### MT4 피해·화상: 지금 길 그대로

피해 숫자·피격 반응·사망은 캐릭터 처리기, 화상 아이콘은 상태 사건이 이미 받는다. 운석 전용 피격 규칙을 만들지 않는다. **확인 대상:** 가해자 없는 환경 피해 묶음이 낙석처럼 근원 사건(충돌) 완료 뒤 바로 시작하는지(코드상 낙석과 같은 꼴, 재생으로 확인).

### MT5 호버 설명

`CombatEnvironmentText`가 낙석 경고 칸과 같은 자리에서 운석 경고 칸·불길 칸 설명을 붙인다. 토큰은 `CombatEnvironmentTokenBindings`에 메테오 줄: `{피해}`(최대 체력 %), `{충돌까지}`(경고 칸, 남은 진영 종료 수 = 충돌 경계 − 지금 누계), `{불길 남은}`, `{화상}`(진영 시작 수). 수치는 Core 설정(`MeteorGimmickSpec`)·상태에서 읽고 View가 규칙을 베끼지 않는다.

### MT6 소리

소리 표 `CombatEventSounds`에 `MeteorWarning`·`MeteorImpact` 두 함수. 맞는 `SfxEvent` 슬롯이 없어 낙석처럼 기존 슬롯을 임시로 쓴다(경고 = `MineExplosion`, 충돌 = `FallStone`) — 사운드 작업자 안내에 새 슬롯 요청 한 줄.

### MT7 연결

- `ViewTableKey`·`ViewDataBase`·`ViewDataBaseFactory` 한 줄씩, `CombatDisplayTables.Meteor`.
- `CombatSceneDisplayFactory` 표시 생성 줄, `CombatFieldDisplay` 결과 끝 `Render` 한 줄, 처리기 표 칸, 특성 확인 씬 Factory(`CombatTraitPreviewFactory`)도 낙석처럼 한 줄.
- Factory·ViewTableKey는 민형님 영역 연결 줄 → 민형님 Factory 공유 새 절(미전달).

### MT8 범위 밖

- Core 예보(`HazardCellFact`) 표시 — 다음 경고 전 "언제쯤 떨어지나" 예고. 경고 자체가 2턴 전에 칸을 보여 주므로 이번엔 하지 않는다.
- 공격·이동 미리보기에 "불길로 들어가면 화상" 표시 — 이동 미리보기 쪽 별도 작업.
- 용암 사슬·용암 분출·꼬리 보스는 다음 설계.

### MT3 2판 — 낙하는 이펙트로 (2026-11-19 사용자 "Meteo.Prefab을 EffectTable에 등록해서 쓰는게 좋을듯" → "권장안대로")

Q-MT2 A(임시 낙석 돌을 코드로 떨어뜨림)를 대신한다.

- 민형님 `Script/Render/Effect/EventEffect/Meteorite/Meteo.prefab`(`af7da88b9`): 루트는 묶음만, `Rock`이 루트 기준 높이 51.2에서 중력 ×10으로 약 1초에 땅 근처까지 떨어지고 수명 끝, `Smoke`·`Fire`는 돌을 따라가는 반복 꼬리. 착지 폭발은 없음(충돌 큐가 맡음).
- 등록: `EffectType.Meteor = 29`(맨 끝), Render 이펙트 표 항목 `EffectTable/Items/Meteor.asset`(풀 최대 16)·`EffectDataTable.asset` 한 줄 — 민형님 Render DB(공유 대상).
- 재생: 충돌 사건이 오면 운석 가운데 자리(+ 보정)에 낙하 이펙트를 내고(`CombatMeteorFallPiece`), **고정 지연 `impactDelaySeconds`(기본 1.0초)** 뒤가 착지 = 조각 끝 → 충돌 큐·소리·경고 끄기·불길 켜기·그 운석의 피해. 착지 때 이펙트를 거둬 꼬리가 사그라듦. 꼬리가 반복이라 "이펙트 끝"은 착지로 못 씀.
- `MeteorVisual` 칸: `fallEffect`(기본 Meteor, Empty 불가)·`fallPositionOffset`·`fallRotationOffset`·`impactDelaySeconds`·`dropDelaySeconds`(남김). 걷은 칸: `meteorPrefab`·`meteorScale`·`dropHeight`·`dropSideDistance`·`dropSeconds`·`spinDegrees`.
- 걷은 코드: `CombatMeteorDrops`·운석 몸 풀, 낙석과 공유하던 `ICombatFallingBodies`(낙석 파일 둘은 HEAD 그대로 — 호진님 줄 무변경, 계획 TP-2 철회).
- 크기·낙하 시간은 프리팹 고정이라 코드에서 바꾸지 못함. 3×3에 안 맞으면 프리팹 쪽(민형님)이나 작은 복사본.

## 3. 정할 것

| 번호 | 질문 | 권장 |
|---|---|---|
| Q-MT1 | 운석 여러 개를 어떻게 떨어뜨리나 | **A 사건 순서대로 하나씩**(운석 → 그 피해 → 다음 운석, 낙하 0.5초쯤이면 4개라도 짧음). B 모두 한꺼번에 — 첫 충돌 사건에서 결과 안 다음 충돌을 미리 찾아 함께 떨어뜨리고 피해 묶음을 붙잡아야 해 복잡 |
| Q-MT2 | 운석 모델 | **A 임시로 낙석 돌 프리팹을 크게**(칸만 바꾸면 교체). B 민형님께 새 모델 요청 뒤 착수 |
| Q-MT3 | 불길 표시 | **C 강조 층 채우기 + 칸마다 지속 이펙트**(이펙트가 없어도 층으로 보임). A 이펙트만 / B 층만. 불 이펙트는 Render 표에 없어 민형님 등록 요청(그 전엔 이펙트 칸 비움 = 층만) |
| Q-MT4 | 경고 표지 | **A 운석(3×3 묶음)마다 가운데 표지 하나**. B 칸마다 느낌표(낙석과 같음, 9칸 × 4개 = 36개라 시끄러움) |
| Q-MT5 | 취소된 운석 | **A 경고만 끄고 연출 없음**. B 공중에서 사라지는 큐 |
| Q-MT6 | 충돌까지 남은 턴 | **A 호버 설명에만**. B 경고 표지 위에 숫자 |
| Q-MT7 | 아트 없을 때 검사 | **A 운석 프리팹만 필수, 표지·이펙트는 비워도 됨**(비면 층만). B 모두 필수 |

## 4. Phase(안)

- **MT-a 값:** `MeteorVisual` 표 코드·에셋·연결 줄(화면 변화 없음).
- **MT-b 표시:** `FieldMeteorPresenter`·층 둘·결과 끝 `Render`(사건 연출 없이 결과 끝에 경고·불길이 나타남).
- **MT-c 재생:** 사건 형식 표 두 줄·처리기·떨어짐 조립·소리.
- **MT-d 호버·문서:** 설명·토큰, 폴더 배치 안내, 공유(민형님 Factory·호진님 View DB 표·사운드 작업자), 묶음 끝 검토.

확인용: 사용자가 `Test` 스테이지의 `meteor.enabled`를 켬(커밋하지 않음). 새 시험은 쓰지 않는다(View 작업 규칙), 전투 View라 MSBuild도 돌리지 않는다 — 컴파일·재생은 Unity에서 사용자가 확인.

## 5. 7기준 미리 보기

- SSOT: 칸·순서·피해·수명은 Core 상태·사건만, View는 그리기만. 떨어짐 자리 규칙은 낙석 것을 같이 씀.
- SOLID: 값(표)·표시(Presenter)·재생(처리기) 셋, 처리기 표에 칸 하나 더하는 것으로 확장.
- FW: 새 표는 기존 View DB 표 등록 꼴, 연결 줄만 Factory.
- 독립성: 메테오 값을 바꿔도 낙석·하붑 코드 무변경. 떨어짐 조각을 공유하면 낙석 조각의 입력이 바뀔 수 있음 — 공유가 어색하면 따로 둠(MT-c에서 판단).

## 6. 구현 메모 (2026-11-19, 계획 §4.1~§4.5)

- MT-a~MT-d 코드·에셋 완료(컴파일 미확인, 새 시험 없음, 시험 변경 없음). 낙하는 2판(Meteo.prefab 이펙트 + 고정 지연 착지)으로 구현됨 — Q-MT2 A를 대신함.
- 경고 표지는 운석 칸들의 정확한 가운데(높이 = 가장 높은 칸 표시 높이). 표지 부품 `FieldCellMarkers`에 `ShowAt` 입구를 더함(호진님 줄, 낙석 `Show` 동작 무변경).
- 호버(MT5): 경고 칸 = 토큰 `{피해율}`·`{충돌까지}`·`{화상}`, 불길 칸 = `{불길남은}`·`{화상}`. 값 = Core `MeteorGimmickSpec`·상태 경계 누계(`CommandState.Turn.CompletedControllerTurnCount`). 겹친 불길은 Core `FlameAt`(가장 최근 충돌) 하나만.
- 계획과 다른 점: TP-2(낙석 조각 공유)·TP-3·TP-4(크기 = 한 변 × 배율)는 2판으로 철회, 소리 프리셋 칸 없음(TP-10은 소리 표 함수만), 운석 사이 간격은 `dropDelaySeconds`(충돌 사건 시작 뒤 지연).

