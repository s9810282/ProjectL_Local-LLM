"""새 룰 tac 위의 느린 층(RB-m): 적 턴이 시작할 때 한 번 이번 턴의 작전을 고르고, 수는 룰이 그 작전의 계수로 둔다.

설계와 계획 docs/2026-12-09-tac-llm-commander-design.md(LM1~LM6). 룰(sim/tac_ai.py)은 고치지 않는다.

작전 = 새 룰의 성격 줄 그대로다(허용 범위 없이 후보 전체를 그 계수로 매긴다)
  aggressive  무모: 잃는 것 × 0.5 · 전진 × 1.5      (판 내내 쓰면 tac:reckless와 같은 수)
  balanced    기준                                 (판 내내 쓰면 tac과 같은 수)
  defensive   신중: 잃는 것 × 1.5 · 전진 × 0.7      (판 내내 쓰면 tac:cautious와 같은 수)

고르는 이
  rand     턴마다 셋 가운데 무작위(판 씨앗 · 스테이지 · 상대 · 라운드로 난수를 만든다)
  rule<N>  손으로 쓴 조건문(설계 LM5의 셋). 상황판의 숫자만 읽는다
  table    스테이지마다 정해 둔 작전(config/tac_cmd_table.json)
  llm      LLM 지휘관. 두 순서로 물어 답이 같으면 그 작전, 다르거나 답이 없으면 기준

상황판(LLM에게 주는 글)
  적 턴이 시작할 때의 판을 숫자 몇 개로 줄인 것. 룰도 읽을 수 있는 사실만 준다. 좌표 · 점수 · 스테이지 이름은 주지 않는다.

이름: tac:cmd:rand, tac:cmd:rule1, tac:cmd:rule2, tac:cmd:rule3, tac:cmd:table, tac:cmd:llm.
실행기 · 답의 형식 · 답 저장은 LLM 단계의 것(sim/llm_policy.py)을 고치지 않고 불러 쓴다. LLM을 쓸 때만 불러온다.
저장한 답은 results/tac_llm_cache/에 둔다(sim/tac_llm.py와 같은 자리).
"""

from __future__ import annotations

from collections import Counter
from dataclasses import replace
import hashlib
import json
from pathlib import Path
import random

from .state import ActionUse, BattleState
from .tac_ai import TacPolicy, _Context, _manhattan, class_reach
from .targeting import Side

ROOT = Path(__file__).resolve().parents[1]
PROMPTS = ROOT / "prompts"
# 지시문: v2(2026-12-09, 가름 실험에서 한 번 고친 것. v1에 "작전마다 언제 이득인가" 넉 줄과 "늘 옳은 작전은 없다" 한 줄을 더했다).
# v1은 첫 가름 실험(씨앗 132)에 쓴 그대로 둔다.
PROMPT_FILE = "battle.cmd.v2.txt"
TABLE_FILE = ROOT / "config" / "tac_cmd_table.json"
# 작전 이름 → 새 룰의 성격 이름(None = 기준). 화면에 적는 순서(정해진 순서)이기도 하다.
DOCTRINES = {"aggressive": "reckless", "balanced": None, "defensive": "cautious"}
ORDERS = ("fwd", "rev")              # 정해진 순서, 그것을 뒤집은 순서
KINDS = ("main", "heavy", "rider", "cannon")
CHOOSERS = ("rand", "rule", "table", "llm")


# ---------------------------------------------------------------- 상황판 (LM3)
def _side_summary(units: list, lost: int) -> dict:
    kinds = Counter(u.defn.category.name.lower() for u in units)
    summary = {"units": len(units), "byKind": {kind: kinds.get(kind, 0) for kind in KINDS},
               "hp": sum(u.hp for u in units), "maxHp": sum(u.max_hp for u in units), "lostLastRound": lost}
    other = len(units) - sum(summary["byKind"].values())
    if other:
        summary["byKind"]["other"] = other
    return summary


