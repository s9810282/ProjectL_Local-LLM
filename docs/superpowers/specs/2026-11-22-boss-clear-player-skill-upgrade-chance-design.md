# 보스 클리어 → 액티브 스킬 강화 기회 설계 (초안)

- 날짜: 2026-11-22
- 작성: 천명(Core) + Claude
- 상태: **결정 완료(2026-11-22 사용자 "권장안대로" = Q-BS1~Q-BS6 모두 A).** 코드 변경 없음. Task 계획: [boss-clear-player-skill-upgrade-chance-plan](../plans/2026-11-22-boss-clear-player-skill-upgrade-chance-plan.md).
- 2판(같은 날, 계획 작성 중 코드 대조로 고침): BS3 규칙을 "메인 규칙 + 기회 층"으로 나눔(기존 `Plan` 무변경), BS1 수명(Run 초기화만 지움), §1.6 진입 가능 노드 Buffer 도장, §2.1 적용 순서(화면 없이 데이터를 먼저 잇으면 2장 첫 노드에서 막힘).
- 3판(같은 날, 사용자 지침 "기능별 변경 독립성과 이해 범위 중심 구조 지침"으로 검토, §9): 부여 값을 한 묶음 `PlayerSkillUpgradeChanceGrant`로(BS2), `ShouldGrant` 인자를 가용성 실패 이유 하나로(BS2, 계획 TP-4), 막기 순서·조건의 원본은 Core 진입 규칙(BS4·§6·Q-BS6), 진입 규칙 ↔ 진입 가능 비교 값 상호 주석(§1.6).
- 관련: [플레이어 액티브 스킬 Core 설계](2026-11-15-player-active-skills-core-design.md)(Q2 "강화 획득 방식은 미룸", 474행 "획득 주인은 자기 부여·검증을 이 적용 연산과 한 준비 경계로 묶는다"), [플레이어 스킬 View 설계](2026-11-16-combat-player-skill-view-design.md)

## 0. 요청과 범위

요청(2026-11-22 사용자): "보스 클리어하면 강화 기회 주게 설계 써줘."

범위:
- Core: 강화 기회 사실, 보스 클리어 때 부여, 강화 적용 때 소비, 기회가 남아 있으면 다음 노드 진입 막기.
- View: 고르는 화면은 View 작업자 몫이다. 여기서는 Core가 내놓는 계약과 View가 할 일만 적는다(§6).

범위 밖: 가격·재화 차감, 상점·이벤트로 얻는 강화, 강화 되돌리기, 강화 단계 여러 번.

## 1. 지금 사실 (2026-11-22 코드 대조)

### 1.1 강화 연산은 있고, 부르는 곳이 없다

- 확인 `ICharacterRosterService.ReadPlayerSkillUpgradeAvailability()`, 적용 `TryApplyPlayerSkillUpgrade(runId, rosterRevision, mainId, branch)` — `CharacterRosterService.PlayerSkills.cs`.
- 판정 `PlayerSkillUpgradeRules.Availability`: 덱 메인이 있고, 그 메인 키의 스킬 정의가 있고, 아직 강화하지 않았으면 가능. 그 밖에 전투 중이면 `InBattle`, Run이 없거나 끝났으면 `NoActiveRun`.
- **기회 개념이 없다.** 조건만 맞으면 전투 밖에서 언제든 한 번 강화할 수 있다.
- 강화는 소유 메인 기록 `OwnedCharacterRecord.PlayerSkillUpgrade`에 남고(Run 수명, 한 방향 None → 갈래), 다음 전투 준비가 묶는다(`BattlePreparationCalculator.cs:231`).
- 갈래는 스킬마다 둘: 화약꽃 = Bloom·Condemnation, 마탄 = Distortion·Judgment(`PlayerSkillDefinition.SupportsUpgrade`).
- 운영 코드(LifeCycle·Stage·StageMap·Lobby·Combat View)에서 두 연산을 부르는 곳은 0. 부르는 곳은 Core 시험뿐이다(`PlayerSkillAuthoringTests`·`PlayerSkillEndToEndTests`·`PlayerSkillLifetimeTests`·`RunStartMainSelectionBattleTests`, 모두 천명 작성).

### 1.2 보스 클리어 경로

