"""룰의 바닥 안에서 고르는 이를 갈아 끼운 정책(sim/llm_policy.py)의 시험.
계획 docs/2026-12-04-llm-unit-choice-plan.md LB-a의 a.7. 실제 LLM 없이 가짜 실행기로 돈다.
"""

from __future__ import annotations

from dataclasses import asdict, fields
import io
import json
from contextlib import redirect_stdout
from pathlib import Path
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT))

from test_sim_rules import ASSETS  # noqa: E402
from sim import run as sim_run  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.game_ai import GameAIPolicy, rough_benefit  # noqa: E402
from sim.game_ai import terms as sim_terms  # noqa: E402
from sim.llm_policy import (PROMPT_FILES, AnswerCache, LlamaLibRunner, PickerPolicy, answer_schema,  # noqa: E402
                            build_view, picker_from_name, read_answer)
from sim.player import make_player_policy  # noqa: E402
from sim.rules import EndTurn, apply  # noqa: E402

STAGE = "Combat_LD_P22"
ALLOWED_KEYS = {"self", "players", "allies", "candidates", "unit", "kind", "hp", "maxHp", "n", "main", "id", "action",
                "estimate", "hits", "allyLosses", "battle", "target", "hpBefore", "hpAfter", "stepsToAttackCell",
                "before", "after", "attackAfterMove", "nextPlayerTurn", "maxHit", "dies", "canStrikeNextTurn",
                "blastIfKilledHere"}


class FakeRunner:
    """고른 별칭을 정하는 함수를 받아 답을 만든다. answer(순서째 화면, 별칭들) → 별칭 또는 날 글자."""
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


class Spy(GameAIPolicy):
    """고르는 자리에 넘어오는 것을 모은다. 수는 복제 그대로다."""

    def __init__(self):
        super().__init__()
        self.calls = []

    def choose(self, decision, actor, field, hold, options, kept):
        self.calls.append((decision, actor, field, hold, options, kept))
        return super().choose(decision, actor, field, hold, options, kept)


def battle_calls():
    """한 판을 복제로 돌려 고르는 자리의 입력을 모은다(시험들이 함께 쓴다)."""
    if not hasattr(battle_calls, "saved"):
        spy = Spy()
        sim_run.run_battle(ASSETS.stage(STAGE), ASSETS, make_player_policy("rush"), spy, 0)
        battle_calls.saved = spy.calls
    return battle_calls.saved


def band_of(kept, delta):
    top = max(o.total for o in kept)
    return [o for o in kept if o.total >= top - delta]


def calls_with_band(delta, least=2):
    """범위 안에 화면 후보가 least개 이상 남는 결정."""
    found = []
    for call in battle_calls():
        decision, actor, field, hold, options, kept = call
        if kept and len(build_view(decision, actor, field, None, band_of(kept, delta)).groups) >= least:
            found.append(call)
    return found


def keys_of(value):
    if isinstance(value, dict):
        return set(value) | {k for v in value.values() for k in keys_of(v)}
    if isinstance(value, list):
        return {k for v in value for k in keys_of(v)}
    return set()


class NameTests(unittest.TestCase):
    def test_names_make_the_right_picker(self):
        cases = {"band0:rand": ("rand", 0, None, None), "band20:t0": ("rule", 20, None, 0),
                 "band80:t60": ("rule", 80, None, 60), "pick:rand": ("rand", None, None, None)}
        for name, (picker, delta, persona, rescore) in cases.items():
            policy = make_enemy_policy(name)
            self.assertIsInstance(policy, PickerPolicy)
            self.assertEqual((policy.picker, policy.delta, policy.persona, policy.rescore), (picker, delta, persona, rescore))
            self.assertEqual(policy.floor, delta is not None)
            self.assertEqual(policy.name, f"enemy-{name}")

    def test_llm_names_take_the_persona_and_the_orders(self):
        fake = FakeRunner()
        reckless = picker_from_name("band20:llm:reckless", runner=fake, cache=None)
        cautious = picker_from_name("band20:llm:cautious", runner=fake, cache=None)
        plain = picker_from_name("llm", runner=fake, cache=None)
        self.assertEqual((reckless.persona, cautious.persona, plain.persona), ("reckless", "cautious", None))
        self.assertEqual((reckless.orders, plain.orders), (("fwd", "rev"), ("fwd",)))
        self.assertTrue(plain.floor is False and reckless.floor)

    def test_unknown_names_are_refused(self):
        for name in ("band:rand", "bandx:rand", "band20", "band20:llm", "band20:llm:brave", "band20:t", "pick:t0",
                     "llm:reckless", "band20:rand:x"):
            with self.assertRaises(ValueError):
                make_enemy_policy(name)

    def test_base_values_are_the_replica_values(self):
        self.assertEqual(make_enemy_policy("band20:rand").weights, GameAIPolicy().weights)


