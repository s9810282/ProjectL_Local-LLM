"""여러 턴 계획(sim/tac_plan.py)의 시험. 설계 docs/2026-12-11-commander-multi-turn-plan-design.md, Phase MT-a.

LLM은 쓰지 않는다. 가짜 실행기가 화면을 받아 정해진 규칙으로 답한다. 판과 유닛은 test_sim_tac_cmd.py의 것을 쓴다.
"""

from __future__ import annotations

import json
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
sys.path.insert(0, str(Path(__file__).resolve().parent))

from test_sim_tac_cmd import CLOSE, E_HEAVY, E_MAIN, FAR, P_MAIN, P_RIDER, P_WEAK, at, battle  # noqa: E402
from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.llm_policy import AnswerCache  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.rules import Attack, EndTurn, Move, apply  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.state import ActionUse  # noqa: E402
from sim.tac_ai import tac_from_name  # noqa: E402
from sim.tac_plan import (PROMPT_FILE, TacPlanPolicy, agreed, foe_ids, plan_schema, planner_from_name, read_plan,  # noqa: E402
                          render, rule_plan, target_rows)
from sim.targeting import Side  # noqa: E402


class FakeRunner:
    """answer(화면) → 계획(목록) 또는 날 글자."""
    identity = {"runner": "fake", "version": "0", "backend": "none", "model": "none", "options": {}, "cachePrompt": False}

    def __init__(self, answer):
        self.answer = answer
        self.calls: list[dict] = []

    def ask(self, system, user, schema):
        screen = json.loads(user)
        self.calls.append(screen)
        found = self.answer(screen)
        content = found if isinstance(found, str) else json.dumps({"aim": "시험", "plan": found}, ensure_ascii=False)
        return {"ok": True, "content": content, "ms": 1, "wallMs": 1}


def llm(answer, cache=None):
    fake = FakeRunner(answer)
    return TacPlanPolicy("llm", runner=fake, cache=cache), fake


def play_turn(policy, state):
    """적 턴 하나를 끝까지 둔다. (둔 수, 플레이어 턴을 그냥 넘긴 다음 적 턴의 판)."""
    actions, side_round = [], state.round
    while state.turn_side is Side.ENEMY and state.round == side_round and state.outcome is None:
        action = policy.act(state)
        actions.append(action)
        state = apply(state, action)
    return actions, apply(state, EndTurn()) if state.outcome is None else state


def row(name, kind="heavy", *, hp=10, hit=0, kill=False, steps=3):
    return {"id": name, "kind": kind, "hp": hp, "maxHp": 20, "canHit": hit, "canKill": kill, "steps": steps}


def view_of(reachable=0, own=4):
    return {"own": {"units": own}, "nextPlayerTurn": {"reachable": reachable}}


class NameTests(unittest.TestCase):
    def test_names(self):
        rule, fixed = tac_from_name("tac:plan:rule"), make_enemy_policy("tac:plan:fix:P4-wait-P1")
        self.assertIsInstance(rule, TacPlanPolicy)
        self.assertEqual((rule.writer, rule.name), ("rule", "enemy-tac:plan:rule"))
        self.assertEqual((fixed.writer, fixed.fixed, fixed.name), ("fix", ["P4", "wait", "P1"], "enemy-tac:plan:fix:P4-wait-P1"))
        self.assertEqual(rule.config, tac_from_name("tac").config)
        asked = planner_from_name("tac:plan:llm", runner=FakeRunner(lambda screen: []), cache=None)
        self.assertEqual((asked.writer, asked.asker.prompt), ("llm", PROMPT_FILE))

    def test_bad_names_are_refused(self):
        for name in ("tac:plan", "tac:plan:fix", "tac:plan:fix:", "tac:plan:fix:Q1", "tac:plan:fix:P", "tac:plan:rule:P1",
                     "tac:plan:dice", "tac:plan:llm:reckless", "plan:rule"):
            with self.assertRaises(ValueError, msg=name):
                tac_from_name(name)

    def test_only_the_llm_writer_loads_the_runner_code(self):
        code = ("import sys; sys.path.insert(0, sys.argv[1]); from sim.enemy import make_enemy_policy; "
                "print('sim.tac_plan' in sys.modules, end=' '); "
                "[make_enemy_policy(n) for n in ('tac', 'tac:plan:rule', 'tac:plan:fix:P1')]; "
                "print('sim.tac_plan' in sys.modules, 'sim.llm_policy' in sys.modules)")
        done = subprocess.run([sys.executable, "-c", code, str(ROOT)], capture_output=True, text=True, timeout=120)
        self.assertEqual(done.stdout.split(), ["False", "True", "False"], done.stderr)


