"""의도 층 실증(설계 docs/2026-12-03-enemy-intent-layer-prototype-design.md, 계획 docs/2026-12-03-enemy-intent-layer-prototype-plan.md Ta.6).

집단 돌입형을 판 값의 항이 아니라 국면(모으기 → 돌입)과 후보 거르기로 넣는다(`sim/intent.py`, 이름 토큰 `:rush`).
손 판은 test_sim_rules.battle()로 만든다(players[0]이 메인). 적 유닛은 전투 시작 판에서 Deferred이므로 적 턴으로 넘긴 판
(to_enemy_turn)에서 본다. 유닛 값은 tests/pinned_units.py로 고정된 값이다(Demon·Akimbo·Sniper 모두 이동 3).
"""

from __future__ import annotations

from dataclasses import asdict
import json
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT))

from test_sim_rules import ASSETS, battle, to_enemy_turn, unit_named  # noqa: E402
from test_sim_playstyle import turn_of  # noqa: E402
from test_sim_intent import STAGES, pair, table  # noqa: E402
from sim.analysis import distance_field, simulate, unit_options  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.evaluate import Evaluator  # noqa: E402
from sim.intent import (GATHER, RUSH, RushIntent, group_units, hits_unit, is_word_token, rally_cell,  # noqa: E402
                        striking, target_order, threatened_cells)
from sim.main_focus import initial_state, same_log  # noqa: E402
from sim.planner import planner_from_name  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.playstyle import (ALL_METRICS, INTENT_METRICS, METRICS, PHASE_METRICS, battle_metrics,  # noqa: E402
                           replay_steps, rush_rounds)
from sim.playstyle_compare import judge_prototype, knob, prototype_text  # noqa: E402
from sim.rules import Attack, EndTurn, apply  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.state import ActionUse  # noqa: E402
from sim.targeting import Side  # noqa: E402

BASE = "plan4:g1:l1:i0.25:v1:b1"
RUSH_NAME = BASE + ":rush"


def far_board():
    """Demon 셋이 멀리 있다: 이번 턴에 아무도 못 친다."""
    return to_enemy_turn(battle([("Unit_Akimbo", (0, 4)), ("Unit_Sniper", (1, 4))],
                                [("Unit_Demon", (17, 3)), ("Unit_Demon", (17, 4)), ("Unit_Demon", (17, 5))], size=(18, 9)))


def mid_board():
    """Demon 셋이 이번 턴에는 못 치지만, 걸어갈 수 있는 칸 가운데 일부는 플레이어가 다음 턴에 칠 수 있다."""
    return to_enemy_turn(battle([("Unit_Akimbo", (0, 4)), ("Unit_Sniper", (1, 4))],
                                [("Unit_Demon", (9, 3)), ("Unit_Demon", (9, 4)), ("Unit_Demon", (9, 5))], size=(14, 9)))


def some_board(near: int):
    """Demon 셋 가운데 near명만 Sniper를 칠 수 있다(나머지는 멀다)."""
    spots = [(6, 7), (8, 6)][:near] + [(17, 7), (17, 8), (17, 6)][:3 - near]
    return to_enemy_turn(battle([("Unit_Akimbo", (0, 0)), ("Unit_Sniper", (6, 4))],
                                [("Unit_Demon", cell) for cell in spots], size=(18, 9)))


def both_board():
    """Demon 둘이 Akimbo(HP 30)와 Sniper(HP 10)를 모두 칠 수 있다."""
    return to_enemy_turn(battle([("Unit_Akimbo", (5, 4)), ("Unit_Sniper", (7, 4))],
                                [("Unit_Demon", (6, 7)), ("Unit_Demon", (8, 6))]))


def policy_of(name=RUSH_NAME):
    policy = planner_from_name(Side.ENEMY, name)
    policy.begin_battle(0)
    return policy


def evaluator_of(policy, state):
    return Evaluator(state.clone(), policy.config, Side.ENEMY)