전투 승리 정산 → 결과 확인 → `CombatExitJobs` → `IChapterProgressionCoordinator.CompleteChapter(chapterKey, bossNodeId)` → `ContinueChapter` → 순수 판단 `ChapterContinuationCommands.Complete` → Buffer 거래 `ProgressTransactions.PublishContinuation(ChapterContinuationPreparation)`.

`PublishContinuation`의 갈래 둘:
- `RunCompleted`(다음 챕터 없음): Run 종료 영수증 설치, 증강 비움, 끝 → 로비.
- `NextChapterSelected`: `InstallChapter(next, generated)` → 다음 챕터 StageSelect.

### 1.3 지금 데이터에서는 보스 클리어 = Run 종료

`StageMap_Chapter1.asset`·`StageMap_Chapter2.asset` 둘 다 `nextChapterKey: 0`이다. 1장 보스를 깨면 곧바로 Run이 끝난다.
→ **이 설계를 구현해도, 1장 → 2장 연결 값이 들어오기 전에는 강화 기회가 화면에 나타날 일이 없다**(Q-BS3).

### 1.4 그대로 따라 할 선례: 증강(특성 성장)

- 레벨업으로 생긴 증강 선택이 남아 있으면 `ChapterProgressionCoordinator.EvaluateStageEntry`가 `PendingTraitGrowth`로 노드 진입을 거절한다.
- View는 StageSelect에서 노드 명령 대신 증강 팝업을 띄운다(`StageMapInteraction.cs:221`, 문구 `StageMapEntryText.cs:25`).
- Run 초기화·Run 종료 때 증강 상태를 비운다(`ProgressTransactions.ResetRunProgress`·`PublishContinuation`의 `_growth.Clear()`).

### 1.6 진입 가능 노드 Buffer (2판 추가)

- StageSelect가 그리는 진입 가능 노드는 `StageEntryAvailabilityPublisher`가 노드마다 `PrepareStageEntry`를 불러 `StageEntryAvailabilityBuffer`에 게시한 값이다. 그래서 BS4의 진입 막기는 화면의 진입 가능 노드에도 그대로 반영된다(기회가 남으면 진입 가능 노드 0).
- 게시값은 원본 도장(`StageEntryAvailabilitySource`: Run·전투·로스터 판 번호·증강 상태·현재 위치·맵/노드 진행)이 지금과 같을 때만 쓴다. 진입 규칙이 새로 읽는 사실(강화 기회)은 이 도장에도 넣어야 한다(SSOT: 규칙이 읽는 사실 = 도장이 보는 사실).
  - 지금 경로에서는 기회 부여(챕터 전환과 한 거래 → 현재 위치가 바뀜)와 소비(강화와 한 거래 → 로스터 판 번호가 바뀜)가 이미 다른 도장 칸을 바꾸지만, 그것에 기대지 않는다.
  - "진입 규칙이 읽는 사실 = 도장 칸"은 코드에 드러나지 않는 연결이다(증강도 같음). 3판: 진입 막기 줄과 도장 칸에 서로를 가리키는 주석을 단다 — 진입 규칙을 고치는 사람이 도장의 존재를 Buffer 내부를 읽지 않고 알게.

### 1.7 기획 자료

Dropbox 기획 문서(통합·플레이 플로우·전투 시스템·게임 방향성 등)에 "보스 클리어 보상 = 스킬 강화" 규칙은 없다. 전투 시스템 문서의 옛 스킬 표(`Skill_Level` 1~3)는 지금 구조(갈래 둘 중 하나)와 맞지 않는다. 이 설계의 규칙은 새로 정하는 것이다.

## 2. 설계 (BS1~BS7)

### BS1. 기회는 Run 진행 사실 한 칸

- `RunProgressBuffer`에 **강화 기회** 한 칸을 둔다: `PlayerSkillUpgradeChance`(없음 / 있음 + 준 챕터 키).
  - 수가 아니라 있음/없음인 이유: 강화는 Run당 한 번이고 한 방향이라, 기회가 둘 쌓여도 쓸 곳이 없다.
  - 준 챕터 키는 화면 문구("1장 보스 격파 보상")와 진단용이다. 규칙은 이 값을 보지 않는다.
