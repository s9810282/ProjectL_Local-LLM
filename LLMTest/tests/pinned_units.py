"""시뮬레이터 규칙·상황 시험이 쓰는 유닛 값 고정 표(2026-11-27).

규칙·상황 시험은 실제 게임 에셋에서 유닛을 읽고, 그 값으로 계산한 숫자를 기대값·주석에 적어 두었다.
게임 갱신으로 유닛 수치가 바뀌면 규칙이 그대로여도 시험이 깨지므로, 시험을 쓸 때의 판(Project_L develop
424242ab8)과 달라진 유닛만 그때 값으로 되돌려 준다(사용자 2026-11-27 "시험 값 고정").
에셋을 직접 확인하는 시험(test_sim_assets 등)은 이 표를 쓰지 않고 지금 에셋 값을 본다.

이 파일은 손으로 고치지 않는다. 424242ab8 판 DB와 지금 DB를 GameAssets로 읽어 다른 필드만 옮겨 적었다
(생성 방법은 LLMTest/docs/2026-10-29-llm-enemy-ai-handoff.md §5 2026-11-27). 지금 값은 각 줄 주석.
"""

from __future__ import annotations

import dataclasses

from sim.assets import Category, ChoiceAngle, ChoiceMode, Shape, Splash, Targeting, Trait, UnitDef  # noqa: E402

# 유닛 이름 → 424242ab8 판 값(지금과 다른 필드만)
PINNED: dict[str, dict] = {
    "Unit_Akimbo": {
        "defense": 5,  # 지금 10
    },
    "Unit_Ballista": {
        "defense": 2,  # 지금 5
        "attack": 13,  # 지금 15
    },
    "Unit_CactusCannon": {
        "defense": 2,  # 지금 5
        "traits": (Trait('ThornField', {'thornDamage': 5, 'lifetimeUnitTurns': 5, 'defenseReductionPercent': 0, 'tickPhase': 0}), ),  # 지금 ('ThornBomb',)
    },
    "Unit_Cowboy": {
        "max_hp": 25,  # 지금 17
        "defense": 3,  # 지금 7
        "attack": 10,  # 지금 13
    },
    "Unit_Demon": {
        "defense": 3,  # 지금 5
        "attack": 8,  # 지금 7
    },
    "Unit_Demon_AnkleBreaker": {
        "defense": 3,  # 지금 5
        "attack": 8,  # 지금 7
    },
    "Unit_Demon_SoloAction": {
        "attack": 10,  # 지금 7
    },
    "Unit_DynamiteHammer": {
        "max_hp": 20,  # 지금 17
        "defense": 5,  # 지금 7
        "attack": 10,  # 지금 13
        "targeting": Targeting('TargetingMethod_UndeadHeavyAngle', Shape.EIGHT_DIRECTION_LINE, ChoiceMode.SINGLE, Splash.NONE, 0, ChoiceAngle.FRONT),  # 지금 TargetingMethod_DynamiteHammer
    },
    "Unit_Gravekeeper": {
        "max_hp": 24,  # 지금 17
        "defense": 2,  # 지금 7
        "targeting": Targeting('TargetingMethod_2', Shape.FAN, ChoiceMode.DIRECTION, Splash.NONE, 0, ChoiceAngle.UNRESTRICTED),  # 지금 TargetingMethod_UndeadHeavyAngle
    },
    "Unit_ShotGun": {
        "max_hp": 35,  # 지금 25
        "defense": 6,  # 지금 20
        "traits": (Trait('HuntersMark', {'bonusDamagePercent': 30, 'durationAffectedSideTurnEnds': 1}), ),  # 지금 ('HuntersMark', 'SteadfastWill')
    },
    "Unit_Sniper": {
        "max_hp": 10,  # 지금 20
        "defense": 5,  # 지금 2
        "attack": 5,  # 지금 15
        "targeting": Targeting('TargetingMethod_1', Shape.RADIAL_SQUARE, ChoiceMode.SINGLE, Splash.NONE, 0, ChoiceAngle.UNRESTRICTED),  # 지금 TargetingMethod_SniperCross
        "traits": (),  # 지금 ('PiercingFalloff',)
    },
    "Unit_Stage1Boss": {
        "attack_range": 4,  # 지금 7
        "footprint": (1, 1, ),  # 지금 (3, 3)
        "traits": (Trait('Roar', {'hitThreshold': 5, 'countPerHit': 1, 'countPerOwnSideTurnEnd': 0, 'countPerOpposingSideTurnEnd': 1}), Trait('Knockback', {'distanceCells': 3}), ),  # 지금 ('SoundWave', 'Knockback')
    },
    "Unit_UndeadCannon": {
        "max_hp": 12,  # 지금 15
        "defense": 1,  # 지금 5
        "attack": 15,  # 지금 13
    },
    "Unit_UndeadCannon_ArmorBreaker": {
        "max_hp": 12,  # 지금 15
        "defense": 1,  # 지금 5
        "attack": 15,  # 지금 13
    },
    "Unit_UndeadCannon_SoloAction": {
        "max_hp": 12,  # 지금 15
        "defense": 1,  # 지금 5
        "attack": 15,  # 지금 13
    },
    "Unit_UndeadCannon_StationaryFire": {
        "max_hp": 12,  # 지금 15
        "defense": 1,  # 지금 5
        "attack": 15,  # 지금 13
    },
    "Unit_UndeadHeavy": {
        "max_hp": 35,  # 지금 25
        "defense": 6,  # 지금 20
        "attack": 6,  # 지금 7
    },
    "Unit_UndeadRider_Disarm": {
        "category": Category.CANNON,  # 지금 RIDER
        "max_hp": 12,  # 지금 17
        "defense": 1,  # 지금 7
        "attack": 15,  # 지금 12
        "attack_range": 3,  # 지금 1
        "move": 2,  # 지금 4
        "targeting": Targeting('TargetingMethod_UndeadCannonCart', Shape.RADIAL_SQUARE, ChoiceMode.SINGLE, Splash.RADIAL, 50, ChoiceAngle.UNRESTRICTED),  # 지금 TargetingMethod_1
    },
}

_cache: dict[str, UnitDef] = {}


def pin(defn: UnitDef) -> UnitDef:
    """표에 있는 유닛이면 시험을 쓸 때의 값으로, 없으면 그대로 돌려준다. 같은 유닛은 같은 객체."""
    if defn.name not in PINNED:
        return defn
    if defn.name not in _cache:
        _cache[defn.name] = dataclasses.replace(defn, **PINNED[defn.name])
    return _cache[defn.name]