def demons(state):
    return sorted((u for u in state.living(Side.ENEMY)), key=lambda u: u.uid)


def turn_actions(policy, state):
    """그 정책이 이 턴에 두는 행동 전부(턴 끝내기 전까지)와 끝 판."""
    actions = []
    while state.outcome is None:
        action = policy.act(state)
        if isinstance(action, EndTurn):
            break
        actions.append(action)
        state = apply(state, action)
    return actions, state


class NameTests(unittest.TestCase):
    def test_word_token_is_letters_only_and_longer_than_one(self):
        self.assertTrue(is_word_token("rush"))
        for part in ("r8", "j1", "i0.25", "x", ""):
            self.assertFalse(is_word_token(part))

    def test_rush_token_makes_the_intent_layer(self):
        policy = planner_from_name(Side.ENEMY, RUSH_NAME)
        self.assertEqual(policy.config.intent, "rush")
        self.assertIsInstance(policy.intent, RushIntent)
        self.assertEqual(policy.name, "enemy-" + RUSH_NAME)

    def test_letter_tokens_next_to_the_word_are_still_read(self):
        # `rush`의 r은 다시 매김(r)이 아니다
        self.assertEqual(planner_from_name(Side.ENEMY, "plan4:rush:r8").config.rerank, 8)
        self.assertEqual(planner_from_name(Side.ENEMY, "plan4:r8:rush").config.rerank, 8)

    def test_no_token_means_no_intent_layer(self):
        policy = planner_from_name(Side.ENEMY, BASE)
        self.assertEqual(policy.config.intent, "")
        self.assertIsNone(policy.intent)

    def test_unknown_or_repeated_word_is_refused(self):
        for name in ("plan4:charge", "plan4:rush:rush"):
            with self.assertRaises(ValueError):
                planner_from_name(Side.ENEMY, name)

    def test_knob_reader_skips_words(self):
        self.assertEqual(knob("plan4:g1:rush:r8", "r"), 8.0)
        self.assertEqual(knob(RUSH_NAME, "r"), 0.0)
        self.assertEqual(knob(RUSH_NAME, "i"), 0.25)


class GatherCapTests(unittest.TestCase):
    """모으기 상한 `:e`(계획 §7.4). 없으면 설계 값 2."""

    def phases(self, name, turns=3):
        policy = planner_from_name(Side.ENEMY, name)
        return [policy.intent.begin_turn(far_board(), policy.config) for _ in range(turns)]

    def test_default_is_the_design_value(self):
        policy = planner_from_name(Side.ENEMY, RUSH_NAME)
        self.assertEqual((policy.config.gather_cap, policy.intent.gather_cap), (2, 2))
        self.assertEqual([e["phase"] for e in self.phases(RUSH_NAME)], [GATHER, GATHER, RUSH])

    def test_cap_of_one_turn(self):
        policy = planner_from_name(Side.ENEMY, RUSH_NAME + ":e1")
        self.assertEqual((policy.config.gather_cap, policy.intent.gather_cap), (1, 1))
        entries = self.phases(RUSH_NAME + ":e1")
        self.assertEqual([e["phase"] for e in entries], [GATHER, RUSH, RUSH])
        self.assertEqual(entries[1]["triggers"], ["T2"])

    def test_cap_of_zero_never_gathers(self):
        entries = self.phases(RUSH_NAME + ":e0")
        self.assertEqual([e["phase"] for e in entries], [RUSH, RUSH, RUSH])
        self.assertEqual(entries[0]["triggers"], ["T2"])

    def test_cap_needs_the_layer_and_cannot_be_negative(self):
        for name in (BASE + ":e1", RUSH_NAME + ":e-1"):
            with self.assertRaises(ValueError):
                planner_from_name(Side.ENEMY, name)
        self.assertEqual(knob(RUSH_NAME + ":e1", "e"), 1.0)


