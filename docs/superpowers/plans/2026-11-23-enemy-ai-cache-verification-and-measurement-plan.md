# 적 AI 캐시 검증과 진영 턴 비용 측정 계획

기준은 [11월 22일 Core 리뷰 설계 §3·§10](../specs/2026-11-22-core-review-remaining-improvements-design.md)이며, 대조한 소스는 `e324f8d80`이다. 목표는 현재 적의 행동을 보존하면서 캐시 오류를 자동으로 발견하고, 실제 스테이지에서 다음 최적화의 가치를 판단하는 것이다. 각 Phase가 끝나면 결과를 보고하고 리뷰한다. Phase 1 구현과 검증 결과는 아래 실행 기록에 남긴다.

## 공통 계약

- 같은 입력에서 선택 행동·조준·경로·Hold 사유·점수·결과 상태와 사건·난수 소비가 일치해야 한다. 행동별 Core 정산 → Buffer 게시 순서, 미리보기와 실행의 규칙, 프레임 분할을 유지한다.
- Core가 전투 사실을 소유한다. 각 구조의 빌더가 읽는 값과 결과 비교를 소유하고, `EnemyDecisionSideCache`는 전투 번호·진영 턴 순번으로 수명을 제한하고 값을 보관한다. 비교·계측은 전투 사실이나 행동 결정에 쓰지 않는다.
- SSOT와 SOLID 검토는 빌더 하나의 규칙 변경이 그 빌더와 해당 검증 안에서 끝나는지 확인한다. 조립은 기존 Core 진입점과 캐시 소유자를 이용한다. JMH Framework의 서비스 등록·Export·모듈 수명을 추가할 작업은 없다.

## Phase 1 · 캐시 적중 시 새 계산과 대조 (A2a)

**소스 위치.** 아래 Core 상대 경로의 기준은 `Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/`이다. 캐시 사용 경로는 `Application/Combat/EnemyAi/EnemyDecisionContext.cs`의 `ForecastSteps`와 `ThreatSteps`다. 검증 대상은 `Application/Combat/StageGimmicks/StageHazardForecast.cs`와 `Application/Combat/EnemyAi/EnemyThreatField.cs`다.

- [x] `Assets/Tests/EditMode/EnemyDecisionSideCacheTests.cs`에 두 구조별 실패 사례를 만든다. 기존 내부 `StoreForecast`·`StoreThreat`에 **현재 입력의 읽기 집합 + 다른 입력에서 만든 결과**를 저장한 뒤 실제 적중 경로를 호출한다. 검증을 켜면 구조명·첫 차이의 위치와 값이 담긴 예외가 발생해야 한다. 동일 결과를 별도로 만든 사례는 통과해야 한다.
- [x] 각 구조에 결과의 의미를 비교하는 내부 연산을 둔다. 위협 필드는 칸별 직접·간접 피해, 행위자가 자리를 비웠을 때의 범위 피해, 평가 공백 플래그까지 비교한다. 위험 예보는 순서가 있는 사실·경계, 영향과 지정 규칙의 값, 보관한 입력으로 뒤늦게 평가하는 진입·노출·지정 결과까지 다룬다. 같은 개수의 사실을 가져도 실제 피해·지정 결과가 달라지는 사례를 포함한다. 객체 참조, 사전 순회 순서, 읽기 집합의 일치 여부로 결과 동일성을 판정하면 누락을 잡을 수 없다.
- [x] 검증은 명시적으로 켤 수 있게 하고 일반 플레이의 기본값은 끔으로 둔다. 두 적중 분기에서 현재 입력으로 기존 분할 빌더를 다시 실행하고 비교한 뒤 원래 캐시 값을 전달한다. 검증용 계산은 별도 캐시·난수 소비·후보 평가 예산에 영향을 주지 않아야 한다. 중간 취소 시 빌더를 해제한다. 테스트 실행 전체에서 켜는 경로가 기본 설정 및 별도 튜닝 설정 모두에 도달하는지 확인한다.
- [x] 설계의 위협 필드 특성 연결 누락 제보는 같은 전투에서 해당 사실만 달라지는 입력 쌍으로 확인한다. 새 계산의 공백 플래그가 실제로 달라지고 캐시는 적중하면 재현 테스트를 먼저 고정하고 `EnemyThreatField.ReadSet`에서 수정한다. 재현되지 않으면 관찰한 입력과 결과를 기록한다.
- [x] 아래 공통 회귀를 검증 모드로 실행한다. 전투·진영 전환 후 첫 조회의 miss, 동일 진영의 실제 hit, 분할 크기 1·2·31에서 같은 행동 기록을 확인한다. **리뷰 산출물**은 두 구조의 불일치 주입 결과, 운영 스테이지의 실제 적중 횟수, 특성 연결 제보의 확인 결과다.

### Phase 1 실행 기록 · 2026-11-23

