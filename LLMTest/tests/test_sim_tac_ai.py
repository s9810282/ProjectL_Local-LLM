"""새로 짠 룰 기반 적 AI(sim/tac_ai.py)의 시험. 계획 docs/2026-12-06-rule-ai-rebuild-plan.md TP-17.

유닛은 에셋에서 읽지 않고 이 파일에서 만든다(게임 수치가 바뀌어도 손 계산이 그대로다).
피해 식(엔진): (공격력 × 상성 + 5) // 10 → × (100 − 방어) // 100. 상성은 포병 → 기병 0.9.
  P_MAIN(공 10) → E_MAIN(방 5) 9 · E_RIDER(방 7) 9 · E_CANNON(방 5) 9
  P_CANNON(공 15) → E_RIDER 지정 13, 번짐 70% 8
  E_MAIN(공 7) → P_MAIN(방 10) 6 · P_RIDER(방 7) 6
  E_CANNON(공 13) → P_MAIN 지정 11, 번짐 50% 5
유닛 값: 깎는 값 = 500 × min(피해, 체력) // 최대 체력 (+ 쓰러지면 500).
"""

from __future__ import annotations

import json
from pathlib import Path
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from sim.assets import (Category, ChoiceAngle, ChoiceMode, EnemyPlacement, GameAssets, Objective, Owner,  # noqa: E402
                        PlayerLoadout, Shape, Splash, StageDef, Targeting, TerrainDef, TerrainKind, TerrainPlacement,
                        UnitDef, WallDelivery, WallPropagation)
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.rules import Attack, EndTurn, Move, apply, start_battle  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.state import ActionUse, new_battle  # noqa: E402
from sim import tac_ai  # noqa: E402
from sim.tac_ai import TacPolicy, _Context, class_reach, estimate, tac_from_name, value_loss  # noqa: E402
from sim.targeting import Side  # noqa: E402

# 손 계산은 계획 TP-16의 초기값으로 했다. 조정(RB-c)으로 정책의 값이 바뀌어도 시험이 그대로이도록 그 값을 고정한다.
PINNED = {
    "BASE_ROW": {"loss": 100, "next_turn": 50, "together": 100, "step": 100, "main_target": 150, "hq_threat": 130,
                 "will": 0},          # 공격 의지는 0으로 고정한다(계획 TP-24의 5). 따로 보는 시험만 a 토큰을 쓴다
    "TARGET_BIAS": {Category.CANNON: 180, Category.RIDER: 125, Category.HEAVY: 70, Category.MAIN: 70},
    "KILL_CHANCE": 50, "KILL_CHANCE_LOW": 5, "TOGETHER_CHANCE": 50, "UNMOVED_WEIGHT": 50,
}
_SAVED: dict = {}


def setUpModule():
    for name, value in PINNED.items():
        _SAVED[name] = getattr(tac_ai, name)
        setattr(tac_ai, name, dict(value) if isinstance(value, dict) else value)


def tearDownModule():
    for name, value in _SAVED.items():
        setattr(tac_ai, name, value)


_KEY = [1000]


def make_unit(name, category, hp, defense, attack, reach, move, *, shape=Shape.RADIAL_SQUARE,
              choice=ChoiceMode.SINGLE, splash=0, owner=Owner.ENEMY_ONLY, angle=ChoiceAngle.UNRESTRICTED):
    _KEY[0] += 1
    cannon = category is Category.CANNON
    targeting = Targeting(name + "_T", shape, choice, Splash.RADIAL if splash else Splash.NONE, splash, angle)
    return UnitDef(name=name, key=_KEY[0], owner=owner, category=category, max_hp=hp, defense=defense, attack=attack,
                   attack_range=reach, move=move, targeting=targeting,
                   wall_delivery=WallDelivery.IGNORE_WALLS if cannon else WallDelivery.REQUIRE_CLEAR,
                   wall_propagation=WallPropagation.FROM_IMPACT, can_move=True, can_attack=True,
                   forced_move_immune=False, footprint=(1, 1), traits=())


P_MAIN = make_unit("P_Main", Category.MAIN, 30, 10, 10, 2, 3, owner=Owner.PLAYER_ONLY)
P_RIDER = make_unit("P_Rider", Category.RIDER, 17, 7, 13, 1, 4, owner=Owner.PLAYER_ONLY)
P_FAN = make_unit("P_Fan", Category.HEAVY, 25, 20, 7, 2, 3, shape=Shape.FAN, choice=ChoiceMode.DIRECTION,
                  owner=Owner.PLAYER_ONLY)
P_CANNON = make_unit("P_Cannon", Category.CANNON, 15, 5, 15, 4, 2, splash=70, owner=Owner.PLAYER_ONLY)
E_MAIN = make_unit("E_Main", Category.MAIN, 20, 5, 7, 1, 3)
E_RIDER = make_unit("E_Rider", Category.RIDER, 17, 7, 12, 1, 4)
E_HEAVY = make_unit("E_Heavy", Category.HEAVY, 25, 20, 7, 1, 3)
E_CANNON = make_unit("E_Cannon", Category.CANNON, 15, 5, 13, 3, 2, splash=50)
E_FRONT = make_unit("E_Front", Category.HEAVY, 25, 20, 7, 1, 3, angle=ChoiceAngle.FRONT)   # 앞쪽 세 칸만 친다
TERRAIN = {kind: TerrainDef(kind.name, kind, 2 if kind is TerrainKind.WEAK_GROUND else 0) for kind in TerrainKind}


