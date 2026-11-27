# 보스 클리어 → 액티브 스킬 강화 기회 Task 계획

- 날짜: 2026-11-22
- 설계: [boss-clear-player-skill-upgrade-chance-design](../specs/2026-11-22-boss-clear-player-skill-upgrade-chance-design.md)(BS1~BS7, 3판, Q-BS1~Q-BS6 모두 A)
- 상태: TP-1~TP-15 그대로(2026-11-22 사용자 "추천대로"). 같은 날 지침 검토(설계 §9)로 TP-4·TP-6·TP-7·TP-10을 고치고 TP-16·TP-17을 더함(2판). 진행 기록 §5.
- 작업자: 천명(Core) + Claude

## 0. 착수 조건과 진행 규칙

- 기준 판: HEAD `8ba526d5a`.
- 작업 트리에 이 작업과 무관한 변경이 있다 — Core 셋(`CombatPlacementCalculator.cs`·`NexusReinforcementCalculator.cs`·`CombatSummonCalculator.cs`)과 에셋·FMOD 캐시. 건드리지 않고 커밋 때 뺀다.
- 검증: MSBuild는 돌리지 않는다. Phase 끝마다 Unity Test Runner 대상(아래 각 Phase)을 적고, 사용자가 돌리거나 결과 XML을 읽는다.
- 시험은 Core 시험 어셈블리 둘(`ProjectL.Tests.Core`·`ProjectL.Tests.CoreIntegration`)에만 쓴다. View 시험은 쓰지 않는다.
- Phase마다 멈추고 보고한다. 계획과 다른 결정이 필요하면 구현 전에 묻는다.
- 다른 작업자 영역:
  - `Factory/Runtime/InGame/Core/InGameCoreSystemFactory.cs` 조정자 생성 줄 — 줄 작성은 천명(`920c245d0`)이지만 Factory는 민형님 영역 → 연결 줄 한 줄만, 민형님 공유 한 줄(BS-e).
  - `StageMap_Chapter1.asset` `nextChapterKey` — 줄 작성은 호진님(`3444e8c63`) → BS-e에서 View 팝업이 들어온 뒤에만 바꾼다(설계 §2.1).
  - 고칠 기존 시험은 모두 천명 작성(`git log` 확인).

## 1. 계획에서 정한 것 (TP, 사용자 확인 대상)

