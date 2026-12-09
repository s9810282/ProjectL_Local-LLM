"""게임 Core의 새 룰(적 AI 종류 Tactical · TacticalReckless · TacticalCautious) 결정 내보내기와 시뮬레이터 `tac`을 맞대 본다.

설계 docs/2026-12-08-tac-core-port-design.md (FP13 기록 꼴, §5의 V3~V5). 부르는 곳: `python tools/core_compare.py tac <dump 폴더>`.

줄마다 하는 일
  1. Core의 결정 직전 판을 시뮬레이터 상태로 되살린다(core_compare.build_state).
  2. 시뮬레이터 정책의 턴 상태를 Core가 그 줄에 적은 것(`tac.state`)으로 맞춘다.
  3. 시뮬레이터 `tac`에게 한 결정을 내게 해 행동 · 가만히 있은 유닛 · 고른 후보의 항과 사실을 견준다.
  4. Core의 상태 관리를 따로 본다: 시뮬레이터가 그 결정을 낸 뒤의 턴 상태가 Core의 다음 줄의 `tac.state`와 같은가,
     새 턴의 `stall`이 지난 턴의 두 표시(칠 수 있었나 · 쳤나)에서 나온 값과 같은가, 전투의 첫 줄이 빈 상태인가.

견줌의 묶음(돌리기 전에 정한 것)
  fallback  Core가 지금 게임 AI로 넘긴 결정. V4에서 센다(선: 0). 같음 비율에서 뺀다.
  outside   시뮬레이터가 읽지 않는 것이 낀 줄: 도발이 걸린 결정, 시뮬레이터에 없는 환경, 여러 칸 유닛. 따로 센다.
  main      그 밖. **V3의 같음 비율 = main에서 행동이 같은 줄 ÷ main의 줄**(시뮬레이터 쪽 오류는 다름으로 센다).

2026-12-08 Q-F6(결과를 본 뒤의 사용자 결정): 하붑(모래폭풍) 영역이 있는 줄도 outside로 센다. 게임은 영역 안팎을 가로지르는
칸 조준을 거절하고 시뮬레이터는 하붑을 돌리지 않는다. 처음 정한 묶음(그 줄을 main에 둔 것)으로 센 값도 요약에 함께 적는다.
그 값으로는 선을 넘지 못했다(설계 문서 §11.3 · §11.4).

2026-12-09 LLM 고르는 층(설계 docs/2026-12-09-tac-llm-unity-design.md §5의 U1~U3): 적 AI 종류 TacticalLlmReckless · TacticalLlmCautious로
내보낸 폴더도 받는다. 줄마다 시뮬레이터의 고르는 층(sim/tac_llm.py)을 같은 판에 세워 견준다.
  U2  화면 글자: Core가 줄에 실은 정해진 순서의 화면(`tac.picks[].screen`)과 시뮬레이터가 그 판에서 만든 화면이 글자까지 같은가.
  U3  흐름: 같은 가짜 묻는 길(화면의 사실만으로 답하는 규칙. Core 쪽은 TacFakeOracle.cs)로 두 쪽이 같은 수를 두는가.
      고르는 층의 줄(범위 안 후보 수 · 묶음 수 · 잘린 수 · 룰의 묶음 · 고른 묶음 · 어떻게)도 견준다.
묻는 길을 비우고 내보낸 폴더(U1)는 Core가 묻지 않았으므로 시뮬레이터도 묻지 않게 하고(룰의 선택) 화면만 견준다.
"""

from __future__ import annotations

import json
from collections import Counter, defaultdict
from pathlib import Path

import sim.rules as sim_rules
import sim.tac_ai as sim_tac_ai
from sim.assets import ChoiceMode
from sim.rules import Attack, EndTurn, RuleError
from sim.tac_ai import TacPolicy, tac_from_name

try:
    from sim.tac_llm import TacPickerPolicy, build_view
except ImportError:      # 시뮬레이터의 고르는 층(sim/tac_llm.py)이 없는 체크아웃: 룰만 쓰는 종류의 견줌은 그대로 돈다
    TacPickerPolicy = build_view = None

PERSONA_NAME = {"none": "tac", "reckless": "tac:reckless", "cautious": "tac:cautious"}
MODEL_PERSONA = {"Tactical": "none", "TacticalReckless": "reckless", "TacticalCautious": "cautious",
                 "TacticalLlmReckless": "none", "TacticalLlmCautious": "none"}      # LLM 종류의 바닥 룰은 기준 줄이다
LLM_MODELS = {"TacticalLlmReckless": "reckless", "TacticalLlmCautious": "cautious"}   # 고르는 층의 성격(지시문)
# 화면의 유닛 이름: 시뮬레이터는 유닛 에셋의 파일 이름을, 게임 Core는 유닛 키의 열거 이름을 안다. 둘이 다른 유닛은 Core의 화면이
# 시뮬레이터의 이름을 적는다(TacScreen.NameOf, 설계 문서 §9.3 · §9.4). 이 표는 그 표와 같아야 한다(시험이 유닛 에셋과 견준다).
# 에셋이 없는 판(하네스의 시험 판)에서 시뮬레이터의 유닛 이름을 만들 때 쓴다.
SCREEN_NAMES = {"Unit_UndeadCannonCart": "Unit_UndeadCannon"}
LLM_DELTA = 100                     # 허용 범위의 폭 ‰(Core의 TacPicker.Delta)
SCREEN_LINE = 0.98                  # U2의 선(설계 §5. 기대는 100%)
OPTION_KEYS = ("cell", "move", "aim", "attack", "total")
TERM_KEYS = ("gain", "will", "next", "loss", "together", "advance", "place")
FACT_KEYS = ("hits", "reach", "lost", "lethal", "shared", "strikeNext")
STATE_KEYS = ("done", "pending", "waiting", "asked", "moves", "could", "struck", "stall")
OUTSIDE_NOTES = ("시뮬레이터에 없는 환경", "여러 칸 유닛")
LINE = 0.98          # V3의 선(설계 Q-F4)