def battle(players, enemies, *, size=(9, 9), terrain=()):
    """작은 가상 판의 적 턴. players/enemies = [(유닛 정의, 칸)], players[0]이 메인. terrain = [(종류, 칸)]."""
    width, height = size
    stage = StageDef(name="T", width=width, height=height, objective=Objective.HEADQUARTERS, enemy_level=1, seed=1,
                     enemies=tuple(EnemyPlacement(defn, cell, 0, False) for defn, cell in enemies),
                     headquarters=None, headquarters_anchor=None,
                     deployment_cells=frozenset((x, y) for x in range(width) for y in range(height)),
                     terrain=tuple(TerrainPlacement(TERRAIN[kind], cell, i + 1, (1, 2))
                                   for i, (kind, cell) in enumerate(terrain)),
                     reinforcement=None, rail_cells=(), gimmicks=frozenset(), corner_cut_ticks=128)
    loadout = PlayerLoadout("T", players[0][0], tuple(defn for defn, _ in players[1:]), len(players))
    state = start_battle(new_battle(stage, loadout, {index: cell for index, (_, cell) in enumerate(players)}))
    return apply(state, EndTurn())


def at(state, cell):
    unit = state.unit_at(cell)
    assert unit is not None, cell
    return unit


def scored(state, unit, name="tac"):
    policy = tac_from_name(name)
    context = _Context(policy, state, unit, class_reach(state, Side.PLAYER))
    return policy, policy.options(context)


def option(options, cell, *, attack=False, aim=None):
    for found in options:
        if found.cell == cell and (found.attack is not None) == attack and (aim is None or found.attack.aim == aim):
            return found
    raise AssertionError(f"후보가 없습니다: {cell} attack={attack} aim={aim}")


class UnitValueTests(unittest.TestCase):
    def test_value_is_health_share_plus_alive_share(self):
        self.assertEqual(value_loss(17, 17, 13), 382)            # 500 × 13 // 17
        self.assertEqual(value_loss(17, 17, 17), 1000)           # 다 깎으면 체력 몫 500 + 살아 있음 몫 500
        self.assertEqual(value_loss(2, 20, 5), 550)              # 체력 10% 남은 유닛을 잡음: 50 + 500
        self.assertEqual(value_loss(20, 20, 0), 0)

    def test_any_kill_is_worth_more_than_any_non_kill(self):
        self.assertGreater(value_loss(1, 20, 9), value_loss(20, 20, 19))     # 525 > 475


class ReachTests(unittest.TestCase):
    def reach_of(self, state, cell):
        unit = at(state, cell)
        return next(r for r in class_reach(state, Side.PLAYER) if r.unit.uid == unit.uid)

    def test_reach_is_move_plus_range(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 8))])
        reach = self.reach_of(state, (4, 0))
        self.assertEqual(reach.cells.get((4, 5)), 100)           # 3걸음 가서 (4,3), 사거리 2
        self.assertEqual(reach.cells.get((6, 5)), 100)           # 대각도 사거리 안
        self.assertNotIn((4, 6), reach.cells)
        self.assertFalse(reach.cannon)

    def test_walls_hide_cells_except_from_cannons(self):
        wall_row = [(TerrainKind.WALL, (x, 2)) for x in range(9)]
        state = battle([(P_MAIN, (4, 0)), (P_CANNON, (6, 0))], [(E_MAIN, (4, 8))], terrain=wall_row)
        self.assertNotIn((4, 3), self.reach_of(state, (4, 0)).cells)        # 벽 너머는 안 닿는다
        cannon = self.reach_of(state, (6, 0))
        self.assertEqual(cannon.cells.get((6, 5)), 100)                     # 포병은 벽을 넘겨 쏜다((6,1)에서 거리 4)
        self.assertTrue(cannon.cannon)

    def test_cannon_cannot_hit_adjacent_but_splash_reaches(self):
        state = battle([(P_MAIN, (0, 0)), (P_CANNON, (4, 4))], [(E_MAIN, (8, 8))])
        at(state, (4, 4)).statuses["bind"] = 5                              # 움직이지 못하게
        reach = self.reach_of(state, (4, 4))
        self.assertEqual(reach.cells.get((4, 6)), 100)
        self.assertNotIn((4, 5), reach.direct)                              # 바로 옆은 못 쏜다
        self.assertEqual(reach.cells.get((4, 5)), 70)                       # 옆 칸은 번짐으로만
        self.assertNotIn((4, 4), reach.cells)
        self.assertEqual(reach.cells.get((4, 8)), 100)
        self.assertEqual(reach.cells.get((4, 0)), 100)
        self.assertEqual(reach.cells.get((8, 8)), 100)                      # 가로·세로·대각 거리 4

    def test_attack_shape_is_not_read(self):
        state = battle([(P_MAIN, (0, 0)), (P_FAN, (4, 4))], [(E_MAIN, (8, 8))])
        at(state, (4, 4)).statuses["bind"] = 5
        reach = self.reach_of(state, (4, 4))
        self.assertEqual(reach.cells.get((6, 6)), 100)           # 부채꼴은 (6,6)을 덮지 못하지만 사거리 2 안이다
        self.assertEqual(len(reach.direct), 24)                  # 둘레 5×5에서 제자리 빼고

    def test_disarmed_units_are_left_out(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 8))])
        at(state, (4, 0)).statuses["disarm"] = 1
        self.assertEqual(class_reach(state, Side.PLAYER), [])