| 번호 | 정한 것 | 설계와 다른가 |
|---|---|---|
| TP-1 | 기회 값 = `public readonly struct PlayerSkillUpgradeChance`(`SourceChapterKey` int, 0 = 없음). `None`, `For(chapterKey)`(1 미만이면 예외), `IsEmpty`, 값 같음(`Equals`·`==`). 자리 `Contracts/PlayerSkills/` | 같음 |
| TP-2 | `PlayerSkillUpgradeFailureReason.NoUpgradeChance`는 열거 끝(`SourceChanged` 뒤). 판정 순서는 열거 값이 아니라 `Admission`이 정한다 | 같음 |
| TP-3 | `ChapterProgressionFailureReason.PendingPlayerSkillUpgrade`는 열거 끝. View `StageMapEntryText`는 기본 갈래(`"이동할 수 없습니다."`)가 있어 문구 줄 없이도 멈추지 않는다 | 같음 |
| TP-4 | `PlayerSkillUpgradeChanceRules.ShouldGrant`는 **가용성 실패 이유 하나**를 받는다: `ShouldGrant(reason) => reason == NoUpgradeChance`. 조정자는 이미 합쳐진 가용성 결과(`InBattle`·`NoActiveRun`·메인 규칙·기회·`SourceChanged`)를 읽기 때문 | 설계 3판에 반영(처음 설계는 두 인자) |
| TP-5 | Run 진행 Buffer 쓰기는 한 쌍: `PreparePlayerSkillUpgradeChance(expectedCurrent, next)`(현재 ≠ 기대면 `InvalidOperationException`, 준비 값 반환) · `InstallPlayerSkillUpgradeChance(prepared)`(실패하지 않음). 부여(`next = For(k)`)와 소비(`next = None`)가 같은 쌍을 쓴다. 읽기 `PlayerSkillUpgradeChance`는 읽기 계약과 저장소 계약 둘 다 | 같음(설계는 쌍 둘로 적었으나 하나로 충분) |
| TP-6 | `ChapterContinuationPreparation` 새 생성 인자 하나(필수, null 허용): `upgradeChanceGrant`(TP-16). `RunCompleted`인데 부여가 있으면 생성자 예외. 생성 호출은 조정자 한 곳(grep 확인) | 2판 고침(처음엔 칸 셋) |
| TP-7 | `PublishContinuation` 다음 챕터 갈래 순서: 기존 원본 검사 → (묶음이 있으면) `_characterStore.RosterRevision == grant.ExpectedRosterRevision` 한 줄 → `_runStore.PreparePlayerSkillUpgradeChance(grant.ExpectedCurrent, grant.Grant)`(기회 비교는 이 함수 한 곳) → `InstallChapter` → 기회 설치. 설치만 남기고 실패할 수 있는 일은 모두 앞에 | 같음 |
| TP-8 | `PlayerSkillUpgradeTransactions`가 `IRunProgressBufferStore`를 받는다(`BufferSystemGroup.cs:541` 생성 줄 인자 하나). `TryApply(source, expected, final, expectedChance)`: 검증(기회 = 기대이고 비어 있지 않음, 아니면 `NoUpgradeChance`/`SourceChanged`) → 강화 준비 → 기회 준비(→ `None`) → 재검증 → 강화 설치 → 기회 설치 | 같음 |
| TP-9 | 조정자는 새 좁은 계약 `IPlayerSkillUpgradeAvailabilityRead`(`ReadPlayerSkillUpgradeAvailability()` 하나, `CharacterSystem/`)를 생성 인자로 받는다. `ICharacterRosterService`가 이 계약을 상속한다(증강의 `ITraitGrowthAvailabilityRead`와 같은 꼴). Factory는 같은 `characters`를 한 번 더 넘긴다 | 같음(2판) |
| TP-10 | 부여 판단 자리: 조정자 비공개 함수 `PrepareUpgradeChanceGrant(int chapterKey)` 하나(가용성 읽기 → `ShouldGrant` → 묶음 또는 null). `ContinueChapter`는 `EvaluateContinuation` 승인 뒤·마지막 `ValidateContinuationOrigin` 앞에서 `next`일 때만 한 줄로 부른다. 기대 값은 모두 같은 가용성 결과에서(`Chance`·`RosterRevision`) — Buffer를 따로 읽지 않음 | 2판 고침(함수 하나로) |
| TP-11 | 진입 막기: `EvaluateStageEntry`의 증강 검사 바로 뒤에서 `availability.CanApply`면 `PendingPlayerSkillUpgrade`. `CanApply` = 기회 있고 지금 쓸 수 있음. 전투 진입 재검증(`RevalidateStageEntry`)·진입 가능 노드 게시가 같은 함수라 함께 막힌다 | 같음 |
| TP-12 | `PlayerSkillUpgradeAvailability`에 끝 생성 인자 `chance`(필수)와 속성 `Chance`. 생성 호출은 서비스 한 곳 | 같음 |
| TP-13 | 진입 가능 노드 원본 도장 `StageEntryAvailabilitySource`에 기회 칸 `_upgradeChance`(캡처·`Matches` 둘 다) | 같음(설계 §1.6) |
| TP-14 | 시험 도우미 `CoreIntegrationTestData.GrantPlayerSkillUpgradeChance(IBufferQuery buffers, int chapterKey = 1)` — 기존 꼴대로 읽기 계약을 `IRunProgressBufferStore`로 바꿔 준비/설치 | 같음 |
| TP-16 | 부여 값 묶음 `PlayerSkillUpgradeChanceGrant`(`BufferSystems/Run/`, sealed, 불변): `Grant`(비어 있으면 생성자 예외)·`ExpectedCurrent`·`ExpectedRosterRevision`(음수면 예외). 비교 판단은 하지 않는 값 객체 | 2판 추가(설계 3판 BS2) |
| TP-17 | 진입 막기 줄(`EvaluateStageEntry`)과 진입 가능 노드 도장 칸(`StageEntryAvailabilitySource`)에 서로를 가리키는 주석 한 줄씩. View 공유 글에 "막기 조건·순서의 원본 = Core 진입 규칙, View는 `CanApply`만" | 2판 추가(설계 3판 §1.6·BS4·§6) |
| TP-15 | 개발 챕터 넘기기는 `DevelopmentTransactions` → `ProgressTransactions.InstallChapter`를 직접 부르고 `PublishContinuation`을 지나지 않아 고칠 것 없이 기회를 주지 않는다(BS6) | 같음 |

