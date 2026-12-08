"""게임 Core의 새 룰과 시뮬레이터 `tac`을 맞대 보는 도구(tools/core_tac_compare.py)의 시험.

설계 docs/2026-12-08-tac-core-port-design.md FP13. Core의 내보내기 없이 볼 수 있는 것만 본다:
턴 상태를 기록 꼴로 옮기고 되돌리기, 후보 기록의 견줌, 묶음 가르기, 그리고 시뮬레이터가 스스로 남긴 기록을
"Core가 적은 줄"로 삼아 도구에 넣었을 때 모든 줄이 같다고 나오는지(도구의 턴 상태 맞추기가 정책의 흐름과 같은지).
"""

from __future__ import annotations

from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))
sys.path.insert(0, str(ROOT / "tools"))

import core_tac_compare as tool  # noqa: E402
from sim.assets import GameAssets  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.rules import Attack, EndTurn, Move  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.tac_ai import TacPolicy, tac_from_name  # noqa: E402


class Recorder(TacPolicy):
    """결정마다 결정 전의 턴 상태 · 판 · 낸 행동 · 기록을 남기는 `tac`. Core의 결정 내보내기가 적는 것과 같은 꼴이다."""

    def __init__(self, base: TacPolicy, persona: str):
        super().__init__(base.config, base.side, base.label)
        self.persona = persona
        self.lines: list[dict] = []
        self._depth = 0
        self._pre = None

    def _act(self, state):
        if self._depth == 0:                    # 한 번 더 묻기는 _act가 자신을 다시 부른다. 바깥 호출에서만 적는다
            self._pre = (tool.turn_state(self), state.clone(), dict(self._waiting))
        self._depth += 1
        try:
            return super()._act(state)
        finally:
            self._depth -= 1

    def act(self, state):
        action = super().act(state)
        pre, board, waiting = self._pre
        held = [uid for uid, moves in self._waiting.items() if waiting.get(uid) != moves]
        last = self.last_decision
        ended = isinstance(action, EndTurn)
        self.lines.append({"round": state.round, "board": board, "action": tool.action_tuple(action), "record": {
            "persona": self.persona, "state": pre, "held": held, "how": "end" if ended else last["how"],
            "unit": 0 if ended else last["uid"], "options": 0 if ended else last["options"],
            "win": False if ended else last["win"], "chosen": None if ended else last["chosen"],
            "rule": None if ended else last["rule"], "top": [] if ended else last["top"]}})
        return action


class TurnStateTests(unittest.TestCase):
    STATE = {"done": [5, 3], "pending": [{"uid": 7, "aim": [4, 1]}, {"uid": 6, "aim": "Up"}],
             "waiting": [{"uid": 9, "moves": 2}, {"uid": 8, "moves": 0}], "asked": [8], "moves": 3, "could": True,
             "struck": False, "stall": 2}

    def test_state_round_trip(self):
        policy = tac_from_name("tac")
        tool.set_turn_state(policy, 4, self.STATE)
        self.assertEqual(policy._turn, 4)
        self.assertEqual(policy._pending, {6: Attack(6, "Up"), 7: Attack(7, (4, 1))})
        self.assertEqual(policy._waiting, {8: 0, 9: 2})
        self.assertEqual(policy.will(), 100 + 200)                       # 대치 수 2 → 공격 의지 +200
        self.assertEqual(tool.turn_state(policy), tool.normal_state(self.STATE))
        self.assertEqual(tool.state_diffs(self.STATE, tool.turn_state(policy)), [])

    def test_state_diffs_name_the_fields(self):
        other = tool.normal_state(self.STATE)
        other["done"] = [3]
        other["stall"] = 0
        self.assertEqual(tool.state_diffs(self.STATE, other), ["done", "stall"])

    def test_next_stall(self):
        self.assertEqual(tool.next_stall({"stall": 2, "could": True, "struck": False}), 3)
        self.assertEqual(tool.next_stall({"stall": 2, "could": True, "struck": True}), 0)
        self.assertEqual(tool.next_stall({"stall": 2, "could": False, "struck": False}), 0)
        self.assertEqual(tool.fresh_turn(3)["stall"], 3)


