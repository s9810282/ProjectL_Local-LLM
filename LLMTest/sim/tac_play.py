"""작전 각본을 두는 룰(PB-a): 조건이 맞으면 각본을 시작하고, 각본에 적힌 명령을 차례로 둔다. LLM은 없다.

설계 docs/2026-12-15-llm-playbook-generation-design.md §3(각본의 꼴) · §10.2(두는 법), 명령의 뜻
docs/2026-12-11-commander-order-vocabulary.md §4. 룰의 계산(sim/tac_ai.py)과 사실을 읽는 코드(sim/tac_order.py · tac_cmd.py),
대열 좁히기(sim/tac_plan.py)는 고치지 않고 불러 쓴다.

각본 묶음 파일(JSON, config/playbooks/)
  {"aim": "한 줄", "plays": [{"when": [["canAttack", "<=", 1]], "plan": [{"order": "lure"}, {"order": "assault"}]}]}
  when  조건 하나에서 셋, 모두 맞아야 한다. plan  명령 하나에서 셋. 각본은 넷까지(없으면 기준 룰과 같다)

한 턴의 명령(모든 유닛이 같은 명령을 따른다. 어느 명령이든 상대 메인을 잡는 수가 있으면 룰처럼 그것을 둔다)
  assault      돌입: 맞히는 수가 있으면 그 가운데 룰의 최고점, 없으면 칠 수 있는 칸에 가장 가까워지는 칸. 스스로 끝나지 않는다
  regroup N    집결: 앞줄은 제자리, 나머지는 앞줄을 넘지도 물러나지도 않으면서 붙는다(tac_plan의 hold 그대로)
  withdraw N   후퇴: 치지 않고, 닿는 상대가 가장 적은 칸으로 본진에서 멀어지지 않게 물러난다. 이미 닿지 않으면 그대로 선다
  lure         유인: 가장 튼튼한 앞줄 하나만 닿는 자리에 서고 나머지는 닿지 않는 자리에서 그 앞을 다음 턴에 칠 거리에 있는다
  guard        본진 지키기: 본진 둘레로 돌아와 그 안에서 친다. 본진에 닿는 상대를 먼저 치고 쫓아가지 않는다
  (없음)       두고 있는 각본이 없으면 기준 룰 tac 그대로

끝나는 때는 그 명령을 한 턴 둔 다음 적 턴부터 본다. 집결 · 후퇴 · 유인은 두 턴을 두면 끝난 것으로 본다.
이름: tac:play:<파일>(config/playbooks/<파일>.json).
"""

from __future__ import annotations

from collections import Counter
import copy
import json
from pathlib import Path
import re

from .analysis import distance_field
from .assets import Category
from .rules import reachable
from .state import ActionUse, BattleState, Unit
from .tac_ai import FAR, Option, TacPolicy, _Context, class_reach, estimate
from .tac_order import ASSAULT, COUNTED, COUNTS, GUARD, LENGTH, LURE, REGROUP, WITHDRAW, WORDS, build
from .tac_plan import TacPlanPolicy
from .targeting import Side

PLAYBOOKS = Path(__file__).resolve().parents[1] / "config" / "playbooks"
MAX_PLAYS = 4                         # 묶음 하나의 각본 수(설계 §3)
MAX_CONDITIONS = 3                    # 각본 하나의 조건 수
MAX_AIM = 160                         # 노리는 바 한 줄의 길이(tac_order의 답 형식과 같다)
TURN_LIMIT = 2                        # 집결 · 후퇴 · 유인은 길어야 두 턴(명령문 문서 §4.1)
LIMITED = (REGROUP, WITHDRAW, LURE)
STEP = 100                            # 걸음 하나의 값 ‰(룰의 전진 한 걸음, tac_plan.CLOSE_STEP과 같다. 조정하지 않음)
RING = 3                              # 본진 둘레: 본진까지 걸어서 이 걸음 안(중장 · 메인 직군의 이동력. 조정하지 않음)
FRONT = (Category.HEAVY, Category.MAIN)