class ScreenTests(unittest.TestCase):
    def test_ids_stay_when_a_unit_falls(self):
        state = battle([(P_MAIN, (6, 0)), (P_RIDER, (2, 0))], FAR[1])
        self.assertEqual(sorted(foe_ids(state, Side.ENEMY).values()), ["P1", "P2"])
        later = state.clone()
        at(later, (6, 0)).hp = 0
        rows = target_rows(tac_from_name("tac"), later)
        self.assertEqual([r["id"] for r in rows], ["P2"])

    def test_targets(self):
        rows = target_rows(tac_from_name("tac"), battle(*FAR))
        self.assertEqual([(r["id"], r["kind"], r["hp"], r["canHit"], r["canKill"]) for r in rows],
                         [("P1", "main", 30, 0, False), ("P2", "rider", 17, 0, False)])
        self.assertTrue(all(r["steps"] > 3 for r in rows))
        near = target_rows(tac_from_name("tac"), battle(*CLOSE))
        self.assertEqual((near[0]["canHit"], near[0]["canKill"], near[0]["steps"]), (1, True, 0))

    def test_together_they_can_bring_it_down(self):
        # 하나로는 못 잡고 둘이 함께 치면 잡는다
        state = battle([(P_WEAK, (6, 5))], [(E_MAIN, (6, 6)), (E_HEAVY, (7, 5))])
        target = at(state, (6, 5))
        target.hp = target.max_hp = 8
        self.assertEqual([(r["canHit"], r["canKill"]) for r in target_rows(tac_from_name("tac"), state)], [(2, True)])
        target.hp = target.max_hp = 80
        self.assertEqual([(r["canHit"], r["canKill"]) for r in target_rows(tac_from_name("tac"), state)], [(2, False)])

    def test_a_unit_that_cannot_act_yet_is_not_counted(self):
        state = battle([(P_WEAK, (6, 5))], [(E_MAIN, (6, 6)), (E_HEAVY, (7, 5))])
        at(state, (6, 6)).use = ActionUse.DEFERRED              # 막 나온 증원
        found = target_rows(tac_from_name("tac"), state)[0]
        self.assertEqual((found["canHit"], found["steps"]), (1, 0))
        at(state, (7, 5)).use = ActionUse.DEFERRED
        found = target_rows(tac_from_name("tac"), state)[0]
        self.assertEqual((found["canHit"], found["canKill"], found["steps"]), (0, False, None))

    def test_orders_are_reversed_and_nothing_else(self):
        targets = [row("P1", "main"), row("P3")]
        text, orders = render({"round": 2}, targets, None)
        back, reverse = render({"round": 2}, targets, None, "rev")
        self.assertEqual((orders, reverse), (["P1", "P3", "hold"], ["hold", "P3", "P1"]))
        first, second = json.loads(text), json.loads(back)
        self.assertEqual(first["targets"], second["targets"][::-1])
        self.assertEqual((first["situation"], first["memory"]), (second["situation"], second["memory"]))
        self.assertEqual(plan_schema(orders)["properties"]["plan"]["items"]["enum"], orders)

    def test_no_coordinates_scores_or_stage_on_the_screen(self):
        policy, fake = llm(lambda screen: ["P1", "P1", "P1"])
        _, state = play_turn(policy, battle(*FAR))
        policy.act(state)
        text = json.dumps(fake.calls)
        for word in ("cell", "total", "terms", "stage", "seed"):
            self.assertNotIn(word, text)
        self.assertEqual(set(fake.calls[-1]), {"situation", "targets", "memory", "orders"})

    def test_prompt(self):
        text = (ROOT / "prompts" / PROMPT_FILE).read_bytes().decode("utf-8")
        self.assertNotIn("\r", text)
        self.assertNotIn("wait", text)                          # 첫 눈 점검의 제자리 명령은 LLM에게 보이지 않는다
        for word in ("- hold:", "canHit", "canKill", "steps", "madeAtRound", "thisTurn", "nextTurn", "fallen", "ownLost", "hits"):
            self.assertIn(word, text)


