"""게임 Core의 LLM 고르는 층(Assets/ResearchEnemyPlanner/Tac/TacScreen · TacPicker · TacPrompts · TacFakeOracle)과 시뮬레이터를 잇는 것의 시험.

설계 docs/2026-12-09-tac-llm-unity-design.md (FU2 · FU9, §5의 U2 · U3). Core를 빌드하거나 돌리지 않고 볼 수 있는 것만 본다:
  1. 지시문 상수(TacPrompts.cs)의 글자가 지시문 파일 · 고정한 SHA256과 같은가.
  2. 하네스가 읽는 기대값 파일(core_port/harness/tac_llm_cases.json)이 시뮬레이터의 함수가 내는 값과 같은가.
     그 파일로 하네스(tacllm 모드)가 Core의 답 형식 글자 · 답 읽기 · 가짜 묻는 길을 견준다.
  3. 견줌 도구(tools/core_tac_compare.py)의 가짜 묻는 길과 고르는 층 견줌: 시뮬레이터가 스스로 남긴 기록을 "Core가 적은 줄"로 삼아
     도구에 넣었을 때 모든 줄 · 고르는 층의 줄 · 화면 글자가 같다고 나오는가.
  4. 종류 값 둘이 연결 줄과 도구의 목록에 모두 들어 있는가.

기대값 파일을 다시 만들 때: python LLMTest/tests/test_core_tac_llm.py --write-cases
"""

from __future__ import annotations

import hashlib
import json
from pathlib import Path
import re
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
REPO = ROOT.parent
sys.path.insert(0, str(ROOT))
sys.path.insert(0, str(ROOT / "tools"))

import core_tac_compare as tool  # noqa: E402
import core_tac_harness as harness  # noqa: E402
from sim.assets import GameAssets  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.rules import EndTurn  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.tac_ai import tac_from_name  # noqa: E402

# 기준은 시뮬레이터의 고르는 층(sim/tac_llm.py · sim/llm_policy.py)과 지시문 파일이다. 그것들이 없는 체크아웃에서는 견줄 것이 없어 건너뛴다.
try:
    from sim.llm_policy import answer_schema, read_answer  # noqa: E402
    from sim.tac_llm import MAX_GROUPS, PROMPT_FILES, PROMPTS  # noqa: E402
except ImportError as error:
    raise unittest.SkipTest(f"시뮬레이터의 고르는 층이 이 체크아웃에 없습니다: {error}")
if not all((PROMPTS / name).is_file() for name in PROMPT_FILES.values()):
    raise unittest.SkipTest("지시문 파일(LLMTest/prompts/battle.tac.v2.*.txt)이 이 체크아웃에 없습니다")

TAC = REPO / "Assets" / "ResearchEnemyPlanner" / "Tac"
CASES = ROOT / "core_port" / "harness" / "tac_llm_cases.json"
PINNED = {"reckless": "12a307de856f99a028005c235f70aaaa5b97455efc0ecdb8fd36e9cfbdea8b25",     # RB-e 문서 §10.6
          "cautious": "b35472dc37f2b3823019d7ac740b9fd14402b645dab1ccf694714dc405d018bc"}


# ---------------------------------------------------------------- 기대값 파일
def candidate(action, hits, before, after, attackers, loss, die, blast, strike) -> dict:
    return {"action": action, "hits": hits, "stepsToAttackCell": {"before": before, "after": after},
            "nextPlayerTurn": {"attackers": attackers, "expectedHpLoss": loss, "canDie": die},
            "alliesInSameBlast": blast, "canStrikeNextTurn": strike}


HIT = [{"target": "P1", "hpBefore": 30, "hpAfter": 24, "falls": False}]
SCREENS = {
    # 덜 맞는 쪽과 앞서는 쪽이 다른 후보를 고르는 화면
    "plain": [candidate("wait", [], 3, 3, 0, 0, False, 0, False), candidate("move", [], 3, 1, 1, 5, False, 0, True),
              candidate("move_attack", HIT, 3, 0, 2, 9, True, 1, True)],
    # 두 규칙의 열쇠가 모두 같은 후보 둘: 사실 글자의 순서로 깬다("alliesInSameBlast":0이 1보다 앞이다)
    "ties": [candidate("move", [], 4, 2, 1, 5, False, 1, True), candidate("move", [], 4, 2, 1, 5, False, 0, True),
             candidate("wait", [], 4, 4, 2, 7, False, 0, False)],
    # 걸음을 모르는 후보(null)는 앞서는 쪽에서 맨 뒤다. 죽을 수 있는 후보는 덜 맞는 쪽에서 맨 뒤다
    "unknown": [candidate("wait", [], None, None, 0, 0, True, 0, False), candidate("move", [], None, 0, 3, 12, False, 0, True),
                candidate("move", [], None, 5, 0, 0, False, 2, False), candidate("attack", HIT, None, None, 1, 3, False, 0, False)],
}