class LossTests(unittest.TestCase):
    def test_no_loss_out_of_reach_and_loss_in_reach(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 8))])
        _, options = scored(state, at(state, (4, 8)))
        hold = option(options, (4, 8))
        self.assertEqual(hold.terms["loss"], 0)
        self.assertEqual(hold.facts["reach"], 0)
        # (4,5): 닿는 상대 하나, 피해 9. 잃는 값 225, 몫 1, 깎일 몫 450‰ → 표적 보정 70% → 315‰
        # 잃는 것 = 500 × 315 // 1000 + 500 × 5% = 157 + 25 = 182
        near = option(options, (4, 5))
        self.assertEqual(near.facts, {"hits": [], "reach": 1, "lost": 315, "lethal": False, "shared": 0,
                                      "strikeNext": False})
        self.assertEqual(near.terms["loss"], -182)
        self.assertEqual(option(options, (4, 6)).terms["loss"], 0)

    def test_share_splits_the_single_attack_between_our_units(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 8)), (E_MAIN, (2, 5))])
        _, options = scored(state, at(state, (4, 8)))
        # 그 상대는 (2,5)의 우리 유닛도 칠 수 있다(값 225). 몫 1/2 → 깎일 몫 225‰ → 70% → 157‰ → 78 + 25 = 103
        self.assertEqual(option(options, (4, 5)).terms["loss"], -103)

    def test_kill_chance_when_the_damage_sum_reaches_the_health(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 8))])
        unit = at(state, (4, 8))
        unit.hp = 5
        _, options = scored(state, unit)
        # 피해 9 ≥ 체력 5. 잃는 값 125 + 500, 깎일 몫 250‰ → 70% → 175‰. 잡힐 확률 50% → 87 + 250 = 337
        near = option(options, (4, 5))
        self.assertTrue(near.facts["lethal"])
        self.assertEqual(near.terms["loss"], -337)

    def test_cannon_row_and_target_bias(self):
        state = battle([(P_MAIN, (4, 0))], [(E_CANNON, (4, 7))])
        _, options = scored(state, at(state, (4, 7)))
        # 피해 9, 체력 15: 깎일 몫 600‰ → 표적 보정 180% → 상한 1,000‰. 잃는 것 500 + 25 = 525 → 포병 줄 120% → 630
        near = option(options, (4, 5))
        self.assertEqual(near.facts["lost"], 1000)
        self.assertEqual(near.terms["loss"], -630)
        _, plain = scored(state, at(state, (4, 7)), "tac:k0")
        self.assertEqual(option(plain, (4, 5)).terms["loss"], -525)        # 병종 줄을 끄면 기준 줄

    def test_persona_rows_scale_loss_and_advance(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 8))])
        unit = at(state, (4, 8))
        self.assertEqual(option(scored(state, unit, "tac:reckless")[1], (4, 5)).terms["loss"], -91)     # 182 × 50%
        self.assertEqual(option(scored(state, unit, "tac:cautious")[1], (4, 5)).terms["loss"], -273)    # 182 × 150%
        self.assertEqual(option(scored(state, unit, "tac:reckless")[1], (4, 5)).terms["advance"], 450)  # 150 × 3
        self.assertEqual(option(scored(state, unit, "tac:cautious")[1], (4, 5)).terms["advance"], 210)  # 70 × 3


class TogetherTests(unittest.TestCase):
    def board(self, settled=True):
        state = battle([(P_MAIN, (0, 0)), (P_CANNON, (4, 0))], [(E_RIDER, (4, 4)), (E_RIDER, (6, 5))])
        at(state, (4, 0)).statuses["bind"] = 5                   # 포병은 (4,0)에서만 쏜다: 거리 2~4가 조준 칸
        if settled:
            at(state, (4, 4)).use = ActionUse.ATTACKED           # 이미 자리가 정해진 우리 기병
        return state, at(state, (6, 5))

    def test_standing_next_to_an_ally_adds_the_splash(self):
        state, unit = self.board()
        _, options = scored(state, unit)
        # (5,4): 옆의 기병과 한 포격에 덮인다. 가장 큰 한 방 382 + 235 = 617, 따로면 382. 더 맞는 양 235
        # × 함께 맞을 확률 50% = 117 → 기병 줄 150% → 175
        beside = option(options, (5, 4))
        self.assertEqual(beside.terms["together"], -175)
        self.assertEqual(beside.facts["shared"], 1)
        # (6,4): 사이 칸을 조준하면 둘 다 번짐으로 맞는다. 235 + 235 = 470 − 382 = 88 → 44 → 66
        self.assertEqual(option(options, (6, 4)).terms["together"], -66)
        # (7,4): 세 칸 떨어지면 한 방에 함께 덮이지 않는다
        apart = option(options, (7, 4))
        self.assertEqual(apart.terms["together"], 0)
        self.assertEqual(apart.facts["shared"], 0)

    def test_unsettled_allies_count_half(self):
        state, unit = self.board(settled=False)
        _, options = scored(state, unit)
        # 옆 기병의 값이 절반(191, 번짐 117). 가장 큰 한 방 117 + 382 = 499, 따로면 382 → 117 → 58 → 87
        self.assertEqual(option(options, (5, 4)).terms["together"], -87)

    def test_switches(self):
        state, unit = self.board()
        self.assertEqual(option(scored(state, unit, "tac:c0")[1], (5, 4)).terms["together"], 0)
        self.assertEqual(option(scored(state, unit, "tac:k0")[1], (5, 4)).terms["together"], -117)   # 병종 줄 없이

    def test_only_cannons_count(self):
        state = battle([(P_MAIN, (0, 0)), (P_FAN, (4, 2))], [(E_RIDER, (4, 4)), (E_RIDER, (6, 5))])
        at(state, (4, 4)).use = ActionUse.ATTACKED
        _, options = scored(state, at(state, (6, 5)))
        self.assertTrue(all(found.terms["together"] == 0 for found in options))   # 부채꼴 유닛은 세지 않는다


