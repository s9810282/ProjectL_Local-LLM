"""새로 짠 룰 기반 적 AI(가칭 tac): 유닛 하나씩, 한 턴, 설 수 있는 모든 칸 × 그 칸에서의 모든 공격을 한 단위로 매긴다.

설계 docs/2026-12-06-rule-ai-rebuild-design.md(RB1~RB14), 계획 docs/2026-12-06-rule-ai-rebuild-plan.md(TP-1~TP-16).
게임 AI 복제(sim/game_ai.py)와 턴 계획 AI(sim/planner.py)의 점수·구조를 쓰지 않는다. 엔진(rules.py)에는
"둘 수 있는 수", "그 조준이 맞히는 대상", 피해 식만 묻는다. 판을 미리 돌려 보지 않는다.

  점수(칸, 조준) = 얻는 것 + 공격 의지 + 다음 턴 − λ × 잃는 것 − μ × 함께 맞음 + 전진 + 병종 자리
  모든 항은 정수 ‰(유닛 값 1,000 = 살아 있음 몫 500 + 체력 몫 500), 나눗셈은 내림, 비율 계수는 백분율 정수다.

점수가 읽는 것은 유닛의 기본 수치(체력·공격력·방어·이동력·사거리, 포병의 번짐 비율)와 병종이 정하는 것
(이동력, 상성, 기병의 도약, 포병의 둘레 번짐·바로 옆 못 쏨·벽 넘김)뿐이다. 유닛마다의 공격 모양과 특성은 읽지 않는다.

이름: tac[:reckless|:cautious][:c0][:k0][:p0][:w0][:l<λ%>][:g<γ%>][:m<μ%>][:s<걸음당 ‰>][:t<상대 메인 배수 %>][:a<공격 의지 ‰>]
  c0 = 함께 맞음 끔, k0 = 병종 줄과 자리 항 끔, p0 = 자리 항만 끔,
  w0 = 기다리는 칸 끔(칠 수 있는 칸이 없는 유닛이 상대 유닛 쪽으로 간다. 고침 5 전의 룰, 계획 TP-33).
"""

from __future__ import annotations

from collections import deque
from dataclasses import dataclass, field
import json
from pathlib import Path
import time

from .analysis import distance_field
from .assets import Category, Cell, ChoiceMode
from .policy import Policy
from .rules import (Attack, EndTurn, Hit, Move, RuleError, can_attack, can_move, has_trait, hit_damage, legal_attacks,
                    reachable, resolve_attack)
from .state import ActionUse, BattleState, Unit
from .targeting import Side, splash_offsets, supported_directions

# ---------------------------------------------------------------- 값 (계획 TP-16. 조정 전 초기값)
ALIVE_SHARE = 500                 # 살아 있음 몫(구조 값, 조정하지 않는다)
HEALTH_SHARE = 500                # 체력 몫
NEXT_TURN_CAP = 1000              # 다음 턴 항의 상한(γ를 곱하기 전)
TOGETHER_CAP = 500                # 함께 맞음 항의 상한
PLACE_VALUE = 100                 # 병종 자리 항 하나의 값
# 예측 항: 기록에 맞춘 값(RB-c1, 2026-12-07, 조정용 씨앗 113의 tac 30판. 계획 §7.3·TP-24).
# 처음 값은 표적 보정 180·125·70·70, κ 50, κ0 5, ρ 50이었다(설계 전 조사의 복제 기록에서 온 값).
# 표적 보정은 닿는 상대가 있던 유닛만으로 낸 실제 ÷ 어림이다(모든 유닛으로 내면 포병이 235로 부푼다).
TARGET_BIAS = {Category.CANNON: 175, Category.RIDER: 135, Category.HEAVY: 80, Category.MAIN: 90}   # 표적 보정 %
KILL_CHANCE = 55                  # 닿는 상대의 피해 합이 체력 이상일 때 잡힐 확률 %
KILL_CHANCE_LOW = 10              # 닿기는 하지만 합이 체력에 못 미칠 때 %
TOGETHER_CHANCE = 35              # 함께 덮일 수 있을 때 실제로 그렇게 맞을 확률 %
UNMOVED_WEIGHT = 50               # 아직 움직이지 않은 우리 유닛의 무게 %
# 병종 줄(조정하지 않는다. k0으로 끈다)
CLASS_LOSS = {Category.CANNON: 120, Category.HEAVY: 70}     # λ에 곱하는 %
CLASS_TOGETHER = {Category.RIDER: 150}                      # μ에 곱하는 %
RIDER_CANNON_TARGET = 120                                   # 기병이 상대 포병을 칠 때의 대상 값 %
# 성격 줄(조정하지 않는다): λ에 곱하는 %, s에 곱하는 %
PERSONAS = {"reckless": (50, 150), "cautious": (150, 70)}
# 기준 줄. 이름에 값 토큰이 없으면 이 값을 쓴다. 2026-12-07에 조정용 씨앗 114·115로 정했다(계획 §7.5):
# λ 50 · 공격 의지 100은 아홉 칸에서 골랐고, γ 50 · μ 100 · s 100 · 상대 메인 배수 150은 한 축씩 보아 초기값이 그대로 남았다.
# 우리 본진에 닿는 상대의 배수 130은 조정하지 않은 초기값이다.
BASE_ROW = {"loss": 50, "next_turn": 50, "together": 100, "step": 100, "main_target": 150, "hq_threat": 130,
            "will": 100}
