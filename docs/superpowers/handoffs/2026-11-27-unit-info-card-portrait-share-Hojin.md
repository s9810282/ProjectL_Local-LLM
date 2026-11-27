# 유닛 정보창 보호막 글자·유닛 카드 RectMask2D 뺌·2장 카드 정보창 켬 — 현강님·민형님·재령님 공유 (2026-11-27, 미전달)

호진 요청으로 다른 작업자가 만든 UI 세 곳을 바꿨습니다. **컴파일 미확인**(Unity 컴파일·재생은 호진이 확인), 새 시험 없음. UIId·서비스 조립은 바꾸지 않았습니다.

## 1. 전투 유닛 정보창 체력 글자에 보호막 +값 (현강님)

- 파일: `Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Hud/CombatUnitInfoView.cs`
- 바뀐 줄: `ShowCombat`의 `healthText.text = $"/ {maxHealth}";`(`f698edef87`).
- 지금: 보호막이 있으면 `/ 30<color=#보호막색>+5</color>`, 없으면 `/ 30`. 화면에는 `30 / 30+5`로 보입니다.
- 보호막 수는 보호막 바와 같은 값(`CombatInspectionInfo.Shield` = `TraitEffects.ActiveShieldTotal`), 색은 `shieldFill.color`를 그대로 읽습니다. 바 색을 바꾸면 글자 색도 따라갑니다.
- TMP `SetText(서식, 숫자, 숫자)`라 다시 그릴 때 새 문자열이 생기지 않습니다. 더한 것: `ShieldHealthFormat()`와 필드 둘(`_shieldHealthFormat`·`_shieldFormatColor`).
- 기록: 같은 폴더 `CombatUnitInfo.md` 맨 위 2026-11-27 절.

## 2. 유닛 카드 창의 RectMask2D를 뺌 (민형님, 천명님·재령님 요청분)

- 파일: `Assets/ProjectL/Prefabs/UI/UnitCard.prefab`. 호진 지시("민형이가 한 것은 넣지 말고 현강이가 한 것은 넣어 줘")로 `Mask` 오브젝트의 `RectMask2D`(`&2256135900806627326`)와 컴포넌트 목록 줄을 지웠습니다. 프리팹은 현강님 마지막 판(`eb69aa8fa`)과 똑같습니다.
- 이 `RectMask2D`는 민형님 `6b95aa2de`(11-27 01:45, "천명이랑 재령이형이 부탁한거 수정완료")에서 더해졌고 CronicleDevelop 병합으로 들어왔습니다.
- 증상: 그 뒤 전투 덱 카드 초상(에블린·와이엇·레이븐 등)의 모자·머리가 잘려 나왔습니다. 카드 창은 `Mask` 245×210, 초상(`CharactorPortrait`)은 300×300이고, 카드 그림(`Sprites/AlphaIcon/Card/*.png`)은 캐릭터가 위 끝까지 차 있습니다. 창 크기·그림 구도는 11-10부터 같습니다.
- 원인(Unity 확인, 2026-11-27 호진 — 지우기 전 끈 상태에서 봄): `RectMask2D`를 끄니 전투 덱 카드 초상이 예전처럼 잘리지 않습니다. 기존 스텐실 `Mask`는 전투 덱(Screen Space Overlay 캔버스)에서도 초상을 자르지 않고 있었고, 스텐실을 쓰지 않는 `RectMask2D`가 더해져 창대로 잘리기 시작했습니다. 스텐실 `Mask`가 먹지 않는 이유는 프로젝트 `PC_Renderer`의 스텐실 덮어쓰기(`overrideStencilState: 1`)로 추정합니다(미확인).
- 뺀 뒤 영향: 원래 `RectMask2D`로 막으려던 화면(천명님·재령님 요청)이 있다면 그곳에서 초상이 다시 창 밖으로 넘칠 수 있습니다. 어떤 요청이었는지 알려 주시면 카드 잘림과 함께 볼 방법을 정하겠습니다.
- 참고: 그 전에 시도한 "잘릴 때만 초상을 자동으로 줄이기"(`UnitCardView.FitPortrait`)는 호진 지시로 되돌려 `UnitCardView.cs`는 HEAD와 같습니다.

## 3. 2장 전투 씬의 카드 정보창 캔버스를 켬 (재령님·민형님 2장 씬, 현강님 11-26 수정분)

- 증상: 2장 전투(`Combat_Chapter2.unity`)에서만 덱 카드의 정보(i) 버튼을 눌러도 카드 정보창이 보이지 않았습니다. 1장(튜토리얼 포함)은 정상입니다. 오류 로그는 없었습니다.
- 원인(호진 재현 + 임시 진단 로그로 확인): 'i' 클릭 → `CombatCardInfoUI.Toggle` → `OpenChildUI`까지는 정상인데, 정보창의 부모 오브젝트 `InfoPanelCanvas`가 2장 씬에서 꺼져 있어(`m_IsActive: 0`) 열려도 보이지 않았습니다. 다시 누르면 "이미 열림"으로 보고 닫았습니다.
- 이력: 1장 씬의 `InfoPanelCanvas`는 11-22 병합 과정에서 꺼졌다가 현강님 `eb69aa8fa`(11-26)로 다시 켜졌습니다. 2장 씬은 그 사이 11-24(민형님 병합 `d71763e95`)에 꺼진 1장 씬을 바탕으로 만들어져, 현강님 수정이 2장 씬에는 들어가지 않았습니다.
- 바꾼 것: `Assets/Scenes/Combat_Chapter2.unity`의 `InfoPanelCanvas` GameObject(`&1259287110`) `m_IsActive` 0 → 1, 한 줄. 진단 로그는 모두 지웠습니다. **Unity 확인: 2장에서도 카드 정보창이 나옴(2026-11-27 호진).**
- 확인 부탁: 2장 씬을 고칠 때 이 오브젝트가 다시 꺼지지 않게 해 주세요. 1장 씬을 복사해 새 전투 씬을 만들 때도 같습니다.