class PhaseTests(unittest.TestCase):
    def begin(self, state, intent=None):
        intent = intent or RushIntent(Side.ENEMY)
        return intent, intent.begin_turn(state, planner_from_name(Side.ENEMY, RUSH_NAME).config)

    def test_gathers_when_nobody_can_strike(self):
        intent, entry = self.begin(far_board())
        self.assertEqual((entry["phase"], entry["triggers"], entry["group"], entry["strikers"]), (GATHER, [], 3, 0))
        self.assertIsNotNone(entry["rally"])
        self.assertEqual(intent.gather_turns, 1)

    def test_one_of_three_is_not_enough(self):
        _, entry = self.begin(some_board(1))
        self.assertEqual((entry["phase"], entry["strikers"], entry["group"]), (GATHER, 1, 3))

    def test_two_of_three_rushes_at_once(self):
        intent, entry = self.begin(some_board(2))
        self.assertEqual((entry["phase"], entry["triggers"], entry["strikers"], entry["group"]), (RUSH, ["T1"], 2, 3))
        self.assertEqual(intent.gather_turns, 0)
        self.assertIsNone(entry["rally"])

    def test_two_gather_turns_then_rush(self):
        intent = RushIntent(Side.ENEMY)
        phases = [self.begin(far_board(), intent)[1] for _ in range(3)]
        self.assertEqual([e["phase"] for e in phases], [GATHER, GATHER, RUSH])
        self.assertEqual(phases[2]["triggers"], ["T2"])

    def test_single_unit_rushes(self):
        state = to_enemy_turn(battle([("Unit_Akimbo", (0, 4))], [("Unit_Demon", (17, 4))], size=(18, 9)))
        _, entry = self.begin(state)
        self.assertEqual((entry["phase"], entry["triggers"]), (RUSH, ["T3"]))

    def test_rush_does_not_go_back(self):
        intent, _ = self.begin(some_board(2))
        _, entry = self.begin(far_board(), intent)       # 다음 턴에는 아무도 못 치지만 돌입 그대로
        self.assertEqual((entry["phase"], entry["triggers"]), (RUSH, []))

    def test_reset_forgets(self):
        intent, _ = self.begin(some_board(2))
        intent.reset()
        self.assertEqual((intent.phase, intent.gather_turns, intent.turns), (GATHER, 0, []))

    def test_group_leaves_out_units_that_cannot_act_yet(self):
        start = battle([("Unit_Akimbo", (0, 4))], [("Unit_Demon", (9, 3))])     # 전투 시작 판: 적은 Deferred
        self.assertEqual(group_units(start, Side.ENEMY), [])
        self.assertEqual(len(group_units(to_enemy_turn(start), Side.ENEMY)), 1)

    def test_replanning_inside_a_turn_keeps_the_phase(self):
        state = mid_board()
        policy = policy_of()
        first = policy.act(state)
        self.assertEqual(len(policy.intent.turns), 1)
        after = apply(state, first)
        unit_named(after, "Unit_Akimbo").hp -= 1         # 예측과 다른 판 → 다시 계획
        policy.act(after)
        self.assertEqual(policy.stats.replans, 1)
        self.assertEqual(len(policy.intent.turns), 1)

    def test_begin_battle_resets_the_policy_memory(self):
        policy = policy_of()
        policy.act(some_board(2))
        self.assertEqual(policy.intent.phase, RUSH)
        policy.begin_battle(1)
        self.assertEqual((policy.intent.phase, policy.intent.turns), (GATHER, []))