# ---------------------------------------------------------------- 턴 상태 (FP13의 state 꼴)
def aim_of(value):
    """기록의 조준([x, y] · 방향 이름 · null) → 시뮬레이터의 조준(튜플 · 글자 · None)."""
    return tuple(value) if isinstance(value, list) else value


def aim_json(aim):
    return list(aim) if isinstance(aim, tuple) else aim


def turn_state(policy: TacPolicy) -> dict:
    """시뮬레이터 정책의 턴 상태를 기록 꼴로."""
    return {"done": sorted(policy._done),
            "pending": [{"uid": uid, "aim": aim_json(attack.aim)} for uid, attack in sorted(policy._pending.items())],
            "waiting": [{"uid": uid, "moves": moves} for uid, moves in sorted(policy._waiting.items())],
            "asked": sorted(policy._asked), "moves": policy._moves, "could": policy._could, "struck": policy._struck,
            "stall": policy._stall}


def normal_state(state: dict) -> dict:
    """Core가 적은 턴 상태를 같은 순서로 정리한 것(목록의 순서 차이를 없앤다)."""
    return {"done": sorted(int(uid) for uid in state["done"]),
            "pending": sorted(({"uid": int(p["uid"]), "aim": p["aim"]} for p in state["pending"]), key=lambda p: p["uid"]),
            "waiting": sorted(({"uid": int(w["uid"]), "moves": int(w["moves"])} for w in state["waiting"]),
                              key=lambda w: w["uid"]),
            "asked": sorted(int(uid) for uid in state["asked"]), "moves": int(state["moves"]),
            "could": bool(state["could"]), "struck": bool(state["struck"]), "stall": int(state["stall"])}


def set_turn_state(policy: TacPolicy, round_number: int, state: dict) -> None:
    """정책의 턴 상태를 그 기록으로 맞춘다. 라운드를 맞춰 두어 `act`가 새 턴으로 보고 비우지 않게 한다."""
    state = normal_state(state)
    policy._turn = round_number
    policy._done = set(state["done"])
    policy._pending = {p["uid"]: Attack(p["uid"], aim_of(p["aim"])) for p in state["pending"]}
    policy._waiting = {w["uid"]: w["moves"] for w in state["waiting"]}
    policy._holds = {uid: "hold_best" for uid in policy._waiting}
    policy._asked = set(state["asked"])
    policy._moves, policy._could, policy._struck, policy._stall = state["moves"], state["could"], state["struck"], state["stall"]


def next_stall(post: dict) -> int:
    """지난 턴의 끝 상태에서 나오는 새 턴의 대치 수(계획 TP-29)."""
    return post["stall"] + 1 if post["could"] and not post["struck"] else 0


def fresh_turn(stall: int) -> dict:
    return {"done": [], "pending": [], "waiting": [], "asked": [], "moves": 0, "could": False, "struck": False, "stall": stall}


def state_diffs(core: dict, sim: dict) -> list[str]:
    core = normal_state(core)
    return [key for key in STATE_KEYS if core[key] != sim[key]]


# ---------------------------------------------------------------- 후보 하나의 견줌
def option_diffs(core: dict | None, sim: dict | None) -> list[str]:
    """후보 기록 둘에서 다른 칸의 이름. 한쪽만 없으면 ["missing"]."""
    if core is None or sim is None:
        return [] if core is None and sim is None else ["missing"]
    diffs = [key for key in OPTION_KEYS if core.get(key) != sim.get(key)]
    diffs += [f"terms.{key}" for key in TERM_KEYS if int(core["terms"].get(key, 0)) != int(sim["terms"].get(key, 0))]
    core_facts, sim_facts = core.get("facts") or {}, sim.get("facts") or {}
    for key in FACT_KEYS:
        left, right = core_facts.get(key), sim_facts.get(key)
        if key == "hits":
            left, right = sorted(list(h) for h in left or []), sorted(list(h) for h in right or [])
        if left != right:
            diffs.append(f"facts.{key}")
    return diffs


def action_tuple(action) -> tuple:
    """core_compare.sim_action과 같은 꼴(이 모듈이 그 파일을 되부르지 않게 따로 둔다)."""
    if isinstance(action, Attack):
        return ("attack", action.uid, action.aim)
    if isinstance(action, EndTurn):
        return ("end", 0, None)
    return ("move", action.uid, action.path[-1])


def classify(core: tuple, sim: tuple) -> str:
    if core == sim:
        return "same"
    if core[0] == "end":
        return "core_ends"
    if sim[0] == "end":
        return "sim_ends"
    if core[1] != sim[1]:
        return "actor"
    if core[0] != sim[0]:
        return "kind"
    return "aim" if core[0] == "attack" else "endpoint"


