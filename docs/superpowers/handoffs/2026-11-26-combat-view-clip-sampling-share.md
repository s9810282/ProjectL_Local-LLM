# 전투 View 전용 클립 모델 재생 하나로 — 현강님·천명님·민형님 공유

- 날짜: 2026-11-26
- 상태: **미전달.** 코드는 커밋 전, 컴파일·빌드 미확인.
- 설계: [clip-sampling-design](../specs/2026-11-26-combat-view-clip-sampling-design.md), 계획: [clip-sampling-plan](../plans/2026-11-26-combat-view-clip-sampling-plan.md)

## 1. 무엇이 문제였나

- 기둥 붕괴 사본, 2장 보스 꼬리, 1장 보스 확성기는 Animator 없이 Generic 클립에 `AnimationClip.SampleAnimation`을 불러 자세를 넣었습니다.
- 에디터에서는 그래도 돌지만, Player 빌드에서는 샘플 대상에 Animator가 없으면 샘플되지 않습니다. 그래서 빌드에서만 안 움직였습니다.
- 세 분이 각자 임시로 막아 주셨습니다.
  - 확성기: 현강님 `4961b0369`, `RequireComponent(Animator)`.
  - 꼬리: 천명님 `9a56b6fde`, `RequireComponent(Animator)`.
  - 기둥: 현강님 `5deffca77`, `ClipRootOf`가 Animator를 붙이고 켬.
  - 기둥: 민형님 `75220087f`, 프리팹 Animator + PlayableGraph 판.

## 2. 바꾼 것 (동작은 같게)

- 새 정적 부품 `ViewSystem/Combat/Presentation/Pieces/CombatClipSampling.cs`
  - `PrepareModel(GameObject clipRoot)`: 그 객체의 Animator를 찾고, 없으면 붙입니다. 그다음 컨트롤러를 비우고, 루트 모션을 끄고, `AlwaysAnimate`로 둔 뒤 켭니다.
  - `Sample(Animator, clip, time)`: 대상을 Animator로 받아 샘플합니다. Animator 없는 대상에는 부를 수 없습니다.
- 규칙: 런타임 코드에서 `SampleAnimation`은 이 부품 안에서만 부릅니다. 에디터 도구는 예외입니다(폴더 배치 안내 §2 "View 전용 클립 모델").

| 대상 | 바뀐 줄 |
|---|---|
| **현강님** — `Display/Map/FieldStage1BossSpeaker.cs` | `[RequireComponent(typeof(Animator))]`를 걷었습니다. 처음 샘플할 때 `PrepareModel(gameObject)`로 준비합니다(속성 `Model`). `Sample()` 두 줄을 공용 `Sample`로 바꿨고, remarks의 Animator 문장도 고쳤습니다 |
| **현강님** — `Presentation/Environment/CombatPillarCollapsePlayer.cs` | `ClipRootOf`의 Animator 설정 넉 줄을 `PrepareModel` 한 줄로 바꿨습니다. 클립 루트 고르기(모델 안 첫 Animator 객체, 없으면 모델 루트)는 그대로입니다. 이제 GameObject가 아니라 Animator를 돌려주고, 클립 루트 필드 `_clipRoot`는 걷고 `_animator.transform`을 씁니다(같은 객체). `SampleAnimation` 두 줄을 공용 `Sample`로 바꿨고 remarks도 고쳤습니다 |
| **천명님** — `Display/Map/FieldTailBossTail.cs` | 확성기와 같습니다. 꼬리는 숨긴 채(`SetActive(false)`) 붙어 `Awake`가 늦어서, 처음 샘플할 때 준비합니다 |
| **민형님** — 기둥 | 병합 `136f7c4e7`의 충돌 해결에서 PlayableGraph 판이 빠지고 현강님 판이 남았습니다. 프리팹(`StonePillar_Collapse.prefab`)에 넣어 주신 Animator는 그대로 쓰며, `PrepareModel`이 찾아 씁니다. 기둥·플랫폼 계획 "2026-11-26 기둥 Animator 빌드 대응" 절에 정정 줄을 달았습니다(그 절의 빌드 확인은 빠진 판 기준). 다시 PlayableGraph로 갈지는 설계 Q-CM1 B로 열어 두었습니다 |

`Display/Unit/UnitClipChannel.cs`(우리 줄)의 보충 찍기 세 줄도 같은 부품을 지나게 했습니다.

## 3. 확인 부탁

- 확성기·꼬리·기둥이 에디터와 개발 빌드 모두에서 전처럼 움직이는지(설계 §9).
- 새로 View 전용 클립 물체를 만들 때는 `SampleAnimation`을 직접 부르지 말고 `CombatClipSampling.PrepareModel` → `Sample`을 써 주세요.
