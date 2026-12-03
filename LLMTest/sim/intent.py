"""의도 층(실증). 설계 docs/2026-12-03-enemy-intent-layer-prototype-design.md, 계획 docs/2026-12-03-enemy-intent-layer-prototype-plan.md.

성격을 판 값의 항이 아니라 "국면 + 후보 거르기"로 적는다. 계획 AI(planner.py)는 실행 층으로 그대로 두고, 의도 층은
- 턴 시작에 한 번 국면·집결 칸·주 대상 순서를 정하고(`begin_turn`),
- 유닛의 후보를 만든 직후 국면의 규칙에 안 맞는 후보를 버린다(`gather_moves`·`rush_options`).
판 값은 건드리지 않는다. 지금은 집단 돌입형 하나다(이름 토큰 `:rush`). 값(2/3 · 2턴 · 2걸음)은 조정하지 않는다(설계 §6).
모으기 상한만 `:e`로 바꿔 볼 수 있다(계획 §7.4: 씨앗 0~7의 결과를 보고 세운 가설을 새 씨앗으로 재려고). 없으면 설계 값 2다.

집단 돌입형(설계 IL2~IL5)
- 국면: 모으기 → 돌입. 한 방향이다. 판이 시작하면 모으기다.
- 돌입 조건(턴 시작 판에서 하나라도 참): T1 무리 가운데 이번 턴에 칠 수 있는 유닛이 2/3 이상 · T2 모으기를 2턴 썼다 ·
  T3 무리가 1명 이하.
- 모으기 규칙: G1 공격하지 않는다 · G2 도착 칸은 상대가 다음 턴에 칠 수 없는 칸 · G3 도착 칸은 집결 칸에서 2걸음 안
  (못 닿으면 지금보다 가까워야 한다). 남는 이동이 없으면 G3 → G2 차례로 푼다. G1은 풀지 않는다.
- 돌입 규칙: R1 주 대상을 맞히는 후보가 있으면 그것만 · R2 없으면 공격 후보만 · R3 공격 후보가 없으면 주 대상에
  가까워지는 이동만(없으면 푼다).
- 대기(이동도 공격도 안 함)는 후보가 아니라서 거르지 않는다. 지금 계획 AI처럼 행동 규칙(`:i`)이 값으로 다룬다(계획 TP-9).
"""

from __future__ import annotations

from .analysis import Option, _targets_near, cluster_center, distance_field
from .assets import Cell
from .evaluate import Evaluator, PlannerConfig
from .rules import Move, apply, can_attack, legal_attacks, reachable
from .state import ActionUse, BattleState, Unit
from .targeting import Side

INTENT_NAMES = ("rush",)
GATHER, RUSH = "gather", "rush"
RUSH_SHARE = (2, 3)     # T1: 칠 수 있는 유닛 ÷ 무리 ≥ 2/3 (정수로 견준다)
GATHER_TURNS = 2        # T2: 모으기로 보낸 턴이 이 수가 되면 돌입
SMALL_GROUP = 1         # T3: 무리가 이 수 이하면 돌입
RALLY_STEPS = 2         # G3: 집결 칸에서 이 걸음 안
FAR = 10 ** 6


def is_word_token(part: str) -> bool:
    """낱말 토큰인가: 글자만으로 된 두 글자 이상. 글자 토큰은 늘 숫자가 붙어(`r8`) 겹치지 않는다(계획 TP-1)."""
    return len(part) > 1 and part.isalpha()


def make_intent(name: str, side: Side, gather_cap: int = GATHER_TURNS) -> "RushIntent | None":
    """이름으로 의도 층을 만든다. 빈 이름이면 없다(None). gather_cap = 모으기 상한 턴 수(T2)."""
    if not name:
        return None
    if name == "rush":
        return RushIntent(side, gather_cap)
    raise ValueError(f"모르는 의도 층: {name} (있는 것: {', '.join(INTENT_NAMES)})")


def group_units(state: BattleState, side: Side) -> list[Unit]:
    """무리: 살아 있고, 이번 턴에 행동할 수 있고(방금 들어온 증원 제외), 공격할 수 있는 유닛. 돌입 파도 B7의 분모와 같다(계획 TP-4)."""
    return [u for u in state.living(side) if u.use is not ActionUse.DEFERRED and u.defn.can_attack]