## 2. Phase와 Task

### BS-a 계약·규칙 (동작 변화 없음)

| Task | 파일 | 내용 |
|---|---|---|
| a.1 | 새 `Contracts/PlayerSkills/PlayerSkillUpgradeChance.cs` | TP-1 |
| a.2 | `Contracts/PlayerSkills/PlayerSkillUpgradeResult.cs` | `NoUpgradeChance`(TP-2). 가용성 `Chance`(TP-12)는 생성 호출과 함께 BS-c c.2로 |
| a.3 | `Contracts/Results/ChapterProgressionResult.cs` | `PendingPlayerSkillUpgrade`(TP-3) |
| a.4 | 새 `Application/Roster/PlayerSkillUpgradeChanceRules.cs` | `Admission(mainFailure, chance)`, `ShouldGrant(reason)`(TP-4) |
| a.5 | 새 `Tests/EditMode/PlayerSkillUpgradeChanceRulesTests.cs`(Core 어셈블리) | 메인 실패는 그대로 넘김, 메인 성공 + 기회 없음 = `NoUpgradeChance`, 기회 있음 = `None`, `ShouldGrant`는 `NoUpgradeChance`만 참, 기회 값 같음·`For(0)` 예외 |

Test Runner: `ProjectL.Tests.Core` 전체.

### BS-b Buffer 거래 (부여 값은 아직 늘 `None`이라 동작 변화 없음)

| Task | 파일 | 내용 |
|---|---|---|
| b.1 | `BufferSystems/Run/RunProgressBuffer.cs` | 기회 칸·읽기 둘·준비/설치(TP-5), `Reset`에서 `None` |
| b.2 | 새 `BufferSystems/Run/PlayerSkillUpgradeChanceGrant.cs`, `BufferSystems/Current/ChapterContinuationPreparation.cs` | 묶음(TP-16), 준비 인자 하나·검사(TP-6) |
| b.3 | `BufferSystems/Core/ProgressTransactions.cs` | `PublishContinuation` 부여(TP-7). `_characterStore.RosterRevision`으로 판 번호 비교 |
| b.4 | — | **BS-c c.2로 옮김(§5.3).** 소비 거래는 적용 서비스가 넘기는 기대 기회와 한 몸이라, 따로 넣으면 BS-b가 "동작 변화 없음"을 지킬 수 없다 |
| b.5 | `BufferSystems/Stage/StageEntryAvailabilityBuffer.cs` | 도장 칸(TP-13) + 진입 규칙을 가리키는 주석(TP-17) |
| b.6 | `CoreSystem/ChapterProgressionCoordinator.cs:216` | 준비 생성에 묶음 null을 넘기는 컴파일 맞춤(판단은 BS-c) |

Test Runner: `ProjectL.Tests.CoreIntegration` 전체(기존 결과와 같아야 함).

### BS-c Core 연결 (부여·소비·막기가 켜짐)