class PositionTermTests(unittest.TestCase):
    def test_advance_counts_steps_beyond_one_move(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 8))])
        _, options = scored(state, at(state, (4, 8)))
        # 공격 칸 (4,1)까지 7걸음, 이동력 3 → 남은 걸음 4. (4,5)는 4걸음 → 남은 걸음 1. 줄어든 3걸음 × 100
        self.assertEqual(option(options, (4, 5)).terms["advance"], 300)
        self.assertEqual(option(options, (4, 6)).terms["advance"], 200)
        self.assertEqual(option(options, (4, 8)).terms["advance"], 0)
        self.assertEqual(option(options, (4, 5)).terms["next"], 0)          # 다음 턴에도 못 친다(4걸음)

    def test_next_turn_is_discounted_and_skips_what_this_attack_kills(self):
        state = battle([(P_MAIN, (8, 0)), (P_RIDER, (4, 3))], [(E_MAIN, (4, 4))])
        at(state, (4, 3)).hp = 5
        _, options = scored(state, at(state, (4, 4)))
        # 기병(체력 5)을 치면 피해 6으로 잡는다: 500 × 5 // 17 + 500 = 647
        strike = option(options, (4, 4), attack=True, aim=(4, 3))
        self.assertEqual(strike.terms["gain"], 647)
        self.assertEqual(strike.facts["hits"], [[at(state, (4, 3)).uid, 6, True]])
        self.assertEqual(strike.terms["next"], 0)                           # 잡은 대상은 다음 턴 값에서 뺀다
        self.assertEqual(option(options, (4, 4)).terms["next"], 323)        # 안 치고 서 있으면 647 × 50%

    def test_place_terms_for_cannon_and_heavy(self):
        state = battle([(P_MAIN, (4, 0))], [(E_CANNON, (4, 6)), (E_HEAVY, (4, 3))])
        _, cannon = scored(state, at(state, (4, 6)))
        self.assertEqual(option(cannon, (4, 6)).terms["place"], 200)        # 상대와 3칸 이상 + 전열(중장)보다 뒤
        _, heavy = scored(state, at(state, (4, 3)))
        self.assertEqual(option(heavy, (4, 3)).terms["place"], 100)         # 포병보다 상대에 가깝다
        self.assertEqual(option(scored(state, at(state, (4, 6)), "tac:p0")[1], (4, 6)).terms["place"], 0)
        self.assertEqual(option(scored(state, at(state, (4, 3)), "tac:k0")[1], (4, 3)).terms["place"], 0)

    def test_cannon_close_to_an_opponent_gets_no_distance_bonus(self):
        state = battle([(P_MAIN, (4, 0))], [(E_CANNON, (4, 4))])
        _, options = scored(state, at(state, (4, 4)))
        self.assertEqual(option(options, (4, 4)).terms["place"], 100)       # 거리 4
        self.assertEqual(option(options, (4, 2)).terms["place"], 0)         # 거리 2


class ConditionTests(unittest.TestCase):
    def test_shots_that_hit_an_ally_are_dropped(self):
        state = battle([(P_MAIN, (4, 3))], [(E_CANNON, (4, 6)), (E_MAIN, (4, 4))])
        cannon = at(state, (4, 6))
        policy, options = scored(state, cannon)
        from_origin = [o for o in options if o.cell == (4, 6) and o.attack is not None]
        self.assertTrue(from_origin)
        self.assertTrue(all(not o.allowed for o in from_origin))            # 제자리의 조준은 모두 옆의 제 편을 맞힌다
        clean = option(options, (4, 5), attack=True, aim=(4, 2))            # 한 칸 옮기면 상대만 번짐으로 맞힌다
        self.assertTrue(clean.allowed)
        self.assertEqual(clean.facts["hits"], [[at(state, (4, 3)).uid, 5, False]])
        chosen = policy._decide(state, cannon, class_reach(state, Side.PLAYER), None)
        self.assertTrue(chosen.allowed)

    def test_winning_shot_is_taken_even_if_it_hits_an_ally(self):
        state = battle([(P_MAIN, (4, 3))], [(E_CANNON, (4, 6)), (E_MAIN, (4, 4))])
        at(state, (4, 3)).hp = 5
        cannon = at(state, (4, 6))
        policy = tac_from_name("tac")
        chosen = policy._decide(state, cannon, class_reach(state, Side.PLAYER), None)
        self.assertTrue(chosen.win)
        self.assertTrue(policy.last_decision["win"])

    def test_clean_winning_shot_is_preferred(self):
        """계획 TP-26: 이기는 수가 여럿이면 제 편을 맞히지 않는 것을 먼저 고른다."""
        state = battle([(P_MAIN, (4, 3))], [(E_CANNON, (4, 6)), (E_MAIN, (4, 4))])
        at(state, (4, 3)).hp = 5                                              # 번짐 5로도 쓰러진다
        cannon = at(state, (4, 6))
        policy, options = scored(state, cannon)
        wins = [o for o in options if o.win]
        self.assertTrue(any(o.friendly for o in wins))                         # 제 편도 맞히는 이기는 수가 있고
        self.assertTrue(any(not o.friendly for o in wins))                     # 맞히지 않는 이기는 수도 있다
        best = min(wins, key=tac_ai.Option.order)
        self.assertTrue(best.friendly)                                         # 점수만 보면 제 편도 맞히는 한 방이 먼저다
        chosen = policy._decide(state, cannon, class_reach(state, Side.PLAYER), None)
        self.assertTrue(chosen.win)
        self.assertFalse(chosen.friendly)

    def test_winning_shot_that_hits_an_ally_is_taken_when_there_is_no_clean_one(self):
        state = battle([(P_MAIN, (4, 3))], [(E_CANNON, (4, 6)), (E_MAIN, (4, 4))])
        at(state, (4, 3)).hp = 11                                             # 지정 11이어야 쓰러진다: 번짐이 옆의 제 편에 닿는다
        cannon = at(state, (4, 6))
        policy, options = scored(state, cannon)
        wins = [o for o in options if o.win]
        self.assertTrue(wins)
        self.assertTrue(all(o.friendly for o in wins))
        chosen = policy._decide(state, cannon, class_reach(state, Side.PLAYER), None)
        self.assertTrue(chosen.win and chosen.friendly)

    def test_cannon_does_not_step_next_to_an_opponent(self):
        state = battle([(P_MAIN, (4, 3))], [(E_CANNON, (4, 6))])
        _, options = scored(state, at(state, (4, 6)))
        self.assertTrue(all(not o.allowed for o in options if o.cell == (4, 4)))
        self.assertTrue(option(options, (4, 5)).allowed)

    def test_staying_next_to_an_opponent_is_not_barred(self):
        state = battle([(P_MAIN, (4, 3))], [(E_CANNON, (4, 4))])
        _, options = scored(state, at(state, (4, 4)))
        self.assertTrue(option(options, (4, 4)).allowed)

    def test_collapsing_ground_is_not_a_candidate(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 8))], terrain=[(TerrainKind.WEAK_GROUND, (4, 7))])
        state.weak_entries[(4, 7)] = 1                                      # 다음 진입에 무너진다(문턱 2)
        _, options = scored(state, at(state, (4, 8)))
        self.assertFalse([o for o in options if o.cell == (4, 7)])
        self.assertTrue([o for o in options if o.cell == (3, 8)])


