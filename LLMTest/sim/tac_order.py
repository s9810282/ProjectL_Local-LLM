"""기동 명령으로 쓰는 여러 턴 계획(MT-e부터): 명령문 · 화면 · 답의 형식. 명령을 유닛의 수로 옮기는 정책은 아직 없다.

명령문 docs/2026-12-11-commander-order-vocabulary.md, 순서 docs/2026-12-11-commander-multi-turn-plan-design.md §13.

명령(편 전체에 하나. 누구를 칠지는 룰이 정한다)
  assault      돌입: 모두 나아가 친다
  regroup N    집결: 앞줄은 버티고 나머지가 모인다. 우리 유닛 N명이 같은 턴에 칠 수 있게 될 때까지
  withdraw N   후퇴: 상대가 닿지 않는 곳까지 본진 쪽으로 물러난다. N명이 같은 턴에 칠 수 있게 될 때까지
  lure         유인: 가장 튼튼한 하나만 닿는 자리에 서고 나머지는 닿지 않는 자리에서 기다린다. 상대가 사거리에 들어올 때까지
  guard        본진 지키기: 본진 둘레에서 다가온 상대를 친다. 본진에 닿는 상대가 없을 때까지
계획은 명령 하나에서 셋. 앞 명령의 끝나는 때가 되면 다음 명령으로 넘어간다.

화면에는 사실만 싣는다. 노릴 상대의 줄, 좌표, 점수, 명령마다의 어림 결과는 싣지 않는다(명령문 문서 §5).
"""

from __future__ import annotations

import json

from .analysis import distance_field
from .rules import reachable
from .state import ActionUse, BattleState
from .tac_ai import TacPolicy, class_reach, estimate
from .tac_cmd import situation

PROMPT_FILE = "battle.order.v1.txt"
ASSAULT, REGROUP, WITHDRAW, LURE, GUARD = "assault", "regroup", "withdraw", "lure", "guard"
WORDS = (ASSAULT, REGROUP, WITHDRAW, LURE, GUARD)
COUNTED = (REGROUP, WITHDRAW)          # 뒤에 N을 붙이는 명령
COUNTS = (2, 3, 4)
LENGTH = 3                             # 계획에 적을 수 있는 명령 수의 상한


def word(order: str) -> str:
    """"regroup 3" → "regroup"."""
    return order.split(" ")[0]


def facts(policy: TacPolicy, state: BattleState) -> dict:
    """명령을 고를 까닭이 되는 사실. policy는 명령이 없는 기준 룰이어야 한다."""
    side = policy.side
    own = sorted(state.living(side), key=lambda u: u.uid)
    ready = [u for u in own if u.use is ActionUse.AVAILABLE or u.use is ActionUse.MOVED]
    reaches = class_reach(state, side.other)
    danger = set().union(*(set(reach.cells) for reach in reaches)) if reaches else set()
    depth = distance_field(state, [u.cell for u in state.living(side.other)])
    steps = [depth[u.cell] for u in ready if u.cell in depth]
    inside = [u for u in ready if u.cell in danger]
    leave = sum(any(cell not in danger for cell in reachable(state, u)) for u in inside)

    def left(unit) -> int:
        """상대 모두가 한 번씩 쳤을 때 남는 체력(어림)."""
        return max(0, unit.hp - sum(estimate(state, reach.unit, unit.uid, 100) for reach in reaches))

    sturdy = min(ready, key=lambda u: (-left(u), -u.hp, u.uid)) if ready else None
    base = [s for s in state.structures.values() if s.alive and s.side is side]
    threat = sum(any(reach.cells.get(cell, 0) > 0 for s in base for cell in s.cells) for reach in reaches)
    return {"unitsThatCanAct": len(ready), "justArrived": len(own) - len(ready),
            "frontToRear": max(steps) - min(steps) if len(steps) >= 2 else 0,
            "inPlayersReach": len(inside), "canStepOutOfReach": leave,
            "sturdiest": None if sturdy is None else {"kind": sturdy.defn.category.name.lower(), "hp": sturdy.hp, "maxHp": sturdy.max_hp,
                                                      "hpIfAllPlayersHitIt": left(sturdy)},
            "playersThatCanReachHeadquarters": threat if base else None}


def orders_for(formation: dict) -> list[str]:
    """이 판에서 적을 수 있는 명령. N은 행동할 수 있는 유닛 수까지, 유인은 유닛이 둘 이상일 때, 본진 지키기는 본진이 있을 때."""
    units = formation["unitsThatCanAct"]
    found = [ASSAULT]
    for name in COUNTED:
        found += [f"{name} {count}" for count in COUNTS if count <= units]
    if units >= 2:
        found.append(LURE)
    if formation["playersThatCanReachHeadquarters"] is not None:
        found.append(GUARD)
    return found


def build(policy: TacPolicy, state: BattleState, lost_own: int = 0, lost_player: int = 0) -> tuple[dict, dict]:
    """(상황, 대형의 사실)."""
    return situation(policy, state, lost_own, lost_player), facts(policy, state)


def render(view: dict, formation: dict, memory: dict | None, order: str = "fwd") -> tuple[str, list[str]]:
    """(화면 글자, 적을 수 있는 명령). 뒤집은 순서는 명령을 적는 순서만 뒤집는다."""
    orders = orders_for(formation)
    if order == "rev":
        orders = orders[::-1]
    text = json.dumps({"situation": view, "formation": formation, "memory": memory, "orders": orders},
                      ensure_ascii=False, separators=(",", ":"))
    return text, orders


def plan_schema(orders: list[str]) -> dict:
    return {"type": "object",
            "properties": {"aim": {"type": "string", "maxLength": 160},
                           "plan": {"type": "array", "items": {"type": "string", "enum": list(orders)},
                                    "minItems": 1, "maxItems": LENGTH}},
            "required": ["aim", "plan"]}


def read_plan(raw: str, orders: list[str]) -> tuple[list[str] | None, str, str]:
    """(계획, 한 문장, 오류 종류). 이어진 같은 명령은 하나로 줄인다. 오류 종류 ""는 통과다."""
    try:
        data = json.loads(raw)
    except (json.JSONDecodeError, TypeError):
        return None, "", "parse"
    plan = data.get("plan") if isinstance(data, dict) else None
    if not isinstance(plan, list) or not 1 <= len(plan) <= LENGTH or any(step not in orders for step in plan):
        return None, "", "plan" if isinstance(data, dict) else "parse"
    short = [step for place, step in enumerate(plan) if place == 0 or word(step) != word(plan[place - 1])]
    aim = data.get("aim")
    return short, aim if isinstance(aim, str) else "", ""


def agreed(first: list[str], second: list[str]) -> list[str]:
    """두 순서의 답이 함께 말한 앞부분. 명령의 낱말로 견주고, N이 다르면 작은 쪽을 쓴다(먼저 끝나는 쪽)."""
    found = []
    for a, b in zip(first, second):
        if word(a) != word(b):
            break
        found.append(min(a, b))
    return found
