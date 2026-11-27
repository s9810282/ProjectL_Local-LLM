# 이동 드래그 출발지 고스트·반투명 잔상 고스트 — 용근님 공유 (2026-11-27, 미전달)

호진 요청("현재 목적지에 도달하는 고스트의 투명도가 너무 높아. 출발지의 고스트는 아예 없고, 그래서 출발지 고스트의 투명도는 현재 목적지에 도달하는 고스트 수준으로 하고 목적지에 도달하는 고스트는 현재의 절반으로")으로 용근님 전투 View 줄을 고쳤습니다. **컴파일 미확인**(Unity 컴파일·재생은 호진이 확인), 새 시험 없음. Core·Factory·에셋 값은 바꾸지 않았습니다.

정책 원본은 [이동 고스트 설계](../specs/2026-10-13-movement-planning-feedback-design.md) 머리 "D9 추가" 줄과 §2 D9입니다(11-23 D6 원본 숨김은 그대로 둠).

## 1. 무엇이 바뀌나 (이동 드래그 표시 `Default` 모드만)

| 고스트 | 전 | 후 |
|---|---|---|
| 출발지 | 없음(원본 모델만 숨김) | 원래 칸에 고스트(원래 재질 + 색 `originGhostTint`의 RGB, 기본 회색 — 옛 목적지 고스트와 같은 모습, 알파는 보이지 않음) |
| 목적지(커서·정지 칸) | 견적 전 중립·가능·불가 색, 원래 재질이라 꽉 찬 모습(알파 0.5가 무시됨) | 같은 색 RGB, 반투명 사본 재질 + 알파 `movementGhostAlpha`(기본 0.75) |
| 배치 드래그 | 유효·무효 색, 원래 재질(꽉 찬 모습) | 그대로 |

`SelectArrow` 모드는 원본을 숨기지 않으므로 출발지 고스트도 없습니다(그대로).

## 2. 바꾼 파일과 줄 (모두 용근님 줄)

- `DataBaseSystem/Data/View/Table/StageField/Item/StageFieldViewDataSO.cs` — "Movement Planning" 묶음에 새 칸 `movementGhostAlpha`(Range 0~1, 기본 0.75)·`originGhostTint`와 읽기 둘, `Validate` 검사 둘, `neutralGhostTint`에 툴팁(이제 RGB만 씀 — 알파는 `movementGhostAlpha`), `movementDragMode` 툴팁 문구.
  - 기존 에셋 `StageFieldView_Default.asset`에는 줄을 넣지 않았습니다. 새 칸은 코드 기본값으로 읽히고 다음에 에디터가 에셋을 저장할 때 줄이 생깁니다.
- `ViewSystem/Combat/Display/Feedback/PlacementGhost.cs` — 출발지 고스트 칸 `_origin`(목적지 고스트와 같은 프리팹 풀에서 빌림), `ShowMovement(key, rotation, originPosition)`(셋째 인자 추가, 출발지 고스트를 바로 보임), 목적지 색 함수 `MovementTint`(유효·무효·중립 RGB + 목적지 알파 — 유효·무효 색은 배치 고스트와 같이 쓰므로 알파만 따로), `Hide`가 두 고스트를 함께 돌려줌(`ReturnToPool`), `Prewarm`이 프리팹마다 둘을 미리 만듦(`MovementGhostCount = 2`).
  - 같은 파일, 반투명 잔상(호진 "고스트 잔상처럼 연하게" → "이동 고스트만"): 새 중첩 클래스 `TransparentMaterials`(원본 재질마다 반투명 사본 하나 — 알파 섞기·깊이 안 씀·투명 큐, 외곽선·그림자·깊이·노멀·효과 가림 패스 끔, `_OutlineWidth` 0, 고스트 해제 때 지움), `GhostInstance`가 원래 재질 묶음과 사본 묶음을 Renderer마다 들고 `SetTransparent`로 바꿔 끼움(빌릴 때·배치 고스트 `Show`·출발지 고스트 = 원래 재질, `ShowMovement`의 목적지 고스트만 사본 — 호진 "출발지 고스트는 건들리지 말지"), `Show`는 `ShowActive` + 원래 재질로 나눔. 사본 규칙은 11-23에 걷은 옛 0.65 흐림의 `CreateTransparent`와 같고, 모르는 셰이더는 원래 재질을 그대로 쓰며 셰이더마다 경고 한 번입니다.
- `ViewSystem/Combat/Input/Contracts/ICombatMovementFeedback.cs` — `BeginMovementPlanning`에 넷째 인자 `CellCoord origin`.
- `ViewSystem/Combat/Input/MovePath/CombatPathInput.cs:524` — `_pathOrigin`을 넘김.
- `ViewSystem/Combat/Input/MovePath/CombatClickMove.cs:182` — 누를 때 사실의 `facts.Origin`을 넘김.
- `ViewSystem/Combat/Display/Feedback/CombatMovementPlanningPresenter.cs` — `BeginEditing`이 출발지 칸을 받아 `FieldGridMapper.CellSurfaceToWorld(origin)`(정지 칸 보이기와 같은 자리 규칙)에 출발지 고스트를 세움, 클래스 설명 두 줄.

## 3. 확인 부탁

- 원본을 흐리게 되돌리지 않고 고스트를 하나 더 세운 이유: 옛 0.65 흐림은 Rider에서 말만 남는 문제가 있어서(D6). 이 방식이 괜찮은지 봐 주세요.
- 출발지 고스트 색을 견적 전 중립 회색으로 둔 것은 호진 요청에 색 지정이 없어서 정한 기본값입니다. 바꾸려면 필드 설정 SO의 `Origin Ghost Tint`만 고치면 됩니다.
- 고스트 재질 `ghostMaterial`은 10-29(`c86703f6a`)부터 지워진 옛 `CannonEnemy.fbx` 안 재질(회색 불투명 `08 - Default`)을 가리켜 Missing입니다. 비어 있는 것과 같아 고스트는 원래 재질을 씁니다. 호진 결정("안 쓰는 거라면 안 넣어도 돼")으로 되살리지 않았습니다. 경고만 없애려면 None으로 비우면 됩니다(동작 같음).
- 목적지 고스트는 반투명일 동안 모델 Renderer를 TransparentFX(1) 레이어로 옮깁니다. `PC_Renderer` 투명 레이어 마스크(민형님 `13e4aee7e`)에 Entity가 없어 투명 큐 재질을 Entity에 두면 그려지지 않기 때문입니다. 유닛을 반투명으로 그릴 일이 더 생기면 마스크에 Entity를 넣을지 민형님과 정하는 편이 낫습니다(이번에는 렌더 설정을 바꾸지 않음).
- 반투명 몸 안쪽이 비쳐 머리가 뚫려 보이던 것(호진 재생 보고)은 깊이 앞 패스로 막았습니다: 고스트 모델 Renderer마다 자식 복제 Renderer(`CreateDepthShell`, 같은 메시·뼈대)에 깊이만 쓰는 사본(색 섞기 Zero·One, 깊이 씀, 큐 2999)을 입혀 반투명일 때만 켭니다. 고스트 뒤 다른 투명 물체는 고스트 실루엣 자리에서 가려집니다.
- 반투명 사본을 못 만드는 셰이더(위 목록 밖)를 쓰는 부위는 진하게 남습니다(콘솔 경고로 알 수 있음).
