# 보스 패턴 경고 큰 화살표 — 변경 정리 (2026-11-27, 호진)

2장 꼬리 휩쓸기·1장 음파·1장 포효 바닥 경고 위에 밀리는 방향을 큰 블록 화살표로 그리게 했다. 칸마다 작은 화살표(휩쓸기)와 포효 윗줄 방향 표지를 대신하고, 음파에도 넣었다. **C#만, 컴파일 미확인, 새 시험 없음, 시험 변경 없음, 커밋 전, 미전달.**

설계·결정·구현 메모는 [큰 화살표 설계](../specs/2026-11-27-boss-pattern-big-arrow-design-Hojin.md)(§4 결정, §7 구현 메모)다.

## 1. 용근님 줄을 바꾼 곳

| 파일 | 바꾼 것 |
|---|---|
| `Display/Map/FieldTailBossPresenter.cs` | `ShowArrows`가 칸마다 `Arrow.prefab`을 놓던 것을 `FieldView.ShowPatternArrows`(밀림 방향 묶음마다 하나)로 바꿈. `_arrows`·`ArrowAt`·해제 때 지우기 걷음. 클래스 설명 두 줄. |
| `Display/Map/FieldStage1BossPresenter.cs` | `PaintWave`·`PaintRoar`가 칸을 칠한 뒤 큰 화살표도 그림(음파 = 열마다, 포효 = 방향 묶음마다). 지우는 곳(`ClearWave`·`ClearRoar`·`Clear`)에 화살표 지우기. 포효 방향 표지(`_roarMark`·`ShowRoarMark`·`HideRoarMark`·`EnsureRoarMark`·`_topRow`)와 쓰지 않게 된 using 둘 걷음. |
| `TailBossVisualDataSO.cs` | `sweepArrowPrefab`·`sweepArrowScale`·`sweepArrowLift` → `sweepArrowColor`(기본 노랑). |
| `Stage1BossVisualDataSO.cs` | `roarMarkPrefab`·`roarMarkScale`·`roarMarkLift` → `waveArrowColor`(주황빛 노랑)·`roarArrowColor`(노랑), 색 검사 `RequireColor`. |
| `StageFieldViewDataSO.cs` | 새 묶음 "Boss Pattern Arrow"(모양 값 여덟, 검사 `ValidatePatternArrow`). 재질은 이동 경로 재질을 같이 씀. 포효 화살표는 범위만큼 크게(`patternArrowAreaWidthRatio`, 최대 너비로 막지 않음 — 설계 §7.5). |
| `Display/Field/FieldView.cs` | 큰 화살표 부품의 구성·해제(궤적·넉백 표지와 같은 수명), 입구 `ShowPatternArrows`·`ClearPatternArrows`. |
| `Display/Field/FieldArrowhead.cs` | 길이·너비를 그 표시에서만 정하는 `ShowSized`. 옛 `Show`는 같은 본문(`Place`)을 부름 — 동작 같음. 그 본문 안 천명님 줄 하나(`57af32449`, 색 넣기)는 자리만 옮김. |

새 파일 셋: `Display/Field/FieldBlockArrow.cs`·`FieldPushArrowGroups.cs`·`FieldPatternArrows.cs`(+ `.meta`).

Factory·생성자·`CombatStage1BossCells`는 고치지 않았다. `RoarTopRow`는 포효 예고 큐 자리가 계속 쓴다.

## 2. 에셋

- `TailBossVisual_Default`·`Stage1BossVisual_Default`에 옛 칸(`sweepArrow*`·`roarMark*`) 값 줄이 남는다. Unity가 읽지 않고, 그 에셋을 다시 저장할 때 빠진다. 새 색 칸은 에셋에 없어 코드 기본값으로 시작한다.
- `StageFieldView_Default`도 새 모양 값이 에셋에 없어 코드 기본값으로 시작한다.
- `Prefabs/Combat/Arrow.prefab`은 넉백 미리보기가 써서 그대로다.

## 3. Unity 확인

1. 2장 보스: 휩쓸기 예고(그리고 보스 호버로 범위를 볼 때) 방향 묶음마다 큰 노란 화살표 하나, 칸마다 작은 화살표 없음. 휩쓸기가 끝나 범위가 사라지면 화살표도 사라짐.
2. 1장 보스 음파: 예고 열마다 확성기 앞에서 닿는 끝까지 주황빛 노란 화살표, 벽·잔해에 막힌 열은 그 앞까지. 예보 답으로 닿는 범위가 바뀌면 화살표 길이도 바뀜.
3. 1장 보스 포효: 포효 예고 범위 안에 노란 화살표 최대 셋(경고 칸 밖으로 나가지 않음). 가운데는 모든 줄이 함께 덮는 통로 폭의 0.9(부채꼴이면 보스 바로 아래 줄 폭 기준, 설계 §7.6), 양옆은 가운데 너비부터 한 칸씩 줄여 칸 안에 드는 가장 넓은 띠에, 그 띠가 드는 먼 줄에만(가운데보다 짧음, 맞는 띠가 없으면 안 나옴, §7.7). 잔해 그림자로 범위가 갈라지면 구역마다.
4. 음파·포효가 겹친 칸은 두 화살표가 함께 보이고 색으로 구분됨.
5. SO에서 세 색을 각각 바꾸면 그 패턴 화살표만 바뀜. 필드 설정 표 "Boss Pattern Arrow" 값(너비·촉·겉선·높이)은 다음 Combat 진입부터 바뀜.
6. 크기가 "잘 보이되 덕지덕지하지 않은지" — 아니면 필드 설정 표 값으로 맞춤.
7. 이동 경로를 끌어 경고 칸을 지나면 겹친 곳에서 화살표가 경로 위에 보임(설계 §7.4 P1 — 경로가 위여야 하면 알려 주세요).