def screen_text(name: str, reverse: bool = False) -> str:
    """시험용 화면 글자(시뮬레이터의 View.render와 같은 꼴: 빈칸 없는 JSON, 별칭은 보이는 순서대로)."""
    groups = SCREENS[name][::-1] if reverse else SCREENS[name]
    header = {"self": {"unit": "Unit_Akimbo", "kind": "heavy", "hp": 20, "maxHp": 25},
              "players": [{"n": "P1", "unit": "Unit_Cowboy", "kind": "cannon", "main": True, "hp": 30, "maxHp": 30}], "allies": []}
    candidates = [{"id": f"c{place + 1}", **facts} for place, facts in enumerate(groups)]
    return json.dumps({**header, "candidates": candidates}, ensure_ascii=False, separators=(",", ":"))


ANSWERS = [
    '{"scores":[9,1],"choice":"c1"}', '{"scores": [9, 1], "choice": "c2", "reason": "가까운 쪽"}',
    ' \n\t{"choice":"c1","scores":[0,10]}\r\n', '{"scores":[-0,10],"choice":"c2"}', '{"scores":[9,1],"choice":"\\u0063\\u0031"}',
    '{"scores":[1,1],"scores":[9,1],"choice":"c9","choice":"c1"}', '{"scores":[9,1],"choice":"c1","extra":{"a":[1,2,{"b":null}]}}',
    tool.GARBAGE, "", None, "[1,2]", "7", '"c1"', "null", '{"scores":[9,1],"choice":"c1"} x', '{"scores":[9,1],"choice":"c1",}',
    "{'scores':[9,1],'choice':'c1'}", '﻿{"scores":[9,1],"choice":"c1"}', '{"scores":[9,1],"choice":"c\t1"}',
    '{"scores":[9,1],"choice":"c1"', '{"scores":[9,01],"choice":"c1"}', '{"scores":[9,1],"choice":"\\x"}',
    '{"scores":[9],"choice":"c1"}', '{"scores":[9,1,1],"choice":"c1"}', '{"scores":[9,11],"choice":"c1"}',
    '{"scores":[9,-1],"choice":"c1"}', '{"scores":[9,1.0],"choice":"c1"}', '{"scores":[9,1e0],"choice":"c1"}',
    '{"scores":[9,true],"choice":"c1"}', '{"scores":[9,"1"],"choice":"c1"}', '{"scores":[9,null],"choice":"c1"}',
    '{"scores":[9,NaN],"choice":"c1"}', '{"scores":[9,Infinity],"choice":"c1"}', '{"scores":[9,-Infinity],"choice":"c1"}',
    '{"scores":[9,123456789012345678901234567890],"choice":"c1"}', '{"scores":{"0":9},"choice":"c1"}', '{"choice":"c1"}',
    '{"scores":[9,1],"choice":"c3"}', '{"scores":[9,1]}', '{"scores":[9,1],"choice":1}', '{"scores":[9,1],"choice":["c1"]}',
    '{"scores":[9,1],"choice":null}', '{"scores":[9,1],"choice":"C1"}',
]


_UNIT_NAMES: list | None = None


def unit_names() -> list[dict]:
    """유닛 키(EntityKey 열거 이름)마다 시뮬레이터가 화면에 적는 이름. 시뮬레이터의 유닛 이름은 유닛 에셋의 파일 이름이다.
    같은 키의 에셋이 여럿이면 열거 이름과 같은 에셋의 이름을 쓴다(Core는 키만 알아 가를 수 없다. assets에 모두 적는다)."""
    global _UNIT_NAMES
    if _UNIT_NAMES is None:
        import core_compare as tools
        defs = tools.Definitions(GameAssets())
        by_value = {value: name for name, value in defs.keys.items()}
        rows = []
        for key, found in sorted(defs._scan().items()):
            names = sorted(defn.name for defn in found)
            enum = by_value[key]
            rows.append({"key": enum, "name": enum if enum in names else names[0], "assets": names})
        _UNIT_NAMES = rows
    return _UNIT_NAMES