| Task | 파일 | 내용 |
|---|---|---|
| c.1 | 새 `CoreSystem/CharacterSystem/IPlayerSkillUpgradeAvailabilityRead.cs`, `CharacterRosterService.cs` | 계약·상속(TP-9) |
| c.2 | `CharacterRosterService.PlayerSkills.cs`, `PlayerSkillUpgradeResult.cs`, `BufferSystems/Core/PlayerSkillUpgradeTransactions.cs`, `BufferSystemGroup.cs:541` | 가용성에 `Admission`·기회 값(`Chance` 속성·생성 인자, TP-12), 소비 거래(TP-8, 옛 b.4), 적용이 `TryApply(..., expectedChance)`를 부름 |
| c.3 | `ChapterProgressionCoordinator.cs` | 생성 인자, `PrepareUpgradeChanceGrant`·`ContinueChapter` 한 줄(TP-10), `EvaluateStageEntry` 막기(TP-11) + 도장 주석(TP-17) |
| c.4 | `Factory/Runtime/InGame/Core/InGameCoreSystemFactory.cs:47` | 인자 하나 |
| c.5 | `Tests/.../CoreIntegration/DevelopmentChapterNavigationTests.cs:228` | 생성 인자 하나(컴파일 맞춤) |

**BS-c는 BS-d와 한 커밋.** c.2 뒤에는 기회 없이 강화하던 기존 시험 넷이 실패한다.

### BS-d 시험

| Task | 파일 | 내용 |
|---|---|---|
| d.1 | `CoreIntegration/CoreIntegrationTestData.cs` | 도우미(TP-14) |
| d.2 | `PlayerSkillAuthoringTests.cs:153`, `PlayerSkillEndToEndTests.cs:182`, `PlayerSkillLifetimeTests.cs`(35·66·102·131·258 주변), `RunStartMainSelectionBattleTests.cs:81` | 강화 전에 도우미로 기회를 넣음. 확인 내용(단언)은 그대로. 새 Run 뒤 다시 강화하는 사례는 다시 넣음 |
| d.3 | 새 `CoreIntegration/PlayerSkillUpgradeChanceTests.cs` | 아래 목록 |

d.3 사례(시험용 이어가기 원본 = `IChapterContinuationSource` 가짜로 1 → 2, 메인에 스킬 있는 로드아웃 — 착수 때 PlayerSkill 시험 도우미 재사용 여부 확인):
1. 스킬 메인으로 1장 보스 클리어 → 다음 챕터 선택과 함께 기회 `For(1)`.
2. 마지막 보스(Final) → 기회 없음, Run 종료.
3. 스킬 없는 메인 / 이미 강화 / 기회 이미 있음 → 부여 안 함.
4. 기회 있음 → `PrepareStageEntry`·`EnterBattle` 모두 `PendingPlayerSkillUpgrade`, 진입 가능 노드 게시 0.
5. 강화 적용 → 강화 설치·기회 `None`·로스터 판 번호 +1이 함께, 그 뒤 진입 가능.
6. 기회 없이 적용 → `NoUpgradeChance`, 로스터 판 번호 그대로.
7. 새 Run(`ResetRunProgress`) → 기회 `None`.
8. 개발 챕터 넘기기 → 기회 없음.
9. 진입 가능 노드 게시값: 기회 값만 바뀌면 `HasCurrent`가 거짓(도장).

Test Runner: `ProjectL.Tests.Core`·`ProjectL.Tests.CoreIntegration` 전체.

### BS-e 공유·데이터·기록

| Task | 내용 |
|---|---|
| e.1 | View 작업자 공유(채팅에 붙여 넣을 글, 파일 없음): 새 실패 이유 둘, 가용성 `Chance`, StageSelect 강화 팝업(갈래 이름·설명 = `PlayerSkillVisualData.Upgrades`), `_blocksEntry`에 `CanApply` 한 줄(조건을 다시 계산하지 않음), 문구 한 줄, 증강 먼저 = Core 검사 순서(Q-BS6·TP-17), 기회가 남으면 진입 가능 노드 0, 데이터 연결은 팝업 뒤 |
| e.2 | 민형님 공유 한 줄: 조정자 생성 줄 인자 하나 |
| e.3 | 데이터 연결 `StageMap_Chapter1.asset` `nextChapterKey: 2` — **View 팝업이 들어온 뒤**, 사용자 확인 후. 호진님께 알림 |
| e.4 | 설계 §10 구현 메모(계획과 다른 점·남은 것) |