class OrderTests(unittest.TestCase):
    def test_class_order(self):
        state = battle([(P_MAIN, (4, 1))],
                       [(E_CANNON, (8, 8)), (E_RIDER, (2, 8)), (E_MAIN, (1, 8)), (E_HEAVY, (0, 8)), (E_CANNON, (4, 4)),
                        (E_MAIN, (1, 6))])
        policy = tac_from_name("tac")
        cells = [unit.cell for unit in policy._ordered(state)]
        # 지금 쏠 수 있는 포병 → 중장 → 메인 직군(상대에 가까운 것 먼저) → 기병 → 나머지 포병
        self.assertEqual(cells, [(4, 4), (0, 8), (1, 6), (1, 8), (2, 8), (8, 8)])


class ActTests(unittest.TestCase):
    def board(self):
        return battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 4))])

    def test_move_then_the_kept_attack(self):
        state = self.board()
        policy = tac_from_name("tac")
        uid = at(state, (4, 4)).uid
        first = policy.act(state)
        # 얻는 것 150(100 × 메인 배수 150%) + 다음 턴 75 − 잃는 것 182 = 43. 제자리는 75 − 182 = −107
        self.assertEqual(first, Move(uid, ((4, 4), (4, 3), (4, 2), (4, 1))))
        self.assertEqual(policy.last_decision["chosen"]["total"], 43)
        self.assertEqual(policy.last_decision["chosen"]["terms"],
                         {"gain": 150, "will": 0, "next": 75, "loss": -182, "together": 0, "advance": 0, "place": 0})
        state = apply(state, first)
        second = policy.act(state)
        self.assertEqual(second, Attack(uid, (4, 0)))
        self.assertEqual(policy.last_decision["how"], "continued")
        state = apply(state, second)
        self.assertIsInstance(policy.act(state), EndTurn)

    def test_kept_attack_is_rescored_when_it_cannot_be_made(self):
        state = self.board()
        policy = tac_from_name("tac")
        state = apply(state, policy.act(state))
        at(state, (4, 0)).cell = (8, 0)                                     # 대상이 사라졌다
        self.assertIsInstance(policy.act(state), EndTurn)

    def test_unit_that_can_only_stay_is_finished(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 8))])
        unit = at(state, (4, 8))
        unit.statuses["bind"] = 5
        policy = tac_from_name("tac")
        self.assertIsInstance(policy.act(state), EndTurn)
        self.assertEqual(policy.holds(), {unit.uid: "hold_best"})

    def test_same_board_gives_the_same_action(self):
        state = self.board()
        self.assertEqual(tac_from_name("tac").act(state), tac_from_name("tac").act(state))

    def test_decision_record(self):
        state = self.board()
        policy = tac_from_name("tac")
        with tempfile.TemporaryDirectory() as folder:
            policy.attach_run(Path(folder), "T", "rush")
            policy.begin_battle(7)
            policy.act(state)
            lines = (Path(folder) / "tac_decisions.jsonl").read_text(encoding="utf-8").splitlines()
        self.assertEqual(len(lines), 1)
        row = json.loads(lines[0])
        self.assertEqual((row["stage"], row["seed"], row["player"], row["enemy"]), ("T", 7, "rush", "enemy-tac"))
        self.assertEqual(row["chosen"]["cell"], [4, 1])
        self.assertEqual(set(row["distinct"]), {"50", "100", "200"})
        self.assertLessEqual(len(row["top"]), 6)
        self.assertEqual(policy.battle_summary()["decisions"], 1)

    def test_choose_seam_gets_the_allowed_options_and_the_rule_pick(self):
        seen = {}

        class Picker(TacPolicy):
            def choose(self, state, unit, options, rule):
                seen.update(options=options, rule=rule)
                return max(options, key=lambda o: o.order())            # 룰이 가장 아래로 본 후보

        state = self.board()
        policy = Picker()
        policy.act(state)
        self.assertIs(seen["rule"], min(seen["options"], key=lambda o: o.order()))
        self.assertTrue(all(o.allowed for o in seen["options"]))
        self.assertEqual(policy.last_decision["how"], "picked")


class WillAndTieTests(unittest.TestCase):
    """2026-12-07에 더한 것(계획 TP-24): 공격 의지 항과 동점 규칙."""

    def test_will_is_added_only_to_options_that_hit_an_opponent(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 4))])
        unit = at(state, (4, 4))
        _, plain = scored(state, unit)
        _, eager = scored(state, unit, "tac:a100")
        strike = option(eager, (4, 1), attack=True, aim=(4, 0))
        self.assertEqual(strike.terms["will"], 100)
        self.assertEqual(strike.total, option(plain, (4, 1), attack=True, aim=(4, 0)).total + 100)     # 43 + 100
        self.assertEqual(option(eager, (4, 1)).terms["will"], 0)                 # 같은 칸에서 치지 않으면 0
        self.assertEqual(option(eager, (4, 1)).total, option(plain, (4, 1)).total)

    def test_ties_go_to_the_cell_closer_to_an_attack_cell(self):
        state = battle([(P_MAIN, (4, 8))], [(E_MAIN, (4, 3))])
        at(state, (4, 8)).statuses["disarm"] = 1                                # 상대가 치지 못한다: 잃는 것 0
        unit = at(state, (4, 3))
        _, options = scored(state, unit)
        # 공격 칸 (4,7)까지 4걸음. 3걸음 안에 드는 칸은 모두 전진 100 + 다음 턴 75 = 175로 같다
        tied = [o for o in options if o.total == 175]
        self.assertGreater(len(tied), 3)
        self.assertEqual({o.cell for o in tied if o.steps == 1}, {(4, 6)})
        policy = tac_from_name("tac")
        self.assertEqual(policy.act(state), Move(unit.uid, ((4, 3), (4, 4), (4, 5), (4, 6))))

    def test_equal_steps_keep_the_unit_in_place(self):
        from sim.tac_ai import FAR, Option
        stay = Option(1, (4, 4), None, None, 50, steps=3)
        same = Option(1, (5, 4), ((4, 4), (5, 4)), None, 50, steps=3)
        closer = Option(1, (4, 5), ((4, 4), (4, 5)), None, 50, steps=2)
        self.assertIs(min([same, stay], key=Option.order), stay)              # 걸음이 같으면 이동이 없는 것
        self.assertIs(min([stay, same, closer], key=Option.order), closer)   # 더 가까운 칸이 있으면 그 칸
        nowhere = [Option(1, (5, 4), ((4, 4), (5, 4)), None, 50, steps=FAR), Option(1, (4, 4), None, None, 50, steps=FAR)]
        self.assertIsNone(min(nowhere, key=Option.order).path)               # 공격 칸이 없으면 제자리