class PromptTests(unittest.TestCase):
    def test_the_three_prompts_differ_only_in_the_persona_paragraph(self):
        texts = [(ROOT / "prompts" / name).read_text(encoding="utf-8") for name in PROMPT_FILES.values()]
        heads = {text.split("\n\nYour personality")[0].split("\n\nGoal:")[0] for text in texts}
        tails = {text[text.index("\nScore EVERY candidate"):] for text in texts}
        self.assertEqual((len(heads), len(tails)), (1, 1))
        self.assertEqual(len(set(texts)), 3)
        for name in PROMPT_FILES.values():
            self.assertNotIn(b"\r", (ROOT / "prompts" / name).read_bytes())

    def test_prompts_carry_no_rule_scores_or_weights(self):
        """지시문에 룰의 점수·가중치·"이기려면 이것부터" 같은 정답 우선순위가 없다.
        성격 단락(v2)은 그 성격이 무엇을 먼저 보는지를 화면의 필드 말로 적는다(계획 §7.5 Q-C1). 그것은 성격의 정의다."""
        for name in PROMPT_FILES.values():
            text = (ROOT / "prompts" / name).read_text(encoding="utf-8").lower()
            for word in ("priority", "weight", "rule score", "to win"):
                self.assertNotIn(word, text)

    def test_first_version_prompts_are_kept(self):
        """첫 가름 실험(씨앗 102)에 쓴 v1 지시문은 그대로 남아 있다."""
        for name in ("battle.persona.v1.reckless.txt", "battle.persona.v1.cautious.txt"):
            self.assertTrue((ROOT / "prompts" / name).exists())