class GatherTests(unittest.TestCase):
    def test_no_attack_while_gathering_even_when_one_unit_could_strike(self):
        state = some_board(1)
        near = demons(state)[0]
        self.assertTrue(striking(state, near)[0])
        base = policy_of(BASE)
        self.assertTrue(any(o.attack is not None for o, _, _ in base._candidates(state, near, evaluator_of(base, state))))
        policy = policy_of()
        policy.intent.begin_turn(state, policy.config)
        candidates = policy._candidates(state, near, evaluator_of(policy, state))
        self.assertTrue(candidates)
        self.assertTrue(all(o.attack is None for o, _, _ in candidates))
        actions, _ = turn_actions(policy_of(), state)    # 턴 전체로도 공격이 없다
        self.assertFalse(any(isinstance(a, Attack) for a in actions))

    def test_kept_moves_are_out_of_reach_and_near_the_rally_cell(self):
        state = mid_board()
        policy = policy_of()
        intent = policy.intent
        intent.begin_turn(state, policy.config)
        evaluator = evaluator_of(policy, state)
        threat = threatened_cells(state, Side.ENEMY, evaluator)
        field = distance_field(state, [intent.rally])
        for unit in demons(state):
            moves = [o for o in unit_options(state, unit) if o.attack is None]
            self.assertTrue(any(o.move.path[-1] in threat for o in moves))      # 거를 것이 있는 판이다
            kept = intent.gather_moves(state, unit, moves, evaluator)
            self.assertTrue(kept)
            for option in kept:
                cell = option.move.path[-1]
                self.assertNotIn(cell, threat)                                  # G2
                self.assertLessEqual(field[cell], 2)                            # G3
        self.assertEqual(intent.timetable()["turns"][0]["relaxed"], {})

    def test_far_from_the_rally_cell_means_getting_closer(self):
        state = mid_board()
        policy = policy_of()
        intent = policy.intent
        intent.begin_turn(state, policy.config)
        intent.rally = (13, 8)                                                  # 한 턴에 2걸음 안으로 못 닿는 곳
        intent._rally_field = distance_field(state, [intent.rally])
        unit = demons(state)[0]
        moves = [o for o in unit_options(state, unit) if o.attack is None]
        self.assertFalse(any(intent._rally_field[o.move.path[-1]] <= 2 for o in moves))
        kept = intent.gather_moves(state, unit, moves, evaluator_of(policy, state))
        self.assertTrue(kept)
        now = intent._rally_field[unit.cell]
        self.assertTrue(all(intent._rally_field[o.move.path[-1]] < now for o in kept))

    def relaxing(self, danger):
        """danger(cell) → 위험 손실인 가짜 평가기로 mid_board의 첫 Demon을 거른다. (의도 층, 유닛, 모든 이동, 남은 이동)"""
        class Fake:
            def danger_loss(self, state, unit, cell):
                return danger(cell)
        state = mid_board()
        policy = policy_of()
        intent = policy.intent
        intent.begin_turn(state, policy.config)
        unit = demons(state)[0]
        moves = [o for o in unit_options(state, unit) if o.attack is None]
        return intent, unit, moves, intent.gather_moves(state, unit, moves, Fake())

    def test_g3_is_dropped_first(self):
        far_cell = (12, 3)      # 집결 칸 (9, 4)에서 4걸음: 2걸음 안에 닿는 이동이 있으므로 G3에 걸린다
        intent, unit, moves, kept = self.relaxing(lambda cell: 0.0 if cell == far_cell else 1.0)
        self.assertIn(far_cell, [o.move.path[-1] for o in moves])
        self.assertEqual([o.move.path[-1] for o in kept], [far_cell])
        self.assertEqual(intent.timetable()["turns"][0]["relaxed"], {"G3": [unit.uid]})

    def test_then_g2(self):
        intent, unit, moves, kept = self.relaxing(lambda cell: 1.0)
        self.assertEqual(kept, moves)
        self.assertEqual(intent.timetable()["turns"][0]["relaxed"], {"G2": [unit.uid], "G3": [unit.uid]})

    def test_no_rally_cell_counts_as_g3_dropped(self):
        state = mid_board()
        policy = policy_of()
        intent = policy.intent
        intent.begin_turn(state, policy.config)
        intent.rally, intent._rally_field = None, {}
        evaluator = evaluator_of(policy, state)
        unit = demons(state)[0]
        moves = [o for o in unit_options(state, unit) if o.attack is None]
        kept = intent.gather_moves(state, unit, moves, evaluator)
        self.assertTrue(all(evaluator.danger_loss(state, unit, o.move.path[-1]) == 0 for o in kept))
        self.assertEqual(intent.timetable()["turns"][0]["relaxed"], {"G3": [unit.uid]})

    def test_g1_is_never_dropped(self):
        state = some_board(1)
        step = next(o for o in unit_options(state, demons(state)[0]) if o.move is not None and o.attack is not None)
        state = apply(state, step.move)                  # 칠 수 있는 칸으로 이미 움직였다: 남은 것은 제자리 공격뿐
        near = demons(state)[0]
        self.assertIs(near.use, ActionUse.MOVED)
        base = policy_of(BASE)
        self.assertTrue(base._candidates(state, near, evaluator_of(base, state)))
        policy = policy_of()
        policy.intent.begin_turn(state, policy.config)
        self.assertEqual(policy.intent.phase, GATHER)
        self.assertEqual(policy._candidates(state, near, evaluator_of(policy, state)), [])

    def test_rally_cell_is_the_nearest_unthreatened_walkable_cell(self):
        state = far_board()
        group = group_units(state, Side.ENEMY)
        self.assertEqual(rally_cell(state, group, set()), (17, 4))               # 무리 중심 그대로
        self.assertEqual(rally_cell(state, group, {(17, 4)}), (17, 3))           # 같은 걸음이면 (y, x)가 작은 칸
        self.assertEqual(rally_cell(state, group, {(17, 4), (17, 3), (16, 4)}), (17, 5))
        everything = {(x, y) for x in range(18) for y in range(9)}
        self.assertIsNone(rally_cell(state, group, everything))
        self.assertIsNone(rally_cell(state, [], set()))