- 검증 스위치는 `PROJECTL_ENEMY_AI_VERIFY_CACHE=1`이다. Editor·Development Build에서 진영 캐시를 만들 때 한 번 읽으므로 기본 설정과 별도 AI 튜닝 양쪽에 적용된다. 일반 실행의 기본값은 꺼짐이다. 검증 상태를 결정 사이의 핸들에 두어 SO와 전투 설정 계약에 진단 값을 추가할 필요가 없었다.
- 입력 쌍으로 제보를 재현했다. 같은 전투 번호에서 적에게 `KillChainAttack` 특성 정의·상태를 함께 연결하면 새 위협 필드에 `ActualOnlyReaction`이 추가되지만 기존 캐시가 이전 공백을 반환했다. 위협 필드 읽기 집합에 살아 있는 비플레이어 유닛의 효과 연결을 포함했다. 이 테스트는 합성 입력으로 재현한 사례다.
- 적중 검사는 두 구조를 현재 입력으로 다시 만든 뒤 기존 캐시 인스턴스를 반환한다. 위험 예보는 현재 행위자의 진입·노출, 자폭 보유자의 무투영/투영 평가, 피해 비율 등 영향 규칙 인자와 공격 지정 결과도 대조한다. 분기공 피해 10/20, 현재 최대 체력에서 반올림 결과가 같은 낙석 피해 60%/61%, 변경된 지정 구역, 잘못된 위협 필드, 취소 뒤 재시도를 회귀 사례에 담았다.
- 운영 스테이지 비교에서 아이템 난수 초기값이 달랐던 원인은 각 실행이 독립적으로 생성한 Run ID였다. 테스트에서 스테이지별 Run ID를 고정하고 환경·아이템·소환·증원 난수 상태를 행동 기록에 포함했다. Core 고정 입력의 캐시 비교는 사용자 확인을 거쳐 동일 입력과 단언을 분할 크기 1·2·31별 NUnit 사례로 나눴다.

- 최종 Unity 6000.0.73f1 EditMode 실행에서 두 스위치(`PROJECTL_ENEMY_AI_VERIFY_CACHE=1`, `PROJECTL_ENEMY_AI_FULL_REGRESSION=1`)를 켰다. Core 6,818 통과·14 건너뜀·실패 0, CoreIntegration 1,407 통과·4 건너뜀·1 실패다. 합계 8,244건 중 8,225 통과, 18 건너뜀, 1 실패다.
- 운영 스테이지에서 분할 1·2·31 합계 561개 결정의 캐시 켬/끔 흔적이 일치했다. 위험 예보 435회, 위협 필드 15회 적중해 새 계산과 대조했다. Core 고정 입력은 분할마다 555개 결정(위험 예보 415회·위협 필드 125회 적중)이 일치했고, 기본/현재 튜닝의 기존 고정 기준도 모두 통과했다.
- 유일한 실패는 `DataBaseAssetTests.Chapter2TailBossDraftPreparesThroughTheDatabaseAdapterWithoutReplacingTheLiveStage`에서 운영 DB의 스테이지 2299 조회가 실패한 것이다(테스트 160행, AI 진입 전). 설계 §11.11 당시 실패했던 SoulEater 테스트는 이번에는 통과했다. Phase 1의 AI 회귀를 확인하고 리뷰 지점에서 마친다.

## Phase 2 · 운영 스테이지 비용 기준선 (A3)

- [x] `Application/Combat/EnemyAi/EnemyDecisionSession.cs`의 `SelectUtility`와 같은 폴더의 `EnemyDecisionDiagnostics.cs`에서 1차 순위 계산에 참여한 행위자 수, 2차 평가에 들어간 행위자와 Hold 결과를 센다. **Hold 재평가**는 같은 적 진영 턴의 앞선 결정에서 Hold한 행위자가 다음 결정에서 다시 2차 평가에 진입한 횟수다. 한 결정 안의 분할 재개는 한 번만 세고 진영이 바뀌면 이력을 비운다. 작은 고정 사례로 일반 Hold 횟수와 재평가 횟수를 구분한다.
- [x] `Assets/Tests/EditMode/CoreIntegration/EnemyStageBehaviorCorpus.cs`의 `PlaySide`에서 기존 결정 행을 확장한다. 스테이지·각본·로드아웃·진영 턴·결정 순번별로 위 횟수, 정밀 미리보기, 확장 노드, 경과 ticks, 현재 스레드 할당 bytes를 기록하고 진영 턴별로 집계한다. 시간·할당 경계는 기존 `Decide` 호출 전후로 맞추고 출판·TSV 작성 비용을 제외한다. `Assets/Tests/EditMode/EnemyAiReuseMeasurements.cs`의 할당 계측 가용성 확인과 `CoreIntegration/EnemyAdvancePreparationMeasurements.cs`의 분할 비용 측정 방식을 참고한다.
- [x] `MeasureProductionStages`는 NUnit `Explicit`이므로 직접 선택하고 `PROJECTL_ENEMY_AI_FULL_REGRESSION=1`, `PROJECTL_ENEMY_AI_RAW` 출력 폴더를 지정한다. 성능 수치는 Phase 1 재계산을 끈 실행에서 수집한다. 상세 후보 기록의 할당도 포함되는 기존 경로이므로 상세 진단 여부를 명시하고, 병목 후보는 상세 기록을 끈 동일 입력에서도 확인한다. 준비 실행 후 같은 조건으로 반복해 편차를 남긴다.
- [x] `docs/superpowers/reports/`에 실행 리비전·Unity 버전·입력 조건·횟수·결정별/진영별 집계·무거운 스테이지를 기록한다. 횟수와 비용의 상관만으로 빌더를 병목으로 확정하지 않는다. 필요하면 해당 스테이지에서 후보 빌더의 소요 시간·할당·반복 입력 빈도를 좁혀 측정한다. **리뷰 결정**은 측정값과 반복 편차를 근거로 종료하거나, 비용과 재사용 기회가 함께 확인된 구조 하나를 선정하는 것이다.