class AnswerTests(unittest.TestCase):
    def test_read(self):
        orders = ["P1", "P2", "wait"]
        self.assertEqual(read_plan('{"aim": "가", "plan": ["P2", "P2", "P1"]}', orders), (["P2", "P2", "P1"], "가", ""))
        for raw, kind in (("P1", "parse"), ("[]", "parse"), ('{"plan": ["P1"]}', "plan"), ('{"plan": ["P1", "P1", "P4"]}', "plan"),
                          ('{"aim": "가"}', "plan")):
            self.assertEqual(read_plan(raw, orders), (None, "", kind), raw)

    def test_only_the_part_both_orders_say_is_the_plan(self):
        self.assertEqual(agreed(["P3", "P3", "P1"], ["P3", "P3", "P1"]), ["P3", "P3", "P1"])
        self.assertEqual(agreed(["P3", "P3", "P1"], ["P3", "P1", "P1"]), ["P3"])
        self.assertEqual(agreed(["P3", "P1", "P1"], ["P2", "P1", "P1"]), [])


class RulePlanTests(unittest.TestCase):
    def test_keeps_the_target_it_was_after(self):
        rows = [row("P1", "main", hit=3), row("P2", hit=1)]
        self.assertEqual(rule_plan(view_of(), rows, "P2"), ["P2", "P2", "P2"])
        self.assertEqual(rule_plan(view_of(), rows, None)[0], "P1")                       # 메인을 칠 수 있으면 메인
        self.assertEqual(rule_plan(view_of(), [row("P1", "main", hit=3), row("P2")], "P2")[0], "P1")      # 칠 수 없게 됐다
        self.assertEqual(rule_plan(view_of(), [row("P1", "main", hit=3)], "P2")[0], "P1")                 # 쓰러졌다

    def test_most_hitters_then_least_hp(self):
        rows = [row("P1", "main"), row("P2", hit=2, hp=12), row("P3", hit=2, hp=7), row("P4", hit=1, hp=1, kill=True)]
        self.assertEqual(rule_plan(view_of(), rows, None), ["P3", "P3", "P3"])
        rows[2]["canKill"] = True
        self.assertEqual(rule_plan(view_of(), rows, None), ["P3", "P1", "P1"])            # 이번 턴에 잡으면 다음은 메인

    def test_nobody_in_range(self):
        rows = [row("P1", "main", steps=6), row("P2", steps=4), row("P3", steps=None)]
        self.assertEqual(rule_plan(view_of(reachable=3), rows, None), ["hold", "P2", "P2"])
        self.assertEqual(rule_plan(view_of(reachable=2), rows, None), ["P2", "P2", "P2"])