## 3. 커밋 묶음

1. BS-a(새 `.cs` + `.meta`와 함께).
2. BS-b.
3. BS-c + BS-d(한 커밋, 새 `.cs` + `.meta`).
4. 데이터 연결(e.3) — View 팝업 커밋 뒤 따로.

## 4. 남는 위험

- 데이터 연결을 View 팝업보다 먼저 넣으면 2장 첫 노드에서 Run이 멈춘다(설계 §2.1). e.3 순서로 막는다.
- `CompleteChapter` 순간 필드 캐릭터가 남아 있으면 가용성이 `InBattle`이라 기회를 주지 않는다. 지금 흐름은 `EndBattle` 뒤라 비어 있어야 한다 — d.3 사례 1이 확인한다.
- 챕터가 셋 이상이 되면 2장 보스는 기회를 주지 않는다(Q-BS4, 의도).

## 5. 진행 기록

### 5.1 지침 검토 (2026-11-22, 코드 변경 없음)

사용자 지침("기능별 변경 독립성과 이해 범위 중심 구조 지침")으로 설계 2판·계획 1판을 검토했다. 결과는 설계 §9(대표 변경 사례 넷, 하지 않은 것, 전후 차이). 계획에 반영한 것:

- 부여 값 한 묶음(TP-16)과 조정자 판단 함수 하나(TP-10) — 챕터 이어가기 쪽이 강화 규칙의 원본 비교 이유를 몰라도 되게(사례 ①).
- 막기 조건·순서의 원본 = Core 진입 규칙, 진입 규칙 ↔ 도장 상호 주석(TP-17) — 숨은 연결 드러내기(사례 ③·④).
- 가용성 `Chance`를 BS-a에서 BS-c로 옮김(생성 호출과 같은 Task).

### 5.2 BS-a 완료 (2026-11-22)

- 새 파일: `Contracts/PlayerSkills/PlayerSkillUpgradeChance.cs`, `Application/Roster/PlayerSkillUpgradeChanceRules.cs`, `Tests/EditMode/PlayerSkillUpgradeChanceRulesTests.cs`(각 `.meta`는 Unity 배치 실행이 만듦).
- 바꾼 파일: `PlayerSkillUpgradeResult.cs`(`NoUpgradeChance` 끝에), `ChapterProgressionResult.cs`(`PendingPlayerSkillUpgrade` 끝에). 두 열거를 값 목록·개수로 확인하는 시험·코드는 없음(grep). View `StageMapEntryText`는 기본 갈래로 받음.
- 동작 변화 없음(아직 아무도 부르지 않음).
- Unity 배치 실행(편집기 닫힘, Core + CoreIntegration): Core 6772 중 실패 2, CoreIntegration 1382 중 실패 1. 새 시험 15사례 모두 통과.
  - 실패 셋 중 둘은 오늘 04:21 결과에도 있던 것(`GimmickSelectionOptimizationTests.SelectionsAndRandomStateMatchOriginalBaseline`, `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster`).
  - 새 실패 `EnemyUtilityDecisionTests.IncompleteTerminalProjectionKeepsDueRailExposure`(기대 Move, 실제 Attack)는 이 작업과 무관 — 작업 트리에 함께 있는 다른 작업(적 AI 근간 개편: `EnemyUtilityScorer.GuaranteedTerminal`이 숨은 환경 공백을 빼고 보게 바뀜)의 영향으로 보임. 이 작업의 변경은 열거 값 두 개 추가와 새 파일뿐이다.
