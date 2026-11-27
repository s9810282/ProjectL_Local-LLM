# 전투 기본 키 바인딩 변경 공유 (2026-11-23)

- 작성: 용근(전투 View), 사용자 지시 "디폴트 키 바인딩으로 세팅해줄래" → 이동↔공격 전환은 "G로"
- 받는 사람: 호진님(§2), 현강님(§3). 민형님·천명님 해당 없음.
- 상태: **미전달**. 컴파일·Unity 확인 미확인.

## 1. 바뀐 기본 키

원본은 `Assets/ProjectL/Input/PlayerInputActions.inputactions`, 전체 표는 [스테이지 입력 안내 "기본 키"](../viewDocs/stage-input-guide.md).

| 기능 | 맵 / 액션 | 전 | 후 |
|---|---|---|---|
| 카메라 90도 회전 | `CombatCamera/Rotate`(1D 묶음 이름 `ZC` → `QE`) | Z·C | Q·E |
| 메인 스킬 | `Combat/Skill` | R | F |
| 이동 되돌리기 | `Combat/Return` | Q | R |
| 이동↔공격 전환 | `Combat/AttackMode` | E | G |
| 전투 시작 | `Deployment/EnterCombat` | G | Space |

그대로: 카메라 이동 WASD + 화살표, 턴 종료 Space, 다음 아군 선택 Tab(현강님 `4a3323b9e`), 설정 Esc. 바인딩 id·액션 이름은 그대로라 코드 이름 상수는 바뀌지 않았다.

## 2. 호진님 — `StageInputKeyBindings` 충돌 그룹

전투 시작(배치 맵)과 턴 종료(전투 맵)가 둘 다 Space가 되어, 같은 그룹 0이면 저장 키를 읽을 때 "중복"으로 버려지고 매번 기본값으로 돌아간다. 두 맵은 `StageInputLayers`에서 함께 켜지지 않으므로 그룹을 나눴다.

- 전투 맵(턴 종료·공격 전환·되돌리기·스킬) = `CombatGroup`(0, 값 그대로)
- 배치 맵(전투 시작) = `DeploymentGroup`(2, 새 값). 아티팩트는 1 그대로.

바뀐 줄은 정의 다섯 줄의 마지막 인자(숫자 → 이름 있는 상수)와 클래스 요약 주석이다. 동작이 바뀐 것은 전투 시작 그룹 하나다.

## 3. 현강님 — 키 설정

- **저장 키 초기화(사용자 지시 "저장 키 v2로 올려서 초기화해줘").** `KeyBindingService.PreferencesKey`를 `ProjectL.Input.KeyBindings.v1` → `v2`로 바꿨다(한 줄 + 주석). 그 전에 저장한 키(공격 E·되돌리기 Q·스킬 R)가 새 카메라 회전 Q·E와 겹쳐서다. 모든 PC가 새 기본값으로 시작한다. 저장 형식(`SavedState.version = 1`)·읽기·검사는 그대로이고, 옛 v1 값은 PlayerPrefs에 남지만 읽는 곳이 없다(지우지 않음).
- **카메라 키는 겹침 검사 밖이다(예전부터).** 키 설정 화면에서 스킬 등을 Q·E·WASD로 바꿔도 막히지 않는다.
- `IKeyBindingService.cs`의 `Skill` 위 주석(우리 줄) "기본 R" → "기본 F" 한 줄만 고쳤다. 열거 값·서명은 그대로.
- Tab은 `KeyBindingService.IsForbidden`에 그대로 있다. 이번 기본값은 Tab을 키 설정 대상에 쓰지 않아 영향 없음.
- 덤: `Deployment/DrawCharacter`(A)는 코드에서 읽는 곳이 없는 액션으로 남아 있다(카메라 A와 같은 키지만 받는 Controller가 없어 동작 영향 없음). 지우지 않았다.