class TurnTests(unittest.TestCase):
    def test_wait_moves_nobody_and_is_not_a_standoff(self):
        policy = tac_from_name("tac:plan:fix:wait")
        actions, state = play_turn(policy, battle(*FAR))
        self.assertEqual([type(a) for a in actions], [EndTurn])
        close = tac_from_name("tac:plan:fix:wait")
        sturdy = battle([(P_MAIN, (6, 5))], [(E_MAIN, (6, 6)), (E_HEAVY, (2, 12))])
        actions, state = play_turn(close, sturdy)
        self.assertEqual([type(a) for a in actions], [Attack, EndTurn])                   # 지금 칸에서 칠 수 있으면 친다
        # 이동하면 칠 수 있는데 명령으로 멈춘 턴은 대치 깨기에 세지 않는다
        held = tac_from_name("tac:plan:fix:wait")
        actions, state = play_turn(held, battle([(P_MAIN, (6, 5))], [(E_MAIN, (6, 8))]))
        self.assertEqual([type(a) for a in actions], [EndTurn])
        held.act(state)
        self.assertEqual(held._stall, 0)
        base = tac_from_name("tac")
        self.assertIsInstance(base.act(battle([(P_MAIN, (6, 5))], [(E_MAIN, (6, 8))])), Move)      # 룰이면 다가가서 친다

    def test_hold_closes_ranks_without_advancing_or_falling_back(self):
        state = battle([(P_MAIN, (6, 0))], [(E_MAIN, (6, 8)), (E_HEAVY, (1, 12)), (E_MAIN, (11, 10))])
        uids = [at(state, cell).uid for cell in ((6, 8), (1, 12), (11, 10))]
        gap = lambda a, b: abs(a[0] - b[0]) + abs(a[1] - b[1])
        foe = (6, 0)
        spread = lambda s: sum(gap(s.units[a].cell, s.units[b].cell) for a in uids for b in uids)
        actions, after = play_turn(tac_from_name("tac:plan:fix:hold"), state)
        self.assertGreaterEqual(sum(isinstance(a, Move) for a in actions), 2)
        self.assertLess(spread(after), spread(state))
        for uid in uids:
            before, now = gap(state.units[uid].cell, foe), gap(after.units[uid].cell, foe)
            self.assertLessEqual(now, before)                   # 물러나지 않는다
            self.assertGreaterEqual(now, 8)                     # 앞줄(여덟 걸음)보다 나가지 않는다
        self.assertEqual(after.units[uids[0]].cell, (6, 8))     # 앞줄은 버틴다

    def test_hold_still_attacks_and_a_lone_unit_stays(self):
        sturdy = battle([(P_MAIN, (6, 5))], [(E_MAIN, (6, 6)), (E_HEAVY, (2, 12))])
        actions, _ = play_turn(tac_from_name("tac:plan:fix:hold"), sturdy)
        self.assertTrue(any(isinstance(a, Attack) for a in actions))
        actions, _ = play_turn(tac_from_name("tac:plan:fix:hold"), battle([(P_MAIN, (6, 0))], [(E_MAIN, (6, 12))]))
        self.assertEqual([type(a) for a in actions], [EndTurn])

    def test_everyone_who_can_hit_the_target_hits_it(self):
        near = [(P_MAIN, (6, 5)), (P_RIDER, (6, 7))], [(E_MAIN, (6, 6)), (E_HEAVY, (7, 6))]
        for name, cell in (("P1", (6, 5)), ("P2", (6, 7))):
            state = battle(*near)
            uid = at(state, cell).uid
            before = {u.uid: u.hp for u in state.living(Side.PLAYER)}
            _, after = play_turn(tac_from_name(f"tac:plan:fix:{name}"), state)
            hurt = {u for u, hp in before.items() if after.units[u].hp < hp}
            self.assertEqual(hurt, {uid}, name)

    def test_a_unit_that_cannot_hit_the_target_goes_toward_it(self):
        spread = [(P_MAIN, (0, 2)), (P_RIDER, (12, 2))], [(E_MAIN, (6, 3))]
        columns = {}
        for name in ("P1", "P2"):
            state = battle(*spread)
            uid = at(state, (6, 3)).uid
            _, state = play_turn(tac_from_name(f"tac:plan:fix:{name}"), state)
            columns[name] = state.units[uid].cell
        gap = lambda cell, goal: abs(cell[0] - goal[0]) + abs(cell[1] - goal[1])
        self.assertLess(gap(columns["P1"], (0, 2)), gap(columns["P2"], (0, 2)))
        self.assertLess(gap(columns["P2"], (12, 2)), gap(columns["P1"], (12, 2)))

    def test_the_winning_move_comes_first(self):
        state = battle([(P_WEAK, (6, 5)), (P_RIDER, (6, 7))], [(E_MAIN, (6, 6))])
        for order in ("P2", "hold", "wait"):
            _, after = play_turn(tac_from_name(f"tac:plan:fix:{order}"), state)
            self.assertEqual(after.outcome.value, "enemy_win", order)

    def test_a_fixed_plan_skips_the_fallen(self):
        policy = tac_from_name("tac:plan:fix:P2-P2-P1")
        _, state = play_turn(policy, battle(*FAR))
        later = state.clone()
        next(u for u in later.units.values() if u.defn is P_RIDER).hp = 0
        policy.act(later)
        self.assertEqual([t["step"] for t in policy.turns], ["P2", "P1"])