class RushTests(unittest.TestCase):
    def test_striking_lists_the_units_a_unit_can_hit(self):
        state = some_board(1)
        near, far = demons(state)[0], demons(state)[1]
        sniper = unit_named(state, "Unit_Sniper")
        self.assertEqual(striking(state, near), (True, {sniper.uid}))
        self.assertEqual(striking(state, far), (False, set()))

    def test_target_order(self):
        state = both_board()
        akimbo, sniper = unit_named(state, "Unit_Akimbo"), unit_named(state, "Unit_Sniper")
        # 맞힐 수 있는 유닛이 많은 대상이 먼저
        self.assertEqual(target_order(state, Side.ENEMY, {1: {akimbo.uid}, 2: {akimbo.uid, sniper.uid}}),
                         [akimbo.uid, sniper.uid])
        # 같으면 남은 체력이 적은 쪽(Sniper 10 < Akimbo 30)
        self.assertEqual(target_order(state, Side.ENEMY, {1: {akimbo.uid, sniper.uid}}), [sniper.uid, akimbo.uid])
        # 그래도 같으면 번호가 작은 쪽
        sniper.hp = akimbo.hp
        self.assertEqual(target_order(state, Side.ENEMY, {}), sorted([akimbo.uid, sniper.uid]))

    def test_only_attacks_on_the_main_target_are_kept(self):
        state = both_board()
        sniper, akimbo = unit_named(state, "Unit_Sniper"), unit_named(state, "Unit_Akimbo")
        unit = demons(state)[0]
        others = [o for o in unit_options(state, unit) if o.attack is not None
                  and not hits_unit(state, simulate(state, o.actions()), sniper.uid)]
        self.assertTrue(others)                                                 # Akimbo만 맞히는 공격도 있는 판이다
        policy = policy_of()
        entry = policy.intent.begin_turn(state, policy.config)
        self.assertEqual((entry["phase"], entry["order"]), (RUSH, [sniper.uid, akimbo.uid]))
        candidates = policy._candidates(state, unit, evaluator_of(policy, state))
        self.assertTrue(candidates)
        for option, after, _ in candidates:
            self.assertIsNotNone(option.attack)
            self.assertTrue(hits_unit(state, after, sniper.uid))

    def test_next_target_once_the_main_target_is_down(self):
        state = both_board()
        sniper, akimbo = unit_named(state, "Unit_Sniper"), unit_named(state, "Unit_Akimbo")
        intent = RushIntent(Side.ENEMY)
        intent.order = [sniper.uid, akimbo.uid]
        self.assertEqual(intent.main_target(state), sniper.uid)
        sniper.hp = 0
        self.assertEqual(intent.main_target(state), akimbo.uid)

    def test_attacks_only_when_the_main_target_is_out_of_reach(self):
        state = some_board(2)
        akimbo = unit_named(state, "Unit_Akimbo")        # (0, 0): 닿지 않는다
        unit = demons(state)[0]
        policy = policy_of()
        policy.intent.begin_turn(state, policy.config)
        policy.intent.order = [akimbo.uid, unit_named(state, "Unit_Sniper").uid]
        candidates = policy._candidates(state, unit, evaluator_of(policy, state))
        self.assertTrue(candidates)
        self.assertTrue(all(o.attack is not None for o, _, _ in candidates))    # R2: 이동만 하는 후보는 없다

    def test_moves_only_get_closer_to_the_main_target(self):
        state = far_board()
        policy = policy_of()
        policy.intent.phase = RUSH
        entry = policy.intent.begin_turn(state, policy.config)
        self.assertEqual(entry["phase"], RUSH)
        main = policy.intent.main_target(state)
        field = distance_field(state, [state.units[main].cell])
        for unit in demons(state):
            candidates = policy._candidates(state, unit, evaluator_of(policy, state))
            self.assertTrue(candidates)
            for option, _, _ in candidates:
                self.assertIsNone(option.attack)
                self.assertLess(field[option.move.path[-1]], field[unit.cell])  # R3
        self.assertEqual(policy.intent.timetable()["turns"][0]["relaxed"], {})

    def test_r3_is_dropped_when_no_move_gets_closer(self):
        state = far_board()
        intent = RushIntent(Side.ENEMY)
        intent.phase = RUSH
        intent.begin_turn(state, planner_from_name(Side.ENEMY, RUSH_NAME).config)
        unit = demons(state)[0]
        field = distance_field(state, [state.units[intent.main_target(state)].cell])
        away = [o for o in unit_options(state, unit) if o.attack is None and field[o.move.path[-1]] >= field[unit.cell]]
        self.assertTrue(away)
        self.assertEqual(intent.rush_options(state, unit, [], away), ([], away))
        self.assertEqual(intent.timetable()["turns"][0]["relaxed"], {"R3": [unit.uid]})

    def test_hits_unit_reads_the_new_attack_events(self):
        state = both_board()
        sniper, akimbo = unit_named(state, "Unit_Sniper"), unit_named(state, "Unit_Akimbo")
        unit = demons(state)[0]
        seen = set()
        for option in unit_options(state, unit):
            after = simulate(state, option.actions())
            if option.attack is None:
                self.assertFalse(hits_unit(state, after, sniper.uid) or hits_unit(state, after, akimbo.uid))
            else:
                seen.add((hits_unit(state, after, sniper.uid), hits_unit(state, after, akimbo.uid)))
        self.assertIn((True, False), seen)
        self.assertIn((False, True), seen)