- 읽기: `IRunProgressBufferReadSink.PlayerSkillUpgradeChance`.
- 쓰기: `IRunProgressBufferStore`에 준비/설치 한 쌍(`PrepareUpgradeChance`·`InstallUpgradeChance`, `PrepareConsumeUpgradeChance`·`InstallConsumeUpgradeChance`) — 기존 준비/설치 규율.
- 수명: Run. `RunProgressBuffer.Reset()`(새 Run·Run 초기화)에서 지운다. Run 종료 영수증 설치 때는 따로 지우지 않는다 — 종료 뒤에는 가용성이 `NoActiveRun`을 먼저 돌려주고, 다음 Run 시작이 `Reset`을 거친다(2판, 처음엔 종료 때도 지운다고 적었음).

다른 자리를 고르지 않은 이유:
- 메인 기록(`OwnedCharacterRecord`)에 두면 로스터 사본·같음 비교·성장/전문화 복사 경로(§1.1에서 본 다섯 곳)를 모두 넓혀야 하고, "기회"는 캐릭터 속성이 아니라 Run 진행 사실이다.
- 증강 버퍼에 두면 증강과 수명·의미가 섞인다.

### BS2. 부여는 챕터 이어가기 거래 안에서, 판단은 Core 순수 규칙 하나

- 새 순수 규칙 `PlayerSkillUpgradeChanceRules` — `Application/Roster/` (강화 규칙 옆). 함수 둘:
  - `Admission(PlayerSkillUpgradeFailureReason mainFailure, PlayerSkillUpgradeChance chance)`: 메인 규칙(`PlayerSkillUpgradeRules.Availability`)이 실패면 그 이유, 아니면 기회가 없을 때 `NoUpgradeChance`, 있으면 `None`.
  - `ShouldGrant(PlayerSkillUpgradeFailureReason availabilityFailure)` = `availabilityFailure == NoUpgradeChance` — 가용성 결과(전투·Run·메인 규칙·기회·원본 변경을 모두 합친 것)가 "기회만 없음"일 때만 준다. 메인에 스킬이 없거나 이미 강화했거나 기회가 이미 있으면 거짓. 쓸 수 없는 기회는 만들지 않는다(BS5). 3판: 조정자는 이미 합쳐진 가용성 결과를 읽으므로 인자를 하나로(처음엔 `(mainFailure, chance)`).
  - 2판: 기존 `PlayerSkillUpgradeRules.Availability`·`Plan`은 바꾸지 않는다(메인·스킬·갈래 규칙). 기회는 그 위 층이다. 규칙 한 줄이 두 곳에 퍼지지 않고, 기존 규칙 시험 `PlayerSkillUpgradeTests`가 그대로 맞다.
- `ChapterProgressionCoordinator.ContinueChapter`가 `NextChapterSelected`일 때만 가용성(`ReadPlayerSkillUpgradeAvailability`, 새 좁은 읽기 계약 `IPlayerSkillUpgradeAvailabilityRead` — 증강의 `ITraitGrowthAvailabilityRead`와 같은 꼴)을 읽고 그 실패 이유로 `ShouldGrant`를 판단해, 결과를 `ChapterContinuationPreparation`에 싣는다:
  - 3판: 부여 값 한 묶음 `PlayerSkillUpgradeChanceGrant`(`BufferSystems/Run/`, 준비 값 꼴) — 줄 기회(`For(chapterKey)`)·판단에 쓴 기회(가용성의 `Chance`)·판단에 쓴 로스터 판 번호(가용성의 `RosterRevision`). 안 주면 null.
  - 이어가기 준비는 이 묶음을 칸 하나로만 실어 나른다. 챕터 이어가기를 고치는 사람은 "있으면 같은 거래에서 설치"만 알면 되고, 판 번호를 왜 비교하는지(메인 기록이 판단 뒤 바뀌지 않았나)는 묶음 쪽에만 적힌다. 처음엔 준비에 세 칸을 따로 두려 했다.
  - 조정자 안에서도 부여 판단은 비공개 함수 하나(`PrepareUpgradeChanceGrant`)에 모은다. `ContinueChapter`에는 호출 한 줄만.