# ---------------------------------------------------------------- 조건에 쓸 사실 (설계 §3 · §10.2)
# 이름 → (읽는 법(상황판, 대형), 적을 수 있는 가장 작은 수, 가장 큰 수). 사실은 tac_cmd.situation과 tac_order.facts의 것뿐이다.
FACTS = {
    "unitsThatCanAct": (lambda view, shape: shape["unitsThatCanAct"], 0, 8),
    "canAttack": (lambda view, shape: view["thisTurn"]["canAttack"], 0, 8),
    "frontToRear": (lambda view, shape: shape["frontToRear"], 0, 20),
    "inPlayersReach": (lambda view, shape: shape["inPlayersReach"], 0, 8),
    "canStepOutOfReach": (lambda view, shape: shape["canStepOutOfReach"], 0, 8),
    "playersThatCanReachHeadquarters": (lambda view, shape: shape["playersThatCanReachHeadquarters"], 0, 4),
    "distance": (lambda view, shape: view["distance"], 1, 20),
    "round": (lambda view, shape: view["round"], 1, 20),
    "ownUnits": (lambda view, shape: view["own"]["units"], 0, 8),
    "playerUnits": (lambda view, shape: view["player"]["units"], 0, 4),
    "ownHpPercent": (lambda view, shape: _percent(view["own"]), 0, 100),
    "playerHpPercent": (lambda view, shape: _percent(view["player"]), 0, 100),
}
COMPARE = {"==": lambda a, b: a == b, ">=": lambda a, b: a >= b, "<=": lambda a, b: a <= b}


def _percent(part: dict) -> int | None:
    return 100 * part["hp"] // part["maxHp"] if part["maxHp"] else None


def read_facts(view: dict, shape: dict) -> dict:
    """조건이 읽는 사실 전부. 그 판에 없는 사실(본진이 없을 때 등)은 None이다."""
    return {name: read(view, shape) for name, (read, _, _) in FACTS.items()}


def holds_true(when: list, facts: dict) -> bool:
    """조건이 모두 맞나. 없는 사실은 맞지 않은 것으로 본다."""
    return all(facts[name] is not None and COMPARE[sign](facts[name], value) for name, sign, value in when)


# ---------------------------------------------------------------- 문법 검사
def _is_count(value) -> bool:
    return isinstance(value, int) and not isinstance(value, bool)


def _keys(found: dict, needed: set, allowed: set, where: str) -> list[tuple[str, str]]:
    out = [("shape", f"{where}: 빠진 칸 {name}") for name in sorted(needed - set(found))]
    return out + [("shape", f"{where}: 모르는 칸 {name}") for name in sorted(set(found) - allowed)]


def check(book) -> list[tuple[str, str]]:
    """각본 묶음이 문법과 뜻에 맞나. 거절하는 까닭의 목록 [(갈래, 글)]을 돌려준다. 비어 있으면 쓸 수 있다.

    갈래: shape 꼴이 다름 · aim 노리는 바 · size 수가 많거나 없음 · fact 모르는 사실 · compare 모르는 비교 · range 범위 밖의 수
          order 모르는 명령 · ready 명령의 N · repeat 같은 명령을 이어 적음 · endless 끝나지 않는 계획"""
    if not isinstance(book, dict):
        return [("shape", "묶음이 객체가 아닙니다")]
    out = _keys(book, {"aim", "plays"}, {"aim", "plays"}, "묶음")
    aim = book.get("aim")
    if "aim" in book and (not isinstance(aim, str) or not aim.strip() or "\n" in aim or len(aim) > MAX_AIM):
        out.append(("aim", f"aim은 {MAX_AIM}자까지의 한 줄이어야 합니다"))
    plays = book.get("plays", [])
    if not isinstance(plays, list):
        return out + [("shape", "plays가 목록이 아닙니다")]
    if len(plays) > MAX_PLAYS:
        out.append(("size", f"각본이 {len(plays)}개입니다({MAX_PLAYS}까지)"))
    for number, play in enumerate(plays, 1):
        where = f"각본 {number}"
        if not isinstance(play, dict):
            out.append(("shape", f"{where}: 객체가 아닙니다"))
            continue
        out += _keys(play, {"when", "plan"}, {"when", "plan"}, where)
        if "when" in play:
            out += _check_when(play["when"], where)
        if "plan" in play:
            out += _check_plan(play["plan"], where)
    return out


