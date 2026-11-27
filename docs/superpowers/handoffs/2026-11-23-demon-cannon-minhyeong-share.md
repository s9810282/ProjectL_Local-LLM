# 악마 대포(Demon_Quadruped) 전투 연결 — 민형님 공유 (2026-11-23, 미전달)

민형님 `7d8952358`("악마 대포 추가")의 `Resources/Characters/New/Enemy/Demon_Quadruped/Demon_Quadruped_IdleAligned.fbx`를 전투 적 유닛으로 연결했습니다. 민형님 파일(FBX·FBX meta·MagemaCannon 이펙트)은 바꾸지 않았고, MagemaCannon 이펙트를 투사체로 쓰려고 Variant를 하나 만들었습니다. 컴파일·Unity 재생 확인 전입니다.

## 1. 클립(`.anim` 사본, 다른 악마 적과 같은 꼴)

FBX 테이크 셋을 `Prefabs/Characters/New/Enemy/DemonCannon/Animation/`에 `.anim`으로 꺼내 씁니다. Idle 컨트롤러와 클립 묶음(`CombatUnitAnimation_DemonCannon`)이 모두 이 `.anim`을 가리키므로 **이벤트 시각을 고칠 곳은 `.anim`**입니다. FBX meta는 원본 그대로입니다(한때 클립 설정을 넣었다가 `.anim`으로 꺼낸 뒤 되돌림).

| 클립 | 길이(30fps) | 반복 | 이벤트 |
|---|---|---|---|
| `Demon_Quadruped_Idle_BonesOnly.anim` | 8초 | 켬 | 없음 |
| `Demon_Quadruped_CannonFire_CartoonImpact.anim` | 3.33초 | 끔 | ClipStart 0 · ClipEvent 1.433초 · ClipEnd 3.333초 |
| `Demon_Quadruped_Hit_Smash.anim` | 1.7초 | 끔 | ClipStart 0 · ClipEvent 0.85초 · ClipEnd 1.7초 |

- 공격 ClipEvent = 포탄이 나가는 순간입니다. 곡선을 읽어 보니 0.87~1.27초에 떨고, 1.43 → 1.53초에 `Back_Cannons`·`Spine`이 크게 튀고(반동), 1.70초에 반동 정점이라 반동 직전에 두었습니다.
- `.anim`은 사본이라 FBX를 다시 내보내도 저절로 바뀌지 않습니다. 동작이 바뀌면 다시 꺼내야 합니다.

## 2. 투사체 Variant `Prefabs/Combat/MagmaCannonBall.prefab`

원본 `Script/Render/Effect/AttackEffect/MagemaCannon/MagemaCannon.prefab`은 그대로 두고 Variant에서 위치 두 곳만 0으로 덮었습니다.

- 루트 `MagemaCannon` 위치 z 4.91 → 0(투사체 풀이 어차피 위치를 정함, 미리보기용).
- 자식 `Fire` 위치 (9.70, −2.10, −2.52) → (0, 0, 0). 그대로면 몸(루트 메시 입자)이 날아갈 때 꼬리 불·연기가 옆으로 약 10m 떨어진 곳에서 따로 나옵니다. 원래 의도한 위치였다면 알려 주세요.
- 이 Variant를 곡사 투사체 부품 `CombatProjectile_MagmaCannon`이 씁니다(Render 이펙트 표의 `MagmaCannon = 29` 항목은 그대로).

## 3. 프리팹 `Prefabs/Characters/New/Enemy/DemonCannon/DemonCannon.prefab`

FBX 중첩 프리팹(다른 악마 적과 같은 꼴): 모든 오브젝트 레이어 Entity, 루트에 몸 상자(1 × 0.82 × 1, 가운데 y 0.41)·Animator(Idle 전용 `DemonCannon.controller`)·`CombatAnimationEvents`, 발사 지점 `EffectPoint` = `Back_Cannons_end` 뼈 자식(대포 반동을 따라감).

- 루트 배율은 1.5입니다(사용자 조정, 모델 높이 약 0.82 × 1.5 ≈ 1.2). `EffectPoint`의 뼈 기준 위치도 사용자가 (0, −0.0033, 0.004)로 옮겼습니다.
- 머티리얼은 FBX 기본 그대로입니다. BaseShader 폴더에 `Demontoad1_basecolor` 대응 머티리얼이 없어 "New 캐릭터 접지·BaseShader 머티리얼 적용" 메뉴를 돌리면 이 프리팹에서 멈출 수 있습니다(다른 악마 적 텍스처도 대응 머티리얼이 없음).
- FBX 안에 쓰이지 않는 두 번째 뼈대 `아마츄어`(뼈대.001~015)가 남아 있습니다(메시는 `Demon_Quadruped_Rig`만 씀). 지우지 않았습니다.