class MemoryTests(unittest.TestCase):
    def test_the_plan_and_what_happened_are_shown_next_turn(self):
        near = [(P_MAIN, (6, 5)), (P_RIDER, (2, 0))], [(E_MAIN, (6, 6)), (E_HEAVY, (8, 12))]
        policy, fake = llm(lambda screen: ["P1", "P1", "P2"])
        state = battle(*near)
        before = at(state, (6, 5)).hp
        _, state = play_turn(policy, state)
        self.assertEqual(len(fake.calls), 2)                    # 한 적 턴에 두 번만 묻는다
        self.assertIsNone(fake.calls[0]["memory"])
        next(u for u in state.units.values() if u.defn is E_HEAVY).hp = 0      # 그사이 우리 중장이 쓰러졌다
        policy.act(state)
        memory = fake.calls[2]["memory"]
        first = policy.turns[0]["round"]
        self.assertEqual(memory["plan"], {"madeAtRound": first, "thisTurn": "P1", "nextTurn": "P2"})
        self.assertEqual(memory["fallen"], [])
        hurt = state.units[next(u.uid for u in state.units.values() if u.defn is P_MAIN)].hp
        self.assertLess(hurt, before)
        self.assertEqual(memory["log"], [{"round": first, "order": "P1", "ownLost": 1,
                                          "hits": [{"id": "P1", "hpBefore": before, "hpAfter": hurt}]}])
        self.assertEqual((policy.turns[1]["forecast"], policy.turns[1]["step"]), ("P1", "P1"))

    def test_a_split_answer_plays_the_base_rule_and_keeps_the_old_plan_on_the_screen(self):
        asked = []

        def answer(screen):
            asked.append(screen)
            if len(asked) <= 2:
                return ["P2", "P2", "P1"]
            return [screen["orders"][0]] * 3                    # 순서를 따라가는 답: 두 순서가 갈린다

        policy, fake = llm(answer)
        state = battle(*FAR)
        _, state = play_turn(policy, state)
        _, state = play_turn(policy, state)
        turn = policy.turns[1]
        self.assertEqual((turn["how"], turn["step"], turn["plan"], turn["forecast"]), ("disagree", None, [], "P2"))
        policy.act(state)
        memory = fake.calls[-1]["memory"]
        self.assertEqual(memory["plan"], {"madeAtRound": policy.turns[0]["round"], "thisTurn": "P1", "nextTurn": None})
        self.assertEqual([item["order"] for item in memory["log"]], ["P2", "none"])

    def test_a_plan_runs_out(self):
        answers = {0: ["P2", "P2", "P1"], 1: ["P2", "P1", "P1"]}
        calls = []

        def answer(screen):
            calls.append(screen)
            return answers[(len(calls) - 1) % 2] if len(calls) <= 2 else [screen["orders"][0]] * 3

        policy, fake = llm(answer)
        state = battle(*FAR)
        _, state = play_turn(policy, state)                     # 함께 말한 것은 이번 턴의 P2뿐이다
        self.assertEqual(policy.turns[0]["plan"], ["P2"])
        policy.act(state)
        self.assertIsNone(fake.calls[2]["memory"]["plan"])
        self.assertIsNone(policy.turns[1]["forecast"])

    def test_an_unreadable_answer_plays_the_base_rule(self):
        policy, fake = llm(lambda screen: "P1")
        policy.act(battle(*FAR))
        self.assertEqual((policy.turns[0]["how"], policy.step, dict(policy.errors), len(fake.calls)), ("error", None, {"parse": 1}, 1))

    def test_log_is_short_and_the_battle_starts_clean(self):
        policy, fake = llm(lambda screen: ["P1", "P1", "P1"])
        state = battle(*FAR)
        for _ in range(5):
            _, state = play_turn(policy, state)
        self.assertEqual(len(fake.calls[-1]["memory"]["log"]), 3)
        policy.begin_battle(2)
        self.assertIsNone(policy.memory())

    def test_same_screen_is_asked_once(self):
        policy, fake = llm(lambda screen: ["P1", "P1", "P1"], AnswerCache(None))
        policy.act(battle(*FAR))
        again = TacPlanPolicy("llm", runner=fake, cache=policy.asker.cache)
        again.act(battle(*FAR))
        self.assertEqual((len(fake.calls), again.plan_stats["cached"], again.step), (2, 2, "P1"))

    def test_files_in_the_run_folder(self):
        with tempfile.TemporaryDirectory() as folder:
            policy, _ = llm(lambda screen: ["P1", "P2", "P1"])
            policy.attach_run(Path(folder), "T", "rush")
            policy.begin_battle(7)
            policy.act(battle(*FAR))
            found = sorted(p.name for p in Path(folder).iterdir())
            raw = (Path(folder) / "tac_plan.jsonl").read_bytes()
            run = json.loads((Path(folder) / "tac_plan_run.json").read_text(encoding="utf-8"))
        self.assertEqual(found, ["tac_decisions.jsonl", "tac_plan.jsonl", "tac_plan_requests.jsonl", "tac_plan_run.json"])
        self.assertNotIn(b"\r", raw)
        turn = json.loads(raw.decode("utf-8").splitlines()[0])
        self.assertEqual((turn["stage"], turn["seed"], turn["plan"], turn["aims"]), ("T", 7, ["P1", "P2", "P1"], ["시험", "시험"]))
        self.assertEqual(run["enemy-tac:plan:llm"]["promptSha256"], policy.asker.system_sha256)