- `ProgressTransactions.PublishContinuation`의 `NextChapterSelected` 갈래에서 `InstallChapter`와 **같은 거래**로 기회를 설치한다(챕터만 바뀌고 기회가 빠지는 중간 상태가 없게).
  - Buffer는 규칙을 다시 판단하지 않고, 판단에 쓴 값이 지금 값과 같은지만 본다(기존 `ExpectedSourceMapClear` 꼴). 기회 비교는 저장소 준비 함수 한 곳(BS3 소비와 같은 함수), 판 번호 비교는 이 갈래 한 줄.
- `RunCompleted`(마지막 보스)에는 주지 않는다(Q-BS2). Run이 끝나 쓸 곳이 없다.

### BS3. 소비는 강화 적용 거래 안에서

- `ReadPlayerSkillUpgradeAvailability`가 기회를 함께 본다(`PlayerSkillUpgradeChanceRules.Admission`). 기회가 없으면 새 실패 이유 **`NoUpgradeChance`**.
  - 순서: `InBattle` → `NoActiveRun` → 메인·스킬·이미 강화(`Availability`) → `NoUpgradeChance` → `SourceChanged`. 이미 강화한 메인은 기회 유무보다 `AlreadyUpgraded`를 먼저 돌려준다.
- `TryApplyPlayerSkillUpgrade` 성공 때 `PlayerSkillUpgradeTransactions.TryApply`가 **강화 설치와 기회 소비를 한 거래**로 한다(둘 다 준비 → 다시 검증 → 둘 다 설치). 강화만 되고 기회가 남거나, 기회만 사라지는 경우가 없다.
- 결과: 강화로 가는 길은 "기회가 있을 때 적용" 하나뿐이다(SSOT). 지금처럼 조건 없이 강화하는 길은 없어진다.
- 가용성 결과 `PlayerSkillUpgradeAvailability`에 `HasChance`(또는 기회 값)를 더해 View가 Buffer를 따로 읽지 않아도 되게 한다.

### BS4. 기회가 남아 있으면 다음 노드 진입을 막는다 (권장, Q-BS1)

- `EvaluateStageEntry`가 증강 검사 바로 뒤에서 기회를 본다:
  - "기회 있음 **그리고** 지금 쓸 수 있음(`ReadPlayerSkillUpgradeAvailability`가 성공)"이면 `ChapterProgressionFailureReason.PendingPlayerSkillUpgrade`로 거절.
  - "쓸 수 없는 기회"로는 막지 않는다(BS5) — 막으면 Run이 영원히 멈춘다.
- 증강과 같은 모양이라 View 처리 방식도 같다(§6).
- 3판: 진입 전 대기 선택(증강·스킬 강화)의 **조건과 순서의 원본은 이 함수 하나**다(증강 → 스킬 강화). View는 각 가용성 결과(`CanApply` 등)만 읽어 팝업을 고르고, 조건을 다시 계산하지 않는다.
- 대안(Q-BS1 B): 막지 않고 Run 동안 아무 때나 쓰게 한다. 그러면 BS4는 없고, 화면에 "강화 가능" 표시만 둔다.

### BS5. 쓸 수 없는 기회가 생기지 않게

| 경우 | 처리 |
|---|---|
| 부여 순간 메인에 스킬 정의가 없음 | 주지 않음(`ShouldGrant` 거짓) |
| 부여 순간 이미 강화함 | 주지 않음 |
| 기회가 이미 있음(이론상, 앞 보스 기회를 안 씀 — BS4를 쓰면 생기지 않음) | 새로 주지 않음 |
| 기회가 있는데 나중에 쓸 수 없게 됨 | 덱 편집으로 메인을 다른 보유 메인으로 바꿀 수 있다(`PlayerSkillAuthoringTests`가 하는 흐름, 3판 정정 — 처음엔 "메인은 바뀌지 않는다"고 적었음). 강화는 메인 인스턴스마다 남으므로 바꾼 메인이 이미 강화했거나 스킬이 없으면 기회를 쓸 수 없다. 그때 BS4는 막지 않아(`CanApply` 거짓) 진행은 계속되고, 메인을 되돌리면 다시 쓸 수 있으며, 안 쓰면 Run 끝에 사라진다. 기회가 남은 동안 메인을 바꾸면 강화는 그때의 덱 메인에 붙는다 |
| Run 종료·새 Run | 기회 지움 |