def expected_cases() -> dict:
    """하네스가 Core와 견주는 기대값. 모두 시뮬레이터의 함수(답의 형식, 답 읽기)와 견줌 도구의 가짜 묻는 길이 낸 값이다."""
    schemas = [{"count": count, "reason": reason,
                "text": json.dumps(answer_schema([f"c{i + 1}" for i in range(count)], reason), ensure_ascii=False,
                                   separators=(",", ":"))}
               for count in (1, 2, 3, MAX_GROUPS) for reason in (False, True)]
    answers = []
    for raw in ANSWERS:
        scores, choice, kind = read_answer(raw, ["c1", "c2"])
        answers.append({"raw": raw, "aliases": ["c1", "c2"], "kind": kind, "choice": choice, "scores": scores})
    fakes = []
    for name in SCREENS:
        for reverse in (False, True):
            user = screen_text(name, reverse)
            for rule in ("safest", "boldest", "first", "garbage", "mixed"):
                for reason in (False, True):
                    aliases = [f"c{i + 1}" for i in range(len(SCREENS[name]))]
                    fakes.append({"name": f"{name}{'-rev' if reverse else ''}{'-reason' if reason else ''}", "rule": rule,
                                  "user": user, "schema": json.dumps(answer_schema(aliases, reason), separators=(",", ":")),
                                  "content": tool.fake_answer(rule, user, reason)})
    return {"about": "하네스 tacllm 모드가 Core의 글자를 견주는 기대값. LLMTest/tests/test_core_tac_llm.py가 만들고 시뮬레이터와 견준다. "
                     "손으로 고치지 않는다.", "schemas": schemas, "answers": answers, "fakes": fakes,
            "names": [{"key": row["key"], "name": row["name"]} for row in unit_names()]}


def cases_bytes() -> bytes:
    return (json.dumps(expected_cases(), ensure_ascii=False, indent=1) + "\n").encode("utf-8")


class CasesFileTests(unittest.TestCase):
    def test_the_file_is_what_the_simulator_says(self):
        self.assertTrue(CASES.exists(), "기대값 파일이 없습니다. python LLMTest/tests/test_core_tac_llm.py --write-cases")
        self.assertEqual(CASES.read_bytes(), cases_bytes())

    def test_the_cases_cover_every_kind_of_answer(self):
        kinds = {case["kind"] for case in expected_cases()["answers"]}
        self.assertEqual(kinds, {"", "parse", "scores", "choice"})


# ---------------------------------------------------------------- 화면의 유닛 이름
class ScreenNameTests(unittest.TestCase):
    """운영 스테이지에서 화면이 유닛 이름 하나 때문에 갈렸다(설계 문서 §9.3). Core의 이름 표가 유닛 에셋과 어긋나면 여기서 걸린다."""

    def test_the_name_table_is_what_the_assets_say(self):
        different = {row["key"]: row["name"] for row in unit_names() if row["name"] != row["key"]}
        self.assertEqual(different, tool.SCREEN_NAMES)
        screen = (TAC / "TacScreen.cs").read_text(encoding="utf-8")
        body = re.search(r"internal static string NameOf\(EntityKey key\)\s*\{(.*?)\n        \}", screen, re.S).group(1)
        table = dict(re.findall(r'case EntityKey\.(\w+): return "(\w+)";', body))
        self.assertEqual(table, tool.SCREEN_NAMES)
        self.assertIn("default: return key.ToString();", body)

    def test_keys_with_more_than_one_asset_are_the_known_ones(self):
        # Core는 키만 안다. 같은 키의 에셋이 여럿이면 화면의 이름을 가를 수 없다(지금은 키 13 하나. 측정 15판은 Unit_Demon만 쓴다).
        many = {row["key"]: row["assets"] for row in unit_names() if len(row["assets"]) > 1}
        self.assertEqual(many, {"Unit_Demon": ["Unit_Demon", "Unit_Demon_SelfDestruct"]})

    def test_the_harness_tool_uses_the_same_names(self):
        board = json.loads(json.dumps(HarnessToolTests.BOARD))
        board["units"][1]["key"] = "Unit_UndeadCannonCart"
        for unit in board["units"]:
            unit["shape"], unit["choice"] = [e.value for e in harness.Shape][0], [e.value for e in harness.ChoiceMode][0]
            unit["splash"], unit["angle"] = [e.value for e in harness.Splash][0], [e.value for e in harness.ChoiceAngle][0]
            unit["delivery"] = [e.value for e in harness.WallDelivery][0]
            unit["propagation"] = [e.value for e in harness.WallPropagation][0]
        state = harness.build(board)
        self.assertEqual((state.units[1].name, state.units[11].name), ("Unit_Akimbo", "Unit_UndeadCannon"))