class RecordTests(unittest.TestCase):
    OPTION = {"cell": [3, 8], "move": True, "aim": [6, 6], "attack": True, "total": 716,
              "terms": {"gain": 519, "will": 100, "next": 260, "loss": -263, "together": 0, "advance": 0, "place": 100},
              "facts": {"hits": [[6, 11, False], [7, 5, False]], "reach": 1, "lost": 778, "lethal": False, "shared": 1,
                        "strikeNext": True}}

    def test_same_option_has_no_diffs(self):
        swapped = {**self.OPTION, "facts": {**self.OPTION["facts"], "hits": [[7, 5, False], [6, 11, False]]}}
        self.assertEqual(tool.option_diffs(self.OPTION, swapped), [])
        self.assertEqual(tool.option_diffs(None, None), [])

    def test_diffs_name_the_fields(self):
        other = {**self.OPTION, "total": 700, "terms": {**self.OPTION["terms"], "loss": -279},
                 "facts": {**self.OPTION["facts"], "lost": 800}}
        self.assertEqual(tool.option_diffs(self.OPTION, other), ["total", "terms.loss", "facts.lost"])
        self.assertEqual(tool.option_diffs(self.OPTION, None), ["missing"])

    def test_buckets(self):
        self.assertEqual(tool.bucket_of({"taunt": 0}, {"how": "rule"}, []), "main")
        self.assertEqual(tool.bucket_of({"taunt": 0}, {"how": "fallback"}, ["시뮬레이터에 없는 환경 Fumarole"]), "fallback")
        self.assertEqual(tool.bucket_of({"taunt": 12}, {"how": "rule"}, []), "outside")
        self.assertEqual(tool.bucket_of({"taunt": 0}, {"how": "rule"}, ["시뮬레이터에 없는 환경 Fumarole"]), "outside")
        self.assertEqual(tool.bucket_of({"taunt": 0}, {"how": "rule"}, ["능력치 다름 X#3: …"]), "main")

    def test_a_line_with_a_haboob_area_is_outside(self):
        """12-08 Q-F6: 하붑 영역이 있는 줄은 outside다. 영역이 비었거나 줄에 적히지 않았으면 처음 정한 묶음 그대로다."""
        storm = frozenset({(1, 2)})
        self.assertEqual(tool.bucket_of({"taunt": 0}, {"how": "rule"}, [], storm), "outside")
        self.assertEqual(tool.bucket_of({"taunt": 0}, {"how": "rule"}, [], frozenset()), "main")
        self.assertEqual(tool.bucket_of({"taunt": 0}, {"how": "rule"}, [], None), "main")
        self.assertEqual(tool.bucket_of({"taunt": 0}, {"how": "fallback"}, [], storm), "fallback")
        self.assertEqual(tool.bucket_of({"taunt": 0}, {"how": "rule"}, [], storm, overlaid=True), "main")   # 진단 실행

    def test_a_line_with_a_gimmick_forecast_is_outside(self):
        """설계 §12 GH8: 게임 쪽 판만 기믹을 읽는다. 후보 칸에 기믹 손실이 있은 세션의 줄은 outside다."""
        hit = {"how": "rule", "gimmick": {"cells": 3, "doomed": 1}}
        clear = {"how": "rule", "gimmick": {"cells": 0, "doomed": 0}}
        self.assertEqual(tool.gimmick_cells(hit), 3)
        self.assertEqual(tool.gimmick_cells(clear), 0)
        self.assertEqual(tool.gimmick_cells({"how": "rule"}), 0)        # 기믹 읽기가 없던 내보내기, 예보가 없는 세션
        self.assertEqual(tool.gimmick_cells(None), 0)
        self.assertEqual(tool.bucket_of({"taunt": 0}, hit, []), "outside")
        self.assertEqual(tool.bucket_of({"taunt": 0}, clear, []), "main")
        self.assertEqual(tool.bucket_of({"taunt": 0}, {"how": "fallback", "gimmick": {"cells": 3, "doomed": 0}}, []), "fallback")
        self.assertEqual(tool.bucket_of({"taunt": 0}, hit, [], frozenset(), overlaid=True), "outside")   # 하붑 진단과는 따로다

    def test_classify(self):
        self.assertEqual(tool.classify(("move", 3, (1, 2)), ("move", 3, (1, 2))), "same")
        self.assertEqual(tool.classify(("move", 3, (1, 2)), ("move", 3, (1, 3))), "endpoint")
        self.assertEqual(tool.classify(("attack", 3, (1, 2)), ("attack", 3, "Up")), "aim")
        self.assertEqual(tool.classify(("attack", 3, (1, 2)), ("move", 3, (1, 2))), "kind")
        self.assertEqual(tool.classify(("attack", 3, (1, 2)), ("attack", 4, (1, 2))), "actor")
        self.assertEqual(tool.classify(("end", 0, None), ("move", 3, (1, 2))), "core_ends")
        self.assertEqual(tool.classify(("move", 3, (1, 2)), ("end", 0, None)), "sim_ends")


