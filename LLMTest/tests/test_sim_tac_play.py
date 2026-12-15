"""작전 각본을 두는 룰(sim/tac_play.py)의 시험. 설계 docs/2026-12-15-llm-playbook-generation-design.md §3 · §10.2, Phase PB-a.

LLM은 쓰지 않는다. 유닛과 작은 판은 test_sim_tac_cmd.py의 것을 쓰고, 본진이 있는 판만 여기서 만든다.
"""

from __future__ import annotations

import copy
import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
sys.path.insert(0, str(Path(__file__).resolve().parent))

from test_sim_tac_cmd import E_HEAVY, E_MAIN, FAR, P_MAIN, P_RIDER, P_WEAK, at, battle, make_unit  # noqa: E402
from sim.assets import Category, EnemyPlacement, GameAssets, Objective, PlayerLoadout, StageDef, StructureDef  # noqa: E402
from sim.analysis import distance_field  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.main_focus import initial_state  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.rules import Attack, EndTurn, Move, apply, start_battle  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.state import ActionUse, new_battle  # noqa: E402
from sim.tac_ai import TacPolicy, class_reach, tac_from_name  # noqa: E402
from sim.tac_order import WORDS, build  # noqa: E402
from sim.tac_play import (FACTS, PLAYBOOKS, RING, TacPlayPolicy, check, end_of, holds_true, load_book, order_text,  # noqa: E402
                          player_from_name, read_facts, sturdiest_front)
from sim.targeting import Side  # noqa: E402

E_RIDER = make_unit("E_Rider", Category.RIDER, 17, 7, 10, 1, 4)
E_CANNON = make_unit("E_Cannon", Category.CANNON, 12, 5, 8, 3, 2)
ALWAYS = [["round", ">=", 1]]
NEVER = [["round", ">=", 20]]


def step(order, ready=None):
    return {"order": order} if ready is None else {"order": order, "ready": ready}


def book(*plans, when=ALWAYS):
    return {"aim": "시험", "plays": [{"when": copy.deepcopy(when), "plan": list(plan)} for plan in plans]}


def policy_of(*plans, when=ALWAYS):
    return TacPlayPolicy(book(*plans, when=when))


def base_battle(players, enemies, *, size=(13, 13), corner=(5, 10)):
    """본진(3×3)이 있는 작은 판의 적 턴."""
    width, height = size
    hq = StructureDef("HQ", 9001, (3, 3), 30, 0)
    taken = {(corner[0] + x, corner[1] + y) for x in range(3) for y in range(3)}
    stage = StageDef(name="T", width=width, height=height, objective=Objective.HEADQUARTERS, enemy_level=1, seed=1,
                     enemies=tuple(EnemyPlacement(defn, cell, 0, False) for defn, cell in enemies),
                     headquarters=hq, headquarters_anchor=corner,
                     deployment_cells=frozenset((x, y) for x in range(width) for y in range(height)) - taken,
                     terrain=(), reinforcement=None, rail_cells=(), gimmicks=frozenset(), corner_cut_ticks=128)
    loadout = PlayerLoadout("T", players[0][0], tuple(defn for defn, _ in players[1:]), len(players))
    state = start_battle(new_battle(stage, loadout, {index: cell for index, (_, cell) in enumerate(players)}))
    return apply(state, EndTurn())


def play_turn(policy, state):
    """적 턴 하나를 끝까지 둔다. (둔 수, 턴을 끝내기 직전의 판, 플레이어가 그냥 넘긴 다음 적 턴의 판)."""
    actions, round_ = [], state.round
    last = state
    while state.turn_side is Side.ENEMY and state.round == round_ and state.outcome is None:
        action = policy.act(state)
        actions.append(action)
        last, state = state, apply(state, action)
    if state.outcome is not None:
        return actions, state, state
    return actions, last, apply(state, EndTurn())


