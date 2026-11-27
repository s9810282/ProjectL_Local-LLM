# 묘지기(Gravedigger) 랙돌 같은 이름 본 · FBX 테이크 — 민형님 공유 (2026-11-22, 미전달)

용근 전투 View 작업 중 민형님 파일과 닿은 두 가지입니다. 원본 기록은 [쓸기 방향 공격 설계 §9.8](../specs/2026-11-21-combat-dead-hand-sweep-side-attack-design.md)입니다.

## 1. 랙돌이 같은 이름 본에서 멈추던 것 (민형님 `CombatUnitRagdoll.cs`, 고침)

- **증상:** 레베카(`UnitVisual_SoulEater`, 묘지기 모델)가 죽는 순간 `ArgumentException: An item with the same key has already been added. Key: DEF-hand.L`(`FindNamedBones`)로 F1 정지.
- **원인:** 묘지기 FBX에 `DEF-hand.L`이 둘입니다 — 몸 손목(`…/DEF-forearm.L.001/DEF-hand.L`)과 손 무기 리그(`…/Hand_IK_Rig/CTRL-root/…/CTRL-hand.L/DEF-hand.L`). 캐릭터 FBX 13개 중 이름이 겹치는 것은 이 모델 하나입니다(FBX 직접 확인).
- **고친 것(2026-11-22, 컴파일 미확인):**
  - `FindNamedBones`가 이름마다 목록으로 모읍니다.
  - `GetBone(bones, role, under)`: 이름이 하나면 그 본(**다른 모델은 옛 동작 그대로**). 여럿이면 부위 본 아래(`IsChildOf`)의 것만 보고, 하나로 좁혀지지 않으면 이유를 적은 예외.
  - `ResolveParts`는 끝 본을 그 부위 본 아래에서 찾습니다(`forearm.L` → 몸 쪽 `hand.L`).
  - 붙임 본(`BindRigifyAttachments`)은 `FindAttachment` — 같은 이름이 여럿이면 예외(지금 데이터에는 없음).
- **확인 부탁:** 앞으로 무기 리그를 몸 뼈 아래에 붙이는 모델은 무기 뼈 이름을 몸과 다르게 짓거나, 이 규칙(끝 본 = 부위 본 아래)으로 충분한지 봐 주세요.

## 2. `30fb098ec`("아웃라인 오류 수정")의 `Gravedigger.fbx` 테이크가 줄었습니다 (질문, FBX는 고치지 않음)

- 이전 `0b71bf3d8`: `Gravedigger_Attack`·`_Recovery`·`_Idle`·`_Hit`·`_Attack_Hand_Left`·`_Attack_Hand_Right`·`_Idle_Hand_Hidden` (7개)
- 지금 `30fb098ec`: `Gravedigger_Recovery`·`_Attack_Hand_Left`·`_Attack_Hand_Right` (3개)
- 게임 실행에는 영향이 없습니다. 클립 묶음·컨트롤러는 모두 `.anim` 사본을 가리키고, FBX를 직접 쓰는 것은 프리팹(모델)뿐입니다.
- 다만 다시 복사할 원본이 없어, 용근 정리 메뉴(`Tool/Editor/GravediggerHandClipSetup.cs`)는 테이크가 없으면 지금 `.anim`을 그대로 정리합니다.
- **질문:** 테이크 넷이 빠진 것이 의도인지(다음 내보내기에서 돌아오는지) 알려 주세요.
- 참고: 새 `Gravedigger_Recovery` 테이크는 손 리그를 기본 자세·크기 1로 구워 두어, 그대로 쓰면 공격 뒤 큰 손이 보입니다. 정리 메뉴가 그 손 곡선을 지웁니다.

## 3. 새 FBX의 기본 자세가 "손 보임"이 됐습니다 (민형님 프리팹에 덮어쓰기 셋 더함)

- `30fb098ec` FBX는 Recovery 테이크가 맨 앞이라, Unity가 그 첫 프레임 자세를 모델 기본 자세로 가져옵니다. Recovery 테이크는 손 리그를 크기 1로 구워 두어, 가져온 모델의 `Hand_IK_Rig/CTRL-root` 기본 크기가 1(큰 손 보임)이 됐습니다(Library 산출물에서 직접 읽음). 옛 FBX(첫 테이크 Attack)는 기본이 숨김이었습니다.
- 그 결과 손 곡선이 없는 클립·자세 되돌리기에서 큰 손(과 그림자)이 보였습니다.
- **용근이 한 것:** `Gravedigger.prefab`에 CTRL-root `m_LocalScale` x·y·z = 0 덮어쓰기 셋을 더했습니다(대상 파일 ID `-8611586476166341923`). FBX를 다시 내보내도 이 덮어쓰기는 남습니다.
- **부탁:** 다음 내보내기에서 손을 숨긴 자세가 기본이 되게(예: 첫 테이크를 손 숨김 테이크로, 또는 CTRL-root 기본 크기 0) 해 주시면 이 덮어쓰기는 지워도 됩니다.