# ---------------------------------------------------------------- 지시문 상수
def csharp_constant(source: str, name: str) -> str:
    """C# 소스의 문자열 상수(줄마다 보통 문자열을 +로 이은 것)를 글자로 되살린다. 쓰인 탈출은 따옴표 · 역슬래시 · 줄바꿈뿐이다."""
    body = re.search(r"internal const string " + name + r" =\s*\n(.*?);\n", source, re.S)
    assert body is not None, name
    return "".join(json.loads(part) for part in re.findall(r'^\s*("(?:[^"\\]|\\.)*")(?: \+)?$', body.group(1), re.M))


class PromptTests(unittest.TestCase):
    def setUp(self):
        self.source = (TAC / "TacPrompts.cs").read_text(encoding="utf-8")

    def test_constants_are_the_prompt_files(self):
        for persona, name in (("reckless", "Reckless"), ("cautious", "Cautious")):
            raw = (PROMPTS / PROMPT_FILES[persona]).read_bytes()
            text = csharp_constant(self.source, name)
            self.assertEqual(text.encode("utf-8"), raw, persona)
            self.assertEqual(hashlib.sha256(text.encode("utf-8")).hexdigest(), PINNED[persona], persona)
            self.assertIn(f'internal const string {name}Sha256 = "{PINNED[persona]}";', self.source)
            self.assertIn(f'internal const string {name}File = "{PROMPT_FILES[persona]}";', self.source)

    def test_the_prompt_files_are_the_measured_ones(self):
        for persona, digest in PINNED.items():
            self.assertEqual(hashlib.sha256((PROMPTS / PROMPT_FILES[persona]).read_bytes()).hexdigest(), digest, persona)


# ---------------------------------------------------------------- 가짜 묻는 길
def chosen_facts(rule: str, name: str, reverse: bool = False) -> dict:
    user = screen_text(name, reverse)
    scores, choice, kind = read_answer(tool.fake_answer(rule, user), [f"c{i + 1}" for i in range(len(SCREENS[name]))])
    assert kind == "", (rule, name, kind)
    picked = next(c for c in json.loads(user)["candidates"] if c["id"] == choice)
    return {key: value for key, value in picked.items() if key != "id"}


class FakeTests(unittest.TestCase):
    def test_safest_and_boldest(self):
        self.assertEqual(chosen_facts("safest", "plain"), SCREENS["plain"][0])          # 잃는 것 0
        self.assertEqual(chosen_facts("boldest", "plain"), SCREENS["plain"][2])         # 치는 후보
        self.assertEqual(chosen_facts("safest", "unknown"), SCREENS["unknown"][2])      # 죽을 수 있는 0보다 죽지 않는 0
        self.assertEqual(chosen_facts("boldest", "unknown"), SCREENS["unknown"][3])     # 치는 후보가 걸음보다 먼저다

    def test_ties_are_broken_by_the_fact_text(self):
        first, second = SCREENS["ties"][0], SCREENS["ties"][1]
        self.assertLess(tool.fragment(second), tool.fragment(first))
        for rule in ("safest", "boldest"):
            self.assertEqual(chosen_facts(rule, "ties"), second, rule)
            self.assertEqual(chosen_facts(rule, "ties", reverse=True), second, rule)

    def test_the_order_of_the_screen_does_not_change_the_pick(self):
        for name in SCREENS:
            for rule in ("safest", "boldest"):
                self.assertEqual(chosen_facts(rule, name), chosen_facts(rule, name, reverse=True), (name, rule))
            self.assertEqual(tool.mixed_rule(screen_text(name)), tool.mixed_rule(screen_text(name, reverse=True)), name)

    def test_first_disagrees_and_garbage_is_unreadable(self):
        self.assertNotEqual(chosen_facts("first", "plain"), chosen_facts("first", "plain", reverse=True))
        self.assertEqual(read_answer(tool.fake_answer("garbage", screen_text("plain")), ["c1", "c2", "c3"])[2], "parse")

    def test_the_fragment_is_the_text_on_the_screen(self):
        user = screen_text("plain")
        for shown in json.loads(user)["candidates"]:
            self.assertIn('{"id":"' + shown["id"] + '",' + tool.fragment(shown)[1:], user)

    def test_reason_and_slow_and_unknown_rules(self):
        user = screen_text("plain")
        self.assertEqual(json.loads(tool.fake_answer("safest", user, True))["reason"], "가짜 답")
        self.assertEqual(tool.fake_answer("slow:boldest", user), tool.fake_answer("boldest", user))
        with self.assertRaises(ValueError):
            tool.fake_answer("bravest", user)

    def test_oracle_replies(self):
        schema = answer_schema(["c1", "c2", "c3"])
        self.assertEqual(tool.FakeOracle("refuse").ask("s", screen_text("plain"), schema)["kind"], "request")
        self.assertEqual(tool.FakeOracle("silent").ask("s", screen_text("plain"), schema)["kind"], "timeout")
        self.assertTrue(tool.FakeOracle("safest").ask("s", screen_text("plain"), schema)["ok"])
        with self.assertRaises(RuntimeError):
            tool.FakeOracle(None).ask("s", screen_text("plain"), schema)