def reached(state):
    """유닛 번호 → 다음 플레이어 턴에 그 유닛에 닿는 상대 수."""
    reaches = class_reach(state, Side.PLAYER)
    return {u.uid: sum(u.cell in reach.cells for reach in reaches) for u in state.living(Side.ENEMY)}


def home(state):
    return distance_field(state, [c for s in state.structures.values() for c in s.cells])


class GrammarTests(unittest.TestCase):
    def test_the_design_example_passes(self):
        example = {"aim": "Pull them in with the heavy, then strike together.",
                   "plays": [{"when": [["inPlayersReach", "==", 0], ["unitsThatCanAct", ">=", 3]], "plan": [step("lure"), step("assault")]},
                             {"when": [["playersThatCanReachHeadquarters", ">=", 1]], "plan": [step("guard")]}]}
        self.assertEqual(check(example), [])
        self.assertEqual(check({"aim": "빈 묶음", "plays": []}), [])
        self.assertEqual([order_text(s) for s in (step("regroup", 3), step("lure"))], ["regroup 3", "lure"])

    def test_every_refusal_has_a_reason(self):
        good = book([step("lure"), step("assault")])

        def broken(change):
            made = copy.deepcopy(good)
            change(made, made["plays"][0])
            return [kind for kind, _ in check(made)]

        cases = {
            "fact": lambda b, p: p.update(when=[["enemyMorale", ">=", 1]]),
            "compare": lambda b, p: p.update(when=[["round", "!=", 1]]),
            "range": lambda b, p: p.update(when=[["canAttack", ">=", 9]]),
            "order": lambda b, p: p.update(plan=[step("flank")]),
            "ready": lambda b, p: p.update(plan=[step("regroup", 5), step("assault")]),
            "repeat": lambda b, p: p.update(plan=[step("regroup", 2), step("regroup", 4)]),
            "endless": lambda b, p: p.update(plan=[step("assault"), step("guard")]),
            "aim": lambda b, p: b.update(aim="두 줄\n입니다"),
            "size": lambda b, p: p.update(when=[]),
            "shape": lambda b, p: p.update(note="모르는 칸"),
        }
        for kind, change in cases.items():
            self.assertEqual(broken(change), [kind], kind)

    def test_more_refusals(self):
        def kinds(plan=None, when=None, plays=None):
            made = book(plan if plan is not None else [step("assault")], when=when if when is not None else ALWAYS)
            if plays is not None:
                made["plays"] = plays
            return [kind for kind, _ in check(made)]

        self.assertEqual(kinds(plan=[step("withdraw")]), ["ready"])                      # N을 빠뜨림
        self.assertEqual(kinds(plan=[step("lure", 2)]), ["ready"])                       # N을 적지 않는 명령
        self.assertEqual(kinds(plan=[]), ["size"])
        self.assertEqual(kinds(plan=[step("lure"), step("guard"), step("lure"), step("assault")]), ["size"])
        self.assertEqual(kinds(when=ALWAYS * 4), ["size"])
        self.assertEqual(kinds(when=[["round", ">=", True]]), ["range"])
        self.assertEqual(kinds(when=[["round", ">=", 1.5]]), ["range"])
        self.assertEqual(kinds(when=[["round", ">="]]), ["shape"])
        self.assertEqual(kinds(when=[[["round"], ">=", 1]]), ["fact"])
        self.assertEqual(kinds(plan=["assault"]), ["shape"])
        self.assertEqual(kinds(plays=book(*[[step("assault")]] * 5)["plays"]), ["size"])
        self.assertEqual(kinds(plays={"when": []}), ["shape"])
        for broken in (None, [], "x"):
            self.assertEqual([kind for kind, _ in check(broken)], ["shape"])
        self.assertEqual([kind for kind, _ in check({"plays": []})], ["shape"])
        with self.assertRaises(ValueError):
            policy_of([step("assault"), step("guard")])

    def test_the_book_given_is_not_shared(self):
        made = book([step("assault")])
        policy = TacPlayPolicy(made)
        made["plays"].clear()
        self.assertEqual(len(policy.book["plays"]), 1)