class HaboobTests(unittest.TestCase):
    """하붑(모래폭풍) 영역 읽기와, 게임의 하붑 조준 규칙을 시뮬레이터에 덧씌우는 진단(HaboobRule)."""

    def test_area_of_a_line(self):
        self.assertIsNone(tool.haboob_area({}))                                  # 12-08 첫 내보내기: 칸이 없다
        self.assertEqual(tool.haboob_area({"haboob": None}), frozenset())        # 기믹이 없는 판
        self.assertEqual(tool.haboob_area({"haboob": {"phase": "Active", "cells": [[1, 2], [3, 4]]}}),
                         frozenset({(1, 2), (3, 4)}))

    def test_rule_rejects_a_cell_aim_across_the_edge(self):
        import sim.rules as rules
        import sim.tac_ai as tac_ai
        assets = GameAssets()
        recorder = Recorder(tac_from_name("tac"), "none")
        run_battle(assets.stage("Combat_LD_P22"), assets, make_player_policy("rush"), recorder, 9)
        line = next(line for line in recorder.lines
                    if line["action"][0] == "attack" and isinstance(line["action"][2], tuple))
        state, (_, uid, aim) = line["board"], line["action"]
        unit = state.units[uid]
        original = rules.resolve_attack
        rule = tool.HaboobRule()
        rule.install()
        try:
            self.assertIs(tac_ai.resolve_attack, rules.resolve_attack)
            self.assertTrue(rules.resolve_attack(state, unit, aim).hits)             # 영역이 없으면 그대로
            rule.area = frozenset({unit.cell})
            with self.assertRaises(rules.RuleError):                                 # 공격자만 영역 안
                rules.resolve_attack(state, unit, aim)
            rule.area = frozenset({unit.cell, aim})
            self.assertTrue(rules.resolve_attack(state, unit, aim).hits)             # 둘 다 영역 안
            rule.area = frozenset({aim})
            self.assertEqual(rules.legal_attacks(state, unit), [a for a in rules.legal_attacks(state, unit)
                                                                if a[0].aim != aim])   # 조준 칸만 영역 안이면 목록에서 빠진다
        finally:
            rule.remove()
        self.assertIs(rules.resolve_attack, original)
        self.assertIs(tac_ai.resolve_attack, original)


class SelfCompareTests(unittest.TestCase):
    """시뮬레이터가 스스로 남긴 줄을 도구에 넣으면 모든 줄이 같다. 턴 상태를 줄마다 맞추는 것이 정책의 흐름을 바꾸지 않는다."""

    @classmethod
    def setUpClass(cls):
        cls.assets = GameAssets()

    def play(self, stage: str, name: str, persona: str, seed: int) -> list[dict]:
        recorder = Recorder(tac_from_name(name), persona)
        run_battle(self.assets.stage(stage), self.assets, make_player_policy("rush"), recorder, seed)
        return recorder.lines

    def check(self, stage: str, name: str, persona: str, seed: int) -> dict:
        lines = self.play(stage, name, persona, seed)
        policy = tac_from_name(name)
        seen = {"lines": len(lines), "moves": 0, "attacks": 0, "ends": 0, "held": 0, "continued": 0}
        previous = None
        for line in lines:
            record = line["record"]
            if previous is not None:            # Core의 상태 관리 확인과 같은 식
                if previous["round"] == line["round"] and previous["action"][0] != "end":
                    self.assertEqual(tool.state_diffs(record["state"], previous["post"]), [])
                else:
                    self.assertEqual(tool.state_diffs(record["state"], tool.fresh_turn(tool.next_stall(previous["post"]))), [])
            found = tool.compare_decision(policy, line["board"], line["action"], record)
            self.assertEqual(found["result"], "same", (stage, line["round"], found["core"], found["sim"]))
            self.assertTrue(found["held"])
            if line["action"][0] != "end":
                self.assertEqual((found["chosen"], found["rule"], found["options"], found["win"], found["how"]),
                                 ([], [], True, True, True))
            seen["moves"] += line["action"][0] == "move"
            seen["attacks"] += line["action"][0] == "attack"
            seen["ends"] += line["action"][0] == "end"
            seen["held"] += len(record["held"])
            seen["continued"] += record["how"] == "continued"
            previous = {"round": line["round"], "action": line["action"], "post": found["post"]}
        return seen

    def test_every_line_of_a_battle_matches_itself(self):
        seen = self.check("Combat_LD_P22", "tac", "none", 9)
        self.assertGreater(seen["moves"], 10)
        self.assertGreater(seen["attacks"], 5)
        self.assertGreater(seen["ends"], 3)
        self.assertGreater(seen["continued"], 0)           # 이동 뒤에 남겨 둔 공격을 잇는 줄이 들어 있다

    def test_personas_match_themselves(self):
        for name, persona in (("tac:reckless", "reckless"), ("tac:cautious", "cautious")):
            seen = self.check("Combat_LD_P30", name, persona, 9)
            self.assertGreater(seen["lines"], 20, name)

    def test_recorder_does_not_change_the_battle(self):
        plain, _ = run_battle(self.assets.stage("Combat_LD_P22"), self.assets, make_player_policy("rush"),
                              tac_from_name("tac"), 9)
        recorder = Recorder(tac_from_name("tac"), "none")
        recorded, _ = run_battle(self.assets.stage("Combat_LD_P22"), self.assets, make_player_policy("rush"), recorder, 9)
        self.assertEqual((plain.outcome, plain.rounds), (recorded.outcome, recorded.rounds))
        kinds = {line["action"][0] for line in recorder.lines}
        self.assertEqual(kinds, {"move", "attack", "end"})
        self.assertTrue(all(isinstance(line["record"]["state"]["moves"], int) for line in recorder.lines))
        self.assertIsInstance(Move(1, ((0, 0), (0, 1))), Move)


if __name__ == "__main__":
    unittest.main()