# ---------------------------------------------------------------- 고르는 층의 견줌 (시뮬레이터가 남긴 기록을 Core의 줄로 삼는다)
class Recorder(tool.ReplayPicker):
    """결정마다 결정 전의 턴 상태 · 판 · 낸 행동 · 기록 · 고르는 층의 줄을 남기는 고르는 층. Core의 기록과 같은 꼴이다.
    skip을 주면 Core가 묻지 않은 것처럼(no_oracle · errors) 묻지 않고 룰의 선택을 둔다."""

    def __init__(self, persona: str, fake: str | None, skip: str | None = None):
        super().__init__(persona, fake)
        self.skip = skip
        self.lines: list[dict] = []
        self._depth = 0
        self._pre = None

    def _pick(self, state, unit, view, listed, rule_index):
        if self.skip is not None:
            return rule_index, "skip"
        return super()._pick(state, unit, view, listed, rule_index)

    def _act(self, state):
        if self._depth == 0:                    # 한 번 더 묻기는 _act가 자신을 다시 부른다. 바깥 호출에서만 적는다
            self._pre = (tool.turn_state(self), state.clone(), dict(self._waiting))
        self._depth += 1
        try:
            return super()._act(state)
        finally:
            self._depth -= 1

    def act(self, state):
        self.picks, self.screens = [], []
        wins = self.pick_stats["win"]
        action = super().act(state)
        pre, board, waiting = self._pre
        held = [uid for uid, moves in self._waiting.items() if waiting.get(uid) != moves]
        last = self.last_decision
        ended = isinstance(action, EndTurn)
        picks = [{"unit": row["uid"], "listed": row["listed"], "groups": len(row["groups"]), "cut": row["cut"], "rule": row["rule"],
                  "picked": row["picked"], "how": row["how"], "skip": self.skip if row["how"] == "skip" else None, "error": None,
                  "screen": text} for row, text in zip(self.picks, self.screens)]
        picks += [{"unit": 0, "listed": 0, "groups": 0, "cut": 0, "rule": 0, "picked": 0, "how": "skip", "skip": "win",
                   "error": None}] * (self.pick_stats["win"] - wins)
        self.lines.append({"round": state.round, "board": board, "action": tool.action_tuple(action), "record": {
            "persona": "none", "state": pre, "held": held, "how": "end" if ended else last["how"],
            "unit": 0 if ended else last["uid"], "options": 0 if ended else last["options"],
            "win": False if ended else last["win"], "chosen": None if ended else last["chosen"],
            "rule": None if ended else last["rule"], "top": [] if ended else last["top"], "llm": self.pick_persona,
            "picks": picks}})
        return action


class ReplayTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.assets = GameAssets()
        cls.stage = cls.assets.stage("Combat_LD_P22")

    def record(self, persona, fake, skip=None):
        recorder = Recorder(persona, fake, skip)
        record, actions = run_battle(self.stage, self.assets, make_player_policy("rush"), recorder, 113, 20, True)
        return recorder, actions

    def replay(self, lines, persona, fake):
        policy = tool.ReplayPicker(persona, fake)
        found = [tool.compare_llm_decision(policy, line["board"], line["action"], line["record"]) for line in lines]
        return policy, found

    def test_every_line_of_a_fake_battle_matches_itself(self):
        for persona, fake in (("reckless", "boldest"), ("cautious", "safest"), ("reckless", "mixed"), ("cautious", "first")):
            recorder, _ = self.record(persona, fake)
            self.assertGreater(len(recorder.lines), 10)
            _, found = self.replay(recorder.lines, persona, fake)
            self.assertEqual([f["result"] for f in found], ["same"] * len(found), (persona, fake))
            self.assertEqual([f["picks"] for f in found], [[]] * len(found), (persona, fake))
            compared = sum(f["screens"][0] for f in found)
            self.assertEqual(compared, sum(f["screens"][1] for f in found), (persona, fake))
            self.assertGreater(compared, 0)
            self.assertTrue(all(f["held"] and (f["chosen"] is None or not f["chosen"]) for f in found), (persona, fake))

    def test_the_mixed_fake_passes_every_way(self):
        recorder, _ = self.record("reckless", "mixed")
        hows = {pick["how"] for line in recorder.lines for pick in line["record"]["picks"]}
        self.assertLessEqual({"adopted", "disagree", "error"}, hows)

    def test_a_battle_without_an_oracle_is_the_rule_battle_and_never_asks(self):
        recorder, actions = self.record("cautious", None, skip="no_oracle")
        _, base = run_battle(self.stage, self.assets, make_player_policy("rush"), tac_from_name("tac"), 113, 20, True)
        self.assertEqual(actions, base)
        policy, found = self.replay(recorder.lines, "cautious", None)
        self.assertEqual(policy.runner.calls, 0)
        self.assertEqual([f["result"] for f in found], ["same"] * len(found))
        self.assertEqual([f["picks"] for f in found], [[]] * len(found))
        self.assertIn("skip:no_oracle", {how for f in found for how in f["hows"]})

    def test_a_different_pick_or_screen_is_reported(self):
        recorder, _ = self.record("cautious", "safest")
        line = next(line for line in recorder.lines if any(p["groups"] > 1 for p in line["record"]["picks"]))
        broken = json.loads(json.dumps(line["record"]))
        pick = next(p for p in broken["picks"] if p["groups"] > 1)
        pick["listed"] += 1
        pick["screen"] = pick["screen"].replace('"hp":', '"hp": ', 1)
        _, found = self.replay([{**line, "record": broken}], "cautious", "safest")
        self.assertEqual(found[0]["picks"], ["listed"])
        self.assertEqual(found[0]["screens"][0] - found[0]["screens"][1], 1)
        self.assertEqual(found[0]["screenDiff"]["unit"], pick["unit"])