class RecordTests(unittest.TestCase):
    def test_battle_record_has_the_timetable_and_replays(self):
        stage = ASSETS.stage("Combat_LD_P22")
        record, actions = run_battle(stage, ASSETS, make_player_policy("rush"), make_enemy_policy(RUSH_NAME), seed=0,
                                     max_rounds=4, keep_actions=True)
        timetable = record.planner["enemy"]["intent"]
        self.assertEqual(timetable["name"], "rush")
        phases = [turn["phase"] for turn in timetable["turns"]]
        self.assertTrue(phases)
        self.assertEqual(phases, sorted(phases, key=lambda p: p == RUSH))       # 한 방향: 모으기들 뒤에 돌입들
        self.assertEqual([turn["round"] for turn in timetable["turns"]], sorted({turn["round"] for turn in timetable["turns"]}))
        json.dumps(asdict(record))                                              # 기록으로 쓸 수 있다
        _, _, final = replay_steps(initial_state(asdict(record)), actions[:-1])
        self.assertTrue(same_log(final, actions[-1]["log"]))

    def test_record_without_the_layer_has_no_key(self):
        stage = ASSETS.stage("Combat_LD_P22")
        record, _ = run_battle(stage, ASSETS, make_player_policy("rush"), make_enemy_policy(BASE), seed=0, max_rounds=1)
        self.assertNotIn("intent", record.planner["enemy"])