def striking(state: BattleState, unit: Unit) -> tuple[bool, set[int]]:
    """(이번 턴에 공격 후보가 있나, 그 공격들이 맞힐 수 있는 상대 유닛 번호). `analysis.unit_options`와 같은 후보를 본다(계획 TP-5).
    구조물만 맞히는 공격도 "공격 후보가 있다"로 센다. 끌어오기는 적대 대상을 맞힐 수 있는 것으로 센다."""
    found, targets = False, set()

    def collect(board: BattleState, attacker: Unit) -> None:
        nonlocal found
        for _, plan in legal_attacks(board, attacker):
            found = True
            for hit in plan.hits:
                if hit.kind == "unit" and board.units[hit.target].side is not attacker.side:
                    targets.add(hit.target)
            if plan.pull is not None and plan.pull.damage:
                targets.add(plan.pull.target)

    if can_attack(state, unit):
        collect(state, unit)
    if unit.use is ActionUse.AVAILABLE:
        for destination, path in reachable(state, unit).items():
            if not _targets_near(state, unit, destination):
                continue
            moved = apply(state, Move(unit.uid, path))
            mover = moved.units[unit.uid]
            if mover.alive and moved.outcome is None:
                collect(moved, mover)
    return found, targets


def threatened_cells(state: BattleState, side: Side, evaluator: Evaluator) -> set[Cell]:
    """side의 상대 유닛들이 지금 자리에서 다음 턴에 (이동해서) 공격이 닿는 칸. `Evaluator.danger_loss`가 쓰는 도달 표와 같다(계획 TP-7)."""
    cells: set[Cell] = set()
    for attacker in state.living(side.other):
        if attacker.defn.can_attack and "disarm" not in attacker.statuses:
            cells.update(cell for cell, percent in evaluator.reach(attacker, attacker.cell).items() if percent)
    return cells


def rally_cell(state: BattleState, group: list[Unit], threat: set[Cell]) -> Cell | None:
    """집결 칸: 무리 중심에서 걸어서 닿는 칸 가운데 구조물·막힌 칸이 아니고 상대가 칠 수 없는 가장 가까운 칸.
    같으면 (y, x)가 작은 칸. 없으면 None(계획 TP-7)."""
    if not group:
        return None
    center = cluster_center(u.cell for u in group)
    structures = {c for s in state.structures.values() if s.alive for c in s.cells}
    found = [(steps, cell[1], cell[0]) for cell, steps in distance_field(state, [center]).items()
             if not state.blocks_entry(cell) and cell not in structures and cell not in threat]
    if not found:
        return None
    _, y, x = min(found)
    return x, y


def target_order(state: BattleState, side: Side, hits: dict[int, set[int]]) -> list[int]:
    """주 대상 순서(설계 IL5): 우리 무리 가운데 이번 턴에 맞힐 수 있는 유닛이 많은 상대가 먼저. 같으면 남은 체력이 적은 쪽,
    그래도 같으면 번호가 작은 쪽."""
    def count(uid: int) -> int:
        return sum(1 for targets in hits.values() if uid in targets)
    return [u.uid for u in sorted(state.living(side.other), key=lambda u: (-count(u.uid), u.hp, u.uid))]


def hits_unit(before: BattleState, after: BattleState, uid: int) -> bool:
    """before에서 후보를 엔진으로 돌린 판 after의 새 공격 사건에 그 유닛이 맞음으로 들어 있나.
    성격 지표 B8(화력 집중)이 세는 것과 같다(계획 TP-10)."""
    for entry in after.log[len(before.log):]:
        if entry["type"] != "attack":
            continue
        if any(hit.get("kind", "unit") == "unit" and hit["target"] == uid for hit in entry.get("hits", [])):
            return True
    return False


