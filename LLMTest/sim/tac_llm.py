"""새 룰 tac 위의 고르는 층(RB-e): 룰이 바닥과 허용 범위를 지키고, 그 안에서 고르는 이가 고른다.

설계와 계획 docs/2026-12-08-tac-llm-layer-design.md(LE1~LE7). 룰(sim/tac_ai.py)은 고치지 않고 고르는 자리(choose)만 바꾼다.

세 층
  바닥       새 룰의 조건(F1 · F2 · F3)과 이기는 수 그대로다. 이기는 수가 있는 결정은 묻지 않는다.
  허용 범위   조건을 지난 후보 가운데 점수(‰)가 최고점 − Δ 이상인 것.
  고르기     화면의 묶음이 하나면 그것, 둘 이상이면 고르는 이에게 묻는다.

고르는 이
  rand                          무작위. 판 씨앗과 화면 글자로 난수를 만든다(같은 화면에는 같은 것을 고른다).
  rule:reckless, rule:cautious  범위 안 후보의 잃는 것 항과 전진 항에 성격 줄을 다시 곱해 최고점(계수로 준 성격).
  llm:reckless, llm:cautious    성격 지시문을 받은 LLM. 두 순서로 물어 답이 같으면 그 묶음, 다르면 룰의 선택.

화면(LLM에게 주는 글)
  룰이 점수에 쓰는 사실과 같은 것만, 점수가 아닌 날것으로 준다. 점수 · 항 · 가중치 · 룰의 선택 · 좌표 · 이동한 칸 수는 주지 않는다.
  화면의 글자가 같은 후보는 하나로 묶는다. 묶음이 골라지면 그 안에서 룰의 순서가 가장 앞인 후보를 둔다.

이름: tac:band<Δ>:rand, tac:band<Δ>:rule:reckless, tac:band<Δ>:rule:cautious, tac:band<Δ>:llm:reckless, tac:band<Δ>:llm:cautious.
실행기 · 답의 형식 · 답 저장은 LLM 단계의 것(sim/llm_policy.py)을 고치지 않고 불러 쓴다. LLM을 쓸 때만 불러온다.
저장한 답은 results/tac_llm_cache/에 둔다(LLM 단계의 results/llm_cache/에는 쓰지 않는다).
"""

from __future__ import annotations

from collections import Counter
from dataclasses import dataclass
import hashlib
import json
from pathlib import Path
import random

from . import tac_ai
from .state import BattleState, Unit
from .tac_ai import FAR, Option, TacPolicy, _Context
from .targeting import Side

ROOT = Path(__file__).resolve().parents[1]
PROMPTS = ROOT / "prompts"
CACHE_DIR = ROOT / "results" / "tac_llm_cache"
# 지시문: v2(2026-12-08, 가름 실험에서 한 번 고친 것. 성격의 뜻과 순서는 v1 그대로이고 "한 단계씩 좁힌다"는 꼴로 다시 썼다).
# v1은 첫 가름 실험(씨앗 120)에 쓴 그대로 둔다.
PROMPT_FILES = {"reckless": "battle.tac.v2.reckless.txt", "cautious": "battle.tac.v2.cautious.txt"}
ORDERS = ("fwd", "rev")              # 정해진 순서, 그것을 뒤집은 순서
MAX_GROUPS = 8                       # 화면에 보이는 묶음의 상한. 넘으면 룰의 순서로 위쪽만 보인다
PICKERS = ("rand", "rule", "llm")


# ---------------------------------------------------------------- 화면 (LE3)
@dataclass
class Group:
    """화면에서 후보 하나로 보이는 묶음."""
    facts: dict                      # 화면에 적는 사실(id 빼고)
    members: list                    # 이 사실로 보이는 후보들(Option)

    @property
    def best(self) -> Option:
        """묶음 안에서 둘 후보: 룰의 순서가 가장 앞인 것."""
        return min(self.members, key=Option.order)


@dataclass
class View:
    header: dict                     # self, players, allies
    groups: list                     # 정해진 순서: 제자리 → 제자리 공격 → 이동(도착 칸 순, 같은 칸이면 공격 없는 것 · 조준 순)
    cut: int = 0                     # 상한을 넘어 보이지 않게 된 묶음 수

    def render(self, order: str = "fwd") -> tuple[str, list[int]]:
        """(화면 글자, 보이는 순서대로의 묶음 번호). 별칭 c1, c2…는 보이는 순서대로 붙는다."""
        indexes = list(range(len(self.groups)))
        if order == "rev":
            indexes.reverse()
        candidates = [{"id": f"c{place + 1}", **self.groups[index].facts} for place, index in enumerate(indexes)]
        text = json.dumps({**self.header, "candidates": candidates}, ensure_ascii=False, separators=(",", ":"))
        return text, indexes


