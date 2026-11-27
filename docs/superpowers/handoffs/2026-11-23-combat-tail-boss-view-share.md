# 2장 꼬리 보스 View 공유 — 민형님·호진님 (2026-11-23, 미전달)

- 근거: [꼬리 보스 View 설계](../specs/2026-11-20-combat-tail-boss-view-design.md) TB1~TB25, [Task 계획](../plans/2026-11-20-combat-tail-boss-view-plan.md) §2~§8. Core 쪽은 [Core 전달 문서](2026-09-24-view-core-data-boundary-handoff.md) §82.
- 상태: 코드·에셋 완료, **컴파일·Unity 미확인**. 사용자 커밋 전 묶음이 남아 있습니다(계획 §8.6 커밋 조건).
- 바꾼 줄은 모두 전투 View 영역입니다. 아래는 두 분 파일에 닿은 연결 줄과, 두 분이 알면 좋은 값·규칙입니다.

## 1. 민형님 — Factory·Framework 연결 줄과 Render 이펙트

### 1.1 연결 줄(기능·동작·계약은 그대로, 우리 구조를 잇는 줄만)

| 파일 | 줄 | 하는 일 |
|---|---|---|
| `Factory/DBFactory/Group/ViewDataBaseFactory.cs` | `new TailBossVisualTable(…).ExportServices(builder)` 한 줄 + using | 새 View 표 `TailBossVisual` 등록 |
| `ServiceKeys`의 `ViewTableKey` | `TailBossVisual` 값 하나(끝에 더함) | 같은 표의 서비스 키 |
| `Factory/Runtime/InGame/View/CombatSceneDisplayFactory.cs` | `new FieldTailBossPresenter(field, tables.TailBoss, units.Presentation.SetStance)` 와 필드 표시·입력 피드백에 넘기는 인자 | 꼬리 보스 필드 표시(셋째 인자 = 결과 끝에 보스의 "꼬리 넣은 채" 상태를 맞추는 입구) |
| `Factory/Runtime/InGame/View/CombatTraitPreviewFactory.cs` | 같은 표시 하나(특성 연출 확인 도구, 셋째 인자 같음) | 확인 도구도 같은 표시 |
| `Factory/Runtime/InGame/View/CombatSceneInputFactory.cs` | 환경 설명에 `tables.TailBoss`·`feedback.TailBossInspection`(마지막으로 그린 표시 사실을 읽음), 보스 호버에 `feedback.TailBossInspection` | 경고 칸·꼬리 칸 호버 설명, 꼬리 칸 → 보스 호버 |
| `Factory/Runtime/InGame/View/CombatEnvironmentDescriptionFactory.cs`(우리 파일) | 설명 틀 둘(경고 칸·꼬리 칸) | 틀이 잘못되면 전투 입력 조립 때 멈춤 |

### 1.2 Render 이펙트 등록

- `EffectType.Stage2BossTailEruption = 53`(끝에 더함), 표 항목 `DataBaseSO/RenderGroup/EffectTable/Items/Stage2BossTailEruption.asset`(풀 0/4), `EffectDataTable.asset` 한 줄. 프리팹은 민형님 `Render/Effect/AttackEffect/Stage2BossTailEruption/Stage2BossTailEruption.prefab` 그대로(루트에 `ParticleStopNotifier` 있음, 반복 없음 1.9초).
- 같은 `EffectType.cs`에 다른 작업의 `MeleeAttack = 52`(커밋 전)가 있어 커밋 때 나눕니다.
- 꼬리 보스 외형 표 `shatterCues`가 이 이펙트를 분쇄 중앙 칸에 냅니다. 사용자가 `FallingRocks`(15)를 1초 지연으로 더 넣었습니다(타일 사라짐 가리기).

### 1.3 모델·프리팹