class ScreenTests(unittest.TestCase):
    def test_screen_has_only_the_planned_fields(self):
        """점수·가중치·룰의 선택·좌표가 화면에 없다."""
        for decision, actor, field, hold, options, kept in battle_calls():
            if not options:
                continue
            view = build_view(decision, actor, field, hold, options)
            for order in ("fwd", "rev"):
                screen = json.loads(view.render(order)[0])
                self.assertLessEqual(keys_of(screen), ALLOWED_KEYS)
                for candidate in screen["candidates"]:
                    self.assertIn(candidate["action"], ("wait", "attack", "move"))      # 이동한 칸 수도 없다(Q-F2)

    def test_order_does_not_follow_the_score(self):
        """제자리 → 공격 → 이동, 그 안에서는 칸 순서. 넣는 순서나 점수를 바꿔도 화면이 같다."""
        checked = 0
        for decision, actor, field, hold, options, kept in battle_calls():
            if len(options) < 3:
                continue
            base = build_view(decision, actor, field, hold, options)
            again = build_view(decision, actor, field, hold, sorted(options, key=lambda o: -o.total))
            self.assertEqual(base.render()[0], again.render()[0])
            keys = [min(m.intent() for m in g.members) for g in base.groups if not g.hold]
            self.assertEqual(keys, sorted(keys))
            self.assertTrue(base.groups[0].hold)
            checked += 1
        self.assertGreater(checked, 5)

    def test_reverse_order_puts_the_same_groups_under_reversed_aliases(self):
        decision, actor, field, hold, options, kept = calls_with_band(320, least=3)[0]
        view = build_view(decision, actor, field, None, band_of(kept, 320))
        forward, f_index = view.render("fwd")
        backward, b_index = view.render("rev")
        self.assertEqual(b_index, list(reversed(f_index)))
        first, last = json.loads(forward)["candidates"], json.loads(backward)["candidates"]
        self.assertEqual([c["id"] for c in last], [c["id"] for c in first])           # 별칭은 보이는 순서대로
        strip = lambda cs: [{k: v for k, v in c.items() if k != "id"} for c in cs]
        self.assertEqual(strip(last), list(reversed(strip(first))))

    def test_groups_are_distinct_and_keep_the_best_member(self):
        merged = 0
        for decision, actor, field, hold, options, kept in battle_calls():
            if not options:
                continue
            view = build_view(decision, actor, field, None, options)
            texts = [json.dumps(g.facts, sort_keys=True) for g in view.groups]
            self.assertEqual(len(texts), len(set(texts)))
            self.assertEqual(sum(len(g.members) for g in view.groups), len(options))
            for group in view.groups:
                self.assertEqual(group.best.total, max(m.total for m in group.members))
                merged += len(group.members) > 1
        self.assertGreater(merged, 0)             # 같아 보이는 후보가 실제로 묶이는 판이다

    def test_facts_are_the_ones_the_replica_scores(self):
        """화면의 위협은 복제의 위협 필드, 공격의 HP 변화는 복제의 어림 이득과 같은 값이다."""
        attacks = 0
        for decision, actor, field, hold, options, kept in battle_calls():
            if not options:
                continue
            view = build_view(decision, actor, field, hold, options)
            screen = json.loads(view.render()[0])
            max_hp = {p["n"]: p["maxHp"] for p in screen["players"] + screen["allies"]}
            max_hp["self"] = actor.max_hp
            for structure in decision.state.structures.values():
                max_hp["HQ1"] = structure.max_hp
            for group in view.groups:
                cell = actor.cell if group.hold or group.members[0].kind == "attack" else group.members[0].endpoint
                self.assertEqual(group.facts["nextPlayerTurn"]["maxHit"], decision.threat.get(cell, 0))
                if group.hold or group.members[0].kind != "attack":
                    continue
                gain = sum((h["hpBefore"] - h["hpAfter"]) * 1000 // max_hp[h["target"]] for h in group.facts["hits"])
                loss = sum((h["hpBefore"] - h["hpAfter"]) * 1000 // max_hp[h["target"]]
                           for h in group.facts["allyLosses"])
                for member in group.members:
                    self.assertEqual(gain - 3 * loss, rough_benefit(decision.state, actor, member.action.aim))
                    attacks += 1
        self.assertGreater(attacks, 5)


class LayerTests(unittest.TestCase):
    def test_floor_and_band_follow_the_plan(self):
        """고른 것은 늘 바닥을 지난 후보 가운데 최고점 − Δ 이상인 것이다(무작위, 룰 무모, 룰 신중)."""
        for delta in (0, 20, 320):
            for policy in (PickerPolicy("rand", delta=delta), PickerPolicy("rule", delta=delta, rescore=0),
                           PickerPolicy("rule", delta=delta, rescore=60)):
                for seed in (0, 1):
                    policy.begin_battle(seed)
                    for decision, actor, field, hold, options, kept in battle_calls():
                        chosen = policy.choose(decision, actor, field, hold, options, kept)
                        if not kept:
                            self.assertIsNone(chosen)
                            continue
                        self.assertTrue(any(chosen is o for o in band_of(kept, delta)))

    def test_delta_zero_keeps_only_ties(self):
        policy = PickerPolicy("rand", delta=0)
        policy.begin_battle(0)
        picked = 0
        for decision, actor, field, hold, options, kept in battle_calls():
            chosen = policy.choose(decision, actor, field, hold, options, kept)
            if kept:
                self.assertEqual(chosen.total, max(o.total for o in kept))
                picked += 1
        self.assertGreater(picked, 10)
        self.assertTrue(all(len({c["total"] for c in row["listed"]}) == 1 for row in policy.decisions))

    def test_rule_personas_rescore_only_the_threat_term(self):
        """룰 무모(0%)는 위협을 안 보고, 룰 신중(60%)은 범위 안에서 위협이 더 낮은 쪽으로 기운다.
        잡힐 수 있는 칸(threatLethal)은 위협 회피 %와 무관하게 목숨값만 깎이므로 이 비교에서 뺀다
        (복제의 점수식이 그렇다: tools/rule_game.py terms. 12-04 가름 실험에서 확인한 것)."""
        reckless, cautious = PickerPolicy("rule", delta=320, rescore=0), PickerPolicy("rule", delta=320, rescore=60)
        weights = dict(cautious.weights, threatPercent=60)
        lower = higher = 0
        for decision, actor, field, hold, options, kept in calls_with_band(320):
            a = reckless.choose(decision, actor, field, hold, options, kept)
            b = cautious.choose(decision, actor, field, hold, options, kept)
            if any(o.facts["threatLethal"] for o in band_of(kept, 320)):
                continue
            threat = lambda o: decision.threat.get(o.endpoint, 0)
            lower += threat(b) < threat(a)
            higher += threat(b) > threat(a)
            if threat(b) > threat(a):      # 위험 항이 정수로 내려져 동점이 됐을 때뿐이다(그때는 칸 순서)
                self.assertEqual(sim_terms(a.facts, weights)["total"], sim_terms(b.facts, weights)["total"])
        self.assertGreater(lower, higher)

    def test_random_is_fixed_by_the_seed_and_the_screen(self):
        calls = calls_with_band(320)

        def picks(seed):
            policy = PickerPolicy("rand", delta=320)
            policy.begin_battle(seed)
            return [id(policy.choose(*call)) for call in calls]

        self.assertEqual(picks(3), picks(3))
        self.assertNotEqual(picks(3), picks(4))
        self.assertGreater(len(set(picks(3) + picks(4) + picks(5))), len(calls))     # 늘 같은 자리만 고르지 않는다

    def test_no_floor_lists_hold_and_every_option(self):
        policy = PickerPolicy("rand")
        policy.begin_battle(0)
        holds = acts = 0
        for decision, actor, field, hold, options, kept in battle_calls():
            before = len(policy.decisions)
            chosen = policy.choose(decision, actor, field, hold, options, kept)
            if not options:
                self.assertIsNone(chosen)
                self.assertEqual(len(policy.decisions), before)       # 후보가 없는 유닛은 묻지 않는다
                continue
            row = policy.decisions[-1]
            self.assertEqual(row["listed"][0]["kind"], "hold")
            self.assertEqual(sum(c["n"] for c in row["listed"][1:]), len(options))
            if chosen is None:
                self.assertEqual(decision.reasons[actor.uid], "picked_hold")
                holds += 1
            else:
                self.assertTrue(any(chosen is o for o in options))
                acts += 1
        self.assertGreater(holds, 0)
        self.assertGreater(acts, 0)

    def test_precise_decisions_fall_back_to_the_rule(self):
        """정밀 미리보기가 켜진 결정은 화면을 만들지 않고 룰의 선택을 둔다."""
        stage, loadout = ASSETS.stage(STAGE), ASSETS.player_loadout()
        from sim.player import deployment
        from sim.rules import start_battle
        from sim.state import new_battle
        state = apply(start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=0)), EndTurn())
        policy = PickerPolicy("rand", delta=320)
        policy.precise_gate = False
        self.assertEqual(policy.act(state), GameAIPolicy(precise_gate=False).act(state))
        self.assertGreater(policy.stats["unsupported"], 0)
        self.assertEqual(policy.decisions, [])


