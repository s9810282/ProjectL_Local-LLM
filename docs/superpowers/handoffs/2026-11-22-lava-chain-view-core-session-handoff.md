# 용암 사슬 다음 세션 인계 · 2026-11-22

**이어갈 지점은 두 곳이다.** View는 Phase 1~3 구현 후 Phase 4 Unity 확인 중이다. 몸통 색 수정 후 재생 결과를 기다리고 있다. 가장 최근 논의는 Core의 8방향 추첨과 최적화였다. 방향 선택 코드는 확인했고, 성능은 측정 전이다.

작업 위치는 `D:\Github_LocalFile\Project_L`, 확인 당시 브랜치는 `feature/Cheon/Core/NewCombatSytem`, HEAD는 `eec1837f1`이다. 사슬 구현과 문서, 신규 메시·재질·Shader Graph 및 `.meta`가 같은 로컬 작업 트리에 미커밋 상태로 있다. 새 채팅도 이 폴더에서 열어야 이어진다. 기존 프리팹·테스트 스테이지 편집과 다른 작업자의 변경이 섞여 있으므로 현재 저장 상태를 기준으로 삼는다.

## 마지막으로 확인한 Core 동작

- 경고 때 머리의 상하좌우·대각선 8방향을 한 번씩 확인한다. 바로 옆 칸이 보드 안이고 벽·살아 있는 구조물·확정 점유 등으로 막히지 않은 방향이 후보가 된다. 일반 유닛이 있는 칸은 접촉을 위해 후보에 포함된다. 후보가 0개면 제자리에 있고, 1개면 난수 소비 없이 확정한다. 발동은 저장된 `Heading`을 따라간다. [방향 목록](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/StageGimmicks/LavaChainGeometry.cs) · [ChooseHeading·Warn·Extend](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/StageGimmicks/LavaChainGimmickRule.cs)
- 사용자는 첫 발동이 아래 대각선으로 반복되는 모습을 봤다. 코드에는 그 방향에 주는 추가 가중치가 없다. 같은 후보 목록과 같은 환경 난수 상태에서 같은 선택이 재현된다. 환경 난수는 다른 기믹과 공유한다. 예컨대 8개 후보가 같은 순서로 유지되고 난수를 사슬만 소비한다는 조건에서 환경 상태 1로 계산하면 서 → 북서 → 남 → 남서 → 동 → 남동 → 북 → 북동이 반복된다. 이는 난수식의 예이며 해당 플레이에서 소비한 난수나 실제 경로는 기록하지 않았다. 스테이지의 `TimelineSeed`와 경고 직전의 `EnvironmentProgress.RandomState`를 구분해서 본다. [환경 난수식](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/Combat/EnvironmentRandomSequence.cs) · [기믹 초기화](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/StageGimmicks/StageGimmickComposition.cs) · [8개 후보를 확인하는 기존 시험](../../../Assets/Tests/EditMode/LavaChainGimmickTests.cs)
- **성능 측정 후보 1**　결과 검증기의 `ValidateRetraction`과 `AdvanceToContact`는 경로를 따라가며 `LivingAt(cell)`로 유닛 컬렉션을 검색한다. 유닛 수가 많은 보드에 긴 빈 경로를 만들어 측정할 지점이다. [LavaChainGimmickEvidenceValidator](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/StageGimmicks/LavaChainGimmickEvidenceValidator.cs)
- **성능 측정 후보 2**　발동 계산은 빈 칸에서 칸별 점유 사전을 조회한다. 접촉한 칸의 효과를 처리한 뒤에는 `RefreshOccupants`가 전체 유닛을 ID순으로 정렬하고 점유 사전을 재구성한다. 이후 전진을 계속할 때 차단 칸 집합도 다시 만든다. 같은 길이의 빈 경로와 연속 접촉 경로를 비교하면 두 비용을 구분하기 좋다. 다중 칸 유닛, 강제 이동, 사망·재구성 뒤 점유와 같은 칸의 대상 처리 순서도 함께 고려해야 한다. [Extend·RefreshOccupants](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/StageGimmicks/LavaChainGimmickRule.cs)

Core는 소스 검토까지 진행했다. Profiler 실측, 성능 저하 재현, Core 코드 변경은 없었다. 랜덤 체감 변경과 성능 개선은 각각 별도 결정 사항이다.

## View 구현과 Unity 확인 상태