def compare_decision(policy: TacPolicy, state, core_action: tuple, record: dict) -> dict:
    """한 줄의 견줌. policy의 턴 상태를 record["state"]로 맞추고 한 결정을 내게 한다."""
    set_turn_state(policy, state.round, record["state"])
    before = dict(policy._waiting)
    action = policy.act(state)
    sim = action_tuple(action)
    held = sorted(uid for uid, moves in policy._waiting.items() if before.get(uid) != moves)
    result = {"result": classify(core_action, sim), "core": core_action, "sim": sim, "post": turn_state(policy),
              "held": sorted(int(uid) for uid in record.get("held") or []) == held, "simHeld": held,
              "chosen": None, "rule": None, "options": None, "win": None, "how": None}
    if sim[0] != "end" and record.get("how") not in ("end", "fallback") and policy.last_decision.get("uid") == record.get("unit"):
        last = policy.last_decision
        result.update(chosen=option_diffs(record.get("chosen"), last["chosen"]), rule=option_diffs(record.get("rule"), last["rule"]),
                      options=record.get("options") == last["options"], win=bool(record.get("win")) == bool(last["win"]),
                      how=record.get("how") == last["how"])
    return result


# ---------------------------------------------------------------- LLM 고르는 층: 가짜 묻는 길 (설계 2026-12-09 FU9)
FAKE_RULES = ("safest", "boldest", "first", "garbage", "refuse", "silent", "mixed")
GARBAGE = "c99"                     # 못 읽을 답(JSON이 아니다)


def fragment(candidate: dict) -> str:
    """후보의 사실 글자: 화면에 적힌 그 후보에서 id를 뺀 빈칸 없는 JSON 조각. 가짜 묻는 길의 동점은 이 글자의 순서로 깬다."""
    return json.dumps({k: v for k, v in candidate.items() if k != "id"}, ensure_ascii=False, separators=(",", ":"))


def mixed_rule(user: str) -> str:
    """mixed가 그 화면에서 쓰는 규칙: 화면의 모든 글자 값의 합을 7로 나눈 나머지. 두 순서의 화면은 글자의 구성이 같아 같은 규칙이 걸린다."""
    slot = sum(ord(ch) for ch in user) % 7
    return "garbage" if slot == 0 else "first" if slot == 1 else "safest" if slot <= 4 else "boldest"


def fake_answer(rule: str, user: str, reason: bool = False) -> str:
    """가짜 묻는 길의 답 글자. Core의 TacFakeOracle.Answer와 같은 규칙 · 같은 글자다.
    safest = 덜 맞는 쪽(canDie가 거짓인 후보 먼저, 다음으로 expectedHpLoss가 가장 낮은 후보),
    boldest = 앞서는 쪽(치는 후보 먼저, 다음으로 stepsToAttackCell.after가 가장 작은 후보. null은 맨 뒤),
    first = 늘 첫 별칭(두 순서에서 갈린다), garbage = 못 읽을 답, mixed = 화면마다 위의 넷 가운데 하나."""
    if rule.startswith("slow:"):
        rule = rule[5:]
    if rule == "mixed":
        rule = mixed_rule(user)
    if rule == "garbage":
        return GARBAGE
    candidates = json.loads(user)["candidates"]
    places = range(len(candidates))
    if rule == "first":
        chosen = 0
    elif rule == "safest":
        chosen = min(places, key=lambda i: (bool(candidates[i]["nextPlayerTurn"]["canDie"]),
                                            candidates[i]["nextPlayerTurn"]["expectedHpLoss"], fragment(candidates[i])))
    elif rule == "boldest":
        chosen = min(places, key=lambda i: (not candidates[i]["hits"], candidates[i]["stepsToAttackCell"]["after"] is None,
                                            candidates[i]["stepsToAttackCell"]["after"] or 0, fragment(candidates[i])))
    else:
        raise ValueError(f"모르는 가짜 묻는 길: {rule}")
    scores = ",".join("9" if place == chosen else "1" for place in places)
    tail = ',"reason":"가짜 답"' if reason else ""
    return '{"scores":[' + scores + '],"choice":' + json.dumps(candidates[chosen]["id"]) + tail + "}"


class FakeOracle:
    """시뮬레이터의 고르는 층에 끼우는 가짜 실행기(LlamaLibRunner.ask와 같은 꼴). rule이 None이면 부르면 안 된다."""
    identity = {"runner": "fake", "version": "0", "backend": "none", "model": "none", "options": {}, "cachePrompt": False}

    def __init__(self, rule: str | None):
        self.rule = rule
        self.calls = 0

    def ask(self, system: str, user: str, schema: dict) -> dict:
        self.calls += 1
        if self.rule is None:
            raise RuntimeError("묻는 길이 빈 견줌에서 시뮬레이터가 물었습니다")
        if self.rule == "refuse":
            return {"ok": False, "kind": "request", "error": "가짜 요청 오류", "ms": 1}
        if self.rule == "silent":
            return {"ok": False, "kind": "timeout", "error": "응답 없음", "ms": 1}
        return {"ok": True, "content": fake_answer(self.rule, user, "reason" in schema["properties"]), "ms": 1, "wallMs": 1}


