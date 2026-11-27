# 보스 등장 시네마틱 — 맵 생성 연출 보스 예외 변경 공유 (민형님께)

- 작성: 2026-11-24 (용근 작업, Claude)
- 상태: **미전달**, 코드 변경 완료·Unity 확인 문제 없음(2026-11-24 용근)
- 설계: [보스 예외 설계](../specs/2026-11-24-combat-boss-intro-entry-exception-design.md)

## 1. 왜 바꿨나

`31af9ed92`에서 넣어 주신 "시네마틱 보스는 맵 생성의 적 상승에서 뺀다"는 `BossIntroTimeline`에 `cartoonEruption`이 있을 때만 걸렸습니다.
그래서 1장 보스(`Stage1BossCutScene` — 파열 부품 없음)는 다른 적과 함께 땅에서 솟은 뒤, 시네마틱이 `Stage1Boss_Spawn_WallClimb`으로 한 번 더 등장했습니다.
이제 **인트로가 등록된 스테이지면 등장 방식과 상관없이 보스를 맵 생성에서 뺍니다.**

## 2. 바꾼 민형님 줄

| 파일 | 바뀐 것 |
|---|---|
| `ViewSystem/Combat/Presentation/BossIntroTimeline.cs` | `PrepareEntrance()`가 파열 부품이 없어도 늘 보스를 찾아 숨기고 돌려줌(보스가 없으면 예외 — 지금 2장과 같음). 숨김은 이 클래스가 쥠(`_heldBoss`·`_heldVisibility`, `RevealEntrance`). `Prepare(director)`에서 파열 부품이 있으면 `cartoonEruption.Bind(director, boss, RevealEntrance)`, 없으면 그 자리에서 보스를 보임(재생 직전). `CancelEntrance()`는 파열 효과를 끄고 숨긴 보스를 되돌림. |
| `ViewSystem/Combat/Presentation/CartoonBossEruption.cs` | 숨김(`HoldBelowGround`·`_visibility`)을 걷음. `Bind`가 셋째 인자로 공개 함수를 받고, `PlayEruption`이 그 함수를 한 번 부름. `ResetEffect`는 효과·연결만 비우고 보스를 보이게 하지는 않음(그 일은 `BossIntroTimeline.CancelEntrance`). |

타임라인·프리팹·신호 에셋은 바꾸지 않았습니다.

## 3. 같이 바뀐 동작

- 1장 확성기는 맵 생성 끝이 아니라 **시네마틱이 끝난 뒤** 솟습니다(인트로가 있는 스테이지만, 우리 파일 `CombatEntryPresentation`·`CombatEntryDeferredDisplay`).
- 1장 보스에는 이제 챕터 소환 이펙트(`Stage1Spawn`)가 나오지 않습니다(적 상승에서 빠져서).

## 4. 확인 부탁

1. 1장: 맵 생성 동안 보스가 안 보이고, 시네마틱 벽 타기에서 처음 보이는지. 재생 첫 프레임에 서 있는 자세가 튀지 않는지(재생 직전에 보이므로 같은 프레임 Director 평가로 첫 자세가 잡힐 것으로 봄).
2. 2장(`Test 2`): 파열 신호 순간에 나타나는 지금 동작 그대로인지.
3. Inspector 우클릭 `Play Boss Intro`(전투 진입 없이 다시 재생)는 이제 보스를 미리 숨기지 않습니다. 2장에서 파열 효과는 나오지만 보스는 처음부터 보입니다(개발용 길만 달라짐).