### 실행 기록 · 2026-11-23

운영 스테이지 16개·144개 조합을 3회 재생했다. 매회 343개 적 진영 턴에서 2,226개 결정을 기록했고, 2차 평가 4,954회 중 앞서 Hold한 적의 재평가는 1,979회였다. 1132·1134번에서 실제 교전 필드 360개를 따로 측정했다. 같은 적의 직전 필드와 출력이 같았던 경우는 6회였고 1134번에서는 0회였다. **Phase 3 캐시 확대는 진행하지 않는다.** 결정·진영별 시간과 메인 스레드 할당, 빌더 반복 비교, DB 2299 기존 실패를 포함한 회귀 결과는 [Phase 2 측정 보고서](../reports/2026-11-23-enemy-ai-phase-cost-baseline.md)에 기록했다.

## Phase 3 · 측정 결과에 따른 정확한 재사용 (조건부 A1·A2b)

- [ ] Phase 2 리뷰에서 선정한 구조 하나만 대상으로 세부 Task를 확정한다. 후보는 행위자별 `EnemyEngagementField.BuildSteps`, `EnemyAttackReach`·`EnemyPursuitSearch`의 공격 도달/목표 집합, 1차 공격 후보 생성이다. 보드 변화가 먼 곳에서 일어나도 위협·도발·목표가 바뀔 수 있으므로 거리로 Hold 결과를 재사용하지 않는다.
- [ ] 새로 캐시할 구조는 빌더의 실제 읽기를 기록하는 방식(A2b)과 Phase 1의 적중 검증을 함께 갖춘다. 기존 두 구조에 기록 방식을 확대하는 것은 Phase 1에서 실제 누락을 발견했거나 선정된 구조에 필요할 때 검토한다. 정밀 미리보기는 결정 간 다른 공개 입력에 재사용하지 않는다. 같은 결정 안의 중복이 측정되면 기존 중복 제거(`b47c54a1a`)가 남긴 호출부터 확인한다.
- [ ] 선택한 구조의 적중·무효화·잘못된 적중 사례와 공통 회귀를 검증하고, Phase 2와 같은 조건으로 전후 비용을 비교한다. 효과가 작거나 편차와 구별되지 않으면 확대를 종료한다. **A1-Q1은 별도 기획 결정**이다. 현재 Hold한 적은 같은 진영 턴에 다시 행동할 수 있으며, Hold를 턴 끝까지 확정하는 안은 별도 승인 대상이다.

## A4 · 소규모 검토

- [ ] `Application/Combat/EnemySpawnCalculator.cs`와 `Application/Combat/EnemyAi/EnemyAiPolicy.cs`의 호출자, 최초 사용 리허설과 일반 결정 경로의 차이를 읽고 발견 사항을 보고한다. 이 확인은 Phase 3 착수 여부와 독립적으로 할 수 있다.
- [ ] 같은 튜닝 값을 변경할 때 `EnemyUtilityScorer`, `EnemyAiTuning`, `EnemyDecisionSettings` 중 실제로 두 곳 이상 고쳐야 하는 사례가 있는지 확인한다. 사례가 있으면 소유 위치를 제안하고, 없으면 현재 배치를 유지한다.

## 공통 회귀와 보고

각 구현 Phase에서 Unity EditMode의 `ProjectL.Tests.Core`와 `ProjectL.Tests.CoreIntegration`을 확인한다. AI 회귀에서는 `PROJECTL_ENEMY_AI_FULL_REGRESSION=1`로 `EnemyStageBehaviorCorpus.CacheOnOffIdenticalTracesOnProductionStages`가 실제 실행됐는지, `EnemyDecisionReuseParityTests.FrozenDecisionsAndResultsMatch`와 기존 `Enemy*` 테스트의 결과를 기록한다. 난수 상태와 소비가 기존 trace에 담기는지도 확인해 빠진 부분만 보강한다. 설계 §11.11의 SoulEater 실패는 11월 22일의 기록이므로 실행 시점의 결과와 구분한다. Phase 보고에는 실제 검증 범위·실패·건너뛴 항목을 남긴다.