class LlmTests(unittest.TestCase):
    def policy(self, answer=None, delta=320, persona="cautious", cache=None):
        fake = FakeRunner(answer)
        return PickerPolicy("llm", delta=delta, persona=persona, runner=fake, cache=cache), fake

    def test_one_candidate_is_not_asked(self):
        policy, fake = self.policy(delta=0)
        singles = 0
        for decision, actor, field, hold, options, kept in battle_calls():
            if kept and len(build_view(decision, actor, field, None, band_of(kept, 0)).groups) == 1:
                before = len(fake.calls)
                chosen = policy.choose(decision, actor, field, hold, options, kept)
                self.assertEqual(len(fake.calls), before)
                self.assertIs(chosen, GameAIPolicy().choose(decision, actor, field, hold, options, kept))
                singles += 1
        self.assertGreater(singles, 5)
        self.assertEqual(policy.stats["single"], singles)

    def test_same_answer_in_both_orders_is_adopted(self):
        """화면의 사실로 고르는 가짜 LLM(위협이 가장 낮은 후보, 동점은 사실 글자 순): 순서를 뒤집어도 같은 후보다."""
        def safest(screen, aliases):
            rows = screen["candidates"]
            best = min(rows, key=lambda c: (c["nextPlayerTurn"]["maxHit"],
                                            json.dumps({k: v for k, v in c.items() if k != "id"}, sort_keys=True)))
            return best["id"]

        policy, fake = self.policy(safest)
        calls = calls_with_band(320)
        for decision, actor, field, hold, options, kept in calls:
            chosen = policy.choose(decision, actor, field, hold, options, kept)
            band = band_of(kept, 320)
            self.assertEqual(decision.threat.get(chosen.endpoint, 0), min(decision.threat.get(o.endpoint, 0) for o in band))
        self.assertEqual(policy.stats["adopted"], len(calls))
        self.assertEqual(len(fake.calls), 2 * len(calls))
        self.assertEqual({row["order"] for row in policy.requests}, {"fwd", "rev"})
        self.assertEqual({call[0] for call in fake.calls}, {policy.system})
        self.assertIn("CAUTIOUS", policy.system)

    def test_different_answers_fall_back_to_the_rule(self):
        policy, fake = self.policy(lambda screen, aliases: aliases[0])       # 늘 첫 자리: 순서를 뒤집으면 다른 후보
        calls = calls_with_band(320)
        for decision, actor, field, hold, options, kept in calls:
            chosen = policy.choose(decision, actor, field, hold, options, kept)
            self.assertIs(chosen, GameAIPolicy().choose(decision, actor, field, hold, options, kept))
        self.assertEqual(policy.stats["disagree"], len(calls))
        self.assertEqual(policy.stats["adopted"], 0)

    def test_broken_answers_fall_back_to_the_rule(self):
        for broken in ("not json", '{"scores": [1], "choice": "c1"}', '{"scores": [1, 2], "choice": "zz"}'):
            policy, fake = self.policy(lambda screen, aliases, text=broken: text)
            decision, actor, field, hold, options, kept = calls_with_band(320)[0]
            chosen = policy.choose(decision, actor, field, hold, options, kept)
            self.assertIs(chosen, GameAIPolicy().choose(decision, actor, field, hold, options, kept))
            self.assertEqual(policy.stats["error"], 1)
            self.assertEqual(len(fake.calls), 1)                              # 첫 순서에서 못 읽으면 둘째는 묻지 않는다
            self.assertEqual(sum(policy.errors.values()), 1)
            self.assertTrue(policy.requests[-1]["error"])

    def test_runner_failure_falls_back_to_the_rule(self):
        class Dead(FakeRunner):
            def ask(self, system, user, schema):
                return {"ok": False, "kind": "timeout", "error": "응답 없음", "ms": 5}

        policy = PickerPolicy("llm", delta=320, persona="reckless", runner=Dead(), cache=None)
        decision, actor, field, hold, options, kept = calls_with_band(320)[0]
        self.assertIs(policy.choose(decision, actor, field, hold, options, kept),
                      GameAIPolicy().choose(decision, actor, field, hold, options, kept))
        self.assertEqual(dict(policy.errors), {"timeout": 1})

    def test_same_input_is_asked_once(self):
        policy, fake = self.policy(cache=AnswerCache(None))
        call = calls_with_band(320)[0]
        policy.choose(*call)
        asked = len(fake.calls)
        policy.choose(*call)
        self.assertEqual((asked, len(fake.calls)), (2, 2))
        self.assertEqual(policy.stats["cached"], 2)
        self.assertEqual([row["cached"] for row in policy.requests], [False, False, True, True])

    def test_cache_file_is_read_back_and_keyed_by_runner(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "cache.jsonl"
            schema = answer_schema(["c1", "c2"])
            key = AnswerCache.key(FakeRunner.identity, "system", "user", schema)
            AnswerCache(path).put(key, '{"scores":[1,2],"choice":"c2"}', {"ms": 7})
            self.assertEqual(AnswerCache(path).get(key)["content"], '{"scores":[1,2],"choice":"c2"}')
            self.assertNotIn(b"\r", path.read_bytes())
            other = dict(FakeRunner.identity, backend="cublas")
            self.assertNotEqual(key, AnswerCache.key(other, "system", "user", schema))
            self.assertNotEqual(key, AnswerCache.key(FakeRunner.identity, "system", "user", answer_schema(["c1", "c2"], True)))

    def test_cache_file_with_a_torn_tail_is_still_usable(self):
        """쓰는 도중에 PC가 꺼져 끝줄이 깨진(0으로 채워진) 파일: 온전한 줄은 읽고, 새 답은 새 줄에 덧붙인다."""
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "cache.jsonl"
            AnswerCache(path).put("k1", "first", {})
            with path.open("ab") as handle:
                handle.write(b'{"key": "k2", "cont' + bytes(64))          # 쓰다 만 줄 + 0
            cache = AnswerCache(path)
            self.assertEqual(cache.get("k1")["content"], "first")
            self.assertIsNone(cache.get("k2"))
            self.assertEqual(cache.skipped, 1)
            cache.put("k3", "third", {})
            again = AnswerCache(path)
            self.assertEqual((again.get("k1")["content"], again.get("k3")["content"]), ("first", "third"))
            self.assertEqual(again.skipped, 1)

    def test_no_floor_llm_asks_once_and_plays_its_pick(self):
        fake = FakeRunner(lambda screen, aliases: aliases[-1])
        policy = PickerPolicy("llm", runner=fake, cache=None)
        self.assertIn("Goal:", policy.system)
        asked = 0
        for decision, actor, field, hold, options, kept in battle_calls():
            if not options:
                continue
            before = len(fake.calls)
            chosen = policy.choose(decision, actor, field, hold, options, kept)
            self.assertEqual(len(fake.calls), before + 1)
            view = build_view(decision, actor, field, hold, options)
            self.assertIs(chosen, view.groups[-1].best)
            self.assertEqual(json.loads(fake.calls[-1][1])["candidates"][0]["action"], "wait")
            asked += 1
        self.assertEqual(policy.stats["picked"], asked)

    def test_answer_schema_and_reader(self):
        schema = answer_schema(["c1", "c2", "c3"])
        self.assertEqual(list(schema["properties"]), ["scores", "choice"])
        self.assertEqual(schema["required"], ["scores", "choice"])
        self.assertEqual(schema["properties"]["scores"]["minItems"], 3)
        self.assertEqual(list(answer_schema(["c1"], reason=True)["properties"]), ["scores", "choice", "reason"])
        self.assertEqual(read_answer('{"scores":[1,2,3],"choice":"c2"}', ["c1", "c2", "c3"]), ([1, 2, 3], "c2", ""))
        self.assertEqual(read_answer('{"scores":[1,2,11],"choice":"c2"}', ["c1", "c2", "c3"])[2], "scores")
        self.assertEqual(read_answer('{"scores":[1,2,3],"choice":"c9"}', ["c1", "c2", "c3"])[2], "choice")
        self.assertEqual(read_answer("[1]", ["c1"])[2], "parse")


FAKE_SERVE = r'''
import json, sys, time
print("실행기의 다른 출력", flush=True)
sys.stdout.write('@@LLM {"ready": true, "loadMs": 5}\n'); sys.stdout.flush()
for line in sys.stdin.buffer:
    body = json.loads(line.decode("utf-8"))
    if body.get("quit"):
        break
    if body["user"] == "die":
        sys.exit(3)
    if body["user"] == "sleep":
        time.sleep(30)
    if body["user"] == "fail":
        reply = {"id": body["id"], "ok": False, "error": "boom"}
    else:
        reply = {"id": body["id"], "ok": True, "content": body["user"] + "|" + str(body["seed"]), "ms": 3,
                 "tokensEvaluated": 10, "tokensPredicted": 2, "stop": "eos"}
    print("잡음", flush=True)
    sys.stdout.buffer.write(("@@LLM " + json.dumps(reply, ensure_ascii=False) + "\n").encode("utf-8")); sys.stdout.flush()
'''


class RunnerTests(unittest.TestCase):
    """실행기와의 줄 주고받기. 확인 프로그램 대신 같은 약속을 지키는 작은 파이썬 스크립트를 띄운다."""

    def setUp(self):
        self.folder = tempfile.TemporaryDirectory()
        script = Path(self.folder.name) / "fake_serve.py"
        script.write_text(FAKE_SERVE, encoding="utf-8")
        self.runner = LlamaLibRunner({"runner": "fake", "version": "0", "backend": "none", "exe": sys.executable,
                                      "model": str(script), "options": {"temperature": 0, "seed": 42, "n_predict": 200},
                                      "cachePrompt": False, "timeoutSeconds": 2})

    def tearDown(self):
        self.runner.close(kill=True)
        self.folder.cleanup()

    def test_ask_reads_only_marked_lines_and_keeps_korean(self):
        reply = self.runner.ask("system", "한글 화면", {"type": "object"})
        self.assertEqual((reply["ok"], reply["content"], reply["ms"]), (True, "한글 화면|42", 3))
        self.assertEqual(self.runner.load_ms, 5)
        self.assertEqual(self.runner.ask("system", "둘째", {})["content"], "둘째|42")

    def test_request_error_keeps_the_runner(self):
        reply = self.runner.ask("system", "fail", {})
        self.assertEqual((reply["ok"], reply["kind"], reply["error"]), (False, "request", "boom"))
        self.assertTrue(self.runner.ask("system", "again", {})["ok"])

    def test_dead_runner_is_reported_and_started_again(self):
        self.assertEqual(self.runner.ask("system", "die", {})["kind"], "runner")
        self.assertTrue(self.runner.ask("system", "again", {})["ok"])

    def test_timeout_is_reported_and_started_again(self):
        self.assertEqual(self.runner.ask("system", "sleep", {})["kind"], "timeout")
        self.assertTrue(self.runner.ask("system", "again", {})["ok"])

    def test_missing_program_is_a_runner_error(self):
        runner = LlamaLibRunner(dict(self.runner.config, exe="없는 프로그램.exe"))
        self.assertEqual(runner.ask("system", "user", {})["kind"], "runner")


class RecordTests(unittest.TestCase):
    def test_replica_record_shape_is_unchanged(self):
        record, _ = sim_run.run_battle(ASSETS.stage(STAGE), ASSETS, make_player_policy("rush"),
                                       make_enemy_policy("game"), 0)
        self.assertEqual(record.planner, {})
        self.assertEqual(list(asdict(record)), [f.name for f in fields(sim_run.BattleRecord)])

    def test_picker_summary_goes_into_the_battle_record(self):
        record, _ = sim_run.run_battle(ASSETS.stage(STAGE), ASSETS, make_player_policy("rush"),
                                       make_enemy_policy("band20:rand"), 0)
        summary = record.planner["enemy"]
        self.assertEqual(summary["picker"], "band20:rand")
        self.assertEqual(summary["decisions"], summary["single"] + summary["picked"])
        self.assertEqual((summary["requests"], summary["errors"]), (0, {}))

    def test_run_folder_gets_the_decision_records(self):
        with tempfile.TemporaryDirectory() as folder:
            with redirect_stdout(io.StringIO()):
                code = sim_run.main(["--stages", STAGE, "--seeds", "1", "--player", "rush", "--enemy", "band20:rand,game",
                                     "--out", folder])
            self.assertEqual(code, 0)
            raw = (Path(folder) / "decisions.jsonl").read_bytes()
            self.assertNotIn(b"\r", raw)
            rows = [json.loads(line) for line in raw.decode("utf-8").splitlines()]
            self.assertTrue(rows)
            self.assertEqual({(r["stage"], r["player"], r["seed"], r["enemy"]) for r in rows},
                             {(STAGE, "rush", 0, "enemy-band20:rand")})
            for row in rows:
                self.assertTrue(0 <= row["rule"] < len(row["listed"]) and 0 <= row["picked"] < len(row["listed"]))
                self.assertEqual(set(row["listed"][0]), {"kind", "n", "total", "threat", "dies", "steps", "at"})
            described = json.loads((Path(folder) / "picker_run.json").read_text(encoding="utf-8"))
            self.assertEqual(described["enemy-band20:rand"]["delta"], 20)
            self.assertFalse((Path(folder) / "llm_requests.jsonl").exists())


if __name__ == "__main__":
    unittest.main()