class ReplayPicker(TacPickerPolicy or object):
    """견줌용 고르는 층. 시뮬레이터의 고르는 층 그대로이되, Core만 가진 규칙으로 Core가 묻지 않은 결정은 따라서 묻지 않는다:
    묻는 길이 빔(skip no_oracle), 오류가 이어져 그 전투에서 그만 묻기(skip errors), 고르는 층의 예외. 그 결정에는 룰의 선택을 둔다.
    결정마다 정해진 순서의 화면 글자를 남긴다(screens). 시뮬레이터 파일은 바꾸지 않는다."""

    def __init__(self, persona: str, fake: str | None):
        if TacPickerPolicy is None:
            raise RuntimeError("시뮬레이터의 고르는 층(LLMTest/sim/tac_llm.py)이 없어 LLM 종류를 견줄 수 없습니다")
        super().__init__("llm", LLM_DELTA, persona=persona, runner=FakeOracle(fake), cache=None)
        self.begin_battle(0)
        self.follow: list[dict] = []        # 이 줄에서 Core가 묶음을 둘 이상 본 결정의 기록, 순서대로
        self.screens: list[str] = []        # 이 줄에서 시뮬레이터가 만든 화면(이기는 수가 아닌 결정마다), 순서대로

    def choose(self, state, unit, options, rule):
        before = len(self.picks)
        chosen = super().choose(state, unit, options, rule)
        if len(self.picks) > before:        # 이기는 수가 아니면 한 줄이 남는다. 같은 재료로 화면을 한 번 더 만든다
            context = self._context
            steps = context.nearest(unit.cell) if context is not None and context.unit.uid == unit.uid else None
            listed = [o for o in options if o.total >= rule.total - self.delta]
            self.screens.append(build_view(state, unit, listed, steps).render("fwd")[0])
        return chosen

    def _pick(self, state, unit, view, listed, rule_index):
        entry = self.follow.pop(0) if self.follow else None
        if entry is not None and (entry.get("how") == "skip" or entry.get("error") == "exception"):
            return rule_index, entry["how"]
        return super()._pick(state, unit, view, listed, rule_index)


PICK_KEYS = ("unit", "listed", "groups", "cut", "rule", "picked", "how")


def compare_llm_decision(policy: ReplayPicker, state, core_action: tuple, record: dict) -> dict:
    """LLM 종류의 한 줄: compare_decision에 고르는 층의 줄과 화면 글자의 견줌을 더한다.
    picks = 다른 칸의 이름들(줄 수가 다르면 "count"), screens = (견준 화면 수, 같은 수), screenDiff = 처음 다른 화면."""
    core = record.get("picks") or []
    asked = [p for p in core if not (p.get("how") == "skip" and p.get("skip") == "win")]     # 시뮬레이터는 이기는 수의 줄을 남기지 않는다
    policy.picks, policy.requests, policy.screens = [], [], []
    policy.follow = [p for p in asked if int(p.get("groups") or 0) > 1 or p.get("error") == "exception"]
    wins = policy.pick_stats["win"]
    found = compare_decision(policy, state, core_action, record)
    diffs = []
    if len(asked) != len(policy.picks) or sum(1 for p in core if p.get("skip") == "win") != policy.pick_stats["win"] - wins:
        diffs.append("count")
    for mine, theirs in zip(asked, policy.picks):
        sim = {"unit": theirs["uid"], "listed": theirs["listed"], "groups": len(theirs["groups"]), "cut": theirs["cut"],
               "rule": theirs["rule"], "picked": theirs["picked"], "how": theirs["how"]}
        diffs += [key for key in PICK_KEYS if mine.get(key) != sim[key] and key not in diffs]
    compared = same = 0
    first = None
    for mine, text in zip(asked, policy.screens):
        if "screen" not in mine:
            continue
        compared += 1
        if mine["screen"] == text:
            same += 1
        elif first is None:
            first = {"unit": mine.get("unit"), "core": mine["screen"], "sim": text}
    found.update(picks=diffs, screens=(compared, same), screenDiff=first,
                 hows=[p.get("how") + (":" + str(p.get("skip") or p.get("error")) if p.get("how") in ("skip", "error") else "")
                       for p in core])
    return found


# ---------------------------------------------------------------- 하붑(모래폭풍) 기믹
def haboob_area(line: dict) -> frozenset | None:
    """결정 줄에 적힌 하붑 영역. 줄에 haboob 칸이 없으면(12-08 첫 내보내기) None, 기믹이 없는 판이면 빈 집합."""
    if "haboob" not in line:
        return None
    storm = line["haboob"]
    return frozenset(tuple(cell) for cell in storm["cells"]) if storm else frozenset()


class HaboobRule:
    """진단 전용: 게임의 하붑 조준 규칙을 시뮬레이터의 조준 판정에 덧씌운다. 시뮬레이터 파일은 바꾸지 않는다.

    게임 규칙(HaboobTargetingRules.CanDesignate, CombatAttackQueries.DirectAimFailure): 한 칸을 골라 조준하는 공격은
    공격자 칸과 조준 칸이 둘 다 영역 안이거나 둘 다 영역 밖이어야 한다. 시뮬레이터는 하붑 기믹을 돌리지 않는다
    (sim/assets.py StageDef.gimmicks). 이 클래스는 "Core와 시뮬레이터가 갈린 까닭이 이 규칙 하나인가"를 볼 때만 쓴다."""

    def __init__(self):
        self.area: frozenset = frozenset()
        self._original = sim_rules.resolve_attack

    def install(self) -> None:
        original = self._original

        def resolve(state, unit, aim):
            if (self.area and unit.defn.targeting.choice is ChoiceMode.SINGLE and isinstance(aim, tuple)
                    and (unit.cell in self.area) != (aim in self.area)):
                raise RuleError("하붑 영역 안팎을 가로지르는 조준입니다")
            return original(state, unit, aim)

        sim_rules.resolve_attack = resolve          # legal_attacks가 쓴다
        sim_tac_ai.resolve_attack = resolve         # tac의 "그 칸에서 맞히나"(_hits)가 쓴다

    def remove(self) -> None:
        sim_rules.resolve_attack = self._original
        sim_tac_ai.resolve_attack = self._original


# ---------------------------------------------------------------- 폴더 하나의 견줌
def gimmick_cells(record: dict | None) -> int:
    """그 세션에서 매긴 후보 칸 가운데 기믹 손실이 있는 칸 수(설계 §12 GH7). 기믹 읽기가 없던 내보내기와 예보가 없는 세션은 0."""
    return int(((record or {}).get("gimmick") or {}).get("cells") or 0)