- 꼬리 모델 `Prefabs/Characters/New/Enemy/Stage2BossTail/Stage2BossTail.prefab`은 Animator 없이 씁니다. 전투가 인스턴스 루트에 클립 재생 부품(`FieldTailBossTail`, `AnimationClip.SampleAnimation`)을 붙여 `Tail_MountainPiercer`(솟기·회수는 역재생)·`Tail_Idle`·`Tail_Hit`을 돌립니다. 클립 경로는 프리팹 루트 기준이라 프리팹 계층을 바꾸면 클립도 같이 맞춰야 합니다.
- 보스 프리팹 `Stage2Boss.prefab`의 이벤트 컴포넌트 `eventPoints`에 꼬리 끝 `TailTip`(0번)을 넣었습니다(휩쓸기 대상별 피격 — 꼬리 끝 각도 추적).
- 보스 클립은 사용자가 나눔: `Stage2Boss_TailStab_Enter`(꼬리 공격)·`_Idle`(꼬리 넣은 채 Idle, 반복 켬)·`_Exit`(회수)·`_Hit`(꼬리 넣은 채 피격), 옛 `Stage2Boss_TailStab`은 지움. `Stage2Boss_Attack`(휩쓸기)의 0초 중복 `ClipEvent`는 지웠습니다(부트 DB 생성 멈춤 원인).

## 2. 호진님 — View DB

### 2.1 새 View 표 `TailBossVisual`

- 코드 `DataBaseSystem/Data/View/Table/TailBoss/`(표 SO·항목 SO·조회 `TailBossVisualTable`), 에셋 `DataBaseSO/ViewGroup/Stage2BossVisual/`(사용자가 폴더 이름을 바꿈) + `ViewGroup.asset` 한 줄.
- 칸: 꼬리 모델(프리팹·배율·보정·클립 셋), 나옴 지연 `tailEmergeDelaySeconds`·뚫는 시간 `tailPierceHitSeconds`·회수 깊이 `tailRetractDepth`, 큐(꼬리 피격·경고·분쇄·불길·휩쓸기), 타일 사라짐 `shatterTileVanishSeconds`, 휩쓸기 시간·꼬리 끝 지점 `sweepTipPoint`, 경고 표지·휩쓸기 화살표, 호버 문구(경고·꼬리·패턴). 검사는 항목 Data 생성자 한 곳(클립 필수, 맞는 순간 ≤ 솟기 클립 길이, 불길 큐 흔들림 금지 등).
- 경고 칸 설명 토큰 `{분쇄피해}`·`{불길피해}`(값 = Core 표시 사실). 패턴 설명 `patternDescription`은 보스 패턴 정보창 설계(2026-11-23 BI)가 맡아 아직 쓰는 곳이 없습니다.

### 2.2 클립 묶음 SO 새 칸

- 패턴 동작 줄 `motions` 열쇠 셋: `TailSweep = 2`(휩쓸기), `TailShatter = 3`(꼬리 공격), `TailRetract = 4`(회수 — 꼬리가 다 들어간 뒤 재생, 이벤트 줄은 순간으로 안 씀).
- **상태 동작 줄 `stances`**(새 `CombatUnitStance.cs`): 열쇠 `TailExposed = 1` + 반복 Idle(필수) + 섞기 시간(기본 0.2) + 피격 동작(선택). 그 상태가 켜진 동안 유닛의 바닥 Idle이 그 클립이 되고, 맞으면 그 피격 동작을 씁니다. 규칙: Idle은 **반복 켬**·표식 없음·루트 곡선 금지(사건 클립과 반대), 피격은 묶음 피격 칸과 같음. 다른 유닛에도 쓸 수 있는 일반 칸입니다.

### 2.3 이름 바꿈

- 용암 분출 발사 해석 `CombatLavaEruptionLaunches` → `CombatLaunchMoves`(`git mv`, GUID 그대로) — 분쇄 중앙 대상이 날아가는 걸음도 같은 해석을 씁니다.