class NoAttackCellTests(unittest.TestCase):
    """2026-12-07에 더한 것(계획 TP-25): 칠 수 있는 칸이 판에 없는 유닛은 가장 가까운 상대 유닛 쪽으로 간다.
    2026-12-08에 고친 것(계획 TP-32): 상대 옆이 아니라 상대와 두 칸 떨어진 기다리는 칸까지만 간다.
    상대 메인 (4,1)의 기다리는 칸은 (2,0)~(2,3), (3,3)~(6,3), (6,0)~(6,2)다."""

    WALLS = [(TerrainKind.WALL, (3, 2)), (TerrainKind.WALL, (4, 2)), (TerrainKind.WALL, (5, 2))]

    def pocket(self, enemy_cell):
        """상대 메인이 (4,1)에 서고 그 앞 세 칸이 벽이다. 앞쪽만 치는 적은 어디에 서도 칠 수 없다."""
        state = battle([(P_MAIN, (4, 1))], [(E_FRONT, enemy_cell)], terrain=self.WALLS)
        at(state, (4, 1)).statuses["disarm"] = 1                                # 상대가 치지 못한다: 잃는 것 0
        return state, at(state, enemy_cell)

    def test_unit_without_any_attack_cell_walks_toward_the_nearest_opponent(self):
        state, unit = self.pocket((4, 6))
        policy, options = scored(state, unit)
        context = _Context(policy, state, unit, class_reach(state, Side.PLAYER))
        self.assertFalse(any(context.steps.values()))                           # 공격 칸이 하나도 없다
        # 가장 가까운 기다리는 칸 (4,3)까지: (4,6)에서 3걸음, (4,3)은 그 칸이라 0
        self.assertEqual((context.nearest((4, 6)), context.nearest((4, 3))), (3, 0))
        self.assertEqual(option(options, (4, 3)).terms["advance"], 300)
        self.assertEqual(option(options, (4, 6)).terms["advance"], 0)
        self.assertEqual(option(options, (4, 7)).terms["advance"], -100)         # 멀어지면 음수
        self.assertFalse(any(o.attack is not None for o in options))
        self.assertEqual(tac_from_name("tac").act(state), Move(unit.uid, ((4, 6), (4, 5), (4, 4), (4, 3))))

    def test_w0_walks_toward_the_opponent_as_before_the_waiting_cells(self):
        """계획 TP-33: tac:w0은 기다리는 칸을 끈다. 걸음이 고침 5 전의 값(벽을 돌아 상대까지)으로 돌아간다."""
        state, unit = self.pocket((4, 6))
        policy, options = scored(state, unit, "tac:w0")
        context = _Context(policy, state, unit, class_reach(state, Side.PLAYER))
        self.assertFalse(any(context.steps.values()))
        # 벽을 돌아가는 걸음: (4,6)에서 상대까지 9, (4,3)에서 6(계획 TP-25의 시험이 보던 값)
        self.assertEqual((context.nearest((4, 6)), context.nearest((4, 3))), (9, 6))
        self.assertEqual(option(options, (4, 3)).terms["advance"], 300)
        state, unit = self.pocket((2, 3))                                       # 켠 쪽에서는 기다리는 칸이라 가만히 있는 자리
        self.assertIsInstance(tac_from_name("tac:w0").act(state), Move)          # 끈 쪽은 상대 쪽으로 더 간다

    def test_steps_are_not_clipped_when_there_is_no_attack_cell(self):
        state, unit = self.pocket((4, 7))
        _, options = scored(state, unit)
        # (4,7)에서 기다리는 칸 (4,3)까지 4걸음(이동력 3보다 한 걸음 멀다). 잘라내면 100이 되지만 줄어든 걸음을 그대로 센다
        self.assertEqual(option(options, (4, 4)).terms["advance"], 300)
        self.assertEqual(option(options, (4, 5)).terms["advance"], 200)
        self.assertEqual(option(options, (4, 4)).steps, 1)

    def test_unit_next_to_an_opponent_steps_out_of_its_three_by_three(self):
        state, unit = self.pocket((3, 1))                                       # 상대 바로 왼쪽에 붙어 있다
        policy, options = scored(state, unit)
        context = _Context(policy, state, unit, class_reach(state, Side.PLAYER))
        self.assertEqual(context.nearest((3, 1)), 1)                            # 기다리는 칸 (2,1)까지 한 걸음
        self.assertEqual(option(options, (3, 1)).terms["advance"], 0)
        self.assertEqual(option(options, (2, 1)).terms["advance"], 100)         # 3×3 밖으로 나오면 전진 항이 붙는다
        self.assertEqual(option(options, (3, 0)).terms["advance"], 0)           # 여전히 상대 옆이다
        action = tac_from_name("tac").act(state)
        self.assertIsInstance(action, Move)
        self.assertEqual(tac_ai._chebyshev(action.path[-1], (4, 1)), 2)

    def test_unit_on_a_waiting_cell_stays(self):
        state, unit = self.pocket((2, 3))
        policy, options = scored(state, unit)
        context = _Context(policy, state, unit, class_reach(state, Side.PLAYER))
        self.assertEqual(context.nearest((2, 3)), 0)
        self.assertEqual(option(options, (3, 1)).terms["advance"], -100)        # 상대 옆으로 들어가면 음수
        self.assertEqual(option(options, (2, 2)).terms["advance"], 0)           # 다른 기다리는 칸은 같다
        self.assertIsInstance(tac_from_name("tac").act(state), EndTurn)

    def test_blocked_cannon_fires_after_the_idle_units_step_out(self):
        """혼자 남은 상대 양옆에 칠 수 없는 유닛이 붙어 있으면 포병의 조준이 모두 제 편에 번진다(계획 §7.7).
        그 유닛들이 3×3 밖으로 나오고, 포병이 같은 턴에 상대를 지정해 쏜다."""
        state = battle([(P_MAIN, (4, 1))], [(E_FRONT, (3, 1)), (E_FRONT, (5, 1)), (E_CANNON, (4, 4))],
                       terrain=self.WALLS)
        at(state, (4, 1)).statuses["disarm"] = 1
        left, right, cannon = at(state, (3, 1)), at(state, (5, 1)), at(state, (4, 4))
        _, options = scored(state, cannon)
        strikes = [o for o in options if o.attack is not None]
        self.assertTrue(strikes)
        self.assertFalse(any(o.allowed for o in strikes))                       # 고치기 전의 맞물림: 쏠 수 있는 조준이 없다
        policy = tac_from_name("tac")
        actions = []
        while True:
            action = policy.act(state)
            state = apply(state, action)
            actions.append(action)
            if isinstance(action, EndTurn):
                break
        for uid in (left.uid, right.uid):
            self.assertEqual(tac_ai._chebyshev(state.units[uid].cell, (4, 1)), 2)
        shots = [a for a in actions if isinstance(a, Attack)]
        self.assertEqual([(a.uid, a.aim) for a in shots], [(cannon.uid, (4, 1))])

    def test_units_with_an_attack_cell_keep_the_old_measure(self):
        state = battle([(P_MAIN, (4, 1))], [(E_MAIN, (4, 6))], terrain=self.WALLS)
        at(state, (4, 1)).statuses["disarm"] = 1
        unit = at(state, (4, 6))
        policy, options = scored(state, unit)
        context = _Context(policy, state, unit, class_reach(state, Side.PLAYER))
        self.assertIsNone(context.toward)                                       # 옆과 아래에서 칠 수 있다
        # 가장 가까운 공격 칸 (3,1)·(5,1)까지 (4,6)에서 8걸음, (4,3)에서 5걸음. 다음 턴에 칠 수 있는 3걸음 안은 더 주지 않는다
        self.assertEqual((context.nearest((4, 6)), context.nearest((4, 3))), (8, 5))
        self.assertEqual(option(options, (4, 3)).terms["advance"], 300)