def situation(policy: TacPolicy, state: BattleState, lost_own: int = 0, lost_player: int = 0) -> dict:
    """적 턴이 시작할 때의 상황판. policy는 기준 작전(성격 없음)이어야 한다: 후보를 기준 계수로 한 번 매겨 사실만 읽는다."""
    side = policy.side
    own = sorted(state.living(side), key=lambda u: u.uid)
    players = sorted(state.living(side.other), key=lambda u: u.uid)
    reaches = class_reach(state, side.other)
    can_attack = can_main = can_kill = reachable = can_die = 0
    for unit in own:
        context = _Context(policy, state, unit, reaches)
        options = policy.options(context)
        hold = next(o for o in options if o.path is None and o.attack is None)
        reachable += hold.facts["reach"] > 0
        can_die += bool(hold.facts["lethal"])
        acts = unit.use is ActionUse.AVAILABLE or unit.use is ActionUse.MOVED
        shots = [o for o in options if acts and o.allowed and o.facts["hits"]]
        can_attack += bool(shots)
        can_main += any(target in state.units and state.units[target].is_main for o in shots for target, _, _ in o.facts["hits"])
        can_kill += any(falls for o in shots for _, _, falls in o.facts["hits"])
    main = state.main_character()
    player = _side_summary(players, lost_player)
    player["main"] = None if main is None or not main.alive else {"hp": main.hp, "maxHp": main.max_hp}
    distance = min((_manhattan(a.cell, b.cell) for a in own for b in players), default=None)
    # 플레이어가 이기려면 부숴야 하는 것: 우리 본진(목표 1) 또는 격파 대상 유닛(목표 2)
    objective = None
    structure = next((s for s in state.structures.values() if s.alive and s.side is side), None)
    target = next((u for u in own if u.victory_target), None)
    if structure is not None:
        threatened = any(reach.cells.get(cell, 0) > 0 for reach in reaches for cell in structure.cells)
        objective = {"kind": "headquarters", "hp": structure.hp, "maxHp": structure.max_hp, "threatened": threatened}
    elif target is not None:
        threatened = any(reach.cells.get(target.cell, 0) > 0 for reach in reaches)
        objective = {"kind": "unit", "hp": target.hp, "maxHp": target.max_hp, "threatened": threatened}
    return {"round": state.round, "own": _side_summary(own, lost_own), "player": player,
            "thisTurn": {"canAttack": can_attack, "canAttackMain": can_main, "canKill": can_kill},
            "nextPlayerTurn": {"reachable": reachable, "canDie": can_die},
            "distance": distance, "objective": objective}


def render(view: dict, order: str = "fwd") -> tuple[str, list[str]]:
    """(화면 글자, 보이는 순서대로의 작전 이름). 별칭 c1 · c2 · c3은 보이는 순서대로 붙는다."""
    names = list(DOCTRINES)
    if order == "rev":
        names.reverse()
    candidates = [{"id": f"c{place + 1}", "doctrine": name} for place, name in enumerate(names)]
    text = json.dumps({"situation": view, "candidates": candidates}, ensure_ascii=False, separators=(",", ":"))
    return text, names


# ---------------------------------------------------------------- 조건문 지휘관 (LM5. 재기 전에 적은 셋)
def _ratio(part: dict) -> float:
    return part["hp"] / part["maxHp"] if part["maxHp"] else 0.0


def rule1(view: dict) -> str:
    """메인을 칠 수 있는 우리 유닛이 있으면 무모. 아니고, 잡힐 수 있는 우리 유닛이 칠 수 있는 우리 유닛보다 많으면 신중. 그 밖은 기준."""
    if view["thisTurn"]["canAttackMain"] > 0:
        return "aggressive"
    if view["nextPlayerTurn"]["canDie"] > view["thisTurn"]["canAttack"]:
        return "defensive"
    return "balanced"


def rule2(view: dict) -> str:
    """우리 HP 비율이 상대보다 10%p 넘게 높으면 무모, 10%p 넘게 낮으면 신중, 그 밖은 기준."""
    gap = _ratio(view["own"]) - _ratio(view["player"])
    if gap > 0.10:
        return "aggressive"
    if gap < -0.10:
        return "defensive"
    return "balanced"


