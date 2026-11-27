# 검은 불꽃

`WhiteFlame`(민형님 하얀 불꽃)을 그대로 복사한 이펙트입니다(2026-11-20, 전투 View 작업자). 파티클 구성·메시·셰이더(`WavyFlame`)·반복 설정·루트 값은 원본과 같고, 머티리얼 셋(`BlackFlame_Flame`·`BlackFlame_Inner`·`BlackFlame_Ember`)의 색만 바꿨습니다.

가운데는 거의 검정, 가장자리(바깥 색)는 보라로 남겨 어두운 바닥에서도 윤곽이 보이게 했습니다. 불꽃 몸 머티리얼 둘(Flame·Inner)은 `_Additive` 0(빛을 더하지 않고 어둡게 덮음), 불씨(Ember)는 원본 값 0.12로 옅게 빛납니다.

색 값은 첫 초안입니다. 화면에서 보고 머티리얼에서 바로 고칩니다. Render DB(`EffectType`·이펙트 표)에는 아직 등록하지 않았습니다.