- 주의: 작업 트리에 다른 작업이 동시에 진행 중이다(적 AI·플랫폼 이동·스테이지 생성·훈련 상점 등 20여 파일, `ChapterProgressionCoordinator.cs` 384행 근처 포함). BS-c가 같은 조정자 파일을 고치므로 착수 전에 그 작업과 순서를 정한다. 커밋 때 이 작업 파일만 고른다.

### 5.3 BS-b 완료 (2026-11-22)

- 새 파일: `BufferSystems/Run/PlayerSkillUpgradeChanceGrant.cs`(+ `.meta`, Unity 배치가 만듦).
- 바꾼 파일:
  - `RunProgressBuffer.cs`: 기회 칸(읽기 계약·저장소 계약 둘 다), 준비/설치 한 쌍(`PreparePlayerSkillUpgradeChance(expectedCurrent, next)` — 지금 값이 기대와 다르면 예외), `Reset`에서 `None`.
  - `ChapterContinuationPreparation.cs`: 끝 인자 `upgradeChanceGrant`(필수, null 허용), 다음 챕터가 아니면 부여 금지.
  - `ProgressTransactions.PublishContinuation`: 묶음이 있으면 로스터 판 번호 비교 → 기회 준비 → `InstallChapter` → 기회 설치.
  - `StageEntryAvailabilityBuffer.cs`: 도장 칸 `_upgradeChance`(캡처·`Matches`), 요약 주석에 "진입 판정이 새 사실을 읽으면 여기도"(TP-17의 도장 쪽).
  - `ChapterProgressionCoordinator.cs:216`: 준비 생성에 `upgradeChanceGrant: null`(컴파일 맞춤, 판단은 BS-c).
- 계획과 다른 점:
  - **b.4 소비 거래를 BS-c c.2로 옮김.** 소비는 적용 서비스가 넘기는 기대 기회와 한 몸이라, BS-b에 넣으면 서비스 호출도 같이 바꿔야 해 "동작 변화 없음"이 깨진다.
  - **`ICharacterBufferStore`에 `long RosterRevision { get; }` 한 줄.** `ProgressTransactions`는 캐릭터 저장소만 받아 판 번호를 읽을 길이 없었다. `CharacterBuffer`의 같은 공개 속성이 그대로 구현하고, 이 계약을 구현한 가짜는 없다(시험은 캐스트만). 생성 인자를 늘리는 것보다 작은 변경.
  - **TP-6 grep 누락**: 준비를 직접 만드는 시험이 하나 더 있었다 — `TraitGrowthBoundaryIntegrationTests.cs:123`(천명 작성, `d48542034`). 끝 인자 `upgradeChanceGrant: null`만 더함(확인 내용 그대로). 처음 grep이 완전 이름(`new ProjectL....ChapterContinuationPreparation(`)을 놓쳤다.
- 동작 변화 없음(부여 묶음은 늘 null).
- Unity 배치 실행(Core + CoreIntegration): Core 6777 중 실패 2, CoreIntegration 1382 중 실패 1 — BS-a 실행과 같은 실패 셋(§5.2). 새 실패 없음.

### 5.4 BS-c·BS-d 완료 (2026-11-22)