def rule3(view: dict) -> str:
    """쓰러뜨릴 수 있는 수가 있으면 무모. 아니고, 닿는 우리 유닛이 절반을 넘는데 칠 수 있는 유닛이 없으면 신중. 그 밖은 기준."""
    if view["thisTurn"]["canKill"] > 0:
        return "aggressive"
    if view["nextPlayerTurn"]["reachable"] * 2 > view["own"]["units"] and view["thisTurn"]["canAttack"] == 0:
        return "defensive"
    return "balanced"


RULES = {1: rule1, 2: rule2, 3: rule3}


def load_table(path: Path | None = None) -> dict:
    """스테이지 이름 → 작전 이름. 파일이 없으면 빈 표(모든 스테이지가 기준)."""
    path = path or TABLE_FILE
    if not path.exists():
        return {}
    table = json.loads(path.read_text(encoding="utf-8")).get("stages", {})
    unknown = sorted(set(table.values()) - set(DOCTRINES))
    if unknown:
        raise ValueError(f"스테이지 표에 모르는 작전이 있습니다: {unknown}")
    return table


def _stable_int(text: str) -> int:
    return int(hashlib.sha256(text.encode("utf-8")).hexdigest()[:16], 16)


# ---------------------------------------------------------------- 정책
class TacCommandPolicy(TacPolicy):
    """턴마다 작전을 고르는 정책. 후보 · 점수 식 · 조건 · 유닛 순서 · 턴 상태는 룰 그대로이고 성격 줄만 턴마다 바뀐다."""

    def __init__(self, chooser: str, *, rule: int | None = None, table: dict | None = None, side: Side = Side.ENEMY,
                 label: str | None = None, runner=None, cache="shared"):
        """chooser = rand | rule | table | llm. rule = 조건문 번호(1~3). table = 스테이지 표(주지 않으면 설정 파일).
        runner · cache = LLM 실행기와 저장한 답(주지 않으면 설정 파일의 것과 results/tac_llm_cache/). cache=None이면 저장하지 않는다."""
        if chooser not in CHOOSERS:
            raise ValueError(f"모르는 고르는 이: {chooser}")
        if (chooser == "rule") != (rule is not None) or (rule is not None and rule not in RULES):
            raise ValueError(f"조건문 번호가 맞지 않습니다: {chooser} {rule}")
        self.chooser, self.rule = chooser, rule
        self.table = (table if table is not None else load_table()) if chooser == "table" else None
        self.system = self.system_sha256 = None
        self.runner = self.cache = None
        self._read_answer = self._schema = self._key = None
        if chooser == "llm":
            # LLM 단계 세션의 파일을 고치지 않고 불러 쓴다. 다른 고르는 이는 이 파일 없이 돈다.
            from .llm_policy import AnswerCache, answer_schema, read_answer, shared_runner
            from .tac_llm import _CACHES, cache_path
            raw = (PROMPTS / PROMPT_FILE).read_bytes()
            self.system, self.system_sha256 = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
            self.runner = runner if runner is not None else shared_runner()
            if cache == "shared":
                path = cache_path(self.runner.identity)
                cache = _CACHES.setdefault(str(path), AnswerCache(path))
            self.cache = cache
            self._read_answer, self._schema, self._key = read_answer, answer_schema, AnswerCache.key
        self.turns: list[dict] = []              # 실행 폴더가 없을 때(시험)만 여기에 쌓는다
        self.requests: list[dict] = []
        default = f"tac:cmd:{chooser}" + (str(rule) if rule is not None else "")
        super().__init__(None, side, label or default)     # 바탕 룰은 기준 줄의 tac이다
        self._base = self.config

    # ---- 판과 실행 폴더 ----
    def begin_battle(self, seed: int) -> None:
        super().begin_battle(seed)
        if hasattr(self, "_base"):
            self.config = self._base
        self._cmd_round = None
        self._alive: tuple[int, int] | None = None   # 지난 우리 턴이 시작할 때 살아 있던 수(우리, 상대)
        self.doctrine = "balanced"
        self.cmd_stats = Counter()
        self.errors = Counter()
        self.llm_ms = 0

    def attach_run(self, out: Path, stage: str, player: str) -> None:
        super().attach_run(out, stage, player)
        path = self._out / "tac_cmd_run.json"
        known = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}
        if self.name not in known:
            known[self.name] = self.describe()
            path.write_bytes((json.dumps(known, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))

    def describe(self) -> dict:
        info = {"chooser": self.chooser, "rule": self.rule, "doctrines": {k: v or "none" for k, v in DOCTRINES.items()},
                "orders": list(ORDERS) if self.chooser == "llm" else None}
        if self.chooser == "rule":
            info["ruleText"] = RULES[self.rule].__doc__
        if self.chooser == "table":
            info["table"] = self.table
        if self.chooser == "llm":
            info.update(prompt=PROMPT_FILE, promptSha256=self.system_sha256,
                        runner=getattr(self.runner, "identity", None), answer="scores+choice")
        return info

    def battle_summary(self) -> dict:
        summary = super().battle_summary()
        summary["cmd"] = {key: self.cmd_stats[key] for key in
                          ("turns", "aggressive", "balanced", "defensive", "switches", "adopted", "disagree", "error",
                           "requests", "cached", "choiceNotMax")}
        summary["cmd"]["errors"] = dict(self.errors)
        summary["cmd"]["llm_seconds"] = round(self.llm_ms / 1000, 3)
        return summary

    def _write(self, name: str, row: dict, memory: list) -> None:
        if self._out is None:
            memory.append(row)
            return
        with (self._out / name).open("a", encoding="utf-8", newline="\n") as handle:
            handle.write(json.dumps(row, ensure_ascii=False) + "\n")

    # ---- 턴이 시작할 때 한 번 고른다 (LM1) ----
    def act(self, state: BattleState):
        if state.turn_side is self.side and self._cmd_round != state.round:
            self._cmd_round = state.round
            self._begin_turn(state)
        return super().act(state)

    def _begin_turn(self, state: BattleState) -> None:
        self.config = self._base                 # 상황판은 기준 계수로 읽는다
        self._done = set()                       # 지난 턴에 둔 유닛의 표시를 지운다(룰도 이 라운드의 첫 수에서 지운다)
        own, players = len(state.living(self.side)), len(state.living(self.side.other))
        lost = (0, 0) if self._alive is None else (max(0, self._alive[0] - own), max(0, self._alive[1] - players))
        self._alive = (own, players)
        view = situation(self, state, *lost)
        doctrine, how, detail = self._choose(state, view)
        self.cmd_stats["turns"] += 1
        self.cmd_stats[doctrine] += 1
        self.cmd_stats[how] += how in ("adopted", "disagree", "error")
        self.cmd_stats["switches"] += self.cmd_stats["turns"] > 1 and doctrine != self.doctrine
        self.doctrine = doctrine
        self.config = replace(self._base, persona=DOCTRINES[doctrine])
        self._write("tac_cmd.jsonl", {
            "stage": self._stage, "seed": self._seed, "player": self._player, "enemy": self.name,
            "round": state.round, "situation": view, "doctrine": doctrine, "how": how, **detail}, self.turns)

    def _choose(self, state: BattleState, view: dict) -> tuple[str, str, dict]:
        """(작전, 어떻게, 기록에 더할 것)."""
        if self.chooser == "rand":
            # 판마다 다른 난수 줄기를 쓴다(씨앗만 쓰면 같은 씨앗의 모든 판이 같은 작전 순서를 받는다. 2026-12-09 RB-m2에서 고침)
            rng = random.Random(_stable_int(f"{self._seed}|{self._stage}|{self._player}|{state.round}"))
            return rng.choice(list(DOCTRINES)), "rand", {}
        if self.chooser == "rule":
            return RULES[self.rule](view), "rule", {}
        if self.chooser == "table":
            return self.table.get(self._stage, "balanced"), "table", {}
        picks = []
        for order in ORDERS:
            name = self._ask(state, view, order)
            if name is None:
                return "balanced", "error", {"picks": picks}     # 못 읽은 답 · 응답 없음 · 시간 초과는 기준
            picks.append(name)
        if len(set(picks)) == 1:
            return picks[0], "adopted", {"picks": picks}
        return "balanced", "disagree", {"picks": picks}          # 순서에 따라 바뀌는 답은 두지 않는다

    def _ask(self, state: BattleState, view: dict, order: str) -> str | None:
        """한 순서로 묻는다. 고른 작전 이름, 못 읽으면 None."""
        text, names = render(view, order)
        aliases = [f"c{place + 1}" for place in range(len(names))]
        schema = self._schema(aliases)
        key = self._key(self.runner.identity, self.system, text, schema)
        saved = self.cache.get(key) if self.cache is not None else None
        if saved is not None:
            reply = {"ok": True, "content": saved["content"], "ms": None}
            self.cmd_stats["cached"] += 1
        else:
            reply = self.runner.ask(self.system, text, schema)
            self.cmd_stats["requests"] += 1
            self.llm_ms += reply.get("wallMs") or reply.get("ms") or 0
        scores = alias = None
        kind = "" if reply["ok"] else reply.get("kind", "request")
        if not kind:
            scores, alias, kind = self._read_answer(reply["content"], aliases)
        if not kind and saved is None and self.cache is not None:
            self.cache.put(key, reply["content"], {"ms": reply.get("ms"), "tokensEvaluated": reply.get("tokensEvaluated"),
                                                   "tokensPredicted": reply.get("tokensPredicted")})
        name = names[aliases.index(alias)] if not kind else None
        not_max = bool(not kind and scores[aliases.index(alias)] != max(scores))
        self.cmd_stats["choiceNotMax"] += not_max
        if kind:
            self.errors[kind] += 1
        self._write("tac_cmd_requests.jsonl", {
            "stage": self._stage, "seed": self._seed, "player": self._player, "enemy": self.name,
            "round": state.round, "order": order, "prompt": PROMPT_FILE, "user": text,
            "aliases": dict(zip(aliases, names)), "content": reply.get("content"), "scores": scores, "choice": alias,
            "doctrine": name, "choiceIsMax": None if kind else not not_max,
            "error": kind, "errorDetail": reply.get("error", ""), "ms": reply.get("ms"), "wallMs": reply.get("wallMs"),
            "promptMs": reply.get("promptMs"), "predictedMs": reply.get("predictedMs"),
            "tokensEvaluated": reply.get("tokensEvaluated"), "tokensPredicted": reply.get("tokensPredicted"),
            "cached": saved is not None, "key": key}, self.requests)
        return name


# ---------------------------------------------------------------- 이름
def commander_from_name(name: str, side: Side = Side.ENEMY, runner=None, cache="shared") -> TacCommandPolicy:
    """tac:cmd:rand | tac:cmd:rule1 | tac:cmd:rule2 | tac:cmd:rule3 | tac:cmd:table | tac:cmd:llm."""
    tokens = name.split(":")
    if len(tokens) == 3 and tokens[:2] == ["tac", "cmd"]:
        kind = tokens[2]
        if kind == "rand":
            return TacCommandPolicy("rand", side=side, label=name)
        if kind[:4] == "rule" and kind[4:].isdigit() and int(kind[4:]) in RULES:
            return TacCommandPolicy("rule", rule=int(kind[4:]), side=side, label=name)
        if kind == "table":
            return TacCommandPolicy("table", side=side, label=name)
        if kind == "llm":
            return TacCommandPolicy("llm", side=side, label=name, runner=runner, cache=cache)
    raise ValueError(f"모르는 느린 층 이름: {name} (tac:cmd:rand, tac:cmd:rule1, tac:cmd:rule2, tac:cmd:rule3, tac:cmd:table, "
                     "tac:cmd:llm)")