### BS6. 개발 경로

- 개발 챕터 넘기기 `GoToNextDevelopmentChapter`는 보스 클리어가 아니므로 **주지 않는다**(권장, Q-BS5).
- 시험은 내부 저장소 입구(`IRunProgressBufferStore`, `ProjectL.Tests.CoreIntegration`에 InternalsVisibleTo 있음)로 기회를 직접 넣거나, 실제 보스 클리어를 거친다.

### BS7. 챕터가 셋 이상이 되어도 Run당 강화 한 번

- Core 설계 D08(갈래는 서로 배타, Run 동안 유지)과 한 방향 규칙을 그대로 둔다.
- 1장 보스에서 강화를 고르면 2장 보스에서는 `ShouldGrant`가 거짓이라 기회가 없다.
- 강화 단계를 늘리는 것(갈래를 더 깊게)은 범위 밖이다(Q-BS4).

### 2.1 적용 순서 (2판 추가)

- Core 변경(BS1~BS6)은 지금 데이터(`nextChapterKey: 0`)에서는 기회를 줄 일이 없어 운영 화면이 바뀌지 않는다. 먼저 넣어도 안전하다.
- **1장 → 2장 데이터 연결(Q-BS3)은 View 강화 팝업이 들어온 뒤에 넣는다.** 팝업 없이 연결하면 2장 진입 직후 기회가 생기고 BS4가 모든 노드를 막는데, 쓸 화면이 없어 Run이 멈춘다.
- 개발 챕터 넘기기는 기회를 주지 않으므로(BS6) 2장 개발 확인에는 영향이 없다.

## 3. 바뀌는 파일 (Core·Buffer, 예상)

| 파일 | 변경 |
|---|---|
| `Contracts/PlayerSkills/PlayerSkillUpgradeResult.cs` | 실패 이유 `NoUpgradeChance`, 가용성 결과에 기회 값 |
| 새 `Contracts/PlayerSkills/PlayerSkillUpgradeChance.cs` | 기회 값(없음 / 준 챕터 키) |
| 새 `Application/Roster/PlayerSkillUpgradeChanceRules.cs` | `ShouldGrant` |
| `BufferSystems/Run/RunProgressBuffer.cs` | 기회 칸, 준비/설치, `Reset`·종료 영수증 때 지움 |
| `BufferSystems/Current/ChapterContinuationPreparation.cs` | 부여 여부 + 비교 값 |
| `BufferSystems/Core/ProgressTransactions.cs` | `PublishContinuation` 다음 챕터 갈래에서 기회 설치 |
| `BufferSystems/Core/PlayerSkillUpgradeTransactions.cs` | 강화 + 기회 소비 한 거래 |
| `CoreSystem/ChapterProgressionCoordinator.cs` | `ContinueChapter`에서 판단, `EvaluateStageEntry` 막기 |
| `CoreSystem/CharacterSystem/CharacterRosterService.PlayerSkills.cs` | 가용성에 기회, `NoUpgradeChance` |
| `Contracts/Results/ChapterProgressionResult.cs` | `PendingPlayerSkillUpgrade` |
| 새 `CoreSystem/CharacterSystem/IPlayerSkillUpgradeAvailabilityRead.cs` | 좁은 읽기 계약(2판) |
| 새 `BufferSystems/Run/PlayerSkillUpgradeChanceGrant.cs` | 부여 값 묶음(3판) |
| `BufferSystems/Stage/StageEntryAvailabilityBuffer.cs` | 원본 도장에 강화 기회(2판, §1.6) |
| `Factory/Runtime/InGame/Core/InGameCoreSystemFactory.cs` | 조정자 생성 인자 하나(2판) |

다른 작업자 영역 접점:
- `ChapterProgressionFailureReason`에 값 하나가 늘어 View `StageMapEntryText`의 switch에 문구 한 줄이 필요하다(호진님·View 쪽, §6).
- ServiceKeys 변경은 없다. Factory는 조정자 생성 줄에 인자 하나(같은 `characters`)를 더한다(2판).

## 4. 기존 시험 영향