def bucket_of(decision: dict, record: dict | None, notes: list, storm: frozenset | None = None,
              overlaid: bool = False) -> str:
    """storm = 그 줄의 하붑 영역(haboob_area). 영역이 있는 줄은 outside다(12-08 Q-F6). storm을 주지 않으면 처음 정한 묶음이다.
    overlaid = 진단(--haboob-rule): 하붑 규칙을 시뮬레이터에 덧씌웠으므로 영역이 있는 줄도 main에 둔다.
    기믹 예보가 걸린 줄(gimmick_cells > 0)도 outside다: 게임 쪽 판만 기믹을 읽는다(설계 §12 GH8)."""
    if record is not None and record.get("how") == "fallback":
        return "fallback"
    if int(decision.get("taunt") or 0) != 0 or any(mark in note for note in notes for mark in OUTSIDE_NOTES):
        return "outside"
    if gimmick_cells(record) > 0:
        return "outside"
    if storm and not overlaid:
        return "outside"
    return "main"


def timing_lines(timings: list[dict]) -> list[str]:
    """V6(선 없음, 보고): 결정 하나의 시간. ms = 세션을 만든 때부터 결정이 준비될 때까지, maxStepMs = 한 번 멈출 때까지 가장 긴 구간."""
    if not timings:
        return ["", "## 결정 시간 (V6)", "", "- 결정 줄에 시간 칸(tacTiming)이 없습니다."]

    def stats(values: list[float]) -> str:
        ordered = sorted(values)
        pick = lambda q: ordered[min(len(ordered) - 1, int(q * len(ordered)))]
        return (f"평균 {sum(ordered) / len(ordered):.1f} | {pick(0.5):.1f} | {pick(0.95):.1f} | {ordered[-1]:.1f} | "
                f"{sum(1 for v in ordered if v > 16.0)}")

    lines = ["", "## 결정 시간 (V6, ms)", "",
             "| 묶음 | 줄 | 재는 것 | 평균 | 중앙 | 95% | 최대 | 16ms 넘는 줄 |", "|---|---:|---|---:|---:|---:|---:|---:|"]
    groups = [("전체", timings)] + [(f"how = {how}", [t for t in timings if t["how"] == how])
                                    for how in sorted({str(t["how"]) for t in timings})]
    for name, group in groups:
        if not group:
            continue
        lines.append(f"| {name} | {len(group)} | 결정 전체 | " + stats([float(t["ms"]) for t in group]).replace("평균 ", "") + " |")
        lines.append(f"| {name} | {len(group)} | 한 번 멈출 때까지 가장 긴 구간 | "
                     + stats([float(t["maxStepMs"]) for t in group]).replace("평균 ", "") + " |")
    slow = max(timings, key=lambda t: float(t["ms"]))
    lines += ["", f"- 가장 오래 걸린 결정: {slow['tag']} {float(slow['ms']):.1f}ms(구간 {slow['steps']}개)",
              f"- 결정 하나의 구간 수: 평균 {sum(int(t['steps']) for t in timings) / len(timings):.1f}"]
    return lines


def run_tac(folder: Path, out: Path, stages: str | None, tools, haboob_rule: bool = False) -> int:
    """tools = core_compare 모듈(판 되살리기와 읽기 도우미를 빌려 쓴다).
    haboob_rule = 진단: 게임의 하붑 조준 규칙을 시뮬레이터에 덧씌우고 견준다(HaboobRule). V3 판정에는 쓰지 않는다."""
    rule = HaboobRule() if haboob_rule else None
    if rule is not None:
        rule.install()
    try:
        return _run_tac(folder, out, stages, tools, rule)
    finally:
        if rule is not None:
            rule.remove()