class BattleTests(unittest.TestCase):
    def test_without_an_order_the_game_is_the_base_rule_game(self):
        # 두 순서의 답이 늘 갈리면 명령이 없다: 기준 tac과 한 수도 다르지 않아야 한다(층이 룰을 건드리지 않는다).
        assets = GameAssets()
        stage = assets.stage("Combat_LD_P22")
        base, base_actions = run_battle(stage, assets, make_player_policy("rush"), make_enemy_policy("tac"), 113, 20, True)
        policy, fake = llm(lambda screen: [screen["orders"][0]] * 3)
        same, same_actions = run_battle(stage, assets, make_player_policy("rush"), policy, 113, 20, True)
        self.assertEqual((base.outcome, base.rounds), (same.outcome, same.rounds))
        self.assertEqual(base_actions, same_actions)
        self.assertEqual(policy.plan_stats["disagree"], policy.plan_stats["turns"])
        self.assertGreater(len(fake.calls), 0)

    def test_real_stages_run_to_the_end(self):
        assets = GameAssets()
        for name in ("tac:plan:rule", "tac:plan:fix:P4-P4-P1", "tac:plan:fix:wait-P1", "tac:plan:fix:hold-P1"):
            policy = make_enemy_policy(name)
            record, _ = run_battle(assets.stage("Combat_LD_P22"), assets, make_player_policy("rush"), policy, 113)
            self.assertIn(record.outcome, ("player_win", "enemy_win", "timeout"), name)
            self.assertFalse([note for note in record.anomalies if "행동이" in note], name)
            summary = policy.battle_summary()["plan"]
            self.assertGreater(summary["turns"], 0)
            self.assertEqual(summary["turns"], summary["foe"] + summary["hold"] + summary["wait"] + summary["none"])

    def test_a_fake_llm_plans_a_real_stage(self):
        assets = GameAssets()

        def answer(screen):                                     # 남은 체력이 가장 적은 상대를 잡고 메인으로
            weakest = min(screen["targets"], key=lambda item: (item["hp"], item["id"]))["id"]
            return [weakest, weakest, "P1"]

        policy = planner_from_name("tac:plan:llm", runner=FakeRunner(answer), cache=AnswerCache(None))
        record, _ = run_battle(assets.stage("Combat_LD_P22"), assets, make_player_policy("plan8:c1"), policy, 113)
        self.assertFalse([note for note in record.anomalies if "행동이" in note])
        summary = policy.battle_summary()["plan"]
        self.assertEqual((summary["adopted"], summary["foe"]), (summary["turns"], summary["turns"]))


if __name__ == "__main__":
    unittest.main()