class FixRoundTests(unittest.TestCase):
    """2026-12-07에 더한 것(계획 TP-27~TP-30): 걸음은 막힌 칸을 못 지난다, 가만히 있던 유닛을 한 번 더 묻는다, 대치 깨기, 동점 규칙."""

    # y = 4 줄이 (4, 4)만 열린 벽이다. 위쪽(적)과 아래쪽(상대)을 잇는 길은 그 한 칸뿐이다.
    GATE = [(TerrainKind.WALL, (x, 4)) for x in range(9) if x != 4]
    # x = 4의 한 칸 너비 골목(y = 4~8). 그 아래는 열린 판이다.
    LANE = [(TerrainKind.WALL, (x, y)) for x in (3, 5) for y in range(4, 9)]

    def test_walk_does_not_pass_a_cell_where_an_opponent_stands(self):
        state = battle([(P_MAIN, (4, 1)), (P_RIDER, (4, 4))], [(E_MAIN, (4, 6))], terrain=self.GATE)
        for cell in ((4, 1), (4, 4)):
            at(state, cell).statuses["disarm"] = 1
        at(state, (4, 1)).hp = 6                                  # 한 방(6)에 쓰러진다: 문에 선 기병보다 값진 대상
        unit, main, rider = at(state, (4, 6)), at(state, (4, 1)), at(state, (4, 4))
        policy = tac_from_name("tac")
        context = _Context(policy, state, unit, class_reach(state, Side.PLAYER))
        self.assertNotIn((4, 6), context.steps[main.uid])        # 메인을 칠 칸은 문 너머다. 문에 상대가 서 있어 갈 수 없다
        self.assertNotIn((4, 5), context.steps[main.uid])        # 유닛을 지나가면 (4, 5)에서 (4, 2)까지 세 걸음이었다
        self.assertEqual(context.steps[rider.uid][(4, 6)], 1)    # 문에 선 상대는 (4, 5)에서 칠 수 있다
        self.assertEqual(context.nearest((4, 6)), 1)
        self.assertGreater(context.strike[main.uid], context.strike[rider.uid])    # 900 대 176
        value, strike = context.next_turn((4, 5), set())
        self.assertTrue(strike)
        self.assertEqual(value, context.strike[rider.uid] * 50 // 100)   # 다음 턴 값에 갈 수 없는 메인이 들지 않는다

    def test_walk_passes_an_unmoved_ally_but_not_a_settled_one(self):
        state = battle([(P_MAIN, (4, 1))], [(E_MAIN, (4, 6)), (E_HEAVY, (4, 4))], terrain=self.GATE)
        at(state, (4, 1)).statuses["disarm"] = 1
        unit, ally = at(state, (4, 6)), at(state, (4, 4))
        policy = tac_from_name("tac")
        before = _Context(policy, state, unit, class_reach(state, Side.PLAYER))
        self.assertEqual(before.nearest((4, 6)), 4)               # 문에 선 제 편은 곧 움직인다고 본다: (4, 5) · (4, 4) · (4, 3) · (4, 2)
        policy._done.add(ally.uid)                                # 그 제 편이 이번 턴 결정을 마쳤다
        after = _Context(policy, state, unit, class_reach(state, Side.PLAYER))
        self.assertIsNone(after.nearest((4, 6)))                  # 길이 막혔다

    def test_unit_that_stood_still_is_asked_again_after_an_ally_moves(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 5)), (E_HEAVY, (4, 6))], terrain=self.LANE)
        at(state, (4, 0)).statuses["disarm"] = 1
        front, back = at(state, (4, 5)), at(state, (4, 6))
        policy = tac_from_name("tac")
        first = policy.act(state)                                 # 중장이 먼저 묻히지만 앞이 막혀 가만히 있고, 앞 유닛이 나간다
        self.assertIsInstance(first, Move)
        self.assertEqual(first.uid, front.uid)
        self.assertIn(back.uid, policy._waiting)
        state = apply(state, first)
        second = policy.act(state)                                # 다른 유닛이 끝난 뒤 중장을 한 번 더 묻는다
        self.assertIsInstance(second, Move)
        self.assertEqual(second.uid, back.uid)
        self.assertLess(second.path[-1][1], 6)                    # 앞으로 나간다
        state = apply(state, second)
        self.assertIsInstance(policy.act(state), EndTurn)
        self.assertEqual(policy._asked, {back.uid})               # 유닛마다 한 번뿐이다

    def test_stall_raises_the_will_and_an_attack_resets_it(self):
        state = battle([(P_MAIN, (4, 0))], [(E_CANNON, (4, 5))])
        policy = tac_from_name("tac:l300")                        # 잃는 것을 크게 잡아 쏘지 않게 한다
        self.assertEqual(policy.will(), 0)
        actions = []
        while True:
            action = policy.act(state)
            state = apply(state, action)
            actions.append(action)
            if isinstance(action, EndTurn):
                break
        self.assertFalse(any(isinstance(a, Attack) for a in actions))
        self.assertTrue(policy._could)                            # 한 칸 나가면 쏠 수 있었다
        state = apply(state, EndTurn())                           # 상대 턴(아무것도 하지 않음)
        policy.act(state)
        self.assertEqual(policy._stall, 1)
        self.assertEqual(policy.will(), 100)
        policy._turn, policy._could, policy._struck = 1, True, True     # 누가 쳤으면 0으로 돌아간다
        policy.act(state)
        self.assertEqual(policy._stall, 0)

    def test_stall_bonus_is_capped(self):
        policy = tac_from_name("tac:a100")
        policy._stall = 9
        self.assertEqual(policy.will(), 100 + 500)

    def test_ties_go_to_the_cell_shared_with_fewer_allies(self):
        from sim.tac_ai import Option
        apart = Option(1, (5, 4), ((4, 4), (5, 4)), None, 50, facts={"shared": 0}, steps=3)
        close = Option(1, (4, 4), None, None, 50, facts={"shared": 1}, steps=1)
        self.assertIs(min([close, apart], key=Option.order), apart)      # 걸음이 더 멀어도 함께 덮이지 않는 칸
        better = Option(1, (4, 4), None, None, 51, facts={"shared": 1}, steps=1)
        self.assertIs(min([better, apart], key=Option.order), better)    # 점수가 먼저다