- 강화를 조건 없이 적용하던 Core 통합 시험 넷(`PlayerSkillAuthoringTests:153`·`PlayerSkillEndToEndTests:182`·`PlayerSkillLifetimeTests` 여러 곳·`RunStartMainSelectionBattleTests:81`)은 BS3 뒤 `NoUpgradeChance`로 실패한다. 규칙 단위 `PlayerSkillUpgradeTests`는 2판에서 `Plan`을 바꾸지 않아 그대로다.
- 조정자를 직접 만드는 `DevelopmentChapterNavigationTests:228`은 생성 인자 하나를 더해야 컴파일된다(천명 작성).
  - 모두 천명 작성 → 시험 준비에서 기회를 넣도록 고친다(확인 내용은 그대로).
- 챕터 이어가기 시험 중 다음 챕터로 가는 것은 기회 설치가 더해져도 결과가 같아야 한다(메인에 스킬이 없는 fixture면 부여 안 됨).
- 새 시험(Core·CoreIntegration): 부여 조건 넷(스킬 있음/없음, 이미 강화, 기회 있음), 마지막 보스 미부여, 적용 시 소비 원자성, 기회 없음 거절, 노드 진입 막기·풀림, Run 초기화 때 지움.

## 5. 원칙 점검

- **SSOT:** 기회 사실은 `RunProgressBuffer` 한 곳, 부여 판단은 `ShouldGrant` 한 곳(내부에서 기존 `Availability`를 재사용), 강화 경로는 "기회 소비 + 적용" 하나.
- **SRP:** 부여 = 챕터 이어가기의 결과, 소비 = 강화 적용, 막기 = 진입 규칙. 각자 원래 주인 안에 들어간다.
- **FW 계약:** Buffer는 준비/설치와 원본 비교만, 규칙은 Core.
- **변경 독립성:** 획득 경로를 나중에 더할 때(상점·이벤트) 같은 기회 칸에 다른 부여자를 붙이면 되고, 소비·막기·화면은 그대로다.
- **변경 영향:** 강화 적용의 뜻이 바뀌어(기회 필수) 위 시험 다섯과, 앞으로 이 연산을 부를 View가 기회를 읽어야 한다.

## 6. View 쪽에 넘길 것 (View 작업자, 구현은 이 문서 범위 밖)

- StageSelect에서 증강과 같은 꼴: `ReadPlayerSkillUpgradeAvailability()`가 성공이면 노드 명령 대신 강화 팝업.
- 팝업 내용: 두 갈래 이름·설명은 `PlayerSkillVisualData.Upgrades`(이미 있음), 고르면 `TryApplyPlayerSkillUpgrade(runId, rosterRevision, mainId, branch)`.
- 실패 문구: `PendingPlayerSkillUpgrade` → 예: "스킬 강화를 먼저 선택해야 합니다."
- 증강과 동시에 남으면 증강 먼저 → 스킬 강화(Q-BS6). 3판: 이 순서는 Core 진입 규칙(`EvaluateStageEntry`)의 검사 순서와 같게 둔다 — 거절 이유(`PendingTraitGrowth` → `PendingPlayerSkillUpgrade`)와 보이는 팝업이 어긋나지 않게. 순서를 바꾸려면 Core 줄부터 바꾼다.
- 노드 진입을 화면에서 먼저 막는 자리는 `StageMapInteraction`의 `_blocksEntry` 판정 하나다(지금은 증강만). 스킬 강화도 이 판정에 `ReadPlayerSkillUpgradeAvailability().CanApply`를 더하는 것으로 충분하고, 기회 칸·메인 규칙을 View가 따로 읽지 않는다.
- 노드 외형 `NodeVisual_MainSkillUpgrade.asset`(Shop 종류, stageKey 1)은 이 기능과 무관하다(보스 보상은 노드가 아니다). 강화 노드 방식으로 가려면 따로 설계.

## 7. 결정 (2026-11-22 사용자 "권장안대로" — 모두 A)