BANDS = (50, 100, 200)            # 결정 기록에 남기는 허용 범위의 폭(‰)
TOP_KEPT = 6                      # 결정 기록에 남기는 위쪽 후보 수
RING = tuple((dx, dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1) if (dx, dy) != (0, 0))
ORDER_TIER = {Category.HEAVY: 2, Category.MAIN: 3, Category.BOSS: 3, Category.RIDER: 4, Category.CANNON: 5}
FAR = 1 << 20                     # 걸음을 셀 수 없는 칸의 걸음(동점 규칙에서 모두 같게 본다)
STALL_STEP = 100                  # 대치 깨기: 칠 수 있었는데 아무도 치지 않은 턴마다 공격 의지에 더하는 값 ‰(계획 TP-29, 조정하지 않음)
STALL_CAP = 500                   # 대치 깨기로 더하는 몫의 상한 ‰
WAIT_DISTANCE = 2                 # 칠 수 있는 칸이 없는 유닛이 기다리는 거리: 상대의 3×3(우리 포병의 한 방) 바깥(계획 TP-32, 조정하지 않음)


@dataclass(frozen=True)
class TacConfig:
    loss: int = 50                # λ: 잃는 것에 곱하는 %
    next_turn: int = 50           # γ: 다음 턴 항의 할인 %
    together: int = 100           # μ: 함께 맞음에 곱하는 %
    step: int = 100               # s: 공격 칸 쪽으로 한 걸음의 값 ‰
    main_target: int = 150        # 상대 메인의 대상 값 배수 %
    hq_threat: int = 130          # 우리 본진에 닿는 상대의 대상 값 배수 %
    will: int = 100               # 공격 의지: 상대를 맞히는 조준이 있는 후보에 더하는 값 ‰(계획 TP-24)
    persona: str | None = None
    class_rows: bool = True       # 병종 줄
    place_terms: bool = True      # 병종 자리 항
    wait_cells: bool = True       # 칠 수 있는 칸이 없는 유닛이 기다리는 칸까지만 간다(계획 TP-32). 끄면 상대 유닛 쪽으로 간다(TP-25, TP-33)


# ---------------------------------------------------------------- 한 단위와 피해 어림 (TP-3, TP-4)
def value_loss(hp: int, max_hp: int, damage: int) -> int:
    """피해가 그 유닛에게서 깎는 유닛 값 ‰. 쓰러지면 살아 있음 몫까지."""
    if damage <= 0 or hp <= 0 or max_hp <= 0:
        return 0
    return HEALTH_SHARE * min(damage, hp) // max_hp + (ALIVE_SHARE if damage >= hp else 0)


def estimate(world: BattleState, attacker: Unit, victim_uid: int, percent: int) -> int:
    """피해 어림: 공격력 × 병종 상성 × 방어 × 지형, 번짐이면 번짐 비율. 특성 보정과 표식 증폭은 넣지 않는다."""
    role = "primary" if percent >= 100 else "additional"
    return hit_damage(world, attacker, Hit("unit", victim_uid, role, percent, attacker.cell), attacker.attack, mark=False)


def _chebyshev(a: Cell, b: Cell) -> int:
    return max(abs(a[0] - b[0]), abs(a[1] - b[1]))


def _manhattan(a: Cell, b: Cell) -> int:
    return abs(a[0] - b[0]) + abs(a[1] - b[1])


# ---------------------------------------------------------------- 병종 수준의 도달 (TP-7)
@dataclass
class Reach:
    """상대 유닛 하나가 다음 자기 턴에 닿는 칸. 공격 모양과 특성은 보지 않는다."""
    unit: Unit
    cells: dict                   # 닿는 칸 → 적용 비율(100 또는 번짐 비율)
    direct: frozenset             # 100%로 닿는 칸. 포병이면 그 칸마다 "한 방"(그 칸 + 둘레 한 칸)이 있다
    cannon: bool
    splash: int


def standing_cells(state: BattleState, unit: Unit) -> list[Cell]:
    """그 유닛이 자기 턴이라고 치고 설 수 있는 칸(제자리 + 걸어서 가는 칸). 이동 규칙은 엔진 그대로다."""
    probe = state.clone()
    probe.turn_side = unit.side
    mover = probe.units[unit.uid]
    mover.use = ActionUse.AVAILABLE
    mover.statuses.pop("moved", None)
    return [unit.cell, *reachable(probe, mover)]


def class_reach(state: BattleState, side: Side) -> list[Reach]:
    """side 편 유닛마다 병종 수준의 도달. 무장 해제 상태인 유닛은 뺀다."""
    board, walls = state.board, state.board.walls
    found = []
    for unit in sorted(state.living(side), key=lambda u: u.uid):
        if not unit.defn.can_attack or unit.statuses.get("disarm", 0) > 0:
            continue
        reach = unit.defn.attack_range
        cannon = unit.defn.category is Category.CANNON
        direct = set()
        for sx, sy in standing_cells(state, unit):
            for dx in range(-reach, reach + 1):
                for dy in range(-reach, reach + 1):
                    distance = max(abs(dx), abs(dy))
                    if distance == 0 or (cannon and distance <= 1):
                        continue
                    cell = (sx + dx, sy + dy)
                    if cell in direct or not board.inside(cell) or walls.occupies(cell):
                        continue
                    if not cannon and walls.blocks((sx, sy), cell):
                        continue
                    direct.add(cell)
        cells = {cell: 100 for cell in direct}
        splash = unit.defn.targeting.splash_percent if cannon else 0
        if cannon and splash > 0:
            for cx, cy in direct:
                for dx, dy in RING:
                    near = (cx + dx, cy + dy)
                    if near not in cells and board.inside(near) and not walls.occupies(near):
                        cells[near] = splash
        found.append(Reach(unit, cells, frozenset(direct), cannon, splash))
    return found