class NameTests(unittest.TestCase):
    def test_tokens(self):
        self.assertEqual(tac_from_name("tac").config, TacPolicy().config)
        self.assertEqual(tac_from_name("tac:reckless").config.persona, "reckless")
        self.assertEqual(tac_from_name("tac:c0").config.together, 0)
        off = tac_from_name("tac:k0").config
        self.assertEqual((off.class_rows, off.place_terms), (False, False))
        self.assertEqual((tac_from_name("tac:p0").config.class_rows, tac_from_name("tac:p0").config.place_terms),
                         (True, False))
        self.assertEqual((tac_from_name("tac").config.wait_cells, tac_from_name("tac:w0").config.wait_cells,
                          tac_from_name("tac:cautious:w0").config.wait_cells), (True, False, False))
        tuned = tac_from_name("tac:cautious:l50:g30:m200:s150:t200:a250").config
        self.assertEqual((tuned.loss, tuned.next_turn, tuned.together, tuned.step, tuned.main_target, tuned.will,
                          tuned.persona), (50, 30, 200, 150, 200, 250, "cautious"))

    def test_policy_name_and_factory(self):
        policy = make_enemy_policy("tac:cautious")
        self.assertIsInstance(policy, TacPolicy)
        self.assertEqual(policy.name, "enemy-tac:cautious")
        self.assertEqual(make_enemy_policy("tac").name, "enemy-tac")

    def test_bad_names_are_refused(self):
        for name in ("tic", "tac:x", "tac:reckless:cautious", "tac:reckless:reckless", "tac:l50:l60", "tac:c0:m100",
                     "tac:l", "tac:lx", "tac:k1", "tac:a100:a200", "tac:a", "tac:w0:w0", "tac:w1"):
            with self.assertRaises(ValueError, msg=name):
                tac_from_name(name)

    def test_other_policies_still_resolve(self):
        self.assertEqual(make_enemy_policy("game").name, "enemy-game-asset")
        with self.assertRaises(ValueError):
            make_enemy_policy("tactic")


class EstimateTests(unittest.TestCase):
    def test_estimate_uses_attack_matchup_and_defense(self):
        state = battle([(P_MAIN, (0, 0)), (P_CANNON, (4, 0))], [(E_RIDER, (4, 4))])
        cannon, rider = at(state, (4, 0)), at(state, (4, 4))
        self.assertEqual(estimate(state, cannon, rider.uid, 100), 13)
        self.assertEqual(estimate(state, cannon, rider.uid, 70), 8)


class BattleTests(unittest.TestCase):
    def test_a_real_stage_runs_to_the_end(self):
        assets = GameAssets()
        for name in ("tac", "tac:reckless", "tac:cautious"):
            policy = make_enemy_policy(name)
            record, _ = run_battle(assets.stage("Combat_LD_P22"), assets, make_player_policy("rush"), policy, 113)
            self.assertIn(record.outcome, ("player_win", "enemy_win"), name)
            self.assertFalse([note for note in record.anomalies if "행동이" in note], name)
            self.assertGreater(policy.battle_summary()["decisions"], 0)


if __name__ == "__main__":
    unittest.main()