def with_phase(round_number, phase):
    return {"enemy_spawned": 0, "enemy_units_lost": 0,
            "planner": {"enemy": {"intent": {"name": "rush", "turns": [{"round": round_number, "phase": phase}]}}}}


class PhaseMetricTests(unittest.TestCase):
    """D1r·D3r: 국면 시간표에서 돌입인 적 턴만 D1·D3과 같은 식으로 센다."""

    def test_tables(self):
        self.assertEqual(set(PHASE_METRICS), {"D1r", "D3r"})
        self.assertFalse(set(PHASE_METRICS) & (set(METRICS) | set(INTENT_METRICS)))
        self.assertEqual(ALL_METRICS, {**METRICS, **INTENT_METRICS, **PHASE_METRICS})

    def test_rush_rounds_reads_dict_or_json_text(self):
        record = with_phase(3, RUSH)
        record["planner"]["enemy"]["intent"]["turns"].append({"round": 2, "phase": GATHER})
        self.assertEqual(rush_rounds(record), {3})
        self.assertEqual(rush_rounds({"planner": json.dumps(record["planner"])}), {3})
        self.assertEqual(rush_rounds({}), set())
        self.assertEqual(rush_rounds({"planner": {"enemy": {"plans": 3}}}), set())

    def test_declined_attack_counts_only_in_rush_turns(self):
        # Demon이 붙어 있는 Akimbo를 칠 수 있는데 아무것도 안 한 턴
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 2)), ("Unit_ShotGun", (0, 0))], [("Unit_Demon", (4, 3))]))
        turn = turn_of(state, state, [])
        plain = battle_metrics(state, [turn], [[]], {"enemy_spawned": 0, "enemy_units_lost": 0})
        rushing = battle_metrics(state, [turn], [[]], with_phase(state.round, RUSH))
        gathering = battle_metrics(state, [turn], [[]], with_phase(state.round, GATHER))
        other_round = battle_metrics(state, [turn], [[]], with_phase(state.round + 1, RUSH))
        for row in (plain, rushing, gathering, other_round):
            self.assertEqual(pair(row, "D1"), (1, 1))                           # 옛 지표는 그대로
        self.assertEqual(pair(rushing, "D1r"), (1, 1))
        for row in (plain, gathering, other_round):
            self.assertEqual(pair(row, "D1r"), (0, 0))

    def test_not_approaching_counts_only_in_rush_turns(self):
        state = far_board()                              # 아무도 칠 수 없고, 아무도 다가가지 않은 턴
        turn = turn_of(state, state, [])
        plain = battle_metrics(state, [turn], [[]], {"enemy_spawned": 0, "enemy_units_lost": 0})
        rushing = battle_metrics(state, [turn], [[]], with_phase(state.round, RUSH))
        gathering = battle_metrics(state, [turn], [[]], with_phase(state.round, GATHER))
        for row in (plain, rushing, gathering):
            self.assertEqual(pair(row, "D3"), (0, 3))
        self.assertEqual(pair(rushing, "D3r"), (0, 3))
        self.assertEqual(pair(plain, "D3r"), (0, 0))
        self.assertEqual(pair(gathering, "D3r"), (0, 0))