- 새 파일: `CoreSystem/CharacterSystem/IPlayerSkillUpgradeAvailabilityRead.cs`, `Tests/EditMode/CoreIntegration/PlayerSkillUpgradeChanceTests.cs`(각 `.meta`는 Unity 배치가 만듦).
- 바꾼 파일(Core·Buffer·Factory):
  - `CharacterRosterService.cs`: `ICharacterRosterService`가 새 계약을 상속(같은 멤버 선언은 지움).
  - `PlayerSkillUpgradeResult.cs`: 가용성 `Chance` 속성·끝 생성 인자.
  - `CharacterRosterService.PlayerSkills.cs`: 가용성 = `Admission(메인 규칙, 기회)`, 적용이 기대 기회를 넘김.
  - `PlayerSkillUpgradeTransactions.cs`: 강화 설치 + 기회 소비 한 거래(기회가 판단 때와 다르면 `SourceChanged`, 빈 기대 기회는 호출 오류 `ArgumentException`). `BufferSystemGroup.cs:541` 생성 인자 하나.
  - `ChapterProgressionCoordinator.cs`: 생성 인자 `playerSkillUpgrade`, 비공개 `PrepareUpgradeChanceGrant`, `ContinueChapter` 한 줄(다음 챕터일 때만), `EvaluateStageEntry` 증강 뒤 `CanApply`면 `PendingPlayerSkillUpgrade` + 도장 주석(TP-17).
  - `InGameCoreSystemFactory.cs:47`: 같은 `characters`를 한 번 더(민형님 공유 대상, e.2).
- 바꾼 시험(모두 천명 작성, 확인 내용은 그대로):
  - `CoreIntegrationTestData.cs`: 도우미 `GrantPlayerSkillUpgradeChance`·`ClearPlayerSkillUpgradeChance`(TP-14).
  - `PlayerSkillAuthoringTests`·`PlayerSkillEndToEndTests`·`PlayerSkillLifetimeTests`(둘)·`RunStartMainSelectionBattleTests`: 강화 전에 기회 넣기 한 줄.
  - `PlayerSkillLifetimeTests.RosterRejectsStaleRequests…`: 전투 국면 거절을 보려고 노드에 들어가기 전에 기회를 지우는 한 줄(기회가 남으면 진입이 막히므로). 계획에 없던 준비 변경.
  - `DevelopmentChapterNavigationTests.cs:228`: 조정자 생성 인자 하나.
- 새 통합 시험 10사례(`PlayerSkillUpgradeChanceTests`, 두 챕터 시험 데이터 `TwoChapterData` — `ChapterDistributionTestData` 꼴, 맵 모양은 `TemporaryCoreDatabase`와 같음): 다음 챕터 부여, 마지막 보스 미부여, 스킬 없음·이미 강화·기회 보유 미부여(보유 기회 그대로), 진입 막기(`PrepareStageEntry`·`ConfirmStageEntry`) → 적용 뒤 풀림·판 번호 +1·기회 비움, 기회 없이 적용 거절, 새 Run 비움, 진입 가능 게시값 무효화, 개발 챕터 넘기기 미부여.
  - 계획 d.3의 `EnterBattle` 막기 확인은 뺐다 — 2장 첫 노드 종류가 생성 결과(전투·상점·회복)에 달려 비전투면 다른 이유로 거절된다. 전투 진입도 같은 `RevalidateStageEntry`를 지난다.
- 설계 정정: BS5 "덱 메인은 Run 동안 바뀌지 않는다"는 틀림 — 덱 편집으로 다른 보유 메인으로 바꿀 수 있다(`PlayerSkillAuthoringTests` 흐름). 동작은 문제 없음(쓸 수 없게 되면 막지 않고, 강화는 그때의 덱 메인에 붙음). 설계 BS5 표 고침.
- Unity 배치 실행(Core + CoreIntegration): Core 6777 중 실패 1, CoreIntegration 1392 중 실패 1. **새 시험 10사례·고친 강화 시험 모두 통과.** 남은 실패 둘은 이 작업 전부터 있던 것(`GimmickSelectionOptimizationTests` — 줄바꿈 `\r\n` 대 `\n` 차이, `SoulEaterAuthoringTests`). BS-a·BS-b 때 있던 `EnemyUtilityDecisionTests` 실패는 사라졌다(동시 진행 중인 적 AI 작업 쪽 변화로 보임).
- 커밋 주의: `ChapterProgressionCoordinator.cs`에 다른 작업의 줄(384행 근처 `EnhancementStageDetail { OpensTraining: false }`)이 섞여 있어 hunk를 나눠야 한다. BS-c·BS-d는 한 커밋(§3). Core 총수가 BS-a 때(6772)보다 5 많은 것은 동시 진행 중인 다른 작업이 시험을 더했기 때문으로 보인다.

