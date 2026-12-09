"""새 룰 위의 고르는 층(sim/tac_llm.py)의 시험. 설계 docs/2026-12-08-tac-llm-layer-design.md(LE1~LE5), Task e1.4.

LLM은 쓰지 않는다. 가짜 실행기가 화면을 받아 정해진 규칙으로 답한다.
유닛은 에셋에서 읽지 않고 이 파일에서 만든다. 룰의 점수 값(조정 값)에 기대지 않도록, 점수는 "룰의 선택과의 차이"로만 본다.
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
from sim.rules import Attack, EndTurn, Move, apply, start_battle  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.state import new_battle  # noqa: E402
from sim import tac_llm  # noqa: E402
from sim.tac_ai import FAR, Option, TacPolicy, _Context, class_reach, tac_from_name  # noqa: E402
from sim.tac_llm import (MAX_GROUPS, TacPickerPolicy, action_of, build_view, cache_path, picker_from_name,  # noqa: E402
                         rescored)
from sim.targeting import Side  # noqa: E402

_KEY = [5000]


def make_unit(name, category, hp, defense, attack, reach, move, *, splash=0, owner=Owner.ENEMY_ONLY):
    _KEY[0] += 1
    cannon = category is Category.CANNON
    targeting = Targeting(name + "_T", Shape.RADIAL_SQUARE, ChoiceMode.SINGLE, Splash.RADIAL if splash else Splash.NONE,
                          splash, ChoiceAngle.UNRESTRICTED)
    return UnitDef(name=name, key=_KEY[0], owner=owner, category=category, max_hp=hp, defense=defense, attack=attack,
                   attack_range=reach, move=move, targeting=targeting,
                   wall_delivery=WallDelivery.IGNORE_WALLS if cannon else WallDelivery.REQUIRE_CLEAR,
                   wall_propagation=WallPropagation.FROM_IMPACT, can_move=True, can_attack=True,
                   forced_move_immune=False, footprint=(1, 1), traits=())


P_MAIN = make_unit("P_Main", Category.MAIN, 30, 10, 10, 2, 3, owner=Owner.PLAYER_ONLY)
P_WEAK = make_unit("P_Weak", Category.MAIN, 5, 0, 10, 2, 3, owner=Owner.PLAYER_ONLY)      # 한 방에 쓰러지는 메인
P_RIDER = make_unit("P_Rider", Category.RIDER, 17, 7, 13, 1, 4, owner=Owner.PLAYER_ONLY)
P_CANNON = make_unit("P_Cannon", Category.CANNON, 15, 5, 15, 4, 2, splash=70, owner=Owner.PLAYER_ONLY)
E_MAIN = make_unit("E_Main", Category.MAIN, 20, 5, 7, 1, 3)
E_RIDER = make_unit("E_Rider", Category.RIDER, 17, 7, 12, 1, 4)
E_HEAVY = make_unit("E_Heavy", Category.HEAVY, 25, 20, 7, 1, 3)


def battle(players, enemies, *, size=(9, 9)):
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


def pool_of(state, unit):
    """룰이 고르는 자리에 넘기는 후보(조건을 지난 것)와 룰의 선택."""
    policy = tac_from_name("tac")
    options = [o for o in policy.options(_Context(policy, state, unit, class_reach(state, Side.PLAYER))) if o.allowed]
    return options, min(options, key=Option.order)


def content_key(candidate: dict) -> str:
    """후보의 사실만으로 만든 열쇠(별칭을 뺀 것). 순서와 무관하게 같은 후보를 가리킨다."""
    return json.dumps({k: v for k, v in candidate.items() if k != "id"}, sort_keys=True)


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


def by_content(pick):
    """화면의 후보들에서 pick(후보 목록)이 고른 것의 별칭을 답한다. pick은 순서와 무관해야 한다."""
    def answer(screen, aliases):
        return pick(sorted(screen["candidates"], key=content_key))["id"]
    return answer


def safest(candidates):
    return min(candidates, key=lambda c: (c["nextPlayerTurn"]["canDie"], c["nextPlayerTurn"]["expectedHpLoss"], content_key(c)))


def boldest(candidates):
    return min(candidates, key=lambda c: (not c["hits"], c["stepsToAttackCell"]["after"] is None,
                                          c["stepsToAttackCell"]["after"] or 0, content_key(c)))


def llm(delta, answer=None, persona="reckless", cache=None):
    fake = FakeRunner(answer)
    return TacPickerPolicy("llm", delta, persona=persona, runner=fake, cache=cache), fake


def made(option_cell, total, *, attack=None, path=None, hits=(), reach=0, lost=0, lethal=False, shared=0,
         strike=False, steps=FAR, loss=0, advance=0, uid=1):
    """손으로 만든 후보(화면 · 묶음 · 다시 매김 시험용)."""
    terms = {"gain": 0, "will": 0, "next": 0, "loss": loss, "together": 0, "advance": advance, "place": 0}
    facts = {"hits": sorted(list(h) for h in hits), "reach": reach, "lost": lost, "lethal": lethal, "shared": shared,
             "strikeNext": strike}
    return Option(uid, option_cell, path, attack, total, terms, facts, True, False, steps, False)


OPEN = [(P_MAIN, (4, 0)), (P_RIDER, (2, 1))], [(E_MAIN, (4, 4)), (E_HEAVY, (6, 5))]
FIRST = (6, 5)                       # 이 판에서 룰이 먼저 두는 유닛(중장이 메인 직군보다 먼저다)


class NameTests(unittest.TestCase):
    def test_names(self):
        rand = tac_from_name("tac:band100:rand")
        self.assertIsInstance(rand, TacPickerPolicy)
        self.assertEqual((rand.picker, rand.delta, rand.pick_persona, rand.name), ("rand", 100, None, "enemy-tac:band100:rand"))
        rule = make_enemy_policy("tac:band200:rule:cautious")
        self.assertEqual((rule.picker, rule.delta, rule.pick_persona), ("rule", 200, "cautious"))
        asked = picker_from_name("tac:band50:llm:reckless", runner=FakeRunner(), cache=None)
        self.assertEqual((asked.picker, asked.delta, asked.pick_persona), ("llm", 50, "reckless"))
        self.assertIn("RECKLESS", asked.system)

    def test_the_rule_under_the_layer_is_the_base_tac(self):
        self.assertEqual(tac_from_name("tac:band100:rand").config, tac_from_name("tac").config)
        self.assertIs(type(tac_from_name("tac")), TacPolicy)                # 룰만 쓰는 이름은 그대로 룰이다

    def test_bad_names_are_refused(self):
        for name in ("tac:band:rand", "tac:band100", "tac:band100:llm", "tac:band100:rule", "tac:band100:rule:brave",
                     "tac:band100:rand:reckless", "tac:bandx:rand", "tac:w0:band100:rand", "tac:band100:rand:w0",
                     "band100:rand", "tac:band-5:rand"):
            with self.assertRaises(ValueError, msg=name):
                tac_from_name(name)

    def test_picker_and_persona_must_match(self):
        with self.assertRaises(ValueError):
            TacPickerPolicy("rand", 100, persona="reckless")
        with self.assertRaises(ValueError):
            TacPickerPolicy("rule", 100)
        with self.assertRaises(ValueError):
            TacPickerPolicy("dice", 100)
        with self.assertRaises(ValueError):
            TacPickerPolicy("rand", -1)

    def test_rule_only_runs_do_not_load_the_runner_code(self):
        code = ("import sys; sys.path.insert(0, sys.argv[1]); from sim.enemy import make_enemy_policy; "
                "make_enemy_policy('tac'); make_enemy_policy('tac:band100:rand'); make_enemy_policy('tac:band100:rule:cautious'); "
                "print('sim.tac_llm' in sys.modules, 'sim.llm_policy' in sys.modules)")
        done = subprocess.run([sys.executable, "-c", code, str(ROOT)], capture_output=True, text=True, timeout=120)
        self.assertEqual(done.stdout.split(), ["True", "False"], done.stderr)

    def test_answers_are_kept_apart_from_the_llm_phase_cache(self):
        path = cache_path(FakeRunner.identity)
        self.assertEqual(path.parent.name, "tac_llm_cache")
        self.assertTrue(path.name.startswith("fake0_none_"))


class BandTests(unittest.TestCase):
    def test_only_options_inside_the_band_are_listed(self):
        state = battle(*OPEN)
        unit = at(state, FIRST)
        options, rule = pool_of(state, unit)
        for delta in (0, 50, 200, 100000):
            policy = TacPickerPolicy("rand", delta)
            policy.act(state)
            row = policy.picks[0]
            self.assertEqual(row["uid"], unit.uid)
            self.assertEqual(row["listed"], sum(o.total >= rule.total - delta for o in options), delta)
            self.assertTrue(all(g["total"] >= rule.total - delta for g in row["groups"]), delta)
            self.assertEqual(row["groups"][row["rule"]]["total"], rule.total)

    def test_band_zero_keeps_only_ties(self):
        state = battle(*OPEN)
        policy = TacPickerPolicy("rand", 0)
        policy.act(state)
        self.assertEqual(len({g["total"] for g in policy.picks[0]["groups"]}), 1)

    def test_the_pick_comes_from_the_band_and_is_recorded(self):
        state = battle(*OPEN)
        policy, _ = llm(100000, by_content(safest), "cautious")
        action = policy.act(state)
        row = policy.picks[0]
        self.assertEqual(row["how"], "adopted")
        picked = row["groups"][row["picked"]]
        self.assertEqual(picked["lost"], min(g["lost"] for g in row["groups"] if g["canDie"] == picked["canDie"]))
        chosen = policy.last_decision["chosen"]
        self.assertEqual((chosen["cell"], chosen["aim"]), (picked["cell"], picked["aim"]))
        self.assertEqual(policy.last_decision["how"], "picked" if row["picked"] != row["rule"] else "rule")
        self.assertIsInstance(action, (Move, Attack, EndTurn))


class FloorTests(unittest.TestCase):
    def test_a_winning_move_is_not_asked(self):
        state = battle([(P_WEAK, (4, 0))], [(E_MAIN, (4, 2))])
        policy, fake = llm(100000, by_content(safest), "cautious")
        self.assertEqual(policy.act(state), tac_from_name("tac").act(state))
        self.assertEqual((len(fake.calls), policy.pick_stats["win"], policy.picks), (0, 1, []))

    def test_a_kept_attack_is_not_asked_again(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 4))])
        policy, fake = llm(100000, by_content(boldest))
        first = policy.act(state)
        self.assertIsInstance(first, Move)                       # 가장 앞서는 후보는 이동 뒤 공격이다
        asked, calls = policy.pick_stats["asked"], len(fake.calls)
        second = policy.act(apply(state, first))
        self.assertIsInstance(second, Attack)
        self.assertEqual(policy.last_decision["how"], "continued")
        self.assertEqual((policy.pick_stats["asked"], len(fake.calls)), (asked, calls))

    def test_shots_that_hit_an_ally_never_reach_the_screen(self):
        state = battle(*OPEN)
        policy, fake = llm(100000, by_content(boldest))
        policy.act(state)
        for _, user, _ in fake.calls:
            for candidate in json.loads(user)["candidates"]:
                self.assertTrue(all(hit["target"].startswith("P") for hit in candidate["hits"]))


class ViewTests(unittest.TestCase):
    def setUp(self):
        self.state = battle(*OPEN)
        self.unit = at(self.state, (4, 4))
        self.main, self.rider = at(self.state, (4, 0)), at(self.state, (2, 1))

    def test_fields_and_header(self):
        shot = made((4, 2), 300, attack=Attack(self.unit.uid, (4, 0)), path=((4, 4), (4, 3), (4, 2)),
                    hits=[(self.main.uid, 6, False)], reach=2, lost=350, lethal=True, shared=1, strike=True, steps=0)
        view = build_view(self.state, self.unit, [shot], 2)
        text, _ = view.render()
        screen = json.loads(text)
        self.assertEqual(screen["self"], {"unit": "E_Main", "kind": "main", "hp": 20, "maxHp": 20})
        self.assertEqual(screen["players"], [
            {"n": "P1", "unit": "P_Main", "kind": "main", "main": True, "hp": 30, "maxHp": 30},
            {"n": "P2", "unit": "P_Rider", "kind": "rider", "main": False, "hp": 17, "maxHp": 17}])
        self.assertEqual(screen["allies"], [{"n": "A1", "unit": "E_Heavy", "kind": "heavy", "hp": 25, "maxHp": 25}])
        self.assertEqual(screen["candidates"], [{
            "id": "c1", "action": "move_attack",
            "hits": [{"target": "P1", "hpBefore": 30, "hpAfter": 24, "falls": False}],
            "stepsToAttackCell": {"before": 2, "after": 0},
            "nextPlayerTurn": {"attackers": 2, "expectedHpLoss": 7, "canDie": True},      # 350‰ × 20 // 1000
            "alliesInSameBlast": 1, "canStrikeNextTurn": True}])

    def test_no_scores_or_coordinates_on_the_screen(self):
        policy, fake = llm(100000, by_content(boldest))
        policy.act(self.state)
        self.assertTrue(fake.calls)
        for _, user, _ in fake.calls:
            for word in ("total", "terms", "gain", "loss\"", "advance", "cell\"", "aim", "rule", "reach", "shared"):
                self.assertNotIn(word, user)
            for candidate in json.loads(user)["candidates"]:
                self.assertEqual(set(candidate), {"id", "action", "hits", "stepsToAttackCell", "nextPlayerTurn",
                                                  "alliesInSameBlast", "canStrikeNextTurn"})

    def test_actions_and_fixed_order(self):
        uid = self.unit.uid
        wait = made((4, 4), 10)
        strike = made((4, 4), 10, attack=Attack(uid, (4, 3)), hits=[(self.rider.uid, 3, False)])
        far = made((5, 5), 10, path=((4, 4), (5, 4), (5, 5)), steps=4)
        near = made((4, 2), 10, path=((4, 4), (4, 3), (4, 2)), steps=1)
        hit = made((4, 2), 10, path=((4, 4), (4, 3), (4, 2)), attack=Attack(uid, (4, 0)), hits=[(self.main.uid, 6, False)],
                   steps=0)
        self.assertEqual([action_of(o) for o in (wait, strike, far, near, hit)],
                         ["wait", "attack", "move", "move", "move_attack"])
        view = build_view(self.state, self.unit, [hit, far, strike, near, wait], 3)
        # 제자리 → 제자리 공격 → 이동(도착 칸 y, x 순. 같은 칸이면 공격 없는 것 먼저)
        self.assertEqual([g.members[0] for g in view.groups], [wait, strike, near, hit, far])
        forward, order = view.render("fwd")
        backward, reverse = view.render("rev")
        self.assertEqual((order, reverse), ([0, 1, 2, 3, 4], [4, 3, 2, 1, 0]))
        self.assertEqual([c["id"] for c in json.loads(backward)["candidates"]], ["c1", "c2", "c3", "c4", "c5"])
        self.assertEqual([c["action"] for c in json.loads(backward)["candidates"]],
                         [c["action"] for c in json.loads(forward)["candidates"]][::-1])

    def test_unknown_steps_are_null(self):
        view = build_view(self.state, self.unit, [made((4, 4), 0)], None)
        self.assertEqual(json.loads(view.render()[0])["candidates"][0]["stepsToAttackCell"], {"before": None, "after": None})

    def test_same_facts_are_one_group_and_the_rule_order_decides_inside(self):
        left = made((3, 3), 50, path=((4, 4), (4, 3), (3, 3)), steps=2)
        right = made((5, 3), 60, path=((4, 4), (4, 3), (5, 3)), steps=2)
        other = made((4, 3), 55, path=((4, 4), (4, 3)), steps=1)
        view = build_view(self.state, self.unit, [left, right, other], 3)
        self.assertEqual([len(g.members) for g in view.groups], [2, 1])
        self.assertIs(view.groups[0].best, right)                # 점수가 높은 쪽
        self.assertEqual(view.cut, 0)

    def test_too_many_groups_are_cut_by_the_rule_order_but_shown_in_the_fixed_order(self):
        options = [made((x, 3), 100 - 10 * x, path=((4, 4), (x, 3)), steps=x + 1) for x in range(MAX_GROUPS + 2)]
        view = build_view(self.state, self.unit, options, 3)
        self.assertEqual((len(view.groups), view.cut), (MAX_GROUPS, 2))
        self.assertEqual([g.best.cell[0] for g in view.groups], list(range(MAX_GROUPS)))      # 점수 낮은 둘이 빠졌다


class PickerTests(unittest.TestCase):
    def setUp(self):
        self.state = battle(*OPEN)
        self.unit = at(self.state, (4, 4))

    def test_rescored_totals(self):
        option = made((4, 3), 1000, loss=-181, advance=100)
        self.assertEqual(rescored(option, "reckless"), 1000 + 181 - 90 - 100 + 150)      # 잃는 것 50%, 전진 150%
        self.assertEqual(rescored(option, "cautious"), 1000 + 181 - 271 - 100 + 70)      # 잃는 것 150%, 전진 70%
        back = made((4, 5), 1000, loss=0, advance=-100)
        self.assertEqual((rescored(back, "reckless"), rescored(back, "cautious")), (950, 1030))

    def view(self):
        safe = made((4, 5), 100, path=((4, 4), (4, 5)), lost=0, steps=3, loss=0, advance=-100)
        risky = made((4, 3), 120, path=((4, 4), (4, 3)), reach=1, lost=400, steps=1, loss=-200, advance=100)
        return build_view(self.state, self.unit, [safe, risky], 2), safe, risky

    def test_rule_personas_pick_by_their_own_rows(self):
        view, safe, risky = self.view()
        listed = [safe, risky]
        rule_index = next(i for i, g in enumerate(view.groups) if risky in g.members)
        for persona, expected in (("reckless", risky), ("cautious", safe)):
            index, how = TacPickerPolicy("rule", 100, persona=persona)._pick(self.state, self.unit, view, listed, rule_index)
            self.assertEqual((view.groups[index].best, how), (expected, "picked"), persona)

    def test_random_pick_is_repeatable_and_inside_the_band(self):
        picks = []
        for _ in range(2):
            policy = TacPickerPolicy("rand", 100000)
            policy.begin_battle(7)
            policy.act(self.state)
            picks.append(policy.picks[0]["picked"])
        self.assertEqual(picks[0], picks[1])
        seen = set()
        for seed in range(40):
            policy = TacPickerPolicy("rand", 100000)
            policy.begin_battle(seed)
            policy.act(self.state)
            seen.add(policy.picks[0]["picked"])
            self.assertLess(policy.picks[0]["picked"], len(policy.picks[0]["groups"]))
        self.assertGreater(len(seen), 1)                         # 씨앗이 다르면 다른 묶음도 고른다

    def test_two_orders_that_agree_are_adopted(self):
        policy, fake = llm(100000, by_content(safest), "cautious")
        policy.act(self.state)
        row = policy.picks[0]
        self.assertEqual((row["how"], len(fake.calls), policy.pick_stats["adopted"]), ("adopted", 2, 1))
        self.assertEqual([r["order"] for r in policy.requests], ["fwd", "rev"])
        self.assertEqual({r["choiceIsMax"] for r in policy.requests}, {True})

    def test_two_orders_that_disagree_fall_back_to_the_rule(self):
        policy, fake = llm(100000)                               # 늘 첫 별칭: 두 순서에서 다른 묶음이다
        action = policy.act(self.state)
        row = policy.picks[0]
        self.assertEqual((row["how"], row["picked"], len(fake.calls)), ("disagree", row["rule"], 2))
        self.assertEqual(action, tac_from_name("tac").act(self.state))
        self.assertEqual(policy.last_decision["how"], "rule")

    def test_an_unreadable_answer_falls_back_to_the_rule(self):
        policy, fake = llm(100000, lambda screen, aliases: "c99")
        action = policy.act(self.state)
        self.assertEqual((policy.picks[0]["how"], dict(policy.errors), len(fake.calls)), ("error", {"parse": 1}, 1))
        self.assertEqual(action, tac_from_name("tac").act(self.state))

    def test_no_answer_falls_back_to_the_rule(self):
        class Dead(FakeRunner):
            def ask(self, system, user, schema):
                return {"ok": False, "kind": "timeout", "error": "응답 없음", "ms": 5}

        policy = TacPickerPolicy("llm", 100000, persona="reckless", runner=Dead(), cache=None)
        self.assertEqual(policy.act(self.state), tac_from_name("tac").act(self.state))
        self.assertEqual(dict(policy.errors), {"timeout": 1})

    def test_one_group_is_not_asked(self):
        state = battle([(P_MAIN, (4, 0))], [(E_MAIN, (4, 8))])
        at(state, (4, 8)).statuses["bind"] = 5                   # 움직일 수 없다: 후보는 제자리 하나다
        policy, fake = llm(100000, by_content(boldest))
        self.assertIsInstance(policy.act(state), EndTurn)
        self.assertEqual((policy.picks[0]["how"], len(fake.calls)), ("single", 0))

    def test_same_screen_is_asked_once(self):
        policy, fake = llm(100000, by_content(safest), "cautious", cache=AnswerCache(None))
        policy.act(self.state)
        asked = len(fake.calls)
        again = TacPickerPolicy("llm", 100000, persona="cautious", runner=fake, cache=policy.cache)
        again.act(self.state)
        self.assertEqual((asked, len(fake.calls), again.pick_stats["cached"]), (2, 2, 2))
        self.assertEqual([r["cached"] for r in again.requests], [True, True])

    def test_the_two_personas_use_different_prompts(self):
        reckless, _ = llm(100, persona="reckless")
        cautious, _ = llm(100, persona="cautious")
        self.assertNotEqual(reckless.system_sha256, cautious.system_sha256)
        self.assertIn("CAUTIOUS", cautious.system)
        ours, theirs = reckless.system.split("\n"), cautious.system.split("\n")
        different = [i for i, (a, b) in enumerate(zip(ours, theirs)) if a != b]
        self.assertEqual((len(ours), len(theirs), different), (30, 30, [17, 18, 20, 21, 22]))   # 성격 단락만 다르다


class RecordTests(unittest.TestCase):
    def test_files_in_the_run_folder(self):
        state = battle(*OPEN)
        with tempfile.TemporaryDirectory() as folder:
            policy, _ = llm(100000, by_content(safest), "cautious")
            policy.attach_run(Path(folder), "T", "rush")
            policy.begin_battle(7)
            policy.act(state)
            names = sorted(p.name for p in Path(folder).iterdir())
            picks = [json.loads(line) for line in (Path(folder) / "tac_pick.jsonl").read_text(encoding="utf-8").splitlines()]
            asks = [json.loads(line) for line in
                    (Path(folder) / "tac_llm_requests.jsonl").read_text(encoding="utf-8").splitlines()]
            run = json.loads((Path(folder) / "tac_picker_run.json").read_text(encoding="utf-8"))
            raw = (Path(folder) / "tac_pick.jsonl").read_bytes()
        self.assertEqual(names, ["tac_decisions.jsonl", "tac_llm_requests.jsonl", "tac_pick.jsonl", "tac_picker_run.json"])
        self.assertNotIn(b"\r", raw)
        self.assertEqual((picks[0]["stage"], picks[0]["seed"], picks[0]["player"], picks[0]["enemy"]),
                         ("T", 7, "rush", "enemy-tac:band100000:llm:cautious"))
        self.assertEqual(set(picks[0]["groups"][0]), {"n", "total", "action", "hits", "steps", "attackers", "lost", "canDie",
                                                      "shared", "strikeNext", "cell", "aim"})
        self.assertEqual(len(asks), 2)
        self.assertEqual(asks[0]["prompt"], "battle.tac.v2.cautious.txt")
        self.assertIn(asks[0]["ruleAlias"], asks[0]["aliases"])
        described = run["enemy-tac:band100000:llm:cautious"]
        self.assertEqual((described["picker"], described["delta"], described["persona"], described["orders"]),
                         ("llm", 100000, "cautious", ["fwd", "rev"]))
        self.assertEqual(described["promptSha256"], policy.system_sha256)
        summary = policy.battle_summary()
        self.assertEqual((summary["picker"]["asked"], summary["picker"]["adopted"], summary["picker"]["requests"]), (1, 1, 2))


class BattleTests(unittest.TestCase):
    def test_a_real_stage_runs_to_the_end(self):
        assets = GameAssets()
        for name in ("tac:band100:rand", "tac:band200:rule:reckless", "tac:band200:rule:cautious"):
            policy = make_enemy_policy(name)
            record, _ = run_battle(assets.stage("Combat_LD_P22"), assets, make_player_policy("rush"), policy, 113)
            self.assertIn(record.outcome, ("player_win", "enemy_win", "timeout"), name)
            self.assertFalse([note for note in record.anomalies if "행동이" in note], name)
            self.assertGreater(policy.battle_summary()["picker"]["asked"], 0)

    def test_a_fake_llm_plays_a_real_stage(self):
        assets = GameAssets()
        fake = FakeRunner(by_content(safest))
        policy = picker_from_name("tac:band200:llm:cautious", runner=fake, cache=AnswerCache(None))
        record, _ = run_battle(assets.stage("Combat_LD_P22"), assets, make_player_policy("rush"), policy, 113)
        self.assertFalse([note for note in record.anomalies if "행동이" in note])
        stats = policy.battle_summary()["picker"]
        self.assertEqual(stats["disagree"] + stats["error"], 0)          # 순서와 무관하게 답하는 가짜라 늘 채택된다
        self.assertEqual(stats["adopted"], stats["multi"])
        self.assertGreater(stats["multi"], 0)

    def test_picking_the_rule_group_every_time_plays_the_rule_game(self):
        # 고르는 이가 늘 룰의 묶음을 고르면 판이 룰과 한 수도 다르지 않아야 한다(층이 룰을 건드리지 않는다).
        class Same(TacPickerPolicy):
            def _pick(self, state, unit, view, listed, rule_index):
                return rule_index, "picked"

        assets = GameAssets()
        stage = assets.stage("Combat_LD_P22")
        base, base_actions = run_battle(stage, assets, make_player_policy("rush"), make_enemy_policy("tac"), 113, 20, True)
        same, same_actions = run_battle(stage, assets, make_player_policy("rush"), Same("rand", 200), 113, 20, True)
        self.assertEqual((base.outcome, base.rounds), (same.outcome, same.rounds))
        self.assertEqual(base_actions, same_actions)


if __name__ == "__main__":
    unittest.main()