GOOD = dict(B7=0.8, D1r=0.1, D3r=0.9, D2=0.0, D6=0.0)


class PrototypeJudgeTests(unittest.TestCase):
    """P1 때를 맞추나 · P3 돌입 중에는 자연스러운가 · P4 멈추지 않나. 실증됨 = P1 + P3 + P4."""

    def judge(self, base_spec=None, **spec):
        return judge_prototype(table("b", **(base_spec or dict(B7=0.5))), table("n", **{**GOOD, **spec}))

    def test_everything_passes(self):
        result = self.judge()
        self.assertTrue(result["p1"]["ok"] and result["p3_ok"] and result["p4"]["ok"] and result["proven"])

    def test_p1_needs_movement_against_the_base(self):
        result = self.judge(base_spec=dict(B7=0.8))      # 선은 넘지만 기준과 같다
        self.assertTrue(result["p1"]["new"]["ok"])
        self.assertFalse(result["p1"]["toward"] or result["p1"]["ok"] or result["proven"])

    def test_p1_needs_twelve_stages_over_the_line(self):
        low = [0.55] * 4 + [0.9] * 11                    # 기준(0.5)보다는 모두 높지만 선(0.60) 안은 11판
        result = self.judge(B7=low)
        self.assertTrue(result["p1"]["toward"])
        self.assertEqual((result["p1"]["new"]["met"], result["p1"]["new"]["total"]), (11, 15))
        self.assertFalse(result["p1"]["ok"] or result["proven"])
        self.assertTrue(self.judge(B7=[0.55] * 3 + [0.9] * 12)["p1"]["ok"])

    def test_p3_needs_every_stage_that_has_a_value(self):
        result = self.judge(D1r=[0.5] + [0.1] * 14)
        self.assertFalse(result["p3_ok"] or result["proven"])
        self.assertFalse(self.judge(D3r=[0.7] + [0.9] * 14)["p3_ok"])
        rows = table("n", **{**GOOD, "D1r": [0.5] + [0.1] * 14})
        rows[(STAGES[0], 0, "p")]["D1r_den"] = "0"       # 값이 없는 스테이지는 세지 않는다
        self.assertTrue(judge_prototype(table("b", B7=0.5), rows)["p3_ok"])

    def test_p4_lines_and_floor(self):
        self.assertFalse(self.judge(D2=[0.10] + [0.0] * 14)["p4"]["ok"])        # D2는 0.10 "미만"
        self.assertTrue(self.judge(D6=[0.25] + [0.0] * 14)["p4"]["ok"])         # D6은 0.25 "이하"
        self.assertFalse(self.judge(D6=[0.26] + [0.0] * 14)["p4"]["ok"])
        rows = table("n", **GOOD)
        for stage in STAGES[:2]:
            rows[(stage, 0, "p")]["outcome"] = "timeout"                       # 2/15 > 0.10
        self.assertFalse(judge_prototype(table("b", B7=0.5), rows)["p4"]["ok"])
        rows = table("n", **GOOD)
        rows[(STAGES[0], 0, "p")]["idle_turns"] = "3"                           # 적이 한 번도 공격하지 않은 판
        result = judge_prototype(table("b", B7=0.5), rows)
        self.assertEqual(result["p4"]["never"], 1)
        self.assertFalse(result["p4"]["ok"] or result["proven"])

    def test_text_names_the_verdict_and_needs_both_columns(self):
        base, new = table("b", B7=0.5), table("n", **GOOD)
        text = prototype_text([("기준", base), ("가중치", table("w", B7=0.5)), ("의도", new)])
        self.assertIn("→ 실증됨", text)
        self.assertIn("| 지표 | 방향 | 기준 | 가중치 | 의도 |", text)
        self.assertIn("→ 아님", prototype_text([("기준", base), ("의도", table("m", **{**GOOD, "B7": 0.5}))]))
        with self.assertRaises(ValueError):
            prototype_text([("기준", base)])


if __name__ == "__main__":
    unittest.main()