def _check_when(when, where: str) -> list[tuple[str, str]]:
    if not isinstance(when, list):
        return [("shape", f"{where}: when이 목록이 아닙니다")]
    out = []
    if not 1 <= len(when) <= MAX_CONDITIONS:
        out.append(("size", f"{where}: 조건이 {len(when)}개입니다(하나에서 {MAX_CONDITIONS}까지)"))
    for condition in when:
        if not isinstance(condition, list) or len(condition) != 3:
            out.append(("shape", f"{where}: 조건은 [사실, 비교, 수]여야 합니다: {condition}"))
            continue
        name, sign, value = condition
        if not isinstance(name, str) or name not in FACTS:
            out.append(("fact", f"{where}: 모르는 사실 {name}"))
        if not isinstance(sign, str) or sign not in COMPARE:
            out.append(("compare", f"{where}: 모르는 비교 {sign}"))
        if not _is_count(value):
            out.append(("range", f"{where}: 정수가 아닌 값 {value}"))
        elif isinstance(name, str) and name in FACTS:
            _, low, high = FACTS[name]
            if not low <= value <= high:
                out.append(("range", f"{where}: {name}의 값 {value}이 범위({low} ~ {high}) 밖입니다"))
    return out


def _check_plan(plan, where: str) -> list[tuple[str, str]]:
    if not isinstance(plan, list):
        return [("shape", f"{where}: plan이 목록이 아닙니다")]
    out = []
    if not 1 <= len(plan) <= LENGTH:
        out.append(("size", f"{where}: 명령이 {len(plan)}개입니다(하나에서 {LENGTH}까지)"))
    words = []
    for step in plan:
        order = step.get("order") if isinstance(step, dict) else None
        words.append(order)
        if not isinstance(step, dict):
            out.append(("shape", f"{where}: 명령이 객체가 아닙니다: {step}"))
            continue
        if not isinstance(order, str) or order not in WORDS:
            out.append(("order", f"{where}: 모르는 명령 {order}"))
            continue
        out += _keys(step, {"order"}, {"order", "ready"}, f"{where}의 {order}")
        if order in COUNTED and (not _is_count(step.get("ready")) or step["ready"] not in COUNTS):
            out.append(("ready", f"{where}: {order}의 ready는 {', '.join(map(str, COUNTS))} 가운데 하나여야 합니다"))
        if order not in COUNTED and "ready" in step:
            out.append(("ready", f"{where}: {order}에는 ready를 적지 않습니다"))
    for before, after in zip(words, words[1:]):
        if before == ASSAULT and after != ASSAULT:
            out.append(("endless", f"{where}: 돌입은 스스로 끝나지 않아 뒤의 명령에 닿지 못합니다"))
        if before is not None and before == after:
            out.append(("repeat", f"{where}: 같은 명령을 이어 적었습니다: {before}"))
    return out


def load_book(path: Path) -> dict:
    """파일을 읽고 검사한다. 쓸 수 없으면 까닭을 모두 적어 ValueError."""
    try:
        book = json.loads(Path(path).read_text(encoding="utf-8"))
    except json.JSONDecodeError as error:
        raise ValueError(f"각본 파일을 읽지 못했습니다: {path}: {error}") from error
    return _accept(book, str(path))


def _accept(book, where: str) -> dict:
    refused = check(book)
    if refused:
        raise ValueError(f"쓸 수 없는 각본입니다({where}): " + "; ".join(text for _, text in refused))
    return book