### 5.5 BS-e 일부·커밋 (2026-11-22)

- e.1을 채팅 글 대신 **인계 문서 파일**로(사용자 결정): [boss-clear-player-skill-upgrade-view-handoff](../handoffs/2026-11-22-boss-clear-player-skill-upgrade-view-handoff.md).
- e.4 설계 §10 구현 메모.
- 커밋 묶음은 §3의 셋 대신 **한 커밋**(코드·시험·문서). 사용자 지시("커밋 푸시도 함께, develop과 병합할 수 있게"). 그사이 동시 작업이 `2841205f7`로 커밋되어 작업 트리에 남은 코드 변경은 이 작업 것뿐이었고, 조정자 파일도 hunk를 나눌 필요가 없어졌다. 세션 시작 전부터 있던 에셋·FMOD·글꼴·렌더 텍스처 변경은 넣지 않았다.
- 남은 것: e.2 민형님 한 줄(채팅), e.3 데이터 연결(View 팝업 뒤).

### 5.6 StageSelect 강화 화면과 챕터 연결 (2026-11-22)

- 사용자 승인으로 1장 맵의 `nextChapterKey`를 2로 연결했다. 2장의 값 0은 최종 챕터를 뜻한다.
- 2장 첫 진입에서는 노드가 떨어지고 연결선이 그려진 뒤 카메라가 메인 캐릭터에게 돌아온다. StageSelect는 기존 인트로의 완료 상태를 확인한 후 강화 선택을 연다. 인트로가 꺼져 있거나 이미 본 맵이면 맵 준비와 로딩이 끝나고 선택 입력이 가능해지는 시점에 연다.
- 레벨업 증강도 남았으면 증강 선택을 먼저 마친다. 첨부 시안에 맞춰 전용 강화 레이아웃 왼쪽에 현재 스킬을, 가운데와 오른쪽에 두 강화의 그림과 효과를 표시한다. 카드를 누르면 선택 표시와 하단 버튼 문구가 바뀌고, 다른 카드를 눌러 선택을 바꿀 수 있다. 최초에는 선택이 비어 있다. 하단 확정 버튼을 눌렀을 때 Core가 강화를 적용하고 기회를 한 번 소비한다. 이후 기존 노드 표시가 진입 가능한 노드를 갱신한다.
- 전체 화면 프리팹은 `Assets/ProjectL/Prefabs/UI/PlayerSkillUpgradeUI.prefab`이다. StageSelect의 공통 Canvas에 이 프리팹을 한 번 배치한다. 화면 등록 컴포넌트는 루트에 있고, 배치는 자식 프리팹 `PlayerSkillUpgradeLayout.prefab`에서 편집한다.
- 현재 그림은 배치 확인용이다. UI 작업자의 최종 삽화가 오면 `PlayerSkillVisual_PowderBlossom.asset`과 `PlayerSkillVisual_MagicBullet.asset` 각각의 `comparison.illustration`(현재 스킬)과 `upgrades` 각 항목의 `comparison.illustration`(두 후보)에 넣는다. 이 값은 보상 창 전용이다. 배경은 레이아웃의 `RewardContent`, 외곽 프레임은 `BrassOuterFrame`, 카드 테두리·체크는 두 후보의 `SelectionOutline`·`SelectionMark`, 하단 버튼 그림은 `ConfirmSelection`에서 교체한다.
- Unity 확인 대기(컴파일 미확인). 강화 가능한 메인으로 1장 보스 정상 승리 → 2장 카메라 복귀 → 카드 선택·변경 → 강화 확정 → 첫 노드 진입을 재생한다. 키보드로 카드와 확정 버튼 사이를 이동하는 경우, 증강이 함께 남는 경우의 표시 순서와 `DataBaseAssetTests`의 실제 에셋 검증도 확인 대상이다.
