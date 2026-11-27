# 전투 버튼 단축키 글자 연결 공유 (2026-11-27)

받는 사람: 용근님(`CombatActionPanel`), 현강님(`BattleChangerUI`). 아직 전달하지 않았습니다.
상태: 컴파일 미확인, Unity 재생 미확인, 커밋 전.

## 1. 무엇을 했나

전투 버튼에 붙인 단축키 글자(`[F]`·`[G]`·`[R]`·`[Space]`)를 프리팹에 적은 글자 대신 키 설정에서 읽어 쓰게 했습니다.
설정 창에서 키를 바꾸면 버튼 글자도 따라 바뀝니다.

- 키 이름은 키 설정 화면(`KeySettingUI`)과 같은 곳에서 읽습니다. Global Context → `InputServiceCommand.KeyBindings` → `IKeyBindingService.GetKeyText`이고, 이 함수는 입력 에셋의 바인딩 표시 이름을 돌려줍니다.
- 괄호 꼴 `"[" + 키 + "]"`는 새 파일 `ViewSystem/StageInput/StageInputKeyHints.cs` 한 곳에서만 정합니다.
- 글자는 버튼이 열릴 때만 다시 씁니다(아군 턴마다, 배치 단계마다). 매 프레임 읽지 않고, 글자가 같으면 다시 쓰지 않습니다.
- Factory·서비스 등록·계약은 바꾸지 않았습니다. 두 화면 모두 이미 받던 `BindUIService`에서 같은 Global Context로 서비스를 받습니다.

## 2. 용근님 파일: `Combat/Display/Hud/CombatActionPanel.cs`

- 새 칸 넷(머리말 "단축키 안내 글자"): `attackKeyText`(공격 토글), `endTurnKeyText`(턴 넘기기), `returnKeyText`(되돌리기), `skillKeyText`(스킬).
- `BindUIService`가 키 설정 서비스를 받고, 그때 패널이 켜져 있으면 바로 한 번 씁니다.
- `OnUIOpened`가 열릴 때마다 다시 씁니다. 씬이 켜질 때 서비스 연결보다 먼저 열릴 수 있어서 둘 다 부릅니다.
- 스킬 버튼이 없을 때 남기는 경고 문구가 "R 키"로 되어 있었습니다(지금 스킬 키는 F). 키 설정에서 읽은 키로 바꿨습니다. 툴팁의 "F 키"도 "스킬 키"로 고쳤습니다.

## 3. 현강님 파일: `GlobalSystem/UISystem/Screens/Stage/BattleChangerUI.cs`

- 새 칸 `keyText`(전투 개시 키).
- `BindUIService`가 키 설정 서비스를 받고, `Open`에서 다시 씁니다.

## 4. 칸을 선택으로 둔 이유

글자 칸은 비워 두면 그 버튼에는 키 글자를 쓰지 않습니다.
`Combat_Chapter2.unity`에는 아직 글자 오브젝트가 없어서, 필수 칸으로 두면 2장 전투가 진입에서 멈춥니다.
두 씬에 모두 넣은 뒤 필수로 바꿀 수 있습니다.

## 5. 씬에서 할 일 (사용자·Codex)

`Combat.unity`
- `CombatActionPanel`의 칸에 연결합니다: `Atk/Key` → `attackKeyText`, `Skill/Key` → `skillKeyText`, `Undo/Key` → `returnKeyText`.
- Canvas 바로 아래에 있는 `[Space]` 글자(`Key`)는 지웁니다. 버튼 밖에 있어서 적 턴·결과 화면처럼 두 버튼이 모두 숨을 때도 혼자 남고, 화면 가운데 기준이라 비율이 다른 화면에서는 버튼에서 벗어납니다.
- 대신 `BattleChanger` 안에 하나 두고 `BattleChangerUI.keyText`에, `CombatActionPanel/Turn End` 안에 하나 두고 `endTurnKeyText`에 연결합니다.

`Combat_Chapter2.unity`
- 같은 글자 오브젝트 다섯을 넣고 같은 칸에 연결합니다.

## 6. 확인할 것

1. 1장·2장 전투에서 버튼 글자가 지금 키로 나오는지: `[F]`·`[G]`·`[R]`, 턴 종료 `[Space]`, 배치 단계 전투 개시 `[Space]`.
2. 설정 창에서 공격 토글을 다른 키로 바꾸고 저장한 뒤 버튼이 다시 보일 때 글자가 바뀌는지. 설정 창이 열려 있는 동안 버튼이 숨으면 닫은 직후 바뀌고, 숨지 않으면 다음 아군 턴에 바뀝니다(어느 쪽인지 미확인).
3. 적 턴·결과 재생·결과 화면에서 `[Space]` 글자가 혼자 남지 않는지(5절 씬 작업 뒤).
4. 스킬이 없는 메인이면 스킬 버튼과 `[F]`가 함께 숨는지.