def action_of(option: Option) -> str:
    if option.path is None:
        return "attack" if option.attack is not None else "wait"
    return "move_attack" if option.attack is not None else "move"


def _screen_order(option: Option) -> tuple:
    """정해진 순서의 열쇠. 점수와 무관하다."""
    rank = {"wait": 0, "attack": 1}.get(action_of(option), 2)
    aim = option.attack.aim if option.attack is not None else None
    return (rank, option.cell[1], option.cell[0], option.attack is not None, str(aim))


def _labels(state: BattleState, actor: Unit) -> tuple[dict, list, list]:
    """번호: 플레이어 유닛 P1…, 우리 다른 유닛 A1…(둘 다 유닛 번호 순), 구조물 HQ1…(우리) · PS1…(상대)."""
    players = sorted(state.living(actor.side.other), key=lambda u: u.uid)
    allies = sorted((u for u in state.living(actor.side) if u.uid != actor.uid), key=lambda u: u.uid)
    names = {u.uid: f"P{i}" for i, u in enumerate(players, 1)}
    names.update({u.uid: f"A{i}" for i, u in enumerate(allies, 1)})
    names[actor.uid] = "self"
    own = other = 0
    for structure in sorted(state.structures.values(), key=lambda s: s.sid):
        if not structure.alive:
            continue
        if structure.side is actor.side:
            own += 1
            names[structure.sid] = f"HQ{own}"
        else:
            other += 1
            names[structure.sid] = f"PS{other}"
    return names, players, allies


def _kind(unit: Unit) -> str:
    return unit.defn.category.name.lower()


def screen_facts(state: BattleState, actor: Unit, option: Option, names: dict, before: int | None) -> dict:
    """후보 하나의 화면 사실. 재료는 룰의 후보가 들고 있는 것뿐이다(기록의 사실과 걸음)."""
    hits = []
    for target, damage, falls in option.facts["hits"]:
        victim = state.units[target] if target in state.units else state.structures[target]
        hits.append({"target": names[target], "hpBefore": victim.hp, "hpAfter": max(0, victim.hp - damage),
                     "falls": bool(falls)})
    return {
        "action": action_of(option),
        "hits": hits,
        "stepsToAttackCell": {"before": before, "after": None if option.steps >= FAR else option.steps},
        "nextPlayerTurn": {"attackers": option.facts["reach"],
                           "expectedHpLoss": option.facts["lost"] * actor.max_hp // 1000,
                           "canDie": bool(option.facts["lethal"])},
        "alliesInSameBlast": option.facts["shared"],
        "canStrikeNextTurn": bool(option.facts["strikeNext"]),
    }


def build_view(state: BattleState, actor: Unit, listed: list, before: int | None, limit: int = MAX_GROUPS) -> View:
    """유닛 하나의 화면. listed = 허용 범위 안의 후보, before = 지금 칸에서 공격 칸까지의 걸음(모르면 None)."""
    names, players, allies = _labels(state, actor)
    header = {
        "self": {"unit": actor.name, "kind": _kind(actor), "hp": actor.hp, "maxHp": actor.max_hp},
        "players": [{"n": names[u.uid], "unit": u.name, "kind": _kind(u), "main": u.is_main, "hp": u.hp,
                     "maxHp": u.max_hp} for u in players],
        "allies": [{"n": names[u.uid], "unit": u.name, "kind": _kind(u), "hp": u.hp, "maxHp": u.max_hp}
                   for u in allies],
    }
    groups: list[Group] = []
    seen: dict[str, Group] = {}
    for option in sorted(listed, key=_screen_order):
        facts = screen_facts(state, actor, option, names, before)
        key = json.dumps(facts, ensure_ascii=False, sort_keys=True)
        if key in seen:
            seen[key].members.append(option)
        else:
            seen[key] = Group(facts, [option])
            groups.append(seen[key])
    cut = 0
    if len(groups) > limit:
        # 묶음이 많으면 룰의 순서로 위쪽만 보인다. 보이는 순서는 정해진 순서 그대로다(점수 순으로 바꾸지 않는다).
        kept = {id(g) for g in sorted(groups, key=lambda g: g.best.order())[:limit]}
        cut = len(groups) - limit
        groups = [g for g in groups if id(g) in kept]
    return View(header, groups, cut)