# ---------------------------------------------------------------- 후보
@dataclass
class Option:
    """유닛 하나의 후보: (갈 칸) + (조준). path가 없으면 제자리, attack이 없으면 공격 안 함."""
    uid: int
    cell: Cell
    path: tuple | None
    attack: Attack | None
    total: int = 0
    terms: dict = field(default_factory=dict)      # gain, next, loss, together, advance, place (점수에 더하는 부호 그대로)
    facts: dict = field(default_factory=dict)      # 화면과 기록에 쓰는 사실
    allowed: bool = True                           # 조건 F1·F3을 지났나
    win: bool = False                              # 상대 메인을 잡는 수
    steps: int = FAR                               # 그 칸에서 가장 가까운 공격 칸까지의 걸음(_Context.nearest, 없으면 FAR)
    friendly: bool = False                         # 제 편(우리 유닛·우리 본진)을 맞히는 조준인가

    def order(self) -> tuple:
        """점수 높은 것 → 공격이 있는 것 → 함께 덮이는 제 편이 적은 칸 → 공격 칸까지의 걸음이 적은 칸 → 이동이 없는 것
        → 칸(y, x) → 조준(계획 TP-24의 2, TP-30)."""
        aim = self.attack.aim if self.attack is not None else None
        return (-self.total, self.attack is None, self.facts.get("shared", 0), self.steps, self.path is not None,
                self.cell[1], self.cell[0], str(aim))

    def fact_key(self) -> str:
        return json.dumps(self.facts, ensure_ascii=False, sort_keys=True)

    def summary(self) -> dict:
        aim = self.attack.aim if self.attack is not None else None
        return {"cell": list(self.cell), "move": self.path is not None,
                "aim": list(aim) if isinstance(aim, tuple) else aim, "attack": self.attack is not None,
                "total": self.total, "terms": self.terms, "facts": self.facts}


