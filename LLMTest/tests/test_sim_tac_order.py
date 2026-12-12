"""기동 명령의 명령문 · 화면 · 답(sim/tac_order.py)의 시험. docs/2026-12-11-commander-order-vocabulary.md, Phase MT-e.

LLM은 쓰지 않는다. 판과 유닛은 test_sim_tac_cmd.py의 것을 쓴다.
"""

from __future__ import annotations

import json
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
sys.path.insert(0, str(Path(__file__).resolve().parent))

from test_sim_tac_cmd import E_HEAVY, E_MAIN, FAR, P_MAIN, at, battle  # noqa: E402
from sim.assets import GameAssets  # noqa: E402
from sim.main_focus import initial_state  # noqa: E402
from sim.rules import EndTurn, apply  # noqa: E402
from sim.state import ActionUse  # noqa: E402
from sim.tac_ai import tac_from_name  # noqa: E402
from sim.tac_order import PROMPT_FILE, WORDS, agreed, build, facts, orders_for, plan_schema, read_plan, render, word  # noqa: E402


def formation(units=4, base=0):
    return {"unitsThatCanAct": units, "playersThatCanReachHeadquarters": base}


class FactTests(unittest.TestCase):
    def test_far_apart(self):
        found = facts(tac_from_name("tac"), battle(*FAR))
        self.assertEqual((found["unitsThatCanAct"], found["justArrived"], found["inPlayersReach"], found["canStepOutOfReach"]), (2, 0, 0, 0))
        self.assertIsNone(found["playersThatCanReachHeadquarters"])                 # 이 판에는 본진이 없다
        self.assertEqual(found["sturdiest"], {"kind": "heavy", "hp": 25, "maxHp": 25, "hpIfAllPlayersHitIt": found["sturdiest"]["hpIfAllPlayersHitIt"]})
        self.assertLess(found["sturdiest"]["hpIfAllPlayersHitIt"], 25)

    def test_reach_and_the_way_out(self):
        # 플레이어 메인은 세 칸 걸어 두 칸 앞까지 친다(앞이 막혀 옆으로 돌면 넷째 줄까지). 바로 앞의 유닛은 한 번 이동으로 못 벗어나고,
        # 가장자리의 유닛은 벗어난다
        state = battle([(P_MAIN, (6, 0))], [(E_MAIN, (6, 1)), (E_HEAVY, (6, 4))])
        found = facts(tac_from_name("tac"), state)
        self.assertEqual((found["inPlayersReach"], found["canStepOutOfReach"]), (2, 1))
        self.assertEqual(found["frontToRear"], 3)

    def test_a_unit_that_just_arrived(self):
        state = battle(*FAR)
        at(state, (8, 12)).use = ActionUse.DEFERRED
        found = facts(tac_from_name("tac"), state)
        self.assertEqual((found["unitsThatCanAct"], found["justArrived"], found["frontToRear"]), (1, 1, 0))
        self.assertEqual(found["sturdiest"]["kind"], "main")

    def test_a_real_stage_counts_the_headquarters(self):
        GameAssets()
        state = apply(initial_state({"stage": "Combat_LD_P22", "seed": 113}), EndTurn())
        view, found = build(tac_from_name("tac"), state)
        self.assertIsInstance(found["playersThatCanReachHeadquarters"], int)
        self.assertEqual(view["objective"]["threatened"], found["playersThatCanReachHeadquarters"] > 0)
        self.assertEqual(view["nextPlayerTurn"]["reachable"], found["inPlayersReach"])


class OrderTests(unittest.TestCase):
    def test_offered_orders(self):
        self.assertEqual(orders_for(formation()), ["assault", "regroup 2", "regroup 3", "regroup 4", "withdraw 2", "withdraw 3", "withdraw 4",
                                                   "lure", "guard"])
        self.assertEqual(orders_for(formation(units=2, base=None)), ["assault", "regroup 2", "withdraw 2", "lure"])
        self.assertEqual(orders_for(formation(units=1)), ["assault", "guard"])

    def test_screen(self):
        view, found = build(tac_from_name("tac"), battle(*FAR))
        text, orders = render(view, found, None)
        back, reverse = render(view, found, None, "rev")
        self.assertEqual(orders, reverse[::-1])
        self.assertEqual(json.loads(text)["situation"], json.loads(back)["situation"])
        self.assertEqual(set(json.loads(text)), {"situation", "formation", "memory", "orders"})
        for name in ("cell", "total", "terms", "stage", "seed", "targets", "\"P1\""):
            self.assertNotIn(name, text)
        self.assertEqual(plan_schema(orders)["properties"]["plan"]["items"]["enum"], orders)

    def test_read(self):
        orders = orders_for(formation())
        self.assertEqual(read_plan('{"aim": "a", "plan": ["withdraw 3", "assault"]}', orders), (["withdraw 3", "assault"], "a", ""))
        self.assertEqual(read_plan('{"aim": "a", "plan": ["regroup 2", "regroup 4", "assault"]}', orders)[0], ["regroup 2", "assault"])
        self.assertEqual(read_plan('{"aim": "a", "plan": ["assault", "assault"]}', orders)[0], ["assault"])
        for raw, kind in (("x", "parse"), ("[]", "parse"), ('{"plan": []}', "plan"), ('{"plan": ["charge"]}', "plan"), ('{"aim": "a"}', "plan"),
                          ('{"plan": ["lure", "guard", "lure", "guard"]}', "plan")):
            self.assertEqual(read_plan(raw, orders), (None, "", kind), raw)

    def test_the_part_both_orders_say(self):
        self.assertEqual(agreed(["withdraw 3", "assault"], ["withdraw 2", "assault"]), ["withdraw 2", "assault"])
        self.assertEqual(agreed(["lure", "assault"], ["lure", "guard"]), ["lure"])
        self.assertEqual(agreed(["assault"], ["lure", "assault"]), [])
        self.assertEqual(word("regroup 4"), "regroup")

    def test_prompt(self):
        text = (ROOT / "prompts" / PROMPT_FILE).read_bytes().decode("utf-8")
        self.assertNotIn("\r", text)
        for name in WORDS:
            self.assertRegex(text, rf"\n- {name}( N)?: ")
        _, found = build(tac_from_name("tac"), battle(*FAR))
        for field in (*found, *found["sturdiest"]):
            self.assertIn(field, text)
        for tip in ("when you", "tends to", "pay off", "should use", "best when"):      # 언제 쓰라는 말은 넣지 않는다
            self.assertNotIn(tip, text.lower())


if __name__ == "__main__":
    unittest.main()