def order_text(step: dict) -> str:
    """{"order": "regroup", "ready": 3} → "regroup 3"(tac_order의 꼴)."""
    return f"{step['order']} {step['ready']}" if step["order"] in COUNTED else step["order"]


# ---------------------------------------------------------------- 정책
class TacPlayPolicy(TacPolicy):
    """각본 묶음을 두는 정책. 후보 · 점수 식 · 조건 · 이기는 수는 룰 그대로이고, 명령은 후보를 거르거나 전진 항을 바꾼다."""

    def __init__(self, book: dict, *, side: Side = Side.ENEMY, label: str = "tac:play"):
        self.book = _accept(copy.deepcopy(book), label)
        self.turns: list[dict] = []              # 실행 폴더가 없을 때(시험)만 여기에 쌓는다
        super().__init__(None, side, label)      # 바탕 룰은 기준 줄의 tac이다

    # ---- 판과 실행 폴더 ----
    def begin_battle(self, seed: int) -> None:
        super().begin_battle(seed)
        self._play_round = None
        self._alive: tuple[int, int] | None = None       # 지난 적 턴이 시작할 때 살아 있던 수(우리, 상대)
        self.order: str | None = None            # 이번 턴의 명령의 낱말(None = 기준 룰)
        self.run: dict | None = None             # 두고 있는 각본
        self.runs: list[dict] = []               # 이 판에서 시작한 각본들(시작한 차례)
        self.play_stats = Counter()
        self._front = 0                          # 턴이 시작할 때 상대에게 가장 가까운 우리 유닛의 걸음(집결의 앞줄)
        self._home: dict = {}                    # 본진까지의 걸음(본진이 없으면 비어 있다)
        self._foe: dict = {}                     # 막아야 할 상대까지의 걸음(본진 지키기)
        self._threats: set[int] = set()          # 다음 턴에 본진에 닿는 상대
        self._hitters: set[int] = set()          # 턴이 시작할 때 이번 턴에 칠 수 있던 우리 유닛(돌입의 순서)
        self.bait: int | None = None             # 유인의 미끼

    def attach_run(self, out: Path, stage: str, player: str) -> None:
        super().attach_run(out, stage, player)
        path = self._out / "tac_play_run.json"
        known = json.loads(path.read_text(encoding="utf-8")) if path.exists() else {}
        if self.name not in known:
            known[self.name] = {"book": self.book, "turnLimit": TURN_LIMIT, "step": STEP, "ring": RING}
            path.write_bytes((json.dumps(known, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))

    def battle_summary(self) -> dict:
        """판마다의 기록: 시작한 각본마다 명령의 턴 수와 끝난 까닭. 판이 끝날 때 두고 있던 명령의 까닭은 battle이다."""
        summary = super().battle_summary()
        runs = copy.deepcopy(self.runs)
        for run in runs:
            for step in run["steps"]:
                step["end"] = step["end"] or "battle"
        summary["play"] = {"turns": self.play_stats["turns"], "base": self.play_stats["base"],
                           "orders": {word: self.play_stats[word] for word in WORDS},
                           "started": len(runs), "done": sum(run["done"] for run in runs), "runs": runs}
        return summary

    def _write(self, row: dict) -> None:
        if self._out is None:
            self.turns.append(row)
            return
        with (self._out / "tac_play.jsonl").open("a", encoding="utf-8", newline="\n") as handle:
            handle.write(json.dumps(row, ensure_ascii=False) + "\n")

    # ---- 적 턴이 시작할 때 한 번: 끝나는 때, 다음 명령, 새 각본 ----
    def act(self, state: BattleState):
        if state.turn_side is self.side and self._play_round != state.round:
            self._play_round = state.round
            self._begin_turn(state)
        return super().act(state)

    def _begin_turn(self, state: BattleState) -> None:
        if self.order is not None and self.order != ASSAULT:
            self._could = False                  # 명령으로 치지 않은 턴은 대치가 아니다(룰의 대치 깨기가 세지 않게 한다)
        self.order = None                        # 사실은 명령이 없는 기준 룰로 읽는다
        self._done = set()                       # 지난 턴에 둔 유닛의 표시를 지운다(룰도 이 라운드의 첫 수에서 지운다)
        own, players = len(state.living(self.side)), len(state.living(self.side.other))
        lost = (0, 0) if self._alive is None else (max(0, self._alive[0] - own), max(0, self._alive[1] - players))
        self._alive = (own, players)
        self.play_stats["turns"] += 1
        facts, ended, started = None, None, None
        if self.book["plays"]:
            facts = read_facts(*build(self, state, *lost))
            ended = self._advance(state, facts)
            started = self._start(state, facts, ended)
        if self.run is not None:
            step = self.run["steps"][-1]
            step["turns"] += 1
            self.order = self._step()["order"]
            self._prepare(state, fresh=step["turns"] == 1)
            if self.order == ASSAULT and not self.run["done"]:
                self.run["done"], self.run["doneRound"] = True, state.round      # 마지막 돌입은 한 턴 두면 끝까지 간 것이다
        self.play_stats[self.order or "base"] += 1
        self._write({
            "stage": self._stage, "seed": self._seed, "player": self._player, "enemy": self.name, "round": state.round,
            "facts": facts, "ended": ended, "started": started, "play": self.run["play"] if self.run else None,
            "order": self.run["steps"][-1]["order"] if self.run else None, "step": self.run["at"] if self.run else None,
            "held": self.run["steps"][-1]["turns"] if self.run else None, "bait": self.bait if self.order == LURE else None})

    def _plan(self) -> list[dict]:
        return self.book["plays"][self.run["play"]]["plan"]

    def _step(self) -> dict:
        return self._plan()[self.run["at"]]

    def _advance(self, state: BattleState, facts: dict) -> int | None:
        """두고 있는 명령의 끝나는 때가 됐으면 다음 명령으로 넘어간다. 각본이 끝났으면 그 번호를 돌려준다."""
        if self.run is None:
            return None
        step, row = self._step(), self.run["steps"][-1]
        row["end"] = end_of(step, row["turns"], facts)
        if row["end"] is None:
            return None
        if self.run["at"] + 1 < len(self._plan()):
            return self._enter(state, self.run["at"] + 1, facts)
        self.run["done"], self.run["doneRound"] = True, state.round
        return self._finish()

    def _enter(self, state: BattleState, at: int, facts: dict) -> int | None:
        """at번째 명령부터 둘 수 있는 첫 명령에 들어간다. 하나도 없으면 각본을 끝낸다(끝까지 간 것이 아니다)."""
        for place in range(at, len(self._plan())):
            self.run["at"] = place
            row = {"order": order_text(self._step()), "from": state.round, "turns": 0, "end": None}
            self.run["steps"].append(row)
            if possible(self._step(), facts):
                return None
            row["end"] = "cannot"
        return self._finish()

    def _finish(self) -> int:
        play, self.run = self.run["play"], None
        return play

    def _start(self, state: BattleState, facts: dict, ended: int | None) -> int | None:
        """조건이 맞는 첫 각본을 시작한다. 두고 있는 각본은 마지막 돌입을 한 턴이라도 둔 때에만 바꾼다."""
        lingering = self.run is not None and self._step()["order"] == ASSAULT and self.run["steps"][-1]["turns"] > 0
        if self.run is not None and not lingering:
            return None
        for number, play in enumerate(self.book["plays"]):
            if number == ended or not holds_true(play["when"], facts):
                continue                                     # 끝난 각본은 끝난 그 턴에는 다시 시작하지 않는다
            if lingering and number == self.run["play"] and play["plan"][0]["order"] == ASSAULT:
                return None                                  # 돌입으로 시작하는 같은 각본: 이어 두는 것과 같다
            if lingering:
                self.run["steps"][-1]["end"] = "next"
            self.run = {"play": number, "from": state.round, "at": 0, "done": False, "doneRound": None, "steps": []}
            self.runs.append(self.run)
            self._enter(state, 0, facts)
            return number
        return None

    # ---- 명령을 둘 준비 ----
    def _prepare(self, state: BattleState, fresh: bool) -> None:
        opponents = state.living(self.side.other)
        base = [cell for s in state.structures.values() if s.alive and s.side is self.side for cell in s.cells]
        self._home = distance_field(state, base) if base else {}
        if self.order == ASSAULT:
            self._hitters = self._who_can_hit(state)
        elif self.order == REGROUP:
            depth = distance_field(state, [u.cell for u in opponents])
            self._front = min((depth[u.cell] for u in state.living(self.side) if u.cell in depth), default=0)
        elif self.order == GUARD:
            self._threats = {reach.unit.uid for reach in class_reach(state, self.side.other)
                             if any(reach.cells.get(cell, 0) > 0 for cell in base)}
            self._foe = distance_field(state, [u.cell for u in opponents if not self._threats or u.uid in self._threats])
        elif self.order == LURE:
            kept = None if fresh or self.bait is None else state.units.get(self.bait)
            if kept is None or not kept.alive:
                self.bait = sturdiest_front(state, self.side)

    def _who_can_hit(self, state: BattleState) -> set[int]:
        """이번 턴에 (움직여서라도) 상대를 칠 수 있는 유닛. 수는 사실 canAttack과 같다."""
        reaches = class_reach(state, self.side.other)
        return {unit.uid for unit in state.living(self.side) if unit.use in (ActionUse.AVAILABLE, ActionUse.MOVED)
                and any(o.allowed and o.facts["hits"] for o in self.options(_Context(self, state, unit, reaches)))}

    def _open_reach(self, state: BattleState, unit: Unit) -> list:
        """상대의 도달. 이 유닛과 아직 정하지 않은 우리 유닛은 길을 막는 것으로 치지 않는다(곧 자리를 옮긴다)."""
        ghost = state.clone()
        for other in ghost.units.values():
            if other.side is self.side and other.alive and (other.uid == unit.uid or (
                    other.uid not in self._done and other.use is ActionUse.AVAILABLE)):
                other.hp = 0
        return class_reach(ghost, self.side.other)

    def _decide(self, state: BattleState, unit: Unit, reaches: list, keep) -> Option:
        if self.order in (WITHDRAW, LURE):
            reaches = self._open_reach(state, unit)
        return super()._decide(state, unit, reaches, keep)

    def _ordered(self, state: BattleState) -> list[Unit]:
        units = super()._ordered(state)
        if self.order == ASSAULT:                # 이번 턴에 칠 수 있는 유닛(포병 → 기병 → 앞줄) → 못 치는 유닛(기병 → 앞줄 → 포병)
            # 못 치는 유닛이 먼저 상대 옆으로 들어가면 우리 포병의 번짐에 걸려 포병이 쏘지 못한다
            def rank(unit: Unit) -> int:
                if unit.uid in self._hitters:
                    return {Category.CANNON: 0, Category.RIDER: 1}.get(unit.defn.category, 2)
                return {Category.RIDER: 3, Category.CANNON: 5}.get(unit.defn.category, 4)
        elif self.order == WITHDRAW:             # 포병 → 기병 → 앞줄
            def rank(unit: Unit) -> int:
                return {Category.CANNON: 0, Category.RIDER: 1}.get(unit.defn.category, 2)
        elif self.order == LURE:                 # 미끼 먼저
            def rank(unit: Unit) -> int:
                return int(unit.uid != self.bait)
        else:
            return units
        return sorted(units, key=rank)           # 같은 차례 안은 룰의 순서 그대로

    # ---- 명령을 두는 자리 ----
    def choose(self, state: BattleState, unit: Unit, options: list[Option], rule: Option) -> Option:
        if self.order is None or rule.win:
            return rule
        if self.order == ASSAULT:
            return self._assault(options, rule)
        if self.order == REGROUP:
            return TacPlanPolicy._close_ranks(self, state, unit, options)
        if self.order == WITHDRAW:
            return self._withdraw(unit, options)
        if self.order == LURE:
            return self._show(options) if unit.uid == self.bait else self._hide(state, unit, options)
        return self._guard(unit, options, rule)

    @staticmethod
    def _assault(options: list[Option], rule: Option) -> Option:
        hits = [o for o in options if o.facts["hits"]]
        if hits:
            return min(hits, key=Option.order)
        here = next(o.steps for o in options if o.path is None)
        nearer = [o for o in options if o.steps < here]
        return min(nearer, key=lambda o: (o.steps, *o.order())) if nearer else rule

    def _withdraw(self, unit: Unit, options: list[Option]) -> Option:
        quiet = [o for o in options if o.attack is None]
        stay = next(o for o in quiet if o.path is None)
        if stay.facts["reach"] == 0:
            return stay
        pool, here = _least_reached(quiet), self._home.get(unit.cell)
        if here is None:                         # 본진이 없거나 본진까지 길이 없다: 벗어나기만 한다
            return _best(pool, lambda o: o.total - o.terms["advance"])
        back = [o for o in pool if self._home.get(o.cell, FAR) <= here]
        return _best(back or pool, lambda o: o.total - o.terms["advance"] + STEP * (here - self._home.get(o.cell, here)))

    @staticmethod
    def _show(options: list[Option]) -> Option:
        """미끼: 닿는 상대가 가장 적은(하나 이상) 칸. 닿는 자리까지 못 가면 가장 가까워지는 칸."""
        quiet = [o for o in options if o.attack is None]
        shown = [o for o in quiet if o.facts["reach"] > 0]
        if not shown:
            return min(quiet, key=lambda o: (o.steps, *o.order()))
        return _best(_least_reached(shown), lambda o: o.total)

    def _hide(self, state: BattleState, unit: Unit, options: list[Option]) -> Option:
        """나머지: 닿는 상대가 가장 적은 칸 가운데, 미끼 앞(미끼에서 한 걸음 더)을 다음 턴에 칠 수 있는 거리."""
        bait = state.units.get(self.bait) if self.bait is not None else None
        field = distance_field(state, [bait.cell]) if bait is not None and bait.alive else {}
        reach = unit.defn.move + unit.defn.attack_range
        far = max(field.values(), default=0) + 1

        def short(option: Option) -> int:
            return max(0, field.get(option.cell, far) + 1 - reach) if field else 0

        pool = _least_reached([o for o in options if o.attack is None])
        return _best(pool, lambda o: o.total - o.terms["advance"] - STEP * short(o))

    def _guard(self, unit: Unit, options: list[Option], rule: Option) -> Option:
        here = self._home.get(unit.cell)
        if here is None:                         # 본진까지 길이 없는 유닛은 룰대로 둔다
            return rule
        limit = max(RING, here - 1)              # 둘레 안의 칸. 밖에 있는 유닛은 본진에 가까워지는 칸
        pool = [o for o in options if o.path is None or self._home.get(o.cell, FAR) <= limit]

        def outside(option: Option) -> int:
            return max(0, self._home.get(option.cell, here) - RING)

        def rank(option: Option) -> int:
            hit = [target for target, _, _ in option.facts["hits"]]
            return 0 if any(target in self._threats for target in hit) else 1 if hit else 2

        def value(option: Option) -> int:
            away = self._home.get(option.cell, here)
            post = away if unit.defn.category is Category.CANNON else \
                away + self._foe.get(option.cell, self._foe.get(unit.cell, 0))       # 본진과 상대 사이일수록 작다
            return option.total - option.terms["advance"] - STEP * (post + outside(option))

        first = min(rank(o) for o in pool)
        pool = [o for o in pool if rank(o) == first]
        if first == 2:                           # 칠 상대가 없으면 먼저 둘레로 돌아온다
            nearest = min(outside(o) for o in pool)
            pool = [o for o in pool if outside(o) == nearest]
        return _best(pool, value)


def _best(options: list[Option], value) -> Option:
    """value가 가장 높은 후보. 같으면 움직이지 않는 쪽(까닭 없이 옆으로 걷지 않게), 그다음은 룰의 동점 규칙."""
    def key(option: Option) -> tuple:
        _, quiet, shared, steps, moved, *rest = option.order()
        return (-value(option), quiet, moved, shared, steps, *rest)
    return min(options, key=key)


def _least_reached(options: list[Option]) -> list[Option]:
    """닿는 상대가 가장 적은 후보들. 0이면 벗어난 자리다."""
    least = min(o.facts["reach"] for o in options)
    return [o for o in options if o.facts["reach"] == least]


def sturdiest_front(state: BattleState, side: Side) -> int | None:
    """유인의 미끼: 이번 턴에 닿는 자리에 설 수 있는 앞줄(중장 · 메인 직군) 가운데 가장 튼튼한 유닛. 앞줄이 없으면 모든 유닛에서 본다.
    튼튼함은 tac_order.facts의 sturdiest와 같다(상대 모두가 한 번씩 쳤을 때 남는 체력 → 지금 체력 → 번호)."""
    reaches = class_reach(state, side.other)
    danger = set().union(*(set(reach.cells) for reach in reaches)) if reaches else set()
    ready = [u for u in state.living(side) if u.use is ActionUse.AVAILABLE or u.use is ActionUse.MOVED]
    ready = [u for u in ready if u.defn.category in FRONT] or ready

    def key(unit: Unit) -> tuple:
        left = max(0, unit.hp - sum(estimate(state, reach.unit, unit.uid, 100) for reach in reaches))
        shown = unit.cell in danger or any(cell in danger for cell in reachable(state, unit))
        return (not shown, -left, -unit.hp, unit.uid)

    return min(ready, key=key).uid if ready else None


# ---------------------------------------------------------------- 끝나는 때와 할 수 없을 때 (명령문 문서 §4.1)
def end_of(step: dict, turns: int, facts: dict) -> str | None:
    """그 명령을 turns턴 둔 다음 적 턴의 시작에 끝났나. ready 조건이 됐다, limit 두 턴이 지났다, None 아직."""
    order = step["order"]
    if order in COUNTED and facts["canAttack"] >= step["ready"]:
        return "ready"
    if order == LURE and facts["canAttack"] >= 1:
        return "ready"
    if order == GUARD and not facts["playersThatCanReachHeadquarters"]:
        return "ready"
    return "limit" if order in LIMITED and turns >= TURN_LIMIT else None


def possible(step: dict, facts: dict) -> bool:
    """이 판에서 둘 수 있는 명령인가(tac_order.orders_for와 같은 조건). N은 막지 않는다: 못 채우면 두 턴에 끝난다."""
    if step["order"] == LURE:
        return facts["unitsThatCanAct"] >= 2
    if step["order"] == GUARD:
        return facts["playersThatCanReachHeadquarters"] is not None
    return True


# ---------------------------------------------------------------- 이름
def player_from_name(name: str, side: Side = Side.ENEMY) -> TacPlayPolicy:
    """tac:play:<파일>. 파일은 config/playbooks/<파일>.json이다(영문 · 숫자 · _ · -)."""
    tokens = name.split(":")
    if len(tokens) != 3 or tokens[:2] != ["tac", "play"] or not re.fullmatch(r"[A-Za-z0-9-]+(_[A-Za-z0-9-]+)*", tokens[2]):
        raise ValueError(f"모르는 각본 이름: {name} (tac:play:<파일>)")
    path = PLAYBOOKS / f"{tokens[2]}.json"
    if not path.exists():
        raise ValueError(f"각본 파일이 없습니다: {path}")
    return TacPlayPolicy(load_book(path), side=side, label=name)
