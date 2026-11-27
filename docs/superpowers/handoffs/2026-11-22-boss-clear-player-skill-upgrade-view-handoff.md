# 보스 클리어 액티브 스킬 강화 기회 — View 인계

- 날짜: 2026-11-22
- 보내는 쪽: Core(천명) / 받는 쪽: View 작업자(StageSelect 화면)
- 인계 시점에 Core 구현·시험 완료(브랜치 `feature/Cheon/Core/NewCombatSytem`). 이후 StageSelect 강화 화면과 1장 → 2장 운영 데이터 연결을 반영했습니다. 표시 시점과 Unity 확인 항목은 [계획 §5.6](../plans/2026-11-22-boss-clear-player-skill-upgrade-chance-plan.md#56-stageselect-강화-화면과-챕터-연결-2026-11-22)에 있습니다.
- 근거: [설계](../specs/2026-11-22-boss-clear-player-skill-upgrade-chance-design.md)(BS1~BS7, §6 View 몫, §9 변경 독립성 검토) · [계획](../plans/2026-11-22-boss-clear-player-skill-upgrade-chance-plan.md)(실행 기록 §5)

## 1. 한 줄 요약

보스를 깨고 **다음 챕터로 넘어가면** 액티브 스킬 강화 기회가 한 번 생깁니다. 기회가 남아 있는 동안 Core는 **다음 노드 진입을 거절**합니다. View는 StageSelect에서 증강처럼 강화 팝업을 띄워 두 갈래 중 하나를 고르게 하면 됩니다.

## 2. View 연결 전 상태 (Core 인계 시점)

- 운영 데이터는 아직 1장·2장 모두 `nextChapterKey: 0`이라 1장 보스를 깨면 Run이 끝납니다. **그래서 지금은 기회가 생길 일이 없고, 화면도 바뀌지 않습니다.**
- 1장 → 2장 데이터 연결은 **View 팝업이 들어온 뒤**에 넣습니다(§6). 팝업 없이 연결하면 2장에 들어가자마자 모든 노드가 막히고 고를 화면이 없어 Run이 멈춥니다.

## 3. Core가 주는 계약

View는 Core 서비스 `ICharacterRosterService`(`Core.Characters`)의 두 함수만 쓰면 됩니다. 기회 칸·메인 규칙을 따로 읽거나 계산하지 마세요.

### 3.1 확인 — `ReadPlayerSkillUpgradeAvailability()`

`PlayerSkillUpgradeAvailability`:

| 칸 | 뜻 |
|---|---|
| `CanApply` | **기회가 있고 지금 쓸 수 있음.** 팝업을 띄우고 노드 진입을 막는 조건은 이것 하나 |
| `Definition` | 지금 덱 메인의 스킬 정의(`Key`, `SupportsUpgrade(갈래)`). 스킬 없는 메인이면 null |
| `Chance` | 남은 기회(`SourceChapterKey` = 기회를 준 챕터, 문구용. `IsEmpty`면 없음) |
| `CurrentBranch` | 이미 고른 갈래(없으면 `None`) |
| `RunId`·`RosterRevision`·`MainId` | 적용 때 그대로 돌려줄 값 |
| `FailureReason` | 아래 표 |

`PlayerSkillUpgradeFailureReason`(판정 순서대로):

| 값 | 뜻 | View |
|---|---|---|
| `InBattle` | 전투 중(배치·정리 대기 포함) | 팝업 없음 |
| `NoActiveRun` | Run이 없거나 끝남 | 팝업 없음 |
| `InvalidMain` / `NoSkillConfigured` | 메인이 없거나 스킬이 없음 | 팝업 없음 |
| `AlreadyUpgraded` | 이번 Run에 이미 강화함(Run당 한 번) | 팝업 없음 |
| `NoUpgradeChance` | **새 값.** 조건은 맞지만 기회가 없음 | 팝업 없음(평소 상태) |
| `SourceChanged` | 읽는 동안 원본이 바뀜 | 다시 읽기 |
| `None` | 쓸 수 있음(`CanApply`) | 팝업 |

### 3.2 적용 — `TryApplyPlayerSkillUpgrade(runId, rosterRevision, mainId, branch)`

- 인자는 직전 확인 결과의 `RunId`·`RosterRevision`·`MainId`와 고른 갈래.
- 성공(`Succeeded`)하면 강화 설치와 기회 소비가 **한 번에** 일어나고 `RosterRevision`이 1 오릅니다. 그 뒤 확인하면 `CanApply`는 거짓, `CurrentBranch` = 고른 갈래.
- 실패하면 아무것도 바뀌지 않습니다. `SourceChanged`면 다시 확인하고 다시 그리면 됩니다. `InvalidBranch`는 그 스킬의 갈래가 아님.

### 3.3 노드 진입 거절 — `ChapterProgressionFailureReason.PendingPlayerSkillUpgrade`

- **새 값.** 기회가 남아 있으면(`CanApply`) `PrepareStageEntry`·`ConfirmStageEntry`·전투 진입이 이 이유로 거절됩니다.
- 진입 가능 노드 게시(`IStageEntryAvailabilityReadSink`)도 같은 판정을 쓰므로, 기회가 남은 동안 **진입 가능 노드는 0개**로 게시됩니다.
- 증강(`PendingTraitGrowth`)과 같이 남아 있으면 Core는 **증강을 먼저** 거절 이유로 냅니다(조건·순서의 원본은 Core `ChapterProgressionCoordinator.EvaluateStageEntry`).

## 4. 언제 생기고 사라지나

| 순간 | 기회 |
|---|---|
| 보스 승리 뒤 다음 챕터로 넘어감(`CompleteChapter`) | 메인에 스킬이 있고, 아직 강화 안 했고, 기회가 없을 때만 생김. 챕터 전환과 같은 거래 |
| 마지막 보스(Run 승리) | 생기지 않음 |
| 개발 챕터 넘기기(개발 단축키) | 생기지 않음 |
| 강화 적용 성공 | 사라짐 |
| 새 Run 시작 | 사라짐 |
| 덱 편집으로 메인 교체 | 그대로 남음. 바꾼 메인이 이미 강화했거나 스킬이 없으면 `CanApply`가 거짓이 되어 **진입을 막지 않음**(되돌리면 다시 씀). 강화는 고르는 순간의 덱 메인에 붙음 |

## 5. View가 할 일 (StageSelect)

1. **팝업 여는 조건**: `ReadPlayerSkillUpgradeAvailability().CanApply`. 증강 팝업이 남아 있으면 증강 먼저, 끝난 뒤 강화(Core 거절 순서와 같게).
2. **갈래 두 개**: `PlayerSkillUpgradeKey` 값 중 `availability.Definition.SupportsUpgrade(k)`가 참인 것(화약꽃 = `Bloom`·`Condemnation`, 마탄 = `Distortion`·`Judgment`). InGame DB는 읽지 않습니다.
3. **이름·설명·아이콘**: View DB `IPlayerSkillVisualTableQuery.Get(availability.Definition.Key, 갈래)` → `PlayerSkillVisualLook`(`DisplayName`·`Description`·`Icon`). 강화 줄이 비어 있으면 기본 스킬 값이 나옵니다(에셋 `PlayerSkillVisualData.upgrades` 줄 확인 필요).
4. **고르기**: `TryApplyPlayerSkillUpgrade(...)`. 성공하면 팝업을 닫고 진입 가능 노드를 다시 그립니다(게시값은 원본이 바뀌어 자동으로 낡음 처리 — 다시 요청).
5. **노드 클릭 막기**: `StageMapInteraction`의 `_blocksEntry` 판정(지금은 증강만)에 `CanApply`를 더합니다. 조건을 따로 계산하지 않습니다.
6. **거절 문구**: `StageMapEntryText.Rejected`의 switch에 `PendingPlayerSkillUpgrade` 한 줄(예: "스킬 강화를 먼저 선택해야 합니다."). 지금은 기본 갈래 "이동할 수 없습니다."로 나옵니다(멈추지는 않음).
7. **문구용 값(선택)**: `availability.Chance.SourceChapterKey`로 "1장 보스 격파 보상" 같은 문구를 만들 수 있습니다.

### 5.1 확인용 상황 만들기

운영 데이터 연결 후에는 강화 가능한 메인으로 1장 보스를 클리어하고 2장으로 넘어가 확인합니다. 개발 챕터 넘기기로는 기회가 생기지 않습니다.

## 6. 데이터 연결 순서

- View 팝업이 들어온 뒤 `StageMap_Chapter1.asset` `nextChapterKey: 0 → 2`(그 줄은 호진님 `3444e8c63` 작성 — 바꿀 때 알림).
- 순서가 뒤집히면 2장 첫 노드에서 Run이 멈춥니다(§2).

## 7. 바꾸지 않은 것

- 가격·재화, 상점·이벤트로 얻는 강화, 강화 되돌리기는 없습니다.
- 챕터가 셋 이상이 되어도 강화는 Run당 한 번이라, 2장 보스에서는 기회가 생기지 않습니다(설계 Q-BS4).
- 노드 외형 `NodeVisual_MainSkillUpgrade.asset`(Shop 종류)은 이 기능과 무관합니다.