| 번호 | 질문 | 결정 |
|---|---|---|
| Q-BS1 | 기회가 남아 있으면 다음 노드 진입을 막을까(강제 선택), 아니면 Run 동안 아무 때나 쓰게 둘까 | **A 막음**(증강과 같은 꼴, 기회를 잊고 지나치는 일이 없음) |
| Q-BS2 | 마지막 보스(Run 종료)에도 줄까 | **A 안 줌**(쓸 곳이 없음) |
| Q-BS3 | 지금 데이터는 1장·2장 모두 `nextChapterKey: 0`이라 1장 보스 = Run 종료. 1장 → 2장 연결을 넣을까 | **A 넣음**(`StageMap_Chapter1.nextChapterKey = 2`, 데이터 담당 확인). 안 넣으면 이 기능은 화면에 안 나온다 |
| Q-BS4 | Run당 강화 한 번(지금 규칙)을 유지할까 | **A 유지**(챕터가 늘어도 첫 보스에서만 기회) |
| Q-BS5 | 개발 챕터 넘기기에서도 줄까 | **A 안 줌**(시험은 내부 입구로) |
| Q-BS6 | 증강과 스킬 강화가 함께 남으면 어느 것을 먼저 보일까(View) | **A 증강 먼저** — 3판: Core 진입 규칙의 검사 순서가 원본, View는 같은 순서(§6) |

## 8. 진행

Task 계획 [boss-clear-player-skill-upgrade-chance-plan](../plans/2026-11-22-boss-clear-player-skill-upgrade-chance-plan.md) — BS-a 계약·규칙 → BS-b Buffer 거래 → BS-c 부여·소비·막기 연결 → BS-d 시험 → BS-e 공유·데이터 연결(View 팝업 뒤, §2.1).

## 9. 변경 독립성 검토 (3판, 2026-11-22)

기준: 사용자가 준 "기능별 변경 독립성과 이해 범위 중심 구조 지침"(수정·이해·검증 범위, 필요한 연결과 불필요한 결합 구분, 새 계층을 기본 해법으로 쓰지 않음). 대상은 2판 설계·계획이다. 확인 수준: **코드에서 확인**(파일·호출 경로·생성 호출·시험 작성자), **실행 검증 없음**(코드 착수 전).

### 9.1 대표 변경 사례

| 사례 | 수정 범위 | 이해 범위 | 검증 범위 | 판단 | 조치 |
|---|---|---|---|---|---|
| ① 이번 작업: 보스 클리어에 기회를 붙임 | Core·Buffer 열 남짓(§3) | 챕터 이어가기 거래의 원본 비교 규율, 강화 적용 거래, 진입 규칙, 진입 가능 노드 도장 | 강화 통합 시험 넷, 이어가기, 진입 막기, 진입 가능 게시 | 대부분 **필요한 연결**: "보스 클리어 = 챕터 전환" 순간과 "기회가 남으면 못 지나감"은 게임 규칙. **불필요한 결합 하나**: 2판은 이어가기 준비가 기회 판단의 근거(로스터 판 번호·기존 기회)를 칸 셋으로 직접 들고 있어, 챕터 이어가기를 고치는 사람이 강화 규칙의 원본 비교 이유까지 알아야 했다 | **통합**: 부여 값 묶음 하나(BS2). 조정자 안 판단도 함수 하나로 |
| ② 획득처를 늘림(상점·이벤트) — 액티브 스킬 Core 설계 Q2가 미룬 실제 열린 문제 | 새 부여자와 그 거래에서 같은 저장소 쌍 호출 | 기회 칸 계약, `ShouldGrant`, 저장소 준비/설치 | 새 부여 경로 + 기존 소비·막기 회귀 | 경계가 이미 좋다. 소비·막기·화면·챕터 이어가기 내부를 몰라도 된다 | **유지** |
| ③ 막기 정책을 바꿈(Q-BS1 B: 미루기 허용) | `EvaluateStageEntry` 한 줄, View 팝업의 필수 여부 | 진입 규칙과 진입 가능 노드 도장 | 진입 막기 시험, 진입 가능 게시 | 규칙 자체는 국소적이나, "규칙이 읽는 사실 = 도장 칸"이 코드에 드러나지 않는 **숨은 연결**(증강 때부터 있던 기존 구조). 지금 사례에선 다른 도장 칸이 우연히 함께 바뀌어 드러나지 않을 뿐 | **책임 명확화**: 막기 줄 ↔ 도장 칸 상호 주석(§1.6). 도장 구조 자체를 바꾸는 것은 범위 밖 |
| ④ View가 강화 팝업을 붙임 | StageSelect 팝업, `_blocksEntry` 판정 한 줄, 문구 한 줄 | 가용성 계약(`CanApply`·`Chance`·실패 이유), 적용 계약 | View 재생 확인 | Core 내부는 몰라도 된다. 다만 증강 선례처럼 View가 막기 조건·순서를 따로 정하면 Core와 두 벌이 된다(2판 §6이 "순서는 View 결정"이라 적었음) | **책임 명확화**: 조건·순서의 원본은 Core 진입 규칙(BS4·§6·Q-BS6) |