class ConditionTests(unittest.TestCase):
    def test_facts_are_the_ones_on_the_screen(self):
        state = apply(initial_state({"stage": "Combat_LD_P22", "seed": 113}), EndTurn())
        view, shape = build(tac_from_name("tac"), state)
        found = read_facts(view, shape)
        self.assertEqual(set(found), set(FACTS))
        for name in ("unitsThatCanAct", "frontToRear", "inPlayersReach", "canStepOutOfReach", "playersThatCanReachHeadquarters"):
            self.assertEqual(found[name], shape[name])
        self.assertEqual((found["canAttack"], found["distance"], found["round"]), (view["thisTurn"]["canAttack"], view["distance"], view["round"]))
        self.assertEqual(found["ownHpPercent"], 100 * view["own"]["hp"] // view["own"]["maxHp"])
        for name, value in found.items():
            _, low, high = FACTS[name]
            self.assertTrue(low <= value <= high, name)

    def test_all_conditions_must_hold(self):
        facts = {"canAttack": 1, "round": 4, "playersThatCanReachHeadquarters": None}
        self.assertTrue(holds_true([["canAttack", "<=", 1], ["round", ">=", 4]], facts))
        self.assertFalse(holds_true([["canAttack", "<=", 1], ["round", "==", 5]], facts))
        self.assertFalse(holds_true([["playersThatCanReachHeadquarters", "<=", 4]], facts))      # 본진이 없는 판

    def test_when_orders_end(self):
        facts = {"canAttack": 2, "playersThatCanReachHeadquarters": 1}
        self.assertEqual(end_of(step("regroup", 2), 1, facts), "ready")
        self.assertIsNone(end_of(step("withdraw", 3), 1, facts))
        self.assertEqual(end_of(step("withdraw", 3), 2, facts), "limit")
        self.assertEqual(end_of(step("lure"), 1, facts), "ready")
        self.assertEqual(end_of(step("lure"), 2, {**facts, "canAttack": 0}), "limit")
        self.assertIsNone(end_of(step("guard"), 9, facts))                                      # 닿는 상대가 있으면 두 턴이 넘어도 지킨다
        self.assertEqual(end_of(step("guard"), 1, {**facts, "playersThatCanReachHeadquarters": 0}), "ready")
        self.assertIsNone(end_of(step("assault"), 9, facts))


class NameTests(unittest.TestCase):
    def test_hand_books(self):
        files = sorted(path.stem for path in PLAYBOOKS.glob("*.json"))
        self.assertGreaterEqual(len(files), 4)
        used = set()
        for stem in files:
            self.assertNotIn(b"\r", (PLAYBOOKS / f"{stem}.json").read_bytes())
            policy = make_enemy_policy(f"tac:play:{stem}")
            self.assertIsInstance(policy, TacPlayPolicy)
            self.assertEqual((policy.name, policy.config), (f"enemy-tac:play:{stem}", tac_from_name("tac").config))
            used |= {s["order"] for play in policy.book["plays"] for s in play["plan"]}
        self.assertEqual(used, set(WORDS))                       # 명령 다섯이 모두 한 번은 나온다

    def test_bad_names_are_refused(self):
        for name in ("tac:play", "tac:play:", "tac:play:no_such_book", "tac:play:../tac_cmd_table", "tac:play:a__b", "tac:play:lure_assault:w0",
                     "play:lure_assault"):
            with self.assertRaises(ValueError, msg=name):
                tac_from_name(name)
        with self.assertRaises(ValueError):
            player_from_name("tac:plan:rule")
        self.assertIs(type(tac_from_name("tac")), TacPolicy)

    def test_a_broken_file_says_why(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "x.json"
            path.write_bytes(b"{")
            with self.assertRaisesRegex(ValueError, "읽지 못했습니다"):
                load_book(path)
            path.write_bytes(json.dumps(book([step("assault"), step("lure")])).encode("utf-8"))
            with self.assertRaisesRegex(ValueError, "스스로 끝나지 않아"):
                load_book(path)

    def test_other_names_do_not_load_this_file_and_it_never_loads_the_runner(self):
        code = ("import sys; sys.path.insert(0, sys.argv[1]); from sim.enemy import make_enemy_policy; "
                "[make_enemy_policy(n) for n in ('tac', 'tac:cmd:rule1', 'tac:plan:rule')]; print('sim.tac_play' in sys.modules, end=' '); "
                "make_enemy_policy('tac:play:lure_assault'); print('sim.tac_play' in sys.modules, 'sim.llm_policy' in sys.modules)")
        done = subprocess.run([sys.executable, "-c", code, str(ROOT)], capture_output=True, text=True, timeout=120)
        self.assertEqual(done.stdout.split(), ["False", "True", "False"], done.stderr)


class SameAsTheRuleTests(unittest.TestCase):
    def test_no_play_is_the_base_rule(self):
        # 빈 묶음, 그리고 사실은 매 턴 읽지만 조건이 한 번도 맞지 않는 묶음: 행동 하나까지 기준 룰과 같다
        assets = GameAssets()
        stage = assets.stage("Combat_LD_P22")
        logs = {}
        for name, policy in (("tac", tac_from_name("tac")), ("empty", TacPlayPolicy({"aim": "빈 묶음", "plays": []})),
                             ("never", policy_of([step("withdraw", 4)], when=NEVER + [["distance", "==", 20]]))):
            record, actions = run_battle(stage, assets, make_player_policy("rush"), policy, 1, 8, True)
            logs[name] = (record.outcome, record.rounds, json.dumps(actions))
            if name != "tac":
                summary = record.planner["enemy"]["play"]
                self.assertEqual((summary["started"], summary["base"]), (0, summary["turns"]))
                self.assertGreater(summary["turns"], 2)
        self.assertEqual(logs["tac"], logs["empty"])
        self.assertEqual(logs["tac"], logs["never"])


class ProgressTests(unittest.TestCase):
    def rows(self, policy):
        return [(t["order"], t["held"], t["started"], t["ended"]) for t in policy.turns]

    def test_two_turns_then_the_next_order_which_goes_on(self):
        # 서로 닿지 않는 판: 조건이 안 되므로 두 턴이 지나 넘어가고, 마지막 돌입은 이어진다
        policy = TacPlayPolicy({"aim": "시험", "plays": [{"when": [["round", "<=", 1]], "plan": [step("regroup", 4), step("assault")]}]})
        state = battle([(P_MAIN, (0, 0))], [(E_MAIN, (12, 12)), (E_HEAVY, (11, 12))])
        for _ in range(4):
            _, _, state = play_turn(policy, state)
        self.assertEqual(self.rows(policy), [("regroup 4", 1, 0, None), ("regroup 4", 2, None, None), ("assault", 1, None, None),
                                             ("assault", 2, None, None)])
        run, = policy.battle_summary()["play"]["runs"]
        self.assertEqual([(s["order"], s["turns"], s["end"]) for s in run["steps"]], [("regroup 4", 2, "limit"), ("assault", 2, "battle")])
        self.assertEqual((run["done"], run["doneRound"]), (True, 3))
        self.assertIsNone(policy.runs[0]["steps"][-1]["end"])    # 요약은 기록을 바꾸지 않는다

    def test_an_order_ends_when_its_time_comes(self):
        # 둘이 칠 수 있게 되자 한 턴 만에 다음 명령으로 간다
        policy = policy_of([step("regroup", 2), step("assault")], when=[["round", "<=", 1]])
        state = battle([(P_MAIN, (6, 4))], [(E_MAIN, (6, 6)), (E_HEAVY, (7, 6))])
        _, _, state = play_turn(policy, state)
        play_turn(policy, state)
        self.assertEqual([t["order"] for t in policy.turns], ["regroup 2", "assault"])       # 이미 둘이 칠 수 있어도 한 턴은 둔다
        self.assertEqual(policy.runs[0]["steps"][0]["end"], "ready")

    def test_a_finished_play_rests_for_the_turn_it_ended(self):
        policy = policy_of([step("withdraw", 4)])
        state = base_battle([(P_MAIN, (6, 0))], [(E_MAIN, (6, 8)), (E_HEAVY, (7, 8))])
        for _ in range(4):
            _, _, state = play_turn(policy, state)
        self.assertEqual(self.rows(policy), [("withdraw 4", 1, 0, None), ("withdraw 4", 2, None, None), (None, None, None, 0),
                                             ("withdraw 4", 1, 0, None)])
        self.assertTrue(policy.runs[0]["done"])
        self.assertFalse(policy.runs[1]["done"])
        self.assertEqual(policy.battle_summary()["play"]["done"], 1)

    def test_the_first_play_that_fits_starts_and_nothing_cuts_in(self):
        made = {"aim": "시험", "plays": [{"when": NEVER, "plan": [step("assault")]},
                                        {"when": [["round", "==", 1]], "plan": [step("regroup", 4), step("assault")]},
                                        {"when": ALWAYS, "plan": [step("withdraw", 4)]}]}
        policy = TacPlayPolicy(made)
        state = base_battle([(P_MAIN, (6, 0))], [(E_MAIN, (6, 8)), (E_HEAVY, (7, 8))])
        for _ in range(4):
            _, _, state = play_turn(policy, state)
        # 1턴에 둘째 각본. 2턴에 셋째의 조건이 맞아도 끼어들지 않는다. 3턴의 돌입은 한 턴은 둔다. 4턴에 셋째로 바뀐다
        self.assertEqual([(t["play"], t["order"]) for t in policy.turns], [(1, "regroup 4"), (1, "regroup 4"), (1, "assault"), (2, "withdraw 4")])
        self.assertEqual(policy.runs[0]["steps"][-1]["end"], "next")
        self.assertTrue(policy.runs[0]["done"])

    def test_the_same_assault_play_just_goes_on(self):
        policy = policy_of([step("assault")])
        state = battle(*FAR)
        for _ in range(3):
            _, _, state = play_turn(policy, state)
        self.assertEqual((len(policy.runs), policy.runs[0]["steps"][0]["turns"]), (1, 3))

    def test_an_order_that_cannot_be_played_is_skipped(self):
        policy = policy_of([step("guard"), step("assault")])         # 본진이 없는 판
        play_turn(policy, battle(*FAR))
        self.assertEqual([(s["order"], s["turns"], s["end"]) for s in policy.runs[0]["steps"]], [("guard", 0, "cannot"), ("assault", 1, None)])
        alone = policy_of([step("lure")])                            # 유닛 하나로는 유인할 수 없다: 그 턴은 기준 룰
        state = battle([(P_MAIN, (6, 0))], [(E_MAIN, (6, 12))])
        actions, _, _ = play_turn(alone, state)
        self.assertEqual(actions, play_turn(tac_from_name("tac"), state)[0])
        self.assertEqual((alone.turns[0]["order"], alone.runs[0]["done"]), (None, False))

    def test_a_new_battle_forgets_everything(self):
        policy = policy_of([step("assault")])
        play_turn(policy, battle(*FAR))
        policy.begin_battle(3)
        self.assertEqual((policy.runs, policy.run, policy.order, dict(policy.play_stats)), ([], None, None, {}))

    def test_the_run_folder(self):
        policy = policy_of([step("assault")])
        with tempfile.TemporaryDirectory() as folder:
            policy.attach_run(Path(folder), "T", "rush")
            play_turn(policy, battle(*FAR))
            rows = [json.loads(line) for line in (Path(folder) / "tac_play.jsonl").read_text(encoding="utf-8").splitlines()]
            self.assertEqual([(r["order"], r["play"], r["started"]) for r in rows], [("assault", 0, 0)])
            self.assertEqual(set(rows[0]["facts"]), set(FACTS))
            known = json.loads((Path(folder) / "tac_play_run.json").read_bytes().decode("utf-8"))
            self.assertEqual(known[policy.name]["book"], policy.book)


class OrderTests(unittest.TestCase):
    def test_assault_hits_when_it_can_and_closes_in_when_it_cannot(self):
        state = battle([(P_MAIN, (6, 2))], [(E_MAIN, (6, 5)), (E_HEAVY, (6, 11))])
        hitter, walker = at(state, (6, 5)).uid, at(state, (6, 11)).uid
        actions, after, _ = play_turn(policy_of([step("assault")]), state)
        self.assertIn(hitter, {a.uid for a in actions if isinstance(a, Attack)})
        self.assertEqual(after.units[walker].cell[1], 8)         # 걸을 수 있는 만큼(세 걸음) 다가간다

    def test_assault_sends_riders_in_before_the_front(self):
        state = battle([(P_MAIN, (6, 2))], [(E_HEAVY, (6, 5)), (E_RIDER, (6, 7)), (E_CANNON, (7, 5))])
        rider, cannon, heavy = at(state, (6, 7)).uid, at(state, (7, 5)).uid, at(state, (6, 5)).uid
        actions, _, _ = play_turn(policy_of([step("assault")]), state)
        order = list(dict.fromkeys(a.uid for a in actions if not isinstance(a, EndTurn)))
        self.assertEqual(order, [cannon, rider, heavy])          # 쏠 수 있는 포병, 기병, 앞줄

    def test_assault_lets_those_who_can_hit_go_first(self):
        # 기병은 이번 턴에 못 치고(멀다) 포병은 움직이면 쏠 수 있다. 기병이 먼저 상대 옆에 서면 번짐 때문에 포병이 못 쏜다
        state = battle([(P_MAIN, (6, 2))], [(E_RIDER, (6, 8)), (E_CANNON, (6, 7))])
        rider, cannon = at(state, (6, 8)).uid, at(state, (6, 7)).uid
        policy = policy_of([step("assault")])
        actions, _, _ = play_turn(policy, state)
        self.assertEqual((policy._hitters, policy.turns[0]["facts"]["canAttack"]), ({cannon}, 1))
        self.assertEqual([(a.uid, type(a)) for a in actions[:-1]], [(cannon, Move), (cannon, Attack), (rider, Move)])

    def test_regroup_is_the_hold_of_the_plan_layer(self):
        state = battle([(P_MAIN, (6, 0))], [(E_MAIN, (6, 8)), (E_HEAVY, (1, 12)), (E_MAIN, (11, 10))])
        mine, theirs = play_turn(policy_of([step("regroup", 3)]), state)[0], play_turn(tac_from_name("tac:plan:fix:hold"), state)[0]
        self.assertEqual(mine, theirs)
        self.assertTrue(any(isinstance(a, Move) for a in mine))

    def test_withdraw_gets_out_of_reach_toward_the_headquarters(self):
        # 벗어날 수 있는 유닛은 벗어나고, 이미 닿지 않는 유닛은 그대로 서고, 칠 수 있어도 치지 않는다
        state = base_battle([(P_MAIN, (6, 1))], [(E_HEAVY, (6, 5)), (E_MAIN, (4, 5)), (E_RIDER, (6, 9))])
        before, depth = reached(state), home(state)
        self.assertEqual(sorted(before.values()), [0, 1, 1])
        actions, after, _ = play_turn(policy_of([step("withdraw", 3)]), state)
        self.assertEqual(set(reached(after).values()), {0})
        self.assertFalse(any(isinstance(a, Attack) for a in actions))
        for uid, count in before.items():
            here, there = state.units[uid].cell, after.units[uid].cell
            self.assertEqual(here == there, count == 0)
            self.assertLessEqual(depth[there], depth[here])

    def test_withdraw_takes_the_least_reached_cell_when_there_is_no_way_out(self):
        state = base_battle([(P_MAIN, (6, 4)), (P_RIDER, (9, 4))], [(E_HEAVY, (6, 5))])
        uid = at(state, (6, 5)).uid
        before = reached(state)[uid]
        _, after, _ = play_turn(policy_of([step("withdraw", 2)]), state)
        self.assertEqual(before, 2)
        self.assertGreaterEqual(reached(after)[uid], 1)
        self.assertNotEqual(after.units[uid].cell, (6, 5))
        self.assertLess(home(state)[after.units[uid].cell], home(state)[(6, 5)])

    def test_withdraw_order_and_friends_that_are_leaving_do_not_cover(self):
        state = base_battle([(P_MAIN, (6, 1))], [(E_HEAVY, (6, 5)), (E_RIDER, (8, 5)), (E_CANNON, (5, 5))])
        heavy, rider, cannon = (at(state, cell).uid for cell in ((6, 5), (8, 5), (5, 5)))
        actions, _, _ = play_turn(policy_of([step("withdraw", 3)]), state)
        self.assertEqual(list(dict.fromkeys(a.uid for a in actions if isinstance(a, Move))), [cannon, rider, heavy])
        # 좁은 길에서 앞 유닛이 막아 주고 있어도, 그 유닛이 아직 정하지 않았으면 막는 것으로 치지 않는다
        lane = battle([(P_MAIN, (0, 0))], [(E_HEAVY, (0, 1)), (E_MAIN, (0, 4))], size=(1, 12))
        policy = policy_of([step("withdraw", 2)])
        policy.act(lane)
        rear = at(lane, (0, 4))
        covered = {r.unit.uid: rear.cell in r.cells for r in class_reach(lane, Side.PLAYER)}
        fresh = policy_of([step("withdraw", 2)])
        opened = {r.unit.uid: rear.cell in r.cells for r in fresh._open_reach(lane, rear)}
        self.assertEqual((list(covered.values()), list(opened.values())), ([False], [True]))

    def test_lure_shows_one_and_hides_the_rest(self):
        state = base_battle([(P_MAIN, (6, 1))], [(E_HEAVY, (6, 6)), (E_MAIN, (5, 5)), (E_RIDER, (8, 5))])
        heavy = at(state, (6, 6)).uid
        self.assertEqual(sturdiest_front(state, Side.ENEMY), heavy)
        actions, after, _ = play_turn(policy_of([step("lure"), step("assault")]), state)
        counts = reached(after)
        self.assertEqual([uid for uid, count in counts.items() if count], [heavy])
        self.assertFalse(any(isinstance(a, Attack) for a in actions))
        bait = after.units[heavy].cell
        for uid in counts:
            if uid != heavy:                                     # 미끼 앞을 다음 턴에 칠 수 있는 거리
                unit = after.units[uid]
                self.assertLessEqual(distance_field(after, [bait])[unit.cell] + 1, unit.defn.move + unit.defn.attack_range)

    def test_the_bait_is_a_front_unit_that_can_show_itself(self):
        far = battle([(P_MAIN, (6, 0))], [(E_HEAVY, (6, 12)), (E_MAIN, (6, 7)), (E_RIDER, (5, 7))])
        self.assertEqual(sturdiest_front(far, Side.ENEMY), at(far, (6, 7)).uid)                  # 중장은 이번 턴에 닿는 자리까지 못 간다
        soft = battle([(P_MAIN, (6, 0))], [(E_RIDER, (6, 7)), (E_CANNON, (5, 7))])
        self.assertEqual(sturdiest_front(soft, Side.ENEMY), at(soft, (6, 7)).uid)                # 앞줄이 없으면 모든 유닛에서
        at(soft, (6, 7)).use = ActionUse.DEFERRED
        self.assertEqual(sturdiest_front(soft, Side.ENEMY), at(soft, (5, 7)).uid)                # 막 나온 유닛은 빼고

    def test_the_bait_stays_the_same_for_the_second_turn(self):
        policy = policy_of([step("lure"), step("assault")], when=[["round", "<=", 1]])
        state = battle([(P_MAIN, (0, 0))], [(E_HEAVY, (12, 12)), (E_MAIN, (11, 12)), (E_RIDER, (12, 11))])
        _, _, state = play_turn(policy, state)
        first = policy.bait
        state.units[first].hp = 1                                # 이제 가장 튼튼하지 않다
        _, _, state = play_turn(policy, state)
        self.assertEqual([(t["order"], t["bait"]) for t in policy.turns], [("lure", first)] * 2)

    def test_guard_comes_home_and_does_not_chase(self):
        # 상대 하나는 본진 곁, 하나는 멀리. 멀리 있는 상대를 칠 수 있어도 본진 쪽으로 온다
        state = base_battle([(P_MAIN, (1, 1)), (P_RIDER, (6, 8))], [(E_HEAVY, (1, 4)), (E_MAIN, (9, 7)), (E_CANNON, (4, 9))])
        heavy = at(state, (1, 4)).uid
        depth = home(state)
        _, after, _ = play_turn(policy_of([step("guard")]), state)
        self.assertLess(depth[after.units[heavy].cell], depth[(1, 4)])
        self.assertLess(after.units[next(u.uid for u in state.units.values() if u.defn is P_RIDER)].hp, P_RIDER.max_hp)
        for unit in after.living(Side.ENEMY):
            if unit.uid != heavy:
                self.assertLessEqual(depth[unit.cell], RING)

    def test_guard_steps_into_the_ring_when_there_is_nobody_to_hit(self):
        # 둘레에서 한 걸음 밖(네 걸음)에 선 유닛은, 다음 턴에 칠 상대가 보여도 둘레로 들어온다
        state = base_battle([(P_MAIN, (6, 1))], [(E_MAIN, (6, 6)), (E_HEAVY, (2, 7))])
        depth = home(state)
        self.assertEqual((depth[(6, 6)], depth[(2, 7)]), (4, 6))
        _, after, _ = play_turn(policy_of([step("guard")]), state)
        self.assertTrue(all(depth[u.cell] <= RING for u in after.living(Side.ENEMY)))

    def test_guard_hits_the_one_that_can_reach_the_headquarters_first(self):
        state = base_battle([(P_MAIN, (6, 1)), (P_RIDER, (6, 7))], [(E_MAIN, (6, 9))])
        rider = at(state, (6, 7)).uid
        policy = policy_of([step("guard")])
        _, after, _ = play_turn(policy, state)
        self.assertEqual(policy._threats, {rider})
        self.assertLess(after.units[rider].hp, P_RIDER.max_hp)

    def test_the_winning_move_comes_first(self):
        state = base_battle([(P_WEAK, (6, 5)), (P_RIDER, (9, 6))], [(E_MAIN, (6, 6)), (E_HEAVY, (2, 9))])
        for plan in ([step("withdraw", 2)], [step("lure")], [step("regroup", 2)], [step("guard")], [step("assault")]):
            _, after, _ = play_turn(policy_of(plan), state)
            self.assertEqual(after.outcome.value, "enemy_win", plan)

    def test_turns_quiet_by_order_are_not_a_standoff(self):
        policy = policy_of([step("withdraw", 4)])
        state = base_battle([(P_MAIN, (6, 4))], [(E_MAIN, (6, 6)), (E_HEAVY, (7, 6))])
        actions, _, state = play_turn(policy, state)
        self.assertFalse(any(isinstance(a, Attack) for a in actions))
        policy.act(state)
        self.assertEqual(policy._stall, 0)


if __name__ == "__main__":
    unittest.main()
