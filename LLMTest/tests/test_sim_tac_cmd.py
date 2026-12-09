"""새 룰 위의 느린 층(sim/tac_cmd.py)의 시험. 설계 docs/2026-12-09-tac-llm-commander-design.md(LM1~LM6), Task RB-m1.

LLM은 쓰지 않는다. 가짜 실행기가 화면을 받아 정해진 규칙으로 답한다.
유닛은 에셋에서 읽지 않고 이 파일에서 만든다. 룰의 점수 값(조정 값)에 기대지 않도록, 상황판은 값이 뻔한 판으로만 본다.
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

from sim.assets import (Category, ChoiceAngle, ChoiceMode, EnemyPlacement, GameAssets, Objective, Owner,  # noqa: E402
                        PlayerLoadout, Shape, Splash, StageDef, Targeting, UnitDef, WallDelivery, WallPropagation)
from sim.enemy import make_enemy_policy  # noqa: E402
try:        # 실행기와 답 저장은 LLM 단계의 파일(sim/llm_policy.py)이다. 그 파일이 없는 체크아웃에서는 이 시험을 건너뛴다
    from sim.llm_policy import AnswerCache  # noqa: E402
except ImportError as error:
    raise unittest.SkipTest(f"LLM 단계의 파일(sim/llm_policy.py)이 이 체크아웃에 없습니다: {error}")
from sim.player import make_player_policy  # noqa: E402
from sim.rules import EndTurn, apply, start_battle  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.state import new_battle  # noqa: E402
from sim.tac_ai import TacPolicy, tac_from_name  # noqa: E402
from sim.tac_cmd import (DOCTRINES, PROMPT_FILE, TacCommandPolicy, commander_from_name, load_table, render, rule1,  # noqa: E402
                         rule2, rule3, situation)

_KEY = [7000]


def make_unit(name, category, hp, defense, attack, reach, move, *, owner=Owner.ENEMY_ONLY):
    _KEY[0] += 1
    targeting = Targeting(name + "_T", Shape.RADIAL_SQUARE, ChoiceMode.SINGLE, Splash.NONE, 0, ChoiceAngle.UNRESTRICTED)
    return UnitDef(name=name, key=_KEY[0], owner=owner, category=category, max_hp=hp, defense=defense, attack=attack,
                   attack_range=reach, move=move, targeting=targeting, wall_delivery=WallDelivery.REQUIRE_CLEAR,
                   wall_propagation=WallPropagation.FROM_IMPACT, can_move=True, can_attack=True,
                   forced_move_immune=False, footprint=(1, 1), traits=())


P_MAIN = make_unit("P_Main", Category.MAIN, 30, 10, 10, 2, 3, owner=Owner.PLAYER_ONLY)
P_WEAK = make_unit("P_Weak", Category.MAIN, 5, 0, 10, 2, 3, owner=Owner.PLAYER_ONLY)      # 한 방에 쓰러지는 메인
P_RIDER = make_unit("P_Rider", Category.RIDER, 17, 7, 13, 1, 4, owner=Owner.PLAYER_ONLY)
E_MAIN = make_unit("E_Main", Category.MAIN, 20, 5, 7, 1, 3)
E_HEAVY = make_unit("E_Heavy", Category.HEAVY, 25, 20, 7, 1, 3)


def battle(players, enemies, *, size=(13, 13)):
    """작은 가상 판의 적 턴. players/enemies = [(유닛 정의, 칸)], players[0]이 메인."""
    width, height = size
    stage = StageDef(name="T", width=width, height=height, objective=Objective.HEADQUARTERS, enemy_level=1, seed=1,
                     enemies=tuple(EnemyPlacement(defn, cell, 0, False) for defn, cell in enemies),
                     headquarters=None, headquarters_anchor=None,
                     deployment_cells=frozenset((x, y) for x in range(width) for y in range(height)),
                     terrain=(), reinforcement=None, rail_cells=(), gimmicks=frozenset(), corner_cut_ticks=128)
    loadout = PlayerLoadout("T", players[0][0], tuple(defn for defn, _ in players[1:]), len(players))
    state = start_battle(new_battle(stage, loadout, {index: cell for index, (_, cell) in enumerate(players)}))
    return apply(state, EndTurn())


def at(state, cell):
    unit = state.unit_at(cell)
    assert unit is not None, cell
    return unit


class FakeRunner:
    """answer(화면, 별칭들) → 별칭 또는 날 글자."""
    identity = {"runner": "fake", "version": "0", "backend": "none", "model": "none", "options": {}, "cachePrompt": False}

    def __init__(self, answer=None):
        self.answer = answer or (lambda screen, aliases: aliases[0])
        self.calls: list[tuple[str, str, dict]] = []

    def ask(self, system, user, schema):
        self.calls.append((system, user, schema))
        aliases = schema["properties"]["choice"]["enum"]
        choice = self.answer(json.loads(user), aliases)
        if choice not in aliases:
            return {"ok": True, "content": choice, "ms": 1, "wallMs": 1}
        scores = [9 if alias == choice else 1 for alias in aliases]
        return {"ok": True, "content": json.dumps({"scores": scores, "choice": choice}), "ms": 1, "wallMs": 1}


def names(doctrine):
    """그 작전의 별칭을 답한다(순서와 무관하다)."""
    def answer(screen, aliases):
        return next(c["id"] for c in screen["candidates"] if c["doctrine"] == doctrine)
    return answer


def llm(answer=None, cache=None):
    fake = FakeRunner(answer)
    return TacCommandPolicy("llm", runner=fake, cache=cache), fake


class Fixed(TacCommandPolicy):
    """늘 같은 작전을 고르는 지휘관(시험용)."""

    def __init__(self, doctrine):
        super().__init__("rand")
        self._fixed = doctrine

    def _choose(self, state, view):
        return self._fixed, "rand", {}


FAR = [(P_MAIN, (6, 0)), (P_RIDER, (2, 0))], [(E_MAIN, (6, 12)), (E_HEAVY, (8, 12))]      # 서로 닿지 않는다
CLOSE = [(P_WEAK, (6, 5))], [(E_MAIN, (6, 6))]                                             # 바로 옆, 한 방에 끝난다


class NameTests(unittest.TestCase):
    def test_names(self):
        for name, chooser, rule in (("tac:cmd:rand", "rand", None), ("tac:cmd:rule1", "rule", 1), ("tac:cmd:rule3", "rule", 3),
                                    ("tac:cmd:table", "table", None)):
            policy = tac_from_name(name)
            self.assertIsInstance(policy, TacCommandPolicy)
            self.assertEqual((policy.chooser, policy.rule, policy.name), (chooser, rule, "enemy-" + name))
        asked = commander_from_name("tac:cmd:llm", runner=FakeRunner(), cache=None)
        self.assertEqual(asked.chooser, "llm")
        self.assertIn("Doctrines", asked.system)
        self.assertEqual(make_enemy_policy("tac:cmd:rule2").rule, 2)

    def test_the_rule_under_the_layer_is_the_base_tac(self):
        self.assertEqual(tac_from_name("tac:cmd:rand").config, tac_from_name("tac").config)
        self.assertIs(type(tac_from_name("tac")), TacPolicy)
        self.assertIs(type(tac_from_name("tac:reckless")), TacPolicy)

    def test_bad_names_are_refused(self):
        for name in ("tac:cmd", "tac:cmd:rule", "tac:cmd:rule4", "tac:cmd:rule0", "tac:cmd:llm:reckless", "tac:cmd:dice",
                     "tac:w0:cmd:rand", "tac:cmd:rand:w0", "cmd:rand"):
            with self.assertRaises(ValueError, msg=name):
                tac_from_name(name)
        with self.assertRaises(ValueError):
            TacCommandPolicy("rule")
        with self.assertRaises(ValueError):
            TacCommandPolicy("rand", rule=1)

    def test_only_the_llm_commander_loads_the_runner_code(self):
        code = ("import sys; sys.path.insert(0, sys.argv[1]); from sim.enemy import make_enemy_policy; "
                "[make_enemy_policy(n) for n in ('tac', 'tac:cmd:rand', 'tac:cmd:rule1', 'tac:cmd:table')]; "
                "print('sim.tac_cmd' in sys.modules, 'sim.llm_policy' in sys.modules)")
        done = subprocess.run([sys.executable, "-c", code, str(ROOT)], capture_output=True, text=True, timeout=120)
        self.assertEqual(done.stdout.split(), ["True", "False"], done.stderr)

    def test_prompt_names_the_three_doctrines(self):
        text = (ROOT / "prompts" / PROMPT_FILE).read_text(encoding="utf-8")
        for doctrine in DOCTRINES:
            self.assertIn(f"- {doctrine}:", text)
        self.assertNotIn("\r", text)
        self.assertEqual(DOCTRINES, {"aggressive": "reckless", "balanced": None, "defensive": "cautious"})


class SituationTests(unittest.TestCase):
    def test_far_apart(self):
        state = battle(*FAR)
        view = situation(tac_from_name("tac"), state)
        self.assertEqual(view["round"], state.round)
        self.assertEqual(view["own"], {"units": 2, "byKind": {"main": 1, "heavy": 1, "rider": 0, "cannon": 0},
                                       "hp": 45, "maxHp": 45, "lostLastRound": 0})
        self.assertEqual(view["player"], {"units": 2, "byKind": {"main": 1, "heavy": 0, "rider": 1, "cannon": 0},
                                          "hp": 47, "maxHp": 47, "lostLastRound": 0, "main": {"hp": 30, "maxHp": 30}})
        self.assertEqual(view["thisTurn"], {"canAttack": 0, "canAttackMain": 0, "canKill": 0})
        self.assertEqual(view["nextPlayerTurn"], {"reachable": 0, "canDie": 0})
        self.assertEqual(view["distance"], 12)                  # (6, 0)과 (6, 12)
        self.assertIsNone(view["objective"])                    # 이 판에는 본진도 격파 대상도 없다

    def test_next_to_a_weak_main(self):
        state = battle(*CLOSE)
        view = situation(tac_from_name("tac"), state)
        self.assertEqual(view["thisTurn"], {"canAttack": 1, "canAttackMain": 1, "canKill": 1})
        self.assertEqual(view["nextPlayerTurn"]["reachable"], 1)
        self.assertEqual(view["distance"], 1)
        self.assertEqual(view["player"]["main"], {"hp": 5, "maxHp": 5})

    def test_the_marked_unit_is_the_objective(self):
        state = battle(*FAR)
        target = at(state, (8, 12))
        target.victory_target = True
        target.hp = 20
        view = situation(tac_from_name("tac"), state)
        self.assertEqual(view["objective"], {"kind": "unit", "hp": 20, "maxHp": 25, "threatened": False})

    def test_losses_since_the_last_enemy_turn(self):
        state = battle(*FAR)
        policy = Fixed("balanced")
        policy.act(state)
        self.assertEqual(policy.turns[0]["situation"]["player"]["lostLastRound"], 0)
        later = state.clone()
        later.round += 1
        at(later, (2, 0)).hp = 0                                # 플레이어 기병이 쓰러졌다
        at(later, (8, 12)).hp = 0                               # 우리 중장도 쓰러졌다
        policy.act(later)
        view = policy.turns[1]["situation"]
        self.assertEqual((view["player"]["lostLastRound"], view["own"]["lostLastRound"]), (1, 1))
        self.assertEqual((view["player"]["units"], view["own"]["units"]), (1, 1))

    def test_no_coordinates_scores_or_stage_on_the_screen(self):
        state = battle(*CLOSE)
        text, order = render(situation(tac_from_name("tac"), state))
        self.assertEqual(order, ["aggressive", "balanced", "defensive"])
        for word in ("cell", "total", "terms", "stage", "seed", "\"T\""):
            self.assertNotIn(word, text)
        screen = json.loads(text)
        self.assertEqual(set(screen), {"situation", "candidates"})
        self.assertEqual(screen["candidates"], [{"id": "c1", "doctrine": "aggressive"}, {"id": "c2", "doctrine": "balanced"},
                                                {"id": "c3", "doctrine": "defensive"}])
        backward, reverse = render(situation(tac_from_name("tac"), state), "rev")
        self.assertEqual(reverse, ["defensive", "balanced", "aggressive"])
        self.assertEqual([c["id"] for c in json.loads(backward)["candidates"]], ["c1", "c2", "c3"])
        self.assertEqual(json.loads(backward)["situation"], screen["situation"])


def view_of(*, attack=0, main=0, kill=0, reachable=0, die=0, own=(4, 80, 100), player=(4, 80, 100)):
    side = lambda item: {"units": item[0], "hp": item[1], "maxHp": item[2]}
    return {"own": side(own), "player": side(player),
            "thisTurn": {"canAttack": attack, "canAttackMain": main, "canKill": kill},
            "nextPlayerTurn": {"reachable": reachable, "canDie": die}}


class RuleTests(unittest.TestCase):
    def test_rule1(self):
        self.assertEqual(rule1(view_of(attack=1, main=1, die=3)), "aggressive")       # 메인을 칠 수 있으면 먼저
        self.assertEqual(rule1(view_of(attack=1, die=2)), "defensive")
        self.assertEqual(rule1(view_of(attack=2, die=2)), "balanced")
        self.assertEqual(rule1(view_of()), "balanced")

    def test_rule2(self):
        self.assertEqual(rule2(view_of(own=(4, 90, 100), player=(4, 70, 100))), "aggressive")
        self.assertEqual(rule2(view_of(own=(4, 60, 100), player=(4, 80, 100))), "defensive")
        self.assertEqual(rule2(view_of(own=(4, 80, 100), player=(4, 75, 100))), "balanced")
        self.assertEqual(rule2(view_of(own=(4, 90, 100), player=(4, 80, 100))), "balanced")    # 꼭 10%p는 넘지 않은 것

    def test_rule3(self):
        self.assertEqual(rule3(view_of(attack=1, kill=1, reachable=4)), "aggressive")
        self.assertEqual(rule3(view_of(reachable=3)), "defensive")                    # 넷 가운데 셋이 닿고 칠 수 없다
        self.assertEqual(rule3(view_of(reachable=2)), "balanced")                     # 절반은 넘지 않는다
        self.assertEqual(rule3(view_of(attack=1, reachable=3)), "balanced")

    def test_table(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "table.json"
            path.write_text(json.dumps({"stages": {"S1": "defensive"}}), encoding="utf-8")
            self.assertEqual(load_table(path), {"S1": "defensive"})
            path.write_text(json.dumps({"stages": {"S1": "brave"}}), encoding="utf-8")
            with self.assertRaises(ValueError):
                load_table(path)
            self.assertEqual(load_table(Path(folder) / "none.json"), {})
        state = battle(*FAR)
        policy = TacCommandPolicy("table", table={"S1": "defensive"})
        with tempfile.TemporaryDirectory() as folder:
            policy.attach_run(Path(folder), "S1", "rush")
            policy.begin_battle(1)
            policy.act(state)
            self.assertEqual((policy.doctrine, policy.config.persona), ("defensive", "cautious"))
            policy.attach_run(Path(folder), "S2", "rush")       # 표에 없는 스테이지는 기준이다
            policy.begin_battle(1)
            policy.act(state)
            self.assertEqual((policy.doctrine, policy.config.persona), ("balanced", None))


class TurnTests(unittest.TestCase):
    def test_the_doctrine_sets_the_persona_for_the_turn_and_is_chosen_once_a_round(self):
        state = battle(*FAR)
        policy, fake = llm(names("defensive"))
        first = policy.act(state)
        self.assertEqual((policy.doctrine, policy.config.persona, len(fake.calls)), ("defensive", "cautious", 2))
        policy.act(apply(state, first))                         # 같은 라운드의 다음 수: 다시 묻지 않는다
        self.assertEqual((len(fake.calls), policy.cmd_stats["turns"]), (2, 1))
        policy.begin_battle(3)                                  # 새 판은 기준에서 시작한다
        self.assertEqual((policy.doctrine, policy.config.persona), ("balanced", None))

    def test_random_commander_is_repeatable(self):
        state = battle(*FAR)
        picks = []
        for _ in range(2):
            policy = TacCommandPolicy("rand")
            policy.begin_battle(7)
            policy.act(state)
            picks.append(policy.doctrine)
        self.assertEqual(picks[0], picks[1])
        seen = set()
        for seed in range(40):
            policy = TacCommandPolicy("rand")
            policy.begin_battle(seed)
            policy.act(state)
            seen.add(policy.doctrine)
        self.assertEqual(seen, set(DOCTRINES))

    def test_two_orders_that_agree_are_adopted(self):
        state = battle(*FAR)
        policy, fake = llm(names("aggressive"))
        policy.act(state)
        row = policy.turns[0]
        self.assertEqual((row["doctrine"], row["how"], row["picks"]), ("aggressive", "adopted", ["aggressive", "aggressive"]))
        self.assertEqual([r["order"] for r in policy.requests], ["fwd", "rev"])
        self.assertEqual([r["choice"] for r in policy.requests], ["c1", "c3"])       # 순서가 뒤집혀도 같은 작전이다

    def test_two_orders_that_disagree_fall_back_to_balanced(self):
        state = battle(*FAR)
        policy, fake = llm()                                    # 늘 첫 별칭: 두 순서에서 다른 작전이다
        policy.act(state)
        row = policy.turns[0]
        self.assertEqual((row["doctrine"], row["how"], row["picks"]), ("balanced", "disagree", ["aggressive", "defensive"]))
        self.assertIsNone(policy.config.persona)

    def test_an_unreadable_answer_falls_back_to_balanced(self):
        state = battle(*FAR)
        policy, fake = llm(lambda screen, aliases: "c9")
        policy.act(state)
        self.assertEqual((policy.turns[0]["how"], policy.doctrine, dict(policy.errors), len(fake.calls)),
                         ("error", "balanced", {"parse": 1}, 1))

    def test_same_situation_is_asked_once(self):
        state = battle(*FAR)
        policy, fake = llm(names("defensive"), cache=AnswerCache(None))
        policy.act(state)
        again = TacCommandPolicy("llm", runner=fake, cache=policy.cache)
        again.act(state)
        self.assertEqual((len(fake.calls), again.cmd_stats["cached"], again.doctrine), (2, 2, "defensive"))

    def test_files_in_the_run_folder(self):
        state = battle(*FAR)
        with tempfile.TemporaryDirectory() as folder:
            policy, _ = llm(names("aggressive"))
            policy.attach_run(Path(folder), "T", "rush")
            policy.begin_battle(7)
            policy.act(state)
            found = sorted(p.name for p in Path(folder).iterdir())
            turns = [json.loads(line) for line in (Path(folder) / "tac_cmd.jsonl").read_text(encoding="utf-8").splitlines()]
            run = json.loads((Path(folder) / "tac_cmd_run.json").read_text(encoding="utf-8"))
            raw = (Path(folder) / "tac_cmd.jsonl").read_bytes()
        self.assertEqual(found, ["tac_cmd.jsonl", "tac_cmd_requests.jsonl", "tac_cmd_run.json", "tac_decisions.jsonl"])
        self.assertNotIn(b"\r", raw)
        self.assertEqual((turns[0]["stage"], turns[0]["seed"], turns[0]["player"], turns[0]["enemy"], turns[0]["doctrine"]),
                         ("T", 7, "rush", "enemy-tac:cmd:llm", "aggressive"))
        described = run["enemy-tac:cmd:llm"]
        self.assertEqual((described["chooser"], described["prompt"], described["orders"]), ("llm", PROMPT_FILE, ["fwd", "rev"]))
        self.assertEqual(described["promptSha256"], policy.system_sha256)
        summary = policy.battle_summary()["cmd"]
        self.assertEqual((summary["turns"], summary["aggressive"], summary["adopted"], summary["requests"]), (1, 1, 1, 2))


class BattleTests(unittest.TestCase):
    def test_one_doctrine_for_the_whole_battle_plays_the_fixed_persona_game(self):
        # 판 내내 같은 작전을 고르면 그 성격의 룰과 한 수도 다르지 않아야 한다(층이 룰을 건드리지 않는다).
        assets = GameAssets()
        stage = assets.stage("Combat_LD_P22")
        for doctrine, name in (("balanced", "tac"), ("aggressive", "tac:reckless"), ("defensive", "tac:cautious")):
            base, base_actions = run_battle(stage, assets, make_player_policy("rush"), make_enemy_policy(name), 113, 20, True)
            same, same_actions = run_battle(stage, assets, make_player_policy("rush"), Fixed(doctrine), 113, 20, True)
            self.assertEqual((base.outcome, base.rounds), (same.outcome, same.rounds), doctrine)
            self.assertEqual(base_actions, same_actions, doctrine)

    def test_real_stages_run_to_the_end(self):
        assets = GameAssets()
        for name in ("tac:cmd:rand", "tac:cmd:rule1", "tac:cmd:rule2", "tac:cmd:rule3", "tac:cmd:table"):
            policy = make_enemy_policy(name)
            record, _ = run_battle(assets.stage("Combat_LD_P22"), assets, make_player_policy("rush"), policy, 113)
            self.assertIn(record.outcome, ("player_win", "enemy_win", "timeout"), name)
            self.assertFalse([note for note in record.anomalies if "행동이" in note], name)
            summary = policy.battle_summary()["cmd"]
            self.assertGreater(summary["turns"], 0)
            self.assertEqual(summary["turns"], summary["aggressive"] + summary["balanced"] + summary["defensive"])

    def test_a_fake_llm_commands_a_real_stage(self):
        assets = GameAssets()
        fake = FakeRunner(lambda screen, aliases: next(
            c["id"] for c in screen["candidates"]
            if c["doctrine"] == ("aggressive" if screen["situation"]["thisTurn"]["canAttack"] else "defensive")))
        policy = commander_from_name("tac:cmd:llm", runner=fake, cache=AnswerCache(None))
        record, _ = run_battle(assets.stage("Combat_LD_P22"), assets, make_player_policy("rush"), policy, 113)
        self.assertFalse([note for note in record.anomalies if "행동이" in note])
        summary = policy.battle_summary()["cmd"]
        self.assertEqual(summary["adopted"], summary["turns"])           # 순서와 무관하게 답하는 가짜라 늘 채택된다
        self.assertEqual(summary["balanced"], 0)


if __name__ == "__main__":
    unittest.main()