### 9.2 하지 않은 것과 이유

- **진입 전 대기 선택 공통 목록(gate 목록)**: 지금 둘(증강·스킬 강화)뿐이고, 공통 계층을 두면 둘을 고칠 때 그 계층의 등록·순서 규칙까지 알아야 한다. 효과보다 이해 비용이 크다.
- **부여를 챕터 이어가기 뒤 별도 Job/단계로 빼기**: 챕터 거래가 강화를 모르게 되지만, "챕터는 바뀌었고 기회는 아직 없는" 중간 상태가 생기고, "보스 클리어로 넘어왔는가"를 알리는 사실을 따로 만들어야 해 이해·검증 범위가 오히려 넓어진다. 원자성을 지키는 지금 자리를 유지한다.
- **기회를 메인 기록에 두기**: 로스터 사본·같음 비교·성장 복사 경로 다섯을 넓혀야 해 강화와 무관한 로스터 변경 작업의 이해 범위가 넓어진다(BS1).
- **조정자 생성 인자 대신 기존 `ITraitGrowthAvailabilityRead`에 합치기**: 증강과 스킬 강화가 서로의 변경 이유를 갖게 된다. 좁은 계약 하나를 더하고 Factory 한 줄을 고치는 쪽(등록 계약에 따른 정상 연결 변경)을 고른다.

### 9.3 전후 차이 (예상)

- 챕터 이어가기를 고치는 사람: 강화 규칙·로스터 판 번호를 몰라도 된다. 알아야 할 것은 "부여 묶음이 있으면 같은 거래에서 설치" 하나.
- 강화 규칙(갈래·메인)을 고치는 사람: 기회 층을 몰라도 된다(`PlayerSkillUpgradeRules` 무변경, 기회는 `Admission` 층).
- 진입 규칙을 고치는 사람: 진입 가능 노드 도장의 존재를 주석으로 안다(Buffer 내부를 읽을 필요 없음).
- View 작업자: Core 내부 대신 가용성·적용 계약과 "순서 = Core 진입 규칙"만 안다.
- 계속 알아야 하는 계약: 기회 칸의 수명(Run), 소비 = 강화와 한 거래, 진입 막기 조건 = `CanApply`.

## 10. 구현 메모 (2026-11-22, Core 완료)

- Core·Buffer·시험 구현은 계획 BS-a~BS-d(실행 기록 계획 §5.2~§5.4). Unity 배치 실행(Core + CoreIntegration)에서 새 시험(규칙 15사례·통합 10사례)과 고친 강화 시험이 모두 통과했고, 남은 실패 둘은 이 작업 전부터 있던 것.
- 설계와 다르게 된 점:
  - 소비 거래는 BS-b가 아니라 적용 서비스 변경과 같은 단계(계획 §5.3).
  - 이어가기 거래가 로스터 판 번호를 읽도록 `ICharacterBufferStore`에 `RosterRevision` 읽기 한 줄(계획 §5.3).
  - 빈 기대 기회로 소비 거래를 부르면 `ArgumentException`(호출 오류). Core 서비스는 `Admission`이 `None`일 때만 부르므로 닿지 않는다.
  - BS5 정정: 덱 편집으로 메인이 바뀔 수 있다(위 BS5 표).
- View 인계: [boss-clear-player-skill-upgrade-view-handoff](../handoffs/2026-11-22-boss-clear-player-skill-upgrade-view-handoff.md).
- 남은 것: View 강화 팝업(View 작업자), 그 뒤 1장 → 2장 데이터 연결(§2.1, 호진님 줄), 민형님께 Factory 생성 줄 인자 하나 알림.