# ---------------------------------------------------------------- 하네스 기록 읽기
class HarnessToolTests(unittest.TestCase):
    BOARD = {"w": 6, "h": 5, "sequence": 2, "cut": 128, "gimmicks": 0, "walls": [[2, 2]],
             "terrain": [{"kind": "Cliff", "cell": [0, 4], "threshold": 0, "entries": 0},
                         {"kind": "WeakGround", "cell": [1, 4], "threshold": 2, "entries": 1}],
             "otherTiles": [], "structures": [{"id": 40, "owner": "Enemy", "cells": [[5, 4]], "hp": 30, "maxHp": 30}],
             "units": [{"id": 1, "key": "Unit_Akimbo", "owner": "Player", "main": True, "cell": [0, 0], "cells": 1, "hp": 20,
                        "maxHp": 25, "attack": 7, "defense": 3, "move": 3, "range": 2, "use": "Available", "category": 10,
                        "leap": False, "bind": False, "disarm": False, "canAttack": True, "canMove": True, "shape": 1, "choice": 1,
                        "splash": 0, "splashPercent": 0, "angle": 0, "delivery": 0, "propagation": 0, "traits": []},
                       {"id": 11, "key": "Unit_Demon", "owner": "Enemy", "main": False, "cell": [4, 3], "cells": 1, "hp": 10,
                        "maxHp": 10, "attack": 5, "defense": 1, "move": 2, "range": 1, "use": "Moved", "category": 30,
                        "leap": True, "bind": True, "disarm": False, "canAttack": True, "canMove": True, "shape": 1, "choice": 1,
                        "splash": 0, "splashPercent": 0, "angle": 0, "delivery": 0, "propagation": 0, "traits": ["Leap"]}]}

    def test_board_to_state(self):
        board = json.loads(json.dumps(self.BOARD))
        for unit in board["units"]:             # 열거 값은 시뮬레이터의 것 가운데 하나를 쓴다(값 자체는 이 시험이 보는 것이 아니다)
            unit["shape"], unit["choice"] = [e.value for e in harness.Shape][0], [e.value for e in harness.ChoiceMode][0]
            unit["splash"], unit["angle"] = [e.value for e in harness.Splash][0], [e.value for e in harness.ChoiceAngle][0]
            unit["delivery"] = [e.value for e in harness.WallDelivery][0]
            unit["propagation"] = [e.value for e in harness.WallPropagation][0]
        state = harness.build(board)
        self.assertEqual(sorted(state.units), [1, 11])
        self.assertEqual((state.units[1].name, state.units[1].is_main, state.units[1].defn.category.name.lower()),
                         ("Unit_Akimbo", True, "main"))
        self.assertEqual((state.units[11].defn.category.name.lower(), state.units[11].statuses), ("heavy", {"bind": 1, "moved": 1}))
        self.assertEqual((state.cliffs, state.weak_entries), (frozenset({(0, 4)}), {(1, 4): 1}))
        self.assertEqual(state.structures[40].cells, ((5, 4),))

    def test_decision_text(self):
        self.assertEqual(harness.core_action("End"), ("end", 0, None))
        self.assertEqual(harness.core_action("Move#14 path 8,1>9,1>9,0"), ("move", 14, (9, 0)))
        self.assertEqual(harness.core_action("Attack#14 aim Cell@4,0/None"), ("attack", 14, (4, 0)))
        self.assertEqual(harness.core_action("Attack#12 aim Direction/Up taunt 3"), ("attack", 12, "Up"))


# ---------------------------------------------------------------- 종류 값 둘의 연결
class WiringTests(unittest.TestCase):
    def test_the_two_models_are_everywhere(self):
        core = REPO / "Assets" / "ProjectL" / "Script" / "Systems"
        settings = (core / "RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/Combat/EnemyAi/EnemyDecisionSettings.cs"
                    ).read_text(encoding="utf-8")
        self.assertRegex(settings, r"TacticalLlmReckless = 5,\s+TacticalLlmCautious = 6\s")
        places = {
            "조정 에셋의 설명 글": core / "DataBaseSystem/Data/InGame/Table/EnemyAi/Item/EnemyAiTuningDataSO.cs",
            "고르는 층": TAC / "TacPicker.cs",
            "결정 내보내기": REPO / "Assets/ResearchEnemyPlanner/CoreDecisionDump/EnemyStageBehaviorCorpus.DecisionDump.cs",
            "내보내기 스크립트": ROOT / "core_port/decision_dump/run_dump.ps1",
        }
        for name, path in places.items():
            text = path.read_text(encoding="utf-8-sig")
            for model in tool.LLM_MODELS:
                self.assertIn(model, text, name)
        self.assertEqual(tool.LLM_MODELS, {"TacticalLlmReckless": "reckless", "TacticalLlmCautious": "cautious"})
        self.assertEqual({tool.MODEL_PERSONA[model] for model in tool.LLM_MODELS}, {"none"})     # 바닥 룰은 기준 줄

    def test_the_layer_values_are_the_measured_ones(self):
        picker = (TAC / "TacPicker.cs").read_text(encoding="utf-8")
        screen = (TAC / "TacScreen.cs").read_text(encoding="utf-8")
        self.assertIn(f"internal const int Delta = {tool.LLM_DELTA};", picker)
        self.assertIn(f"internal const int MaxGroups = {MAX_GROUPS};", screen)
        fake = (TAC / "TacFakeOracle.cs").read_text(encoding="utf-8")
        self.assertIn(f'internal const string Garbage = "{tool.GARBAGE}";', fake)
        for rule in tool.FAKE_RULES:
            self.assertIn(f'"{rule}"', fake)


if __name__ == "__main__":
    if "--write-cases" in sys.argv:
        CASES.write_bytes(cases_bytes())
        print(f"{CASES}: {len(cases_bytes())}바이트")
    else:
        unittest.main()