# ---------------------------------------------------------------- 저장한 답의 자리
_CACHES: dict = {}


def cache_path(identity: dict) -> Path:
    """실행기 · 방식 · 모델 · 조건마다 파일 하나. 이름 짓는 법은 LLM 단계와 같고 폴더만 다르다."""
    digest = hashlib.sha256(json.dumps(identity, ensure_ascii=False, sort_keys=True).encode("utf-8")).hexdigest()[:12]
    return CACHE_DIR / f"{identity['runner']}{identity['version']}_{identity['backend']}_{digest}.jsonl"


def _stable_int(text: str) -> int:
    return int(hashlib.sha256(text.encode("utf-8")).hexdigest()[:16], 16)


def rescored(option: Option, persona: str) -> int:
    """성격 줄로 다시 매긴 점수: 잃는 것 항에 λ 줄 %, 전진 항에 s 줄 %를 다시 곱한다(크기에 곱하고 내림)."""
    loss_row, step_row = tac_ai.PERSONAS[persona]
    loss, advance = option.terms["loss"], option.terms["advance"]
    new_loss = -(-loss * loss_row // 100)
    new_advance = abs(advance) * step_row // 100 * (1 if advance >= 0 else -1)
    return option.total - loss - advance + new_loss + new_advance


# ---------------------------------------------------------------- 정책
class TacPickerPolicy(TacPolicy):
    """새 룰에서 고르는 부분만 바꾼 정책. 후보 · 점수 · 조건 · 유닛 순서 · 턴 상태는 룰 그대로다."""

    def __init__(self, picker: str, delta: int, *, persona: str | None = None, side: Side = Side.ENEMY,
                 label: str | None = None, runner=None, cache="shared"):
        """picker = rand | rule | llm. delta = 허용 범위의 폭(‰). persona = rule · llm일 때 reckless | cautious.
        runner · cache = LLM 실행기와 저장한 답(주지 않으면 설정 파일의 것과 results/tac_llm_cache/). cache=None이면 저장하지 않는다."""
        if picker not in PICKERS:
            raise ValueError(f"모르는 고르는 이: {picker}")
        if delta < 0:
            raise ValueError(f"허용 범위의 폭은 0 이상이어야 합니다: {delta}")
        if (picker == "rand") != (persona is None) or (persona is not None and persona not in tac_ai.PERSONAS):
            raise ValueError(f"고르는 이 {picker}의 성격이 맞지 않습니다: {persona}")
        self.picker, self.delta, self.pick_persona = picker, delta, persona
        self.system = self.system_sha256 = None
        self.runner = self.cache = None
        self._read_answer = self._schema = self._key = None
        if picker == "llm":
            # LLM 단계 세션의 파일을 고치지 않고 불러 쓴다. 무작위와 룰 성격은 이 파일 없이 돈다.
            from .llm_policy import AnswerCache, answer_schema, read_answer, shared_runner
            raw = (PROMPTS / PROMPT_FILES[persona]).read_bytes()
            self.system, self.system_sha256 = raw.decode("utf-8"), hashlib.sha256(raw).hexdigest()
            self.runner = runner if runner is not None else shared_runner()
            if cache == "shared":
                path = cache_path(self.runner.identity)
                cache = _CACHES.setdefault(str(path), AnswerCache(path))
            self.cache = cache
            self._read_answer, self._schema, self._key = read_answer, answer_schema, AnswerCache.key
        self.picks: list[dict] = []              # 실행 폴더가 없을 때(시험)만 여기에 쌓는다
        self.requests: list[dict] = []
        self._context: _Context | None = None
        default = f"tac:band{delta}:{picker}" + (f":{persona}" if persona else "")
        super().__init__(None, side, label or default)     # 바탕 룰은 기준 줄의 tac이다(값과 조건을 고치지 않는다)

    # ---- 판과 실행 폴더 ----
    def begin_battle(self, seed: int) -> None:
        super().begin_battle(seed)
        self.pick_stats = Counter()
        self.errors = Counter()
        self.llm_ms = 0

    def attach_run(self, out: Path, stage: str, player: str) -> None:
        super().attach_run(out, stage, player)
        path = self._out / "tac_picker_run.json"
        known = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}
        if self.name not in known:
            known[self.name] = self.describe()
            path.write_bytes((json.dumps(known, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))

    def describe(self) -> dict:
        info = {"picker": self.picker, "delta": self.delta, "persona": self.pick_persona, "maxGroups": MAX_GROUPS,
                "orders": list(ORDERS) if self.picker == "llm" else None}
        if self.picker == "llm":
            info.update(prompt=PROMPT_FILES[self.pick_persona], promptSha256=self.system_sha256,
                        runner=getattr(self.runner, "identity", None), answer="scores+choice")
        return info

    def battle_summary(self) -> dict:
        summary = super().battle_summary()
        summary["picker"] = {key: self.pick_stats[key] for key in
                             ("asked", "win", "single", "multi", "picked", "adopted", "disagree", "error", "differ",
                              "cut", "requests", "cached", "choiceNotMax")}
        summary["picker"]["errors"] = dict(self.errors)
        summary["picker"]["llm_seconds"] = round(self.llm_ms / 1000, 3)
        return summary

    def _write(self, name: str, row: dict, memory: list) -> None:
        if self._out is None:
            memory.append(row)
            return
        with (self._out / name).open("a", encoding="utf-8", newline="\n") as handle:
            handle.write(json.dumps(row, ensure_ascii=False) + "\n")

    # ---- 고르는 자리 ----
    def options(self, context: _Context) -> list[Option]:
        self._context = context                  # 화면의 "지금 칸의 걸음"을 여기서 읽는다
        return super().options(context)

    def choose(self, state: BattleState, unit: Unit, options: list[Option], rule: Option) -> Option:
        self.pick_stats["asked"] += 1
        if rule.win:                             # 이기는 수는 바닥이다. 묻지 않는다
            self.pick_stats["win"] += 1
            return rule
        listed = [o for o in options if o.total >= rule.total - self.delta]
        context = self._context
        before = context.nearest(unit.cell) if context is not None and context.unit.uid == unit.uid else None
        view = build_view(state, unit, listed, before)
        groups = view.groups
        rule_index = next(i for i, g in enumerate(groups) if any(m is rule for m in g.members))
        if len(groups) == 1:
            picked, how = 0, "single"
        else:
            self.pick_stats["multi"] += 1
            picked, how = self._pick(state, unit, view, listed, rule_index)
        self.pick_stats[how] += 1
        self.pick_stats["differ"] += picked != rule_index
        self.pick_stats["cut"] += view.cut > 0
        self._write("tac_pick.jsonl", {
            "stage": self._stage, "seed": self._seed, "player": self._player, "enemy": self.name,
            "round": state.round, "uid": unit.uid, "unit": unit.name, "category": _kind(unit),
            "moved": unit.use.name == "MOVED", "options": len(options), "listed": len(listed), "cut": view.cut,
            "groups": [_group_row(g) for g in groups], "rule": rule_index, "picked": picked, "how": how}, self.picks)
        return groups[picked].best

    def _pick(self, state: BattleState, unit: Unit, view: View, listed: list, rule_index: int) -> tuple[int, str]:
        groups = view.groups
        if self.picker == "rand":
            rng = random.Random(_stable_int(f"{self._seed}|{view.render('fwd')[0]}"))
            return rng.randrange(len(groups)), "picked"
        if self.picker == "rule":
            shown = [m for g in groups for m in g.members]
            best = min(shown, key=lambda o: (-rescored(o, self.pick_persona), o.order()))
            return next(i for i, g in enumerate(groups) if any(m is best for m in g.members)), "picked"
        picks = []
        for order in ORDERS:
            index = self._ask(state, unit, view, order, rule_index)
            if index is None:
                return rule_index, "error"           # 못 읽은 답 · 응답 없음 · 시간 초과는 룰의 선택
            picks.append(index)
        if len(set(picks)) == 1:
            return picks[0], "adopted"
        return rule_index, "disagree"                # 순서에 따라 바뀌는 답은 두지 않는다

    def _ask(self, state: BattleState, unit: Unit, view: View, order: str, rule_index: int) -> int | None:
        """한 순서로 묻는다. 고른 묶음 번호, 못 읽으면 None."""
        text, indexes = view.render(order)
        aliases = [f"c{place + 1}" for place in range(len(indexes))]
        schema = self._schema(aliases)
        key = self._key(self.runner.identity, self.system, text, schema)
        saved = self.cache.get(key) if self.cache is not None else None
        if saved is not None:
            reply = {"ok": True, "content": saved["content"], "ms": None}
            self.pick_stats["cached"] += 1
        else:
            reply = self.runner.ask(self.system, text, schema)
            self.pick_stats["requests"] += 1
            self.llm_ms += reply.get("wallMs") or reply.get("ms") or 0
        scores = alias = None
        kind = "" if reply["ok"] else reply.get("kind", "request")
        if not kind:
            scores, alias, kind = self._read_answer(reply["content"], aliases)
        if not kind and saved is None and self.cache is not None:
            self.cache.put(key, reply["content"], {"ms": reply.get("ms"), "tokensEvaluated": reply.get("tokensEvaluated"),
                                                   "tokensPredicted": reply.get("tokensPredicted")})
        index = indexes[aliases.index(alias)] if not kind else None
        not_max = bool(not kind and scores[aliases.index(alias)] != max(scores))
        self.pick_stats["choiceNotMax"] += not_max
        if kind:
            self.errors[kind] += 1
        self._write("tac_llm_requests.jsonl", {
            "stage": self._stage, "seed": self._seed, "player": self._player, "enemy": self.name,
            "round": state.round, "uid": unit.uid, "unit": unit.name, "order": order,
            "prompt": PROMPT_FILES[self.pick_persona], "user": text,
            "aliases": {alias_: _action_text(view.groups[i]) for alias_, i in zip(aliases, indexes)},
            "ruleAlias": aliases[indexes.index(rule_index)],
            "content": reply.get("content"), "scores": scores, "choice": alias, "choiceIsMax": None if kind else not not_max,
            "error": kind, "errorDetail": reply.get("error", ""), "ms": reply.get("ms"), "wallMs": reply.get("wallMs"),
            "promptMs": reply.get("promptMs"), "predictedMs": reply.get("predictedMs"),
            "tokensEvaluated": reply.get("tokensEvaluated"), "tokensPredicted": reply.get("tokensPredicted"),
            "cached": saved is not None, "key": key}, self.requests)
        return index


def _where(option: Option) -> dict:
    """그 후보의 칸과 조준(기록용. 화면에는 없다)."""
    aim = option.attack.aim if option.attack is not None else None
    return {"cell": list(option.cell), "aim": list(aim) if isinstance(aim, tuple) else aim}


def _group_row(group: Group) -> dict:
    """결정 기록의 묶음 한 줄: 성격 지표가 읽는 사실과, 그 묶음에서 둘 후보."""
    best, facts = group.best, group.facts
    return {"n": len(group.members), "total": best.total, "action": facts["action"], "hits": len(facts["hits"]),
            "steps": facts["stepsToAttackCell"]["after"], "attackers": facts["nextPlayerTurn"]["attackers"],
            "lost": facts["nextPlayerTurn"]["expectedHpLoss"], "canDie": facts["nextPlayerTurn"]["canDie"],
            "shared": facts["alliesInSameBlast"], "strikeNext": facts["canStrikeNextTurn"], **_where(best)}


def _action_text(group: Group) -> str:
    where = _where(group.best)
    text = f"{group.facts['action']} {where['cell']}" + (f" -> {where['aim']}" if group.best.attack is not None else "")
    return text + (f" (+{len(group.members) - 1})" if len(group.members) > 1 else "")


# ---------------------------------------------------------------- 이름
def picker_from_name(name: str, side: Side = Side.ENEMY, runner=None, cache="shared") -> TacPickerPolicy:
    """tac:band<Δ>:rand | tac:band<Δ>:rule:reckless | tac:band<Δ>:rule:cautious | tac:band<Δ>:llm:reckless | tac:band<Δ>:llm:cautious."""
    head, *tokens = name.split(":")
    if head == "tac" and tokens and tokens[0].startswith("band") and tokens[0][4:].isdigit():
        delta, rest = int(tokens[0][4:]), tokens[1:]
        if rest == ["rand"]:
            return TacPickerPolicy("rand", delta, side=side, label=name)
        if len(rest) == 2 and rest[0] in ("rule", "llm") and rest[1] in tac_ai.PERSONAS:
            return TacPickerPolicy(rest[0], delta, persona=rest[1], side=side, label=name, runner=runner, cache=cache)
    raise ValueError(f"모르는 고르는 층 이름: {name} (tac:band<Δ>:rand, tac:band<Δ>:rule:reckless, tac:band<Δ>:rule:cautious, "
                     "tac:band<Δ>:llm:reckless, tac:band<Δ>:llm:cautious)")