class _Context:
    """유닛 하나의 결정 동안 쓰는 계산(공용 지도에서 이 유닛 몫을 뽑은 것)."""

    def __init__(self, policy: "TacPolicy", state: BattleState, unit: Unit, reaches: list[Reach]):
        self.policy, self.state, self.unit, self.reaches = policy, state, unit, reaches
        config = policy.config
        category = unit.defn.category
        side = unit.side
        self.opponents = sorted(state.living(side.other), key=lambda u: u.uid)
        self.others = [u for u in sorted(state.living(side), key=lambda u: u.uid) if u.uid != unit.uid]
        self.move = unit.defn.move
        loss_row, step_row = PERSONAS.get(config.persona, (100, 100))
        class_loss = CLASS_LOSS.get(category, 100) if config.class_rows else 100
        class_together = CLASS_TOGETHER.get(category, 100) if config.class_rows else 100
        self.loss_rate = config.loss * class_loss // 100 * loss_row // 100
        self.together_rate = config.together * class_together // 100
        self.step = config.step * step_row // 100
        self.bias = TARGET_BIAS.get(category, 100)
        self.hq_cells = {c for s in state.structures.values() if s.alive and s.side is side for c in s.cells}
        self.hq = next((s for s in state.structures.values() if s.alive and s.side is side), None)

        # 상대마다: 나 말고 그 상대가 칠 수 있는 것들의 값 합(몫의 분모), 포병이면 한 방마다 다른 우리 유닛이 잃는 값
        self.rest: dict[int, int] = {}
        self.blast: dict[int, dict] = {}            # 포병 → 조준 칸 → 다른 우리 유닛이 잃는 값(무게를 곱한 것)
        self.blast_count: dict[int, dict] = {}      # 포병 → 조준 칸 → 덮이는 다른 우리 유닛 수
        self.without: dict[int, int] = {}           # 포병 → 내가 없을 때의 가장 큰 한 방
        for reach in reaches:
            uid = reach.unit.uid
            rest = 0
            blast: dict[Cell, int] = {}
            count: dict[Cell, int] = {}
            for other in self.others:
                percent = reach.cells.get(other.cell, 0)
                if percent <= 0:
                    continue
                rest += value_loss(other.hp, other.max_hp, estimate(state, reach.unit, other.uid, percent))
                if not reach.cannon:
                    continue
                weight = policy.weight_of(state, other)
                if other.cell in reach.direct:
                    value = value_loss(other.hp, other.max_hp, estimate(state, reach.unit, other.uid, 100))
                    blast[other.cell] = blast.get(other.cell, 0) + value * weight // 100
                    count[other.cell] = count.get(other.cell, 0) + 1
                splash = value_loss(other.hp, other.max_hp, estimate(state, reach.unit, other.uid, reach.splash))
                for dx, dy in RING:
                    aim = (other.cell[0] + dx, other.cell[1] + dy)
                    if aim in reach.direct:
                        blast[aim] = blast.get(aim, 0) + splash * weight // 100
                        count[aim] = count.get(aim, 0) + 1
            if self.hq is not None and any(reach.cells.get(c, 0) > 0 for c in self.hq_cells):
                rest += value_loss(self.hq.hp, self.hq.max_hp, reach.unit.attack)
            self.rest[uid] = rest
            if reach.cannon:
                self.blast[uid], self.blast_count[uid] = blast, count
                self.without[uid] = max(blast.values(), default=0)

        # 대상 값: 상대 유닛마다 내가 한 번 쳤을 때 깎는 값 × 대상 값 배수
        self.rate: dict[int, int] = {}
        self.strike: dict[int, int] = {}
        reach_of = {reach.unit.uid: reach for reach in reaches}
        for target in self.opponents:
            rate = 100
            if target.is_main:
                rate = config.main_target
            elif target.uid in reach_of and any(reach_of[target.uid].cells.get(c, 0) > 0 for c in self.hq_cells):
                rate = config.hq_threat
            if config.class_rows and category is Category.RIDER and target.defn.category is Category.CANNON:
                rate = rate * RIDER_CANNON_TARGET // 100
            self.rate[target.uid] = rate
            damage = estimate(state, unit, target.uid, 100)
            self.strike[target.uid] = value_loss(target.hp, target.max_hp, damage) * rate // 100

        # 내가 칠 수 있는 칸과 거기까지의 걸음(게임 규칙에 묻는다, TP-10)
        leap = has_trait(unit, "Leap")
        # 걸음은 상대 유닛이 선 칸과 자리가 정해진 제 편이 선 칸을 못 지난다(계획 TP-27). 아직 움직이지 않은 제 편은 지나간다.
        blocked = {u.cell for u in self.opponents}
        blocked |= {u.cell for u in self.others if policy.weight_of(state, u) == 100}
        self.steps: dict[int, dict] = {}
        for target, cells in self._attack_cells().items():
            self.steps[target] = _walk(state, cells, leap, blocked)
        # 칠 수 있는 칸이 판에 하나도 없는 유닛(앞쪽만 치는데 상대 앞이 벽인 때 등)은 가장 가까운 기다리는 칸까지의
        # 걸음으로 전진을 센다(계획 TP-25, TP-32). 없으면 갈 곳이 없어 길목에 서서 뒤 유닛을 막는다. 상대 옆까지 가면
        # 우리 포병의 조준(3×3)이 모두 이 유닛에 걸려 아무도 치지 못한다.
        self.toward: dict | None = None
        if unit.defn.can_attack and self.opponents and not any(self.steps.values()):
            goals = self._waiting_cells() if config.wait_cells else [u.cell for u in self.opponents]
            self.toward = _walk(state, goals, leap, blocked)
        self.near = None
        if config.place_terms and category in (Category.CANNON, Category.HEAVY) and self.opponents:
            self.near = distance_field(state, [u.cell for u in self.opponents])

    # ---- 내가 칠 수 있는 칸 ----
    def _attack_cells(self) -> dict[int, list]:
        state, unit = self.state, self.unit
        if not unit.defn.can_attack:
            return {}
        probe = state.clone()
        mover = probe.units[unit.uid]
        mover.use = ActionUse.MOVED
        mover.statuses["moved"] = 1
        mover.statuses.pop("disarm", None)         # 다음 턴에 칠 수 있는 칸을 보는 것이다
        method = unit.defn.targeting
        span = unit.defn.attack_range + (1 if method.splash_percent else 0)
        taken = {u.cell for u in state.living() if u.uid != unit.uid}
        structures = {c for s in state.structures.values() if s.alive for c in s.cells}
        found: dict[int, list] = {}
        for target in self.opponents:
            cells = []
            tx, ty = target.cell
            for dx in range(-span, span + 1):
                for dy in range(-span, span + 1):
                    cell = (tx + dx, ty + dy)
                    if (cell in taken or cell in structures or not state.board.inside(cell) or state.blocks_entry(cell)
                            or self.policy.collapses(state, cell)):
                        continue
                    mover.cell = cell
                    if _hits(probe, mover, target):
                        cells.append(cell)
            found[target.uid] = cells
        return found

    def _waiting_cells(self) -> list:
        """기다리는 칸(계획 TP-32): 가장 가까운 상대 유닛과 정확히 두 칸 떨어진, 설 수 있는 칸.

        거리는 가로 · 세로 차이 가운데 큰 쪽이다. 어느 상대의 3×3에도 들지 않는 칸이라 우리 포병이 그 상대를 지정해
        쏘아도 번지지 않는다. 설 수 있는 칸의 기준은 공격 칸(_attack_cells)과 같다."""
        state, unit = self.state, self.unit
        taken = {u.cell for u in state.living() if u.uid != unit.uid}
        structures = {c for s in state.structures.values() if s.alive for c in s.cells}
        span = range(-WAIT_DISTANCE, WAIT_DISTANCE + 1)
        cells, seen = [], set()
        for target in self.opponents:
            tx, ty = target.cell
            for dx in span:
                for dy in span:
                    cell = (tx + dx, ty + dy)
                    if max(abs(dx), abs(dy)) != WAIT_DISTANCE or cell in seen:
                        continue
                    seen.add(cell)
                    if (cell in taken or cell in structures or not state.board.inside(cell) or state.blocks_entry(cell)
                            or self.policy.collapses(state, cell)):
                        continue
                    if min(_chebyshev(cell, u.cell) for u in self.opponents) == WAIT_DISTANCE:
                        cells.append(cell)
        return cells

    def nearest(self, cell: Cell) -> int | None:
        """그 칸에서 가장 가까운 공격 칸까지의 걸음. 공격 칸이 판에 없으면 가장 가까운 기다리는 칸까지의 걸음(TP-25, TP-32)."""
        if self.toward is not None:
            return self.toward.get(cell)
        found = [steps[cell] for steps in self.steps.values() if cell in steps]
        return min(found) if found else None

    # ---- 칸의 항 ----
    def next_turn(self, cell: Cell, taken_out: set) -> tuple[int, bool]:
        """그 칸에서 다음 우리 턴에 칠 수 있는 가장 값진 대상의 값 × γ. taken_out = 이번 공격으로 잡는 대상."""
        best = 0
        for target, steps in self.steps.items():
            if target in taken_out or steps.get(cell, 1 << 30) > self.move:
                continue
            best = max(best, self.strike[target])
        return min(best, NEXT_TURN_CAP) * self.policy.config.next_turn // 100, best > 0

    def loss(self, world: BattleState, cell: Cell) -> tuple[int, dict]:
        """잃는 것 ‰(λ를 곱하기 전)과 사실. world = 나를 그 칸에 놓은 판."""
        me = world.units[self.unit.uid]
        expected = total = reachers = 0
        for reach in self.reaches:
            percent = reach.cells.get(cell, 0)
            if percent <= 0:
                continue
            damage = estimate(world, reach.unit, me.uid, percent)
            if damage <= 0:
                continue
            reachers += 1
            total += damage
            mine = value_loss(me.hp, me.max_hp, damage)
            expected += mine * (1000 * min(damage, me.hp) // me.max_hp) // (mine + self.rest[reach.unit.uid])
        expected = min(1000 * me.hp // me.max_hp, expected * self.bias // 100)
        lethal = reachers > 0 and total >= me.hp
        chance = 0 if not reachers else (KILL_CHANCE if lethal else KILL_CHANCE_LOW)
        value = HEALTH_SHARE * expected // 1000 + ALIVE_SHARE * chance // 100
        return value, {"reach": reachers, "lost": expected, "lethal": lethal}

    def together(self, world: BattleState, cell: Cell) -> tuple[int, int]:
        """함께 맞음 ‰(μ를 곱하기 전)과, 상대 포병의 한 방에 나와 함께 덮이는 다른 우리 유닛 수."""
        me = world.units[self.unit.uid]
        extra = shared = 0
        for reach in self.reaches:
            if not reach.cannon or cell not in reach.cells:
                continue
            uid = reach.unit.uid
            blast, count = self.blast[uid], self.blast_count[uid]
            whole = value_loss(me.hp, me.max_hp, estimate(world, reach.unit, me.uid, 100))
            part = value_loss(me.hp, me.max_hp, estimate(world, reach.unit, me.uid, reach.splash))
            best = 0
            if cell in reach.direct:
                best = blast.get(cell, 0) + whole
                shared = max(shared, count.get(cell, 0))
            for dx, dy in RING:
                aim = (cell[0] + dx, cell[1] + dy)
                if aim in reach.direct:
                    best = max(best, blast.get(aim, 0) + part)
                    shared = max(shared, count.get(aim, 0))
            alone = whole if cell in reach.direct else part
            extra += max(0, best - max(self.without[uid], alone))
        return min(TOGETHER_CAP, extra * TOGETHER_CHANCE // 100), shared

    def advance(self, cell: Cell) -> int:
        """공격 칸 쪽으로 줄어든 걸음 × s. 이번이나 다음 턴에 칠 수 있는 칸이면 더 주지 않는다. 물러나면 음수.

        공격 칸이 판에 없는 유닛은 가장 가까운 기다리는 칸까지 줄어든 걸음을 그대로 센다(TP-25, TP-32). 다음 턴에
        칠 수 있는 거리라는 것이 없으므로 잘라내지 않는다. 상대의 3×3 안에서 밖으로 나오는 것도 줄어든 걸음이다."""
        here, there = self.nearest(self.unit.cell), self.nearest(cell)
        if here is None or there is None:
            return 0
        if self.toward is not None:
            gained = here - there
        else:
            gained = max(0, here - self.move) - max(0, there - self.move)
        limit = self.step * self.move
        return max(-limit, min(limit, self.step * gained))

    def place(self, cell: Cell) -> int:
        """병종 자리 항(TP-11). 거리는 성격 지표 A5와 같은 것이다(상대 칸에서 퍼뜨린 걸음 수)."""
        if self.near is None:
            return 0
        category = self.unit.defn.category
        mine = self.near.get(cell)
        value = 0
        if category is Category.CANNON:
            if min(_chebyshev(cell, u.cell) for u in self.opponents) >= 3:
                value += PLACE_VALUE
            front = [self.near[u.cell] for u in self.others
                     if u.defn.category in (Category.HEAVY, Category.MAIN) and u.cell in self.near]
            if front and mine is not None and mine > min(front):
                value += PLACE_VALUE
        elif category is Category.HEAVY:
            cannons = [self.near[u.cell] for u in self.others
                       if u.defn.category is Category.CANNON and u.cell in self.near]
            if cannons and mine is not None and mine <= min(cannons):
                value += PLACE_VALUE
        return value


def _walk(state: BattleState, sources: list, leap: bool, blocked: set | frozenset = frozenset()) -> dict:
    """sources에서 퍼뜨린 걸음 수. 기병(도약)은 구조물만 막는다(유닛·벽·낭떠러지를 넘는다).
    그 밖은 벽·낭떠러지·구조물과 blocked(상대 유닛이 선 칸, 자리가 정해진 제 편이 선 칸, 계획 TP-27)가 막는다."""
    board = state.board
    structures = {c for s in state.structures.values() if s.alive for c in s.cells}
    dist = {cell: 0 for cell in sources if board.inside(cell)}
    queue = deque(dist)
    while queue:
        cell = queue.popleft()
        for dx, dy in ((0, 1), (1, 0), (0, -1), (-1, 0)):
            nxt = (cell[0] + dx, cell[1] + dy)
            if nxt in dist or not board.inside(nxt) or nxt in structures:
                continue
            if not leap and (state.blocks_entry(nxt) or nxt in blocked):
                continue
            dist[nxt] = dist[cell] + 1
            queue.append(nxt)
    return dist


def _hits(probe: BattleState, mover: Unit, target: Unit) -> bool:
    """mover가 지금 칸에서 그 대상을 맞히는 조준이 있나(게임 규칙에 묻는다)."""
    method = mover.defn.targeting
    if method.choice is ChoiceMode.SINGLE:
        if _chebyshev(mover.cell, target.cell) > mover.defn.attack_range + (1 if method.splash_percent else 0) + 2:
            return False
        aims = [target.cell] + [(target.cell[0] + dx, target.cell[1] + dy) for dx, dy in splash_offsets(method.splash)]
    elif method.choice is ChoiceMode.DIRECTION:
        aims = list(supported_directions(method.shape))
    else:
        aims = [None]
    for aim in aims:
        try:
            plan = resolve_attack(probe, mover, aim)
        except RuleError:
            continue
        if any(hit.kind == "unit" and hit.target == target.uid for hit in plan.hits):
            return True
    return False


# ---------------------------------------------------------------- 정책
class TacPolicy(Policy):
    def __init__(self, config: TacConfig | None = None, side: Side = Side.ENEMY, label: str = "tac"):
        config = config if config is not None else TacConfig(**BASE_ROW)
        if config.persona is not None and config.persona not in PERSONAS:
            raise ValueError(f"모르는 성격: {config.persona}")
        self.config = config
        self.side = side
        self.label = label
        self.name = f"{'enemy' if side is Side.ENEMY else 'player'}-{label}"
        self.last_decision: dict = {}
        self._out: Path | None = None
        self._stage = self._player = ""
        self.begin_battle(0)

    # ---- 판과 실행 폴더 ----
    def begin_battle(self, seed: int) -> None:
        self._seed = seed
        self._turn = None
        self._done: set[int] = set()
        self._pending: dict[int, Attack] = {}
        self._holds: dict[int, str] = {}
        self._moves = 0                         # 이번 턴에 우리가 둔 수의 수
        self._waiting: dict[int, int] = {}      # 가만히 있기로 한 유닛 → 그때까지 둔 수의 수(계획 TP-28)
        self._asked: set[int] = set()           # 이번 턴에 한 번 더 물은 유닛
        self._could = self._struck = False      # 이번 턴: 칠 수 있는 후보가 있었나, 누가 쳤나(계획 TP-29)
        self._stall = 0                         # 칠 수 있었는데 아무도 치지 않은 우리 턴이 이어진 수
        self.stats = {"decisions": 0, "holds": 0, "wins": 0, "continued": 0, "seconds": 0.0}

    def attach_run(self, out: Path, stage: str, player: str) -> None:
        """실행 폴더와 판 이름을 받는다(sim/run.py가 고르는 이 정책에 쓰는 훅과 같은 이름). 결정 기록을 그 폴더에 남긴다."""
        self._out, self._stage, self._player = Path(out), stage, player

    def battle_summary(self) -> dict:
        return {"policy": self.label, **{k: (round(v, 3) if isinstance(v, float) else v) for k, v in self.stats.items()}}

    def holds(self) -> dict[int, str]:
        return dict(self._holds)

    # ---- 하위 정책이 바꾸는 자리 (TP-14) ----
    def choose(self, state: BattleState, unit: Unit, options: list[Option], rule: Option) -> Option:
        """고르는 자리. options = 조건을 지난 후보(이기는 수가 있으면 그것들만), rule = 룰의 선택(최고점).
        기준 정책은 룰의 선택을 그대로 둔다. LLM 층은 이 메서드만 바꾼다."""
        return rule

    # ---- 판의 사실 ----
    @staticmethod
    def collapses(state: BattleState, cell: Cell) -> bool:
        """다음 진입에 무너지는 약한 지반(F2)."""
        return cell in state.weak_entries and state.weak_entries[cell] + 1 >= state.board.weak_threshold[cell]

    def weight_of(self, state: BattleState, other: Unit) -> int:
        """함께 맞음에서 우리 다른 유닛의 무게: 아직 움직일 수 있으면 절반, 자리가 정해졌으면 그대로."""
        settled = (other.uid in self._done or other.use is not ActionUse.AVAILABLE or not other.defn.can_move
                   or other.defn.move <= 0 or "bind" in other.statuses)
        return 100 if settled else UNMOVED_WEIGHT

    # ---- 한 번 부를 때 행동 하나 (TP-5) ----
    def act(self, state: BattleState):
        if state.turn_side is not self.side:
            raise ValueError(f"{self.name}: 지금은 {state.turn_side.value} 턴입니다")
        if self._turn != state.round:
            if self._turn is not None:                          # 지난 우리 턴이 대치였나(계획 TP-29)
                self._stall = self._stall + 1 if self._could and not self._struck else 0
            self._turn, self._done, self._pending, self._holds = state.round, set(), {}, {}
            self._moves, self._waiting, self._asked = 0, {}, set()
            self._could = self._struck = False
        started = time.perf_counter()
        try:
            action = self._act(state)
            if not isinstance(action, EndTurn):
                self._moves += 1
                self._struck = self._struck or isinstance(action, Attack)
            return action
        finally:
            self.stats["seconds"] += time.perf_counter() - started

    def will(self) -> int:
        """이번 턴의 공격 의지 ‰: 기준 줄의 a + 대치 깨기(계획 TP-29)."""
        return self.config.will + min(STALL_CAP, STALL_STEP * self._stall)

    def _act(self, state: BattleState):
        reaches = class_reach(state, self.side.other)
        for uid in sorted(self._pending):                       # 1. 이동 뒤에 남겨 둔 공격
            keep = self._pending.pop(uid)
            unit = state.units.get(uid)
            if unit is None or not unit.alive or unit.use is not ActionUse.MOVED or not can_attack(state, unit):
                self._done.add(uid)
                continue
            chosen = self._decide(state, unit, reaches, keep)
            self._done.add(uid)
            if chosen.attack is not None:
                return chosen.attack
        for unit in self._ordered(state):                       # 2. 순서대로 다음 유닛
            chosen = self._decide(state, unit, reaches, None)
            if chosen.path is not None:
                if chosen.attack is not None:
                    self._pending[unit.uid] = chosen.attack
                else:
                    self._done.add(unit.uid)
                return Move(unit.uid, chosen.path)
            self._done.add(unit.uid)
            if chosen.attack is not None:
                return chosen.attack
            self._holds[unit.uid] = "hold_best"
            self._waiting[unit.uid] = self._moves
        # 3. 가만히 있기로 한 유닛을 한 번 더 묻는다: 그 결정 뒤에 우리 유닛이 수를 두었을 때만, 유닛마다 한 번(계획 TP-28)
        again = [uid for uid, seen in self._waiting.items() if seen < self._moves and uid not in self._asked]
        if again:
            for uid in again:
                self._asked.add(uid)
                self._done.discard(uid)
                self._holds.pop(uid, None)
            return self._act(state)
        return EndTurn()

    def _ordered(self, state: BattleState) -> list[Unit]:
        """유닛 순서(TP-13): 쏠 수 있는 포병 → 중장 → 메인 직군 → 기병 → 나머지 포병. 같은 차례는 상대에 가까운 유닛, 번호 순."""
        opponents = [u.cell for u in state.living(self.side.other)]

        def key(unit: Unit) -> tuple:
            tier = ORDER_TIER.get(unit.defn.category, 3)
            if (unit.defn.category is Category.CANNON and unit.use is ActionUse.AVAILABLE
                    and self._can_strike_now(state, unit)):
                tier = 1
            gap = min((_manhattan(unit.cell, cell) for cell in opponents), default=0)
            return (tier, gap, unit.uid)

        units = [u for u in state.living(self.side) if u.uid not in self._done
                 and (u.use is ActionUse.AVAILABLE or (u.use is ActionUse.MOVED and can_attack(state, u)))]
        return sorted(units, key=key)

    def _can_strike_now(self, state: BattleState, unit: Unit) -> bool:
        if not can_attack(state, unit):
            return False
        for _, plan in legal_attacks(state, unit):
            sides = [(state.units[h.target] if h.kind == "unit" else state.structures[h.target]).side for h in plan.hits]
            if sides and all(side is not unit.side for side in sides):
                return True
        return False

    # ---- 유닛 하나의 결정 ----
    def _decide(self, state: BattleState, unit: Unit, reaches: list[Reach], keep: Attack | None) -> Option:
        context = _Context(self, state, unit, reaches)
        options = self.options(context)
        wins = [o for o in options if o.win]
        clean = [o for o in wins if not o.friendly]          # 이기는 수가 여럿이면 제 편을 맞히지 않는 것을 먼저(계획 TP-26)
        self._could = self._could or any(o.attack is not None and o.allowed for o in options)
        pool = clean or wins or [o for o in options if o.allowed]
        rule = min(pool, key=Option.order)
        how = "rule"
        kept = next((o for o in pool if keep is not None and o.attack == keep), None)
        if kept is not None:
            chosen, how = kept, "continued"
            self.stats["continued"] += 1
        else:
            chosen = self.choose(state, unit, pool, rule)
            if chosen is not rule:
                how = "picked"
        self.stats["decisions"] += 1
        self.stats["wins"] += bool(wins)
        self.stats["holds"] += chosen.path is None and chosen.attack is None
        self._record(state, unit, pool, rule, chosen, how, bool(wins))
        return chosen

    def options(self, context: _Context) -> list[Option]:
        """후보 전부(TP-6)에 점수를 매긴다. 제자리·공격 안 함이 늘 들어 있다."""
        state, unit = context.state, context.unit
        cells: list[tuple] = [(unit.cell, None)]
        if unit.use is ActionUse.AVAILABLE and can_move(state, unit):
            cells += [(cell, path) for cell, path in sorted(reachable(state, unit).items())
                      if not self.collapses(state, cell)]
        cannon = unit.defn.category is Category.CANNON
        found = []
        for cell, path in cells:
            world = state if path is None else _relocated(state, unit, cell)
            me = world.units[unit.uid]
            loss, loss_facts = context.loss(world, cell)
            together, shared = context.together(world, cell)
            advance, place = context.advance(cell), context.place(cell)
            steps = context.nearest(cell)
            steps = FAR if steps is None else steps
            # F3: 포병은 상대 바로 옆 칸으로 들어가지 않는다(제자리는 걸리지 않는다)
            barred = (cannon and path is not None
                      and any(_chebyshev(cell, u.cell) <= 1 for u in context.opponents))
            shots = [(None, None)]
            if can_attack(world, me):
                shots += legal_attacks(world, me)
            for attack, plan in shots:
                gain, hits, allowed, win, taken_out, friendly = 0, [], not barred, False, set(), False
                if plan is not None:
                    for hit in plan.hits:
                        target = world.units[hit.target] if hit.kind == "unit" else world.structures[hit.target]
                        if target.side is unit.side:            # F1: 제 편을 맞히는 조준
                            allowed, friendly = False, True
                            continue
                        damage = hit_damage(world, me, hit, me.attack, mark=False)
                        rate = context.rate.get(hit.target, 100) if hit.kind == "unit" else 100
                        gain += value_loss(target.hp, target.max_hp, damage) * rate // 100
                        falls = damage >= target.hp
                        hits.append([hit.target, damage, falls])
                        if hit.kind == "unit" and falls:
                            taken_out.add(hit.target)
                            win = win or target.is_main
                    if not hits:
                        continue                                 # 상대를 맞히지 못하는 조준은 후보가 아니다
                upcoming, strike_next = context.next_turn(cell, taken_out)
                will = context.policy.will() if hits else 0               # 공격 의지: 상대를 맞히는 조준이 있을 때
                terms = {"gain": gain, "will": will, "next": upcoming, "loss": -(loss * context.loss_rate // 100),
                         "together": -(together * context.together_rate // 100), "advance": advance, "place": place}
                facts = {"hits": sorted(hits), **loss_facts, "shared": shared, "strikeNext": strike_next}
                found.append(Option(unit.uid, cell, path, attack, sum(terms.values()), terms, facts, allowed, win,
                                    steps, friendly))
        return found

    # ---- 결정 기록 (TP-15) ----
    def _record(self, state: BattleState, unit: Unit, pool: list[Option], rule: Option, chosen: Option, how: str,
                win: bool) -> None:
        ranked = sorted(pool, key=Option.order)
        top = ranked[0].total
        distinct = {str(band): len({o.fact_key() for o in ranked if o.total >= top - band}) for band in BANDS}
        self.last_decision = {
            "stage": self._stage, "seed": self._seed, "player": self._player, "enemy": self.name,
            "round": state.round, "uid": unit.uid, "unit": unit.name, "category": unit.defn.category.name.lower(),
            "moved": unit.use is ActionUse.MOVED, "options": len(pool), "win": win, "how": how,
            "chosen": chosen.summary(), "rule": rule.summary(), "distinct": distinct,
            "top": [o.summary() for o in ranked[:TOP_KEPT]],
        }
        if self._out is not None:
            with (self._out / "tac_decisions.jsonl").open("a", encoding="utf-8", newline="\n") as handle:
                handle.write(json.dumps(self.last_decision, ensure_ascii=False) + "\n")


def _relocated(state: BattleState, unit: Unit, cell: Cell) -> BattleState:
    """유닛의 자리만 그 칸으로 옮긴 판(진입 효과 없음). 그 칸에서의 조준과 피해 어림을 물을 때 쓴다."""
    world = state.clone()
    mover = world.units[unit.uid]
    mover.cell, mover.use = cell, ActionUse.MOVED
    mover.statuses["moved"] = 1
    return world


# ---------------------------------------------------------------- 이름 (TP-1)
_VALUE_TOKENS = {"l": "loss", "g": "next_turn", "m": "together", "s": "step", "t": "main_target", "a": "will"}


def tac_from_name(name: str, side: Side = Side.ENEMY) -> TacPolicy:
    """tac[:reckless|:cautious][:c0][:k0][:p0][:w0][:l<λ%>][:g<γ%>][:m<μ%>][:s<걸음당 ‰>][:t<상대 메인 배수 %>][:a<공격 의지 ‰>].
    tac:band<Δ>:… 는 이 룰 위의 고르는 층이다(sim/tac_llm.py, 설계 docs/2026-12-08-tac-llm-layer-design.md).
    tac:cmd:… 는 턴마다 작전을 고르는 느린 층이다(sim/tac_cmd.py, 설계 docs/2026-12-09-tac-llm-commander-design.md).
    tac:plan:… 는 세 턴짜리 계획을 적는 층이다(sim/tac_plan.py, 설계 docs/2026-12-11-commander-multi-turn-plan-design.md).
    tac:play:<파일> 은 작전 각본을 두는 층이다(sim/tac_play.py, 설계 docs/2026-12-15-llm-playbook-generation-design.md)."""
    head, *tokens = name.split(":")
    if head == "tac" and tokens and tokens[0] == "play":
        from .tac_play import player_from_name
        return player_from_name(name, side)
    if head == "tac" and tokens and tokens[0] == "cmd":
        from .tac_cmd import commander_from_name
        return commander_from_name(name, side)
    if head == "tac" and tokens and tokens[0] == "plan":
        from .tac_plan import planner_from_name
        return planner_from_name(name, side)
    if head == "tac" and tokens and tokens[0].startswith("band"):
        # 룰만 쓰는 실행이 고르는 층의 코드를 읽지 않도록 여기서 가져온다
        from .tac_llm import picker_from_name
        return picker_from_name(name, side)
    values: dict = {}
    persona = None
    class_rows = place_terms = wait_cells = True
    problem = head != "tac" or len(set(tokens)) != len(tokens)
    for token in tokens:
        if token in PERSONAS and persona is None:
            persona = token
        elif token == "c0" and "together" not in values:
            values["together"] = 0
        elif token == "k0":
            class_rows = place_terms = False
        elif token == "p0":
            place_terms = False
        elif token == "w0":
            wait_cells = False
        elif token[:1] in _VALUE_TOKENS and token[1:].isdigit() and _VALUE_TOKENS[token[0]] not in values:
            values[_VALUE_TOKENS[token[0]]] = int(token[1:])
        else:
            problem = True
    if problem:
        raise ValueError(f"모르는 tac 이름: {name} "
                         "(tac[:reckless|:cautious][:c0][:k0][:p0][:w0][:l<값>][:g<값>][:m<값>][:s<값>][:t<값>][:a<값>])")
    row = {**BASE_ROW, **values}
    return TacPolicy(TacConfig(persona=persona, class_rows=class_rows, place_terms=place_terms, wait_cells=wait_cells, **row),
                     side, name)