| 단계 | 구현·관찰 내용 |
|---|---|
| Phase 1 · 대기와 경고 | 사용자가 지정한 `HeadAnchor`를 칸 중심에 맞춘다. 표시 ①은 대기 중 보이는 뾰족한 머리, ②는 첫 고리부터 꼬리까지의 몸통 전체가 반복 단위 하나다. 방향 있는 경고에만 화살표를 붙인다. [사용자 표시 원본](../specs/2026-11-22-lava-chain-head-body.png) |
| Phase 2 · 전진과 회수 | 애니메이션 클립 없이 기존 전투 재생기에서 머리가 `HeadPath`를 따라간다. 몸통이 이동 거리만큼 드러나고 마지막 칸에 머리가 고정되면 꼬리가 그쪽으로 회수된다. [필드 표시](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Map/FieldLavaChainPresenter.cs) · [이동 연출](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Map/FieldLavaChainMotion.cs) |
| Phase 3 · 접촉 | 같은 발동의 접촉 사건과 뒤따르는 `Retracted`를 연결한다. 머리가 대상에 닿은 시점에 기존 강제 이동·체력·사망 연출이 이어진다. 회수는 재타격을 일으키지 않는다. 점유·피해·생존 판정은 Core가 소유한다. [사건 처리](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Playback/Handlers/CombatLavaChainEventHandler.cs) · [회차별 경로 대응](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Playback/Support/CombatLavaChainPaths.cs) |
| Phase 4 · 몸통 색 | 사용자가 **발동 중 몸통에서만** 프리팹과 색이 다르다고 확인했다. 몸통의 원본 색 텍스처 자리를 길이 마스크가 차지한 게 원인이었다. 원본 FBX의 UV0를 복원하고 마스크를 UV1로 옮겼다. 몸통 정점 10,448개의 색 좌표와 마스크 연결은 정적으로 대조했다. 수정 후 실제 색·이음새·회수 끝은 Unity 확인 대기다. [몸통 표시](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Map/FieldLavaChainBody.cs) · [몸통 Shader Graph](../../../Assets/ProjectL/Prefabs/Default/Environment/LavaChain_Body.shadergraph) |

**현재 테스트 시작 칸은 (10, 3)이다.** 이전 체크리스트의 (10, 1)은 작성 당시 값이고, (10, 0)은 아래쪽 방향을 제외하는 테스트 방법으로 제안한 값이다. 매번 Inspector의 `Lava Chain > Initial Head Cell`을 우선한다. 저장본에는 사슬·메테오·낙석이 켜져 있고 분출·백염은 꺼져 있다. 사슬은 첫 진영 종료에 경고, 두 번째에 발동하며 기본 밀림 거리는 1칸이다. 첫 방향과 실제 이동이 어긋나는지 확인하려면 같은 회차의 화살표와 머리 이동을 함께 본다. [현재 테스트 에셋](../../../Assets/ProjectL/DataBaseSO/InGameGroup/Stage/Combat/Test.asset)

**다음 Unity 확인**은 수정 후 같은 전투 조명에서 프리팹과 몸통의 고리 색·무늬를 비교하는 것부터 시작한다. 그 뒤 접촉 순간 밀림·피해, 회수 중 중복 반응, 재구성 생존자 앞 정착, 복합 발동 순서, 이탈·재진입과 기존 `DataBaseAssetTests`를 계획의 해당 항목에서 확인한다. **컴파일 미확인.** 실제 확인 결과는 Phase 4 체크리스트에 기록한다. [Unity 진입 설정과 단계별 정상 기준](../plans/2026-11-22-combat-lava-chain-view-plan.md#unity-수동-확인-순서) · [승인된 View 설계](../specs/2026-11-22-combat-lava-chain-view-design.md) · [Core 사건 인계 §3](2026-11-18-meteor-lava-chain-lava-eruption-core-view-handoff.md)

## 다음 세션에 복사할 프롬프트

> Project_L의 용암 사슬 작업을 이어가자. `docs/superpowers/handoffs/2026-11-22-lava-chain-view-core-session-handoff.md`를 읽고 현재 작업 트리와 대조해줘. 이번에는 마지막에 본 Core의 8방향 선택과 최적화부터 보자. 첫 경고 방향이 재현되는 조건과, 긴 빈 경로·연속 접촉에서 각각 어느 함수의 시간과 할당을 비교하면 좋을지 정리해줘. 이미 확인한 사실과 실제 측정이 필요한 가설을 구분해줘. Core 수정이 필요하면 먼저 근거와 범위를 제시해줘. View는 몸통 색 수정 후 Phase 4 Unity 재확인 대기야. 기존 기믹 구조와 AGENTS.md의 담당 경계를 지켜줘. Unity 컴파일·재생은 내가 하고, 전투 View 테스트 코드 작성이나 MSBuild 실행은 하지 마. 커밋·push도 내가 할게.