def _run_tac(folder: Path, out: Path, stages: str | None, tools, rule: HaboobRule | None) -> int:
    meta = json.loads((folder / "meta.json").read_text(encoding="utf-8"))
    model = meta.get("decisionModel")
    if model not in MODEL_PERSONA:
        raise SystemExit(f"새 룰로 내보낸 폴더가 아닙니다(meta.json decisionModel = {model}).")
    llm = LLM_MODELS.get(model)                 # 고르는 층의 성격. 룰만 쓰는 종류면 None
    fake = meta.get("tacOracle") or None        # 내보낼 때 쓴 가짜 묻는 길. 묻는 길을 비웠으면 None
    if fake == "none":
        fake = None
    if llm and fake is not None and fake not in FAKE_RULES:
        raise SystemExit(f"모르는 가짜 묻는 길입니다(meta.json tacOracle = {fake}).")
    layer = Counter()                           # 고르는 층의 견줌(U3): 줄 수, 다른 줄 수, 칸마다 다른 줄 수, Core가 정한 길
    screens = {name: [0, 0] for name in ("main", "outside", "fallback")}       # 화면 글자(U2): 묶음마다 [견준 수, 같은 수]
    screen_notes: list[dict] = []
    out.mkdir(parents=True, exist_ok=True)
    assets = tools.GameAssets()
    defs = tools.Definitions(assets)
    key_to_stage = {key: name for name, key in tools.stage_keys().items()}
    policies: dict[str, TacPolicy] = {}
    order = ["same", "endpoint", "aim", "kind", "actor", "core_ends", "sim_ends", "error"]
    counts = {name: Counter() for name in ("main", "outside", "fallback")}
    by_stage, by_script, by_kind = defaultdict(Counter), defaultdict(Counter), defaultdict(Counter)
    record_stats, state_stats, note_counts = Counter(), Counter(), Counter()
    mismatches, errors, state_notes = [], [], []
    timings: list[dict] = []                    # V6: 결정 줄의 tacTiming(있을 때만). {ms, steps, maxStepMs, how}
    by_storm = {name: Counter() for name in ("있음", "없음", "기록 없음")}     # 처음 정한 main 묶음을 하붑 영역으로 가른 것
    by_gimmick = Counter()                      # 기믹 예보가 걸린 줄(outside로 센다. 설계 §12 GH8)
    previous: dict[tuple, dict] = {}
    started: set = set()
    for number, text in enumerate(tools.read_lines(folder, "decisions.jsonl"), 1):
        line = json.loads(text)
        stage_name = key_to_stage[line["stage"]]
        if stages and stage_name.replace("Combat_LD_", "") not in stages.split(","):
            continue
        tag = f"{stage_name}/{line['script']}/r{line['round']}#{line['ordinal']}"
        record = line.get("tac")
        core = tools.core_action(line["decision"])
        run = (line["stage"], line["script"])
        stage = assets.stage(stage_name)
        try:
            state, notes = tools.build_state(stage, defs, defs.for_stage(stage), line)
        except Exception as error:      # noqa: BLE001
            notes, state = [], None
            errors.append(f"{tag}: 판 되살리기 {type(error).__name__}: {error}")
        for note in {tools.re.sub(r"#\d+", "", n) for n in notes}:
            note_counts[note] += 1
        storm = haboob_area(line)
        storm_name = "기록 없음" if storm is None else ("있음" if storm else "없음")
        first = bucket_of(line["decision"], record, notes)                      # 처음 정한 묶음(12-08 Q-F6 전)
        bucket = bucket_of(line["decision"], record, notes, storm, overlaid=rule is not None)
        if rule is not None:
            rule.area = storm or frozenset()
        if line.get("tacTiming") and record is not None:
            timings.append({**line["tacTiming"], "how": record.get("how"), "tag": tag})
        if record is None or state is None:
            if record is None:
                errors.append(f"{tag}: 줄에 tac 기록이 없습니다")
            counts[bucket]["error"] += 1
            previous.pop(run, None)
            continue
        # Core의 상태 관리: 앞 줄에서 시뮬레이터가 낸 뒤의 상태와 이 줄의 결정 전 상태
        last = previous.get(run)
        if run not in started:                  # 전투의 첫 줄: 턴 상태가 비어 있고 대치 수가 0이어야 한다
            started.add(run)
            state_stats["battle_start"] += 1
            diffs = state_diffs(record["state"], fresh_turn(0))
            if diffs:
                state_stats["battle_start_diff"] += 1
                if len(state_notes) < 40:
                    state_notes.append({"tag": tag, "what": "battle_start", "diffs": diffs,
                                        "core": normal_state(record["state"]), "expected": fresh_turn(0)})
        elif last is not None and last["usable"]:
            if last["round"] == line["round"] and last["core"][0] != "end":
                diffs = state_diffs(record["state"], last["post"])
                what = "turn"
            else:
                diffs = state_diffs(record["state"], fresh_turn(next_stall(last["post"])))
                what = "new_turn"
            state_stats[what] += 1
            if diffs:
                state_stats[what + "_diff"] += 1
                for key in diffs:
                    state_stats[f"{what}:{key}"] += 1
                if len(state_notes) < 40:
                    state_notes.append({"tag": tag, "what": what, "diffs": diffs, "core": normal_state(record["state"]),
                                        "expected": last["post"] if what == "turn" else fresh_turn(next_stall(last["post"]))})
        persona = record.get("persona") or MODEL_PERSONA[model]
        if persona not in policies:
            policies[persona] = ReplayPicker(llm, fake) if llm else tac_from_name(PERSONA_NAME[persona])
        policy = policies[persona]
        try:
            found = compare_llm_decision(policy, state, core, record) if llm else compare_decision(policy, state, core, record)
        except Exception as error:      # noqa: BLE001
            errors.append(f"{tag}: {type(error).__name__}: {error}")
            counts[bucket]["error"] += 1
            if first == "main":
                by_storm[storm_name]["error"] += 1
            previous.pop(run, None)
            continue
        result = found["result"]
        counts[bucket][result] += 1
        if llm:
            for how in found["hows"]:
                layer["how " + how] += 1
            screens[bucket][0] += found["screens"][0]
            screens[bucket][1] += found["screens"][1]
            if found["screenDiff"] is not None and len(screen_notes) < 40:
                screen_notes.append({"tag": tag, "bucket": bucket, **found["screenDiff"]})
            if bucket == "main":
                layer["lines"] += 1
                layer["diff"] += bool(found["picks"])
                for key in found["picks"]:
                    layer["diff " + key] += 1
        if gimmick_cells(record) > 0 and bucket != "fallback":
            by_gimmick[result] += 1
        if first == "main":
            by_storm[storm_name][result] += 1
        previous[run] = {"round": line["round"], "core": core, "post": found["post"],
                         "usable": result == "same" and bucket != "fallback"}
        if bucket == "main":
            by_stage[stage_name][result] += 1
            by_script[line["script"]][result] += 1
            by_kind[core[0]][result] += 1
        if not found["held"]:
            record_stats["held_diff"] += 1
        detail = {}
        if llm and found["picks"]:
            detail["picks"] = found["picks"]
        if found["chosen"] is not None:
            record_stats["records"] += 1
            for name in ("chosen", "rule"):
                if found[name]:
                    record_stats[name + "_diff"] += 1
                    detail[name] = found[name]
                    for key in found[name]:
                        record_stats[f"{name}:{key}"] += 1
            for name in ("options", "win", "how"):
                if not found[name]:
                    record_stats[name + "_diff"] += 1
                    detail[name] = False
        if result != "same" or detail or not found["held"]:
            names = {unit["id"]: unit["key"] for unit in line["units"]}
            mismatches.append({"line": number, "tag": tag, "bucket": bucket, "result": result,
                               "core": [core[0], names.get(core[1]), core[1], core[2]],
                               "sim": [found["sim"][0], names.get(found["sim"][1]), found["sim"][1], found["sim"][2]],
                               "coreHeld": record.get("held"), "simHeld": found["simHeld"], "notes": notes, "detail": detail,
                               "coreRecord": {key: record.get(key) for key in ("how", "unit", "options", "win", "chosen", "rule")},
                               **({"corePicks": [{key: pick.get(key) for key in (*PICK_KEYS, "skip", "error")}
                                                 for pick in record.get("picks") or []],
                                   "simPicks": [{"unit": pick["uid"], "listed": pick["listed"], "groups": len(pick["groups"]),
                                                 "cut": pick["cut"], "rule": pick["rule"], "picked": pick["picked"],
                                                 "how": pick["how"]} for pick in policy.picks]} if llm else {}),
                               "simRecord": {key: policy.last_decision.get(key) for key in ("how", "uid", "options", "win", "chosen", "rule")}})

    def total(counter):
        return sum(counter[key] for key in order)

    def rate(counter):
        return counter["same"] / max(1, total(counter))

    def row(name, counter):
        return f"| {name} | " + " | ".join(str(counter[key]) for key in order) + f" | {rate(counter):.1%} |"

    everything = Counter()
    for counter in counts.values():
        everything.update(counter)
    main = counts["main"]
    verdict = "넘음" if total(main) and rate(main) >= LINE else "못 넘음"
    hazard_note = {True: ", 기믹 읽기 켬", False: ", 기믹 읽기 끔"}.get(meta.get("tacHazard"), "")
    lines = [f"# Core 새 룰 대 시뮬레이터 `tac` ({folder.name}, {model}{hazard_note})", ""]
    if rule is not None:
        lines += ["**진단 실행**: 게임의 하붑 조준 규칙을 시뮬레이터의 조준 판정에 덧씌우고 견줬다(`--haboob-rule`). "
                  "V3 판정은 이 표가 아니라 덧씌우지 않은 견줌(`tac_compare/summary.md`)으로 한다.", ""]
    first_main = Counter()                      # 처음 정한 main 묶음 = 하붑 영역으로 가른 세 줄의 합
    for counter in by_storm.values():
        first_main.update(counter)
    moved = by_storm["있음"] if rule is None else Counter()        # Q-F6으로 outside로 옮겨 센 줄
    lines += [f"- **V3 같음 비율(main): {main['same']}/{total(main)} = {rate(main):.2%}** (선 {LINE:.0%}) → {verdict}"]
    if total(moved):
        first_verdict = "넘음" if rate(first_main) >= LINE else "못 넘음"
        lines += [f"- 처음 적어 둔 묶음(하붑 영역이 있는 줄도 main)으로는 {first_main['same']}/{total(first_main)} = "
                  f"{rate(first_main):.2%} → {first_verdict}. 12-08 사용자 결정(Q-F6)에 따라 하붑 영역이 있는 줄 "
                  f"{total(moved)}개(같음 {moved['same']})를 outside로 센다. 위의 main은 그 줄을 뺀 값이다"]
    lines += [
             f"- V4 지금 게임 AI로 넘긴 결정: {total(counts['fallback'])} (선 0)",
             f"- 시뮬레이터가 읽지 않는 것이 낀 줄(outside): {total(counts['outside'])}개 중 같음 {counts['outside']['same']}",
             *([f"- 그 가운데 기믹 예보가 걸린 줄(게임 쪽 판만 기믹을 읽는다. 설계 §12): {total(by_gimmick)}개 중 같음 "
                f"{by_gimmick['same']}"] if meta.get("tacHazard") is not None else []),
             f"- 줄 전체: {everything['same']}/{total(everything)} = {rate(everything):.2%}", "",
             "| 묶음 | " + " | ".join(order) + " | 같음 비율 |", "|---|" + "---:|" * (len(order) + 1),
             row("main", main), row("outside", counts["outside"]), row("fallback", counts["fallback"])]
    for name in sorted(by_script):
        lines.append(row(f"main · 각본 {name}", by_script[name]))
    for name in sorted(by_kind):
        lines.append(row(f"main · Core 행동 {name}", by_kind[name]))
    for name in sorted(by_stage):
        lines.append(row("main · " + name.replace("Combat_LD_", ""), by_stage[name]))
    lines += ["", "## 고른 후보의 기록 (두 쪽이 같은 유닛의 결정을 낸 줄)", "",
              f"- 견준 줄 {record_stats['records']}개: 고른 후보가 다른 줄 {record_stats['chosen_diff']}, 룰의 선택이 다른 줄 "
              f"{record_stats['rule_diff']}, 후보 수가 다른 줄 {record_stats['options_diff']}, 이기는 수 표시가 다른 줄 "
              f"{record_stats['win_diff']}, 고른 길(how)이 다른 줄 {record_stats['how_diff']}",
              f"- 가만히 있은 유닛이 다른 줄: {record_stats['held_diff']}", "",
              "| 칸 | 고른 후보 | 룰의 선택 |", "|---|---:|---:|"]
    for key in (*OPTION_KEYS, *(f"terms.{k}" for k in TERM_KEYS), *(f"facts.{k}" for k in FACT_KEYS), "missing"):
        lines.append(f"| {key} | {record_stats[f'chosen:{key}']} | {record_stats[f'rule:{key}']} |")
    lines += ["", "## Core의 턴 상태 관리", "",
              f"- 전투의 첫 줄(빈 상태, 대치 수 0): {state_stats['battle_start']}번 견줘 다름 {state_stats['battle_start_diff']}",
              f"- 같은 턴의 다음 줄: {state_stats['turn']}번 견줘 다름 {state_stats['turn_diff']}",
              f"- 새 턴의 첫 줄(대치 수 포함): {state_stats['new_turn']}번 견줘 다름 {state_stats['new_turn_diff']}"]
    for key in STATE_KEYS:
        if state_stats[f"turn:{key}"] or state_stats[f"new_turn:{key}"]:
            lines.append(f"  - {key}: 같은 턴 {state_stats[f'turn:{key}']}, 새 턴 {state_stats[f'new_turn:{key}']}")
    where = {"있음": "있음 → main(진단: 규칙을 덧씌웠다)" if rule is not None else "있음 → outside(Q-F6)",
             "없음": "없음 → main", "기록 없음": "기록 없음(12-08 첫 내보내기) → main"}
    lines += ["", "## 처음 정한 main 묶음을 하붑(모래폭풍) 영역으로 가른 것", "",
              "게임은 하붑 영역 안팎을 가로지르는 칸 조준을 거절한다. 시뮬레이터는 하붑 기믹을 돌리지 않는다. "
              "이 표는 12-08에 결과를 본 뒤에 더했고, 같은 날 사용자 결정(Q-F6)으로 영역이 있는 줄을 outside로 세게 되었다. "
              "처음 적어 둔 묶음의 V3 값은 마지막 줄(합)이다.", "",
              "| 그 줄의 판에 하붑 영역이 | " + " | ".join(order) + " | 같음 비율 |", "|---|" + "---:|" * (len(order) + 1)]
    lines += [row(where[name], counter) for name, counter in by_storm.items() if total(counter)]
    lines += [row("합(처음 정한 main)", first_main)]
    if llm:
        lines += layer_lines(llm, fake, layer, screens)
    lines += timing_lines(timings)
    lines += ["", "## 판을 옮기며 남긴 메모(줄 수)", ""]
    lines += [f"- {note}: {count}" for note, count in note_counts.most_common(30)] or ["- 없음"]
    if errors:
        lines += ["", "## 오류", ""] + [f"- {error}" for error in errors[:40]]
    (out / "summary.md").write_bytes(("\n".join(lines) + "\n").encode("utf-8"))
    with (out / "mismatches.jsonl").open("w", encoding="utf-8", newline="\n") as sink:
        for item in mismatches:
            sink.write(json.dumps(item, ensure_ascii=False, default=str) + "\n")
    with (out / "state_diffs.jsonl").open("w", encoding="utf-8", newline="\n") as sink:
        for item in state_notes:
            sink.write(json.dumps(item, ensure_ascii=False, default=str) + "\n")
    if llm:
        with (out / "screen_diffs.jsonl").open("w", encoding="utf-8", newline="\n") as sink:
            for item in screen_notes:
                sink.write(json.dumps(item, ensure_ascii=False, default=str) + "\n")
    print("\n".join(lines))
    return 0


