# 메테오 전투 View — 다른 작업자 공유 (2026-11-19, 미전달)

- 작업: 메테오(운석) Core 기믹의 전투 View 대응 MT-a~MT-d. [설계](../specs/2026-11-19-combat-meteor-view-design.md)·[계획](../plans/2026-11-19-combat-meteor-view-plan.md).
- 상태: 코드·에셋 완료, **컴파일·Unity 확인 전, 커밋 전.** Core는 바꾸지 않았습니다.
- 동작 요약: 경고 턴에 운석 자리(기본 3×3)를 칸 강조 + 가운데 표지로 보이고, 충돌 때 Meteo 이펙트가 떨어져 약 1초 뒤 착지와 동시에 Boom·흔들림·피격·불길, 불길은 수명 동안 칸 강조(+ 이펙트 칸)로 남습니다.

## 1. 민형님 (Factory·Render DB·ServiceKeys)

| 파일 | 바뀐 줄 | 이유 |
|---|---|---|
| `DataBaseSystem/Data/Render/Table/Effect/Enum/EffectType.cs` | 맨 끝 `Meteor = 29` | Meteo.prefab을 이펙트 표로 쓰기 위해(번호 저장이라 끝에) |
| `DataBaseSO/RenderGroup/EffectTable/Items/Meteor.asset`(새, + `.meta`) | 종류 29, 풀 최대 16, 프리팹 = `Script/Render/Effect/EventEffect/Meteorite/Meteo.prefab` 루트 | 위와 같음 |
| `DataBaseSO/RenderGroup/EffectTable/EffectDataTable.asset` | 항목 한 줄 | 위와 같음 |
| `ServiceKeys/DBFactory/Group/ViewTableKey.cs` | `MeteorVisual` 키 | 새 View DB 표 |
| `DataBaseSystem/Queries/ViewDataBase/ViewDataBase.cs` | 조회 속성·읽기 한 줄 | 위와 같음 |
| `Factory/DBFactory/Group/ViewDataBaseFactory.cs` | using·표 생성 한 줄 | 위와 같음 |
| `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs` | `FieldMeteorPresenter` 생성, `CreateFieldPorts`·진입 보류·필드 표시 인자 `meteor` | 메테오 표시 연결 |
| `Factory/Runtime/InGame/View/CombatTraitPreviewFactory.cs` | `FieldMeteorPresenter` 생성·`Own`·`CreateFieldPorts` 인자 | 특성 확인 씬도 같은 창구 |
| `Factory/Runtime/InGame/View/CombatEnvironmentDescriptionFactory.cs` | 메테오 설명 틀 둘 | 호버 설명 |
| `Factory/Runtime/InGame/View/CombatSceneInputFactory.cs` | 환경 설명 생성 인자 `tables.Meteor` | 호버 설명 |

**확인 부탁**
1. Meteo.prefab의 돌(`Rock`)이 땅에 닿는 시간 — View는 이펙트를 낸 뒤 **1.0초**를 착지로 봅니다(`MeteorVisual.impactDelaySeconds`). 프리팹을 고치면 이 값도 맞춰야 합니다.
2. 크기 — 전투 칸 간격 1.5에서 3×3 운석 자리에 맞는지. 코드에서 크기를 바꾸지 않으니 안 맞으면 프리팹이나 작은 복사본이 필요합니다.
3. 불길 이펙트 — 불길 칸마다 둘 지속 이펙트가 없어 지금은 칸 강조만 보입니다. 만들어 Render 이펙트 표에 등록해 주시면 `MeteorVisual.flameEffect`에 고르겠습니다.
4. 꼬리(`Fire`·`Smoke`)가 반복이라 View는 착지 순간 이펙트를 거둡니다(방출 멈춤). 거둔 뒤 남는 꼬리가 자연스러운지 봐 주세요.

## 2. 호진님 (표지 부품·View DB 표)

| 파일 | 바뀐 줄 | 이유 |
|---|---|---|
| `ViewSystem/Combat/Display/Field/FieldCellMarkers.cs` | 새 입구 `ShowAt(월드 자리 목록, mapper)`, `Show`의 크기·회전·띄우기·남는 인스턴스 끄기를 도우미 셋(`Begin`·`Place`·`End`)으로 나눔 | 메테오 경고 표지를 운석 칸들의 정확한 가운데에 놓기 위해. **낙석 `Show` 동작은 같음** |
| (새) `DataBaseSO/ViewGroup/MeteorVisual/`, `ViewGroup.asset` 한 줄 | 메테오 표현 표 | 운석 낙하 이펙트·경고 표지·충돌 큐·불길 이펙트·호버 문구 |
| (새) 필드 색 `FieldColorsData.meteorWarningColor`·`meteorFlameColor` + `StageFieldView_Default.asset` 두 줄 | 필드 설정 표 | 경고·불길 칸 색 |

- 낙석 파일(`ICombatRockfallField`·`CombatRockfallDropPiece`·`FieldRockfallPresenter`·`CombatRockfallEventHandler`)은 **바꾸지 않았습니다**(중간에 공유 계약을 만들었다가 이펙트 방식으로 바꾸며 되돌림).
- SO 모드 도구: `CombatStageData.meteor` 칸은 도구에 없습니다(도구는 이 칸을 몰라 저장 때 그대로 남깁니다). 메테오를 도구에서 켜고 고치려면 하붑·낙석처럼 패널이 필요합니다 — 필요하시면 따로 정해 주세요.

## 3. 사운드 작업자

- 경고·착지 소리를 낼 맞는 슬롯이 없어 낙석 슬롯을 임시로 씁니다: 경고 = `SfxEvent.MineExplosion`, 착지 = `SfxEvent.FallStone`(`Playback/Support/CombatEventSounds.cs`의 `MeteorWarning`·`MeteorImpact`).
- 운석 전용 소리가 생기면 슬롯 둘(경고·착지)을 만들어 주시면 이 두 함수만 바꿉니다.

## 4. 천명님 (Core)

- Core 파일은 바꾸지 않았습니다. 읽는 것: `CombatMeteorEvent`(단계·`Final.Warnings`·`Final.Flames`), `CombatMeteorImpactEvent`(`Footprint`·`Cancelled`), Buffer `MeteorGimmickState`, `MeteorGimmickSpec`(호버 수치), `CommandState.Turn.CompletedControllerTurnCount`(남은 턴), `MeteorGimmickState.FlameAt`(겹친 불길 하나).
- 확인 부탁: 한 충돌 경계에서 사건 차례가 `충돌(운석 1) → 그 피해·화상 → 충돌(운석 2) → … → 정산(Resolved)`이고, 운석마다 피해 근원 공격 그룹이 새로 잡힌다는 것을 View가 기대합니다(지금 코드 `MeteorGimmickRule.Impact`와 같음). 바뀌면 알려 주세요.