class RushIntent:
    """집단 돌입형의 의도 층. 판 동안 국면을 기억한다."""

    name = "rush"

    def __init__(self, side: Side, gather_cap: int = GATHER_TURNS):
        self.side = side
        self.gather_cap = gather_cap   # T2: 모으기로 보낸 턴이 이 수가 되면 돌입(설계 값 2)
        self.reset()

    def reset(self) -> None:
        """판 시작: 기억을 지운다."""
        self.phase = GATHER
        self.gather_turns = 0          # 모으기로 보낸 턴 수
        self.turns: list[dict] = []    # 국면 시간표(적 턴마다 한 줄)
        self.rally: Cell | None = None
        self.order: list[int] = []     # 이 턴의 주 대상 순서(상대 유닛 번호)
        self._rally_field: dict[Cell, int] = {}
        self._relaxed: dict[str, set[int]] = {}

    @property
    def gathering(self) -> bool:
        return self.phase == GATHER

    # ---------------------------------------------------------------- 턴 시작
    def begin_turn(self, state: BattleState, config: PlannerConfig) -> dict:
        """턴 시작 판에서 한 번: 국면, 집결 칸, 주 대상 순서를 정하고 시간표에 한 줄을 더한다.
        같은 턴에 다시 계획해도 다시 부르지 않는다(계획 TP-3)."""
        group = group_units(state, self.side)
        hits = {}
        strikers = 0
        for unit in group:
            found, targets = striking(state, unit)
            strikers += found
            hits[unit.uid] = targets
        triggers = []
        if self.phase == GATHER:       # 이미 돌입이면 그대로다(한 방향). 참인 조건은 모두 적는다(계획 TP-6)
            if len(group) <= SMALL_GROUP:
                triggers.append("T3")
            if group and strikers * RUSH_SHARE[1] >= len(group) * RUSH_SHARE[0]:
                triggers.append("T1")
            if self.gather_turns >= self.gather_cap:
                triggers.append("T2")
            if triggers:
                self.phase = RUSH
            else:
                self.gather_turns += 1
        self.order = target_order(state, self.side, hits)
        self.rally, self._rally_field = None, {}
        self._relaxed = {}
        if self.phase == GATHER:
            evaluator = Evaluator(state.clone(), config, self.side)
            self.rally = rally_cell(state, group, threatened_cells(state, self.side, evaluator))
            if self.rally is not None:
                self._rally_field = distance_field(state, [self.rally])
        entry = {"round": state.round, "phase": self.phase, "triggers": triggers, "group": len(group),
                 "strikers": strikers, "rally": list(self.rally) if self.rally is not None else None,
                 "order": list(self.order), "relaxed": self._relaxed}
        self.turns.append(entry)
        return entry

    def timetable(self) -> dict:
        """판 기록에 싣는 국면 시간표(계획 TP-12). 풀린 유닛은 번호순 목록으로."""
        return {"name": self.name,
                "turns": [dict(turn, relaxed={rule: sorted(uids) for rule, uids in sorted(turn["relaxed"].items())})
                          for turn in self.turns]}

    def _relax(self, rule: str, uid: int) -> None:
        """그 턴 계획 중 한 번이라도 규칙이 풀린 유닛으로 적는다(후보 거르기는 빔의 판마다 불리므로 횟수가 아니라 유닛으로 센다)."""
        self._relaxed.setdefault(rule, set()).add(uid)

    # ---------------------------------------------------------------- 모으기
    def gather_moves(self, state: BattleState, unit: Unit, moves: list[Option], evaluator: Evaluator) -> list[Option]:
        """모으는 턴에 남길 이동만 하는 후보. 공격 후보(G1)는 부르는 쪽이 버린다.
        G2·G3을 모두 지키는 이동 → 없으면 G2만 → 없으면 모든 이동(계획 TP-8·TP-9)."""
        if not moves:
            return moves
        safe = [o for o in moves if evaluator.danger_loss(state, unit, o.move.path[-1]) == 0]      # G2
        if self.rally is not None:
            def steps(option: Option) -> int:
                return self._rally_field.get(option.move.path[-1], FAR)
            if any(steps(o) <= RALLY_STEPS for o in moves):                                        # G3: 닿으면 2걸음 안
                kept = [o for o in safe if steps(o) <= RALLY_STEPS]
            else:                                                                                  # 못 닿으면 가까워지는 이동
                now = self._rally_field.get(unit.cell, FAR)
                kept = [o for o in safe if steps(o) < now]
            if kept:
                return kept
        self._relax("G3", unit.uid)
        if safe:
            return safe
        self._relax("G2", unit.uid)
        return moves

    # ---------------------------------------------------------------- 돌입
    def main_target(self, state: BattleState) -> int | None:
        """주 대상: 턴 시작에 정한 순서에서 이 판(빔 안의 판)에 살아 있는 첫 유닛."""
        for uid in self.order:
            unit = state.units.get(uid)
            if unit is not None and unit.alive:
                return uid
        return None

    def rush_options(self, state: BattleState, unit: Unit, scored_attacks: list[tuple],
                     moves: list[Option]) -> tuple[list[tuple], list[Option]]:
        """돌입 턴에 남길 (공격 후보 [(옵션, 돌린 뒤 판, 값)], 이동만 하는 후보).
        R1 주 대상을 맞히는 공격만 → R2 공격만 → R3 주 대상에 가까워지는 이동만(없으면 푼다)."""
        main = self.main_target(state)
        if scored_attacks:
            if main is not None:
                hitting = [item for item in scored_attacks if hits_unit(state, item[1], main)]
                if hitting:
                    return hitting, []                                          # R1
            return scored_attacks, []                                           # R2
        if main is None or not moves:
            return [], moves
        field = distance_field(state, [state.units[main].cell])
        now = field.get(unit.cell, FAR)
        closer = [o for o in moves if field.get(o.move.path[-1], FAR) < now]    # R3
        if closer:
            return [], closer
        self._relax("R3", unit.uid)
        return [], moves