def layer_lines(llm: str, fake: str | None, layer: Counter, screens: dict) -> list[str]:
    """LLM 종류의 요약(설계 2026-12-09 §5): U2 화면 글자와 U3 고르는 층의 줄."""
    compared, same = screens["main"]
    everywhere = [sum(pair[0] for pair in screens.values()), sum(pair[1] for pair in screens.values())]
    if compared:
        verdict = "넘음" if same / compared >= SCREEN_LINE else "못 넘음"
        screen_text = f"{same}/{compared} = {same / compared:.2%} (선 {SCREEN_LINE:.0%}, 기대 100%) → {verdict}"
    else:
        screen_text = "견준 화면이 없습니다(내보낼 때 -TacScreen 1을 주지 않았거나 고르는 층을 지난 결정이 없습니다)"
    oracle = f"가짜 묻는 길 `{fake}`" if fake else "묻는 길 없음(Core는 묻지 않고 룰의 선택을 둔다. 시뮬레이터도 묻지 않게 했다)"
    lines = ["", f"## LLM 고르는 층 (성격 {llm}, {oracle})", "",
             f"- **U2 화면 글자(main): {screen_text}**",
             f"- 화면 글자, 줄 전체: {everywhere[1]}/{everywhere[0]}"
             + (f" = {everywhere[1] / everywhere[0]:.2%}" if everywhere[0] else ""),
             f"- U3 고르는 층의 줄(main): {layer['lines']}줄 가운데 다른 줄 {layer['diff']}"
             + ("" if not layer["diff"] else " — " + ", ".join(f"{key[5:]} {count}" for key, count in sorted(layer.items())
                                                              if key.startswith("diff ") and count)),
             "- U3의 같은 결정 비율은 맨 위의 main 같음 비율이다(같은 가짜 묻는 길로 둔 수)." if fake else
             "- 이 폴더는 U1 · U2용이다. U3은 가짜 묻는 길로 내보낸 폴더에서 본다.",
             "", "| Core가 정한 길 | 결정 수 |", "|---|---:|"]
    lines += [f"| {key[4:]} | {count} |" for key, count in sorted(layer.items()) if key.startswith("how ")] or ["| (없음) | 0 |"]
    return lines
