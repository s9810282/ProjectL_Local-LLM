"""적 AI 플레이 성격 지표. 설계 docs/2026-11-18-enemy-playstyle-consistency-design.md §3·§4.

저장된 전투 기록(run.py --log)을 처음부터 다시 돌려(main_focus.replay와 같은 방법) 적 턴마다 사실을 세고,
판(전투)마다 지표의 분자·분모를 낸다. 판단이 아니라 사실 계산이다. 엔진·정책 코드는 바꾸지 않는다.

- A 역할 정적형: 카테고리별 역할 지표 A1~A9, 한 값 A*(2026-12-02부터 RIDER 몫은 별동대 A9 — 성격 세팅 계획 TP-9)
- B 집단 돌입형: B1 뭉침, B2 홀로 앞섬, B3 첫 교전 동시성, B4 따로 들어감, B5 돌입 뒤 후퇴
- C 안정 운영형: C1 잃은 적, C2 노출(처치 위협 칸), C3 다친 유닛 빼기, C4 무리한 교환
- 자연스러움(성격 공통): D1 칠 수 있는데 안 침(모든 카테고리), D2 제자리(그 턴에 이동도 공격도 안 한 유닛),
  D3 칠 수 없을 때 접근(다치지 않은 유닛이 그 턴에 칠 수 없었을 때 플레이어 쪽으로 다가간 비율)
- 유닛마다 세는 지표는 **그 턴에 행동할 수 있었던 유닛만** 센다. 방금 들어온 증원(use = DEFERRED)은 규칙상 그 턴에
  움직일 수 없어 AI의 선택이 아니다(2026-11-19 정정: 처음에는 섞여 있어 제자리의 78%가 증원이었다).
- 2026-11-19 코드 검토 반영(손잡이 설계 §11.4·§12): 적 턴 도중에 전투가 끝나면 차례가 오기 전이던 유닛은 세지 않는다(H1) ·
  접근·후퇴는 시작 칸·끝 칸을 모두 **턴 시작의 플레이어 칸**까지로 잰다(M1) · 넉백은 밀 수 있는 대상이 있을 때만(M2) ·
  처치 위협은 적이 **턴을 넘긴 뒤** 판에서(M4) · "칠 수 있었다"는 제 편을 맞히지 않는 조준이 있을 때만(M5) ·
  판 열쇠는 사건 기록까지(L1) · 보호막은 켜져 있을 때만(L2) · 이웃·대포 목록에는 방금 온 증원도 넣는다(L3, 무리 중심은 아님).
- 의도 평가 지표(2026-12-02, docs/2026-12-02-enemy-intent-evaluation-design.md EV5, 계획 EV-a): 옛 판정 출력이 바뀌지 않게
  METRICS와 따로 INTENT_METRICS에 둔다(세는 것은 ALL_METRICS).
  D4 처치 놓침 · D5 자멸 · D6 공격 없는 왕복 · A11/A12 HEAVY/CANNON 맞은 몫 · B6 첫 진입 동시성 · B7 돌입 파도 · B8 화력 집중 ·
  C5 교환비. A11·A12·C5는 판 전체 사건 기록을 턴 표지로 갈라 센다(계획 TP-3).
- 국면이 있는 성격의 자연스러움(2026-12-03, docs/2026-12-03-enemy-intent-layer-prototype-design.md IL8, 계획 TP-13):
  PHASE_METRICS의 D1r·D3r은 판 기록의 국면 시간표(planner.enemy.intent)에서 돌입으로 적힌 적 턴만 D1·D3과 같은 식으로 센다.
  시간표가 없는 기록은 분모가 0이다. 옛 지표의 값은 바뀌지 않는다.

사용:
  python -m sim.playstyle <결과 폴더> [...] [--jobs 15] [--out <폴더>]
결과: LLMTest/results/playstyle/<UTC>/ (battles.csv, mismatch.json, run.json)
판 짝 비교는 sim/playstyle_compare.py.
"""

from __future__ import annotations

import argparse
from collections import Counter
import csv
import hashlib
from dataclasses import dataclass, replace
from datetime import datetime, timezone
import json
from multiprocessing import Pool
from pathlib import Path
import statistics
import sys
import time

if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    __package__ = "sim"

from .analysis import attack_destinations, cluster_center, distance_field, is_lone  # noqa: E402
from .assets import Category  # noqa: E402
from .evaluate import Evaluator  # noqa: E402
from .main_focus import EnemyTurn, _short, action_from_json, battle_files, initial_state, same_log  # noqa: E402
from .rules import (Attack, EndTurn, Move, RuleError, _solo_shield_active, apply, can_attack, knockback_immune,  # noqa: E402
                    legal_attacks, reachable)
from .state import ActionUse, BattleState, Unit  # noqa: E402
from .targeting import Side  # noqa: E402

RESULTS = Path(__file__).resolve().parents[1] / "results" / "playstyle"
HURT_RATIO = 0.5        # C3·D3: 턴 시작 HP가 최대의 이 비율 이하면 "다침"
FEW_ATTACKS = 3         # 보고만: 적이 판 전체에서 공격한 유닛 턴이 이 수 이하인 채 진 판 = "거의 안 싸우고 진 판"
STREAK_TURNS = 3        # 보고만: 한 유닛이 이 턴 수 이상 이어서 칠 수 있는데 안 친 판 = "공격을 계속 피한 판"
ATTACK_TYPES = ("attack", "self_destruct")

# 지표 이름 → (성격 쪽 방향, 설명). 방향 +1 = 클수록 성격대로, −1 = 작을수록.
METRICS = {
    "A1": (+1, "MAIN 닿는 턴에 공격"), "A2": (+1, "MAIN 안 닿는 턴에 접근"),
    "A3": (+1, "RIDER 공격 중 넉백"), "A4": (+1, "RIDER 넉백이 위험으로 밂"),
    "A5": (+1, "HEAVY 대포보다 앞"), "A6": (-1, "HEAVY 교전 뒤 후퇴"),
    "A7": (+1, "CANNON 거리 2 이상 사격"), "A8": (-1, "CANNON 맞붙음"),
    # 별동대(2026-12-02 사용자: 기병은 홀로 떨어진 HEAVY 아닌 적과 1대1): RIDER 공격 중, 맞은 플레이어 유닛 가운데 하나라도
    # 공격 직전 판에서 홀로(analysis.LONE_RADIUS) 섰고 HEAVY가 아니었던 비율(성격 세팅 계획 TP-9). 1대1 지표(A10)는 두지 않는다.
    "A9": (+1, "RIDER 별동대(홀로 선 비HEAVY 대상)"),
    "Astar": (+1, "역할 한 값"),
    "B1": (-1, "뭉침(중심까지 평균 걸음)"), "B2": (-1, "홀로 앞섬"),
    "B3": (+1, "첫 교전 동시성"), "B4": (-1, "교전 턴 따로 들어감"), "B5": (-1, "교전 뒤 후퇴"),
    "C1": (-1, "잃은 적 비율"), "C1t": (-1, "적 턴당 잃은 적"), "C2": (-1, "처치 위협 칸 노출"),
    "C3": (+1, "다친 유닛 빼기"), "C4": (-1, "무리한 교환"),
    # 노출을 그 턴에 공격한 유닛·안 한 유닛으로 나눈 것(2026-11-18 사용자: 공격해서 노출되는 것은 어쩔 수 없다)
    "C2n": (-1, "공격 안 한 유닛의 노출"), "C2a": (-1, "공격한 유닛의 노출"),
    # 공격 안 한 유닛 가운데 잡히지 않는 칸으로 갈 수 있었던 유닛만 본 노출(2026-11-19, 손잡이 설계 §12.6):
    # 피할 칸이 없던 노출은 스테이지 생김새이지 AI의 선택이 아니다. 보고만 한다(판정에 쓸지는 정하지 않았다).
    "C2v": (-1, "피할 수 있었는데 노출"),
    # 자연스러움(2026-11-18 사용자: 제자리에 서 있어도, 칠 수 있는데 계속 안 쳐도 이상하다). 성격과 상관없이 본다.
    "D1": (-1, "칠 수 있는데 안 침"), "D2": (-1, "제자리(이동도 공격도 안 함)"),
    # 싸움을 피하지 않는다(2026-11-19 사용자 "권장대로", 손잡이 설계 Q-RV1): 다치지 않았고 그 턴에 칠 수 없던 유닛이
    # 플레이어 쪽으로 다가간 비율. 멀리서 서성이는 적을 거른다.
    "D3": (+1, "칠 수 없을 때 접근(안 다친 유닛)"),
}
# 의도 평가 설계 EV5의 새 지표(2026-12-02). 옛 명령(playstyle_compare compare·profile·stages)은 METRICS만 돌아
# 옛 결과를 그대로 다시 만든다. 판 기록(battles.csv)에는 둘 다 싣는다.
INTENT_METRICS = {
    # 턴 시작에 행동할 수 있는 적이 함께 쳐서 잡을 수 있던 플레이어 유닛이 있었는데, 그 턴에 플레이어 유닛을 하나도 못 잡은 턴
    "D4": (-1, "처치 놓침"),
    # 적 공격이 같은 편 유닛에 피해를 줬거나 적 유닛이 적 턴 안에 떨어진 턴(자폭은 사망 특성이라 세지 않는다)
    "D5": (-1, "자멸(제 편 피해·추락)"),
    # 이어진 두 자기 이동(두 턴 모두 공격 안 함, 사이에 밀려나지 않음, 처음 이동 2걸음 이상) 뒤 처음 칸에서 1걸음 안으로 돌아옴
    "D6": (-1, "공격 없는 왕복"),
    # 플레이어 공격이 그 카테고리를 맞힌 수 ÷ 몫대로라면 맞았을 수(적 턴 시작마다 살아 있던 유닛 몫). 1 = 몫대로
    "A11": (+1, "HEAVY 맞은 몫(몫대로 = 1)"), "A12": (-1, "CANNON 맞은 몫(몫대로 = 1)"),
    # 처음 적 유닛이 플레이어 위협 칸에서 턴을 끝낸 턴에, 위협 칸에 선 행동 가능 적 유닛 몫(공격하지 않아도 센다)
    "B6": (+1, "첫 진입 동시성"),
    # 첫 교전 턴과 다음 적 턴에 한 번이라도 공격한 유닛 ÷ 첫 교전 턴에 칠 수 있게 살아 있던 유닛(B3와 같은 분모)
    "B7": (+1, "돌입 파도(첫 교전 두 턴)"),
    # 교전 턴마다 플레이어 유닛을 맞힌 공격 중 가장 많이 맞은 유닛이 맞은 공격 몫(그런 공격이 2번 이상인 턴만)
    "B8": (+1, "화력 집중"),
    # 적이 준 정규화 피해 ÷ 받은 정규화 피해(정규화 = 남은 체력까지만 센 피해 ÷ 최대 체력, 공격·처치 연쇄·자폭)
    "C5": (+1, "교환비(준 피해 ÷ 받은 피해)"),
}
# 국면이 있는 성격(의도 층 실증)의 자연스러움: 돌입 턴만 센 D1·D3. 모으는 성격은 모으는 턴에 일부러 치지 않고 다가가지 않는다.
PHASE_METRICS = {
    "D1r": (-1, "돌입 턴에 칠 수 있는데 안 침"),
    "D3r": (+1, "돌입 턴에 칠 수 없을 때 접근(안 다친 유닛)"),
}
ALL_METRICS = {**METRICS, **INTENT_METRICS, **PHASE_METRICS}
# 역할 한 값 A*에 들어가는 (카테고리, 지표) — 작을수록 좋은 지표는 1 − 값으로 맞춘다(설계 §4.1).
# RIDER 몫은 2026-12-02부터 넉백(A3·A4) 대신 별동대 A9 하나다(성격 세팅 계획 TP-9). A3·A4는 그대로 세어 내기만 한다.
ROLE_PARTS = {Category.MAIN: ("A1", "A2"), Category.RIDER: ("A9",),
              Category.HEAVY: ("A5", "A6"), Category.CANNON: ("A7", "A8")}


# ---------------------------------------------------------------- 사실 계산 도우미
def reach_table(state: BattleState, side: Side) -> dict[int, dict]:
    """side 유닛마다 다음 자기 턴에 (이동해서) 공격이 닿는 칸 → 적용 비율(지정 칸 100, 스플래시 칸 스플래시 %).
    계획 AI의 위험 계산이 쓰는 도달 표(Evaluator.reach)를 그대로 부른다. 못 치는 유닛(무장 해제 포함)은 뺀다."""
    evaluator = Evaluator(state)
    table: dict[int, dict] = {}
    for unit in state.living(side):
        if not unit.defn.can_attack or unit.statuses.get("disarm", 0) > 0:
            continue
        table[unit.uid] = evaluator.reach(unit, unit.cell)
    return table


def threat_cells(table: dict[int, dict]) -> set:
    return {cell for cells in table.values() for cell, percent in cells.items() if percent > 0}


def kill_threatened(state: BattleState, unit: Unit, table: dict[int, dict]) -> bool:
    """그 칸에 선 unit을 다음 상대 턴에 닿는 상대 유닛들이 함께 쳐서 잡을 수 있나.
    유닛마다 그 칸에 닿는 비율(지정 100·스플래시 %)의 예상 피해(Evaluator.estimate)를 더해 HP + 보호막 이상이면 참.
    보호막은 그 판에서 켜져 있을 때만 더한다(단독 행동: 반경 안에 다른 유닛이 없을 때, 엔진과 같은 판정)."""
    total = 0
    for uid, cells in table.items():
        percent = cells.get(unit.cell, 0)
        if percent > 0:
            total += Evaluator.estimate(state, state.units[uid], unit, percent)
    guard = unit.shield if _solo_shield_active(state, unit) else 0
    return total >= unit.hp + guard


def had_safe_cell(start: BattleState, handed: BattleState, unit: Unit, table: dict[int, dict]) -> bool:
    """그 유닛(턴을 넘긴 판의 유닛)이 이번 턴에 잡히지 않는 칸에 설 수 있었나.
    칸 = 턴 시작 칸, 거기서 걸어 갈 수 있던 칸, 실제로 선 칸. 잡히나는 턴을 넘긴 판의 상대 도달 표로 본다.
    근사: 같은 턴에 다른 유닛이 길을 막거나 연 것, 그 유닛이 자리를 옮겨 상대 도달 표가 달라지는 것은 보지 않는다."""
    origin = start.units.get(unit.uid)
    cells = [unit.cell]
    if origin is not None:
        cells += [origin.cell, *reachable(start, origin)]
    seen = set()
    for cell in cells:
        if cell in seen:
            continue
        seen.add(cell)
        if not kill_threatened(handed, replace(unit, cell=cell), table):
            return True
    return False


def can_hit_opponent(state: BattleState, unit: Unit) -> bool:
    """지금 판에서 그 유닛이 (이동해서) **제 편을 맞히지 않고** 상대 유닛을 맞히는 합법 공격이 하나라도 있나.
    엔진에 묻는다(판은 그 유닛 편의 턴). 제 편도 함께 맞혀야만 하는 조준은 "칠 수 있었다"로 세지 않는다(검토 M5)."""
    if state.outcome is not None or not can_attack(state, unit):
        return False

    def hits(board: BattleState, actor: Unit) -> bool:
        for _, plan in legal_attacks(board, actor):
            sides = [board.units[h.target].side for h in plan.hits if h.kind == "unit"]
            if any(side is not actor.side for side in sides) and not any(side is actor.side for side in sides):
                return True
        return False

    if hits(state, unit):
        return True
    if unit.use is ActionUse.AVAILABLE:
        paths = reachable(state, unit)
        for destination in attack_destinations(state, unit):
            try:
                moved = apply(state, Move(unit.uid, paths[destination]))
            except RuleError:
                continue
            mover = moved.units[unit.uid]
            if mover.alive and moved.outcome is None and hits(moved, mover):
                return True
    return False


def manhattan(a, b) -> int:
    return abs(a[0] - b[0]) + abs(a[1] - b[1])


@dataclass
class Count:
    num: float = 0.0
    den: float = 0.0

    def add(self, hit: bool | float, weight: float = 1.0) -> None:
        self.num += float(hit) * weight if isinstance(hit, bool) else float(hit)
        self.den += weight

    @property
    def value(self) -> float | None:
        return self.num / self.den if self.den else None


def _attack_cells(turn: EnemyTurn) -> dict[int, tuple]:
    """적 유닛이 공격한 순간의 칸: 그 턴의 마지막 이동 끝(없으면 시작 칸)."""
    cells = {u.uid: u.cell for u in turn.start.living(Side.ENEMY)}
    for entry in turn.segment:
        if entry["type"] == "move" and entry["uid"] in cells:
            cells[entry["uid"]] = tuple(entry["path"][-1])
    return cells


# ---------------------------------------------------------------- 다시 돌리기(행동 순간의 판까지)
@dataclass
class StyleTurn(EnemyTurn):
    """적 턴 하나 + 적이 턴을 넘긴 직후 판(플레이어 턴 시작: 적의 재생·상태 만료·보호막 채우기가 끝난 판).
    적 턴 도중에 전투가 끝났으면 handed는 None이다."""
    handed: BattleState | None = None


def replay_steps(initial: BattleState, actions: list[dict]) -> tuple[list[StyleTurn], list[list], BattleState]:
    """main_focus.replay와 같은 순서로 다시 돌리되, 적 턴마다 [(행동 직전 판, 행동)]과 턴을 넘긴 직후 판도 모은다."""
    state, turns, all_steps, current, steps = initial, [], [], None, []
    if state.turn_side is Side.ENEMY and state.outcome is None:
        current, steps = (state, len(state.log)), []
    for entry in actions:
        action = action_from_json(entry["action"])
        closing = None
        if current is not None:
            if isinstance(action, EndTurn):
                closing = StyleTurn(current[0].round, current[0], state, state.log[current[1]:])
                turns.append(closing)
                all_steps.append(steps)
                current = None
            else:
                steps.append((state, action))
        state = apply(state, action)
        if closing is not None:
            closing.handed = state
        if current is not None and state.outcome is not None:
            turns.append(StyleTurn(current[0].round, current[0], state, state.log[current[1]:]))
            all_steps.append(steps)
            current = None
        if isinstance(action, EndTurn) and state.turn_side is Side.ENEMY and state.outcome is None:
            current, steps = (state, len(state.log)), []
    for index, turn in enumerate(turns):
        turn.after = turns[index + 1].start if index + 1 < len(turns) else state
    return turns, all_steps, state


def declined_attackers(turn: EnemyTurn, steps: list, attackers: set[int]) -> set[int]:
    """그 적 턴에 공격하지 않았지만, **자기가 행동한 순간**에 상대를 맞힐 공격이 있었던 적 유닛(점검 R4).
    행동한 순간 = 이동만 했으면 그 이동 직전 판, 아무것도 안 했으면 적 행동이 다 끝난 판.
    이동만 한 유닛은 끝 판에서 제자리 공격이 남았는지도 본다. 그 턴에 죽은 유닛은 뺀다."""
    moved_from = {}
    for state, action in steps:
        if isinstance(action, Move) and action.uid not in moved_from:
            moved_from[action.uid] = state
    declined = set()
    for unit in turn.start.living(Side.ENEMY):
        if unit.uid in attackers or not unit.defn.can_attack:
            continue
        last = turn.end.units[unit.uid]
        if not last.alive:
            continue
        before = moved_from.get(unit.uid)
        if before is not None and can_hit_opponent(before, before.units[unit.uid]):
            declined.add(unit.uid)
        elif can_hit_opponent(turn.end, last):
            declined.add(unit.uid)
    return declined


def rush_rounds(record: dict) -> set[int]:
    """판 기록의 국면 시간표에서 돌입으로 적힌 라운드. 시간표가 없으면(의도 층이 없는 설정·옛 기록) 빈 집합."""
    planner = record.get("planner") or {}
    if isinstance(planner, str):       # battles.csv에서 읽은 기록은 JSON 문자열이다
        planner = json.loads(planner) if planner else {}
    turns = ((planner.get(Side.ENEMY.value) or {}).get("intent") or {}).get("turns", [])
    return {int(turn["round"]) for turn in turns if turn.get("phase") == "rush"}


# ---------------------------------------------------------------- 판 하나
def battle_metrics(initial: BattleState, turns: list[EnemyTurn], all_steps: list[list], record: dict,
                   final: BattleState | None = None) -> dict:
    """판 하나의 지표 분자·분모. final = 판의 마지막 상태(사건 기록 전체, A11·A12·C5). 없으면 마지막 적 턴의 after를 쓴다."""
    counts = {name: Count() for name in ALL_METRICS if name != "Astar"}
    engaged = False
    first_engagement_done = False
    idle_turns = 0
    attack_count = 0
    streaks: dict[int, int] = {}       # 유닛마다 지금 이어지고 있는 "칠 수 있는데 안 침" 턴 수(치거나 칠 수 없던 턴에 끊긴다)
    longest_streak = 0
    entry_done = False                 # B6: 첫 진입 턴을 셌나
    wave = None                        # B7: (첫 교전 턴의 분모 유닛, 그 턴까지 공격한 유닛) — 다음 적 턴에 마무리
    last_moves: dict[int, tuple] = {}  # D6: 유닛마다 바로 앞 적 턴의 공격 없는 자기 이동 (처음 칸, 끝 칸, 걸음 수, 턴 번호)
    rushing = rush_rounds(record)      # D1r·D3r: 국면 시간표에서 돌입인 라운드(없으면 빈 집합)
    for index, (turn, steps) in enumerate(zip(turns, all_steps)):
        start, end, segment = turn.start, turn.end, turn.segment
        attacks = [e for e in segment if e["type"] in ATTACK_TYPES]
        attackers = {e["uid"] for e in attacks}
        movers = {e["uid"] for e in segment if e["type"] == "move"}
        # 이 턴에 행동할 수 있었던 적 유닛(방금 들어온 증원은 뺀다). 유닛마다 세는 지표는 이 유닛들만 본다.
        actable = {u.uid for u in start.living(Side.ENEMY) if u.use is not ActionUse.DEFERRED}
        declined = declined_attackers(turn, steps, attackers)
        # 접근·후퇴는 시작 칸·끝 칸을 모두 턴 시작의 플레이어 칸까지로 잰다(M1: 같은 턴에 다른 적이 가까운 플레이어를
        # 잡거나 밀어도 가만히 있던 유닛이 "후퇴"로 세어지지 않게). 끝 판의 줄 세우기(A5)만 끝 판의 플레이어 칸을 쓴다.
        before_near = distance_field(start, [u.cell for u in start.living(Side.PLAYER)])
        after_near = distance_field(end, [u.cell for u in end.living(Side.PLAYER)])
        turn_engaged = bool(attacks)
        idle_turns += not turn_engaged
        attack_count += len(attackers)
        first = turn_engaged and not first_engagement_done
        if turn_engaged:
            engaged = True

        # ongoing = 적이 행동을 다 하고 턴을 넘겼다(도중에 전투가 끝나지 않았다).
        # faced = 턴을 넘긴 뒤에도 전투가 이어진다 → 그 판(플레이어 턴 시작)에서 다음 턴에 닿는 칸·비율을 본다
        # (C2·C3·C4·B2·A4, M4). 전투가 끝난 판은 다음 턴이 없다.
        ongoing = end.outcome is None
        handed = turn.handed
        faced = handed is not None and handed.outcome is None
        player_reach = reach_table(handed, Side.PLAYER) if faced else {}
        enemy_reach = reach_table(handed, Side.ENEMY) if faced else {}
        threat = threat_cells(player_reach)
        present_end = end.living(Side.ENEMY)                    # 이웃(B2)·대포 목록(A5)에는 방금 온 증원도 넣는다(L3)
        living_end = [u for u in present_end if u.uid in actable]

        # ---- 의도 평가 공통(D4~D6, 설계 EV5)
        # D4: 도달 표는 그 턴 행동할 수 있던 적만(계획 TP-4). 근사는 C2와 같다(유닛 순서·길 막기는 보지 않는다).
        start_reach = {uid: cells for uid, cells in reach_table(start, Side.ENEMY).items() if uid in actable}
        players_start = start.living(Side.PLAYER)
        if start_reach and any(kill_threatened(start, p, start_reach) for p in players_start):
            counts["D4"].add(not any(not end.units[p.uid].alive for p in players_start if p.uid in end.units))
        counts["D5"].add(_self_harm(start, segment))
        _count_back_and_forth(counts["D6"], segment, actable, attackers, last_moves, index)

        # ---- A·B5: 유닛마다
        positions = _attack_cells(turn)
        # 공격 직전 판(A9): 그 턴의 다시 두기에서 그 유닛의 공격 행동 바로 전 판. 없으면(손으로 만든 사건) 턴 시작 판.
        attack_boards = {}
        for board, action in steps:
            if isinstance(action, Attack) and action.uid not in attack_boards:
                attack_boards[action.uid] = board
        for unit in start.living(Side.ENEMY):
            if unit.uid not in actable:
                continue
            last = end.units[unit.uid]
            category = unit.defn.category
            acted = unit.uid in attackers
            if unit.defn.can_attack:
                streaks[unit.uid] = 0 if acted or unit.uid not in declined else streaks.get(unit.uid, 0) + 1
                longest_streak = max(longest_streak, streaks[unit.uid])
            # 적 턴 도중에 전투가 끝났고 그때까지 이동도 공격도 안 한 유닛은 차례가 오지 않은 것이다(H1): 세지 않는다.
            waiting = not ongoing and not acted and unit.uid not in movers
            dist_before = before_near.get(unit.cell)
            dist_after = before_near.get(last.cell) if last.alive else None
            measured = dist_before is not None and dist_after is not None
            retreated = measured and dist_after > dist_before
            if category is Category.MAIN and unit.defn.can_attack:
                if acted or unit.uid in declined:
                    counts["A1"].add(acted)
                elif last.alive and measured and not waiting:
                    counts["A2"].add(dist_after < dist_before)
            if category is Category.HEAVY and engaged and not acted and last.alive and measured and not waiting:
                counts["A6"].add(retreated)
            if not acted and engaged and last.alive and unit.defn.can_attack and measured and not waiting:
                counts["B5"].add(retreated)
            # 자연스러움: 칠 수 있었던 유닛(친 유닛 + 행동한 순간 칠 수 있었는데 안 친 유닛) 중 안 친 비율, 제자리 비율
            if unit.defn.can_attack and (acted or unit.uid in declined):
                counts["D1"].add(not acted)
                if turn.round in rushing:
                    counts["D1r"].add(not acted)
            if last.alive and ongoing:     # 전투가 턴 중간에 끝나면 아직 행동하지 않은 유닛이 제자리로 보이므로 뺀다
                counts["D2"].add(not acted and unit.uid not in movers)
            # 칠 수 없을 때 접근: 다치지 않았고, 움직일 수 있고, 그 턴에 칠 수 없었고(공격도 안 했고 칠 기회도 없었다),
            # 더 다가갈 칸이 있는(거리 2 이상) 유닛이 플레이어 쪽으로 다가갔나.
            can_move = unit.defn.can_move and unit.defn.move > 0 and "bind" not in unit.statuses
            if (unit.defn.can_attack and can_move and not acted and unit.uid not in declined and last.alive
                    and not waiting and unit.hp > HURT_RATIO * unit.max_hp and measured and dist_before >= 2):
                counts["D3"].add(dist_after < dist_before)
                if turn.round in rushing:
                    counts["D3r"].add(dist_after < dist_before)
        for entry in attacks:
            unit = start.units.get(entry["uid"])
            if unit is None:
                continue
            hits = [h for h in entry.get("hits", []) if h.get("kind", "unit") == "unit"
                    and h["target"] in start.units and start.units[h["target"]].side is Side.PLAYER]
            if unit.defn.category is Category.CANNON and hits:
                cell = positions.get(unit.uid, unit.cell)
                counts["A7"].add(min(manhattan(cell, start.units[h["target"]].cell) for h in hits) >= 2)
            if unit.defn.category is Category.RIDER and entry["type"] == "attack":
                # 넉백이 생길 수 있는 공격만 센다: 맞고 살아남았고 넉백 면역이 아닌 플레이어 유닛이 있어야 한다
                # (잡은 대상·면역 대상은 밀 수 없음, M2).
                if any(not h.get("killed") and not knockback_immune(start.units[h["target"]]) for h in hits):
                    knocks = [e for e in _following_knockbacks(segment, entry)
                              if e["type"] == "knockback" and e.get("path") and e["uid"] in start.units
                              and start.units[e["uid"]].side is Side.PLAYER]
                    counts["A3"].add(bool(knocks))
                    for knock in knocks:
                        victim = end.units.get(knock["uid"])
                        if knock.get("fell"):
                            counts["A4"].add(True)
                        elif victim is not None and victim.alive and faced:
                            cell = tuple(knock["path"][-1])
                            hunters = sum(1 for cells in enemy_reach.values() if cells.get(cell, 0) > 0)
                            counts["A4"].add(hunters >= 2)
                        # 그 턴에 다른 공격으로 죽은 대상은 세지 않는다(점검 R7)
            if unit.defn.category is Category.RIDER and entry["type"] == "attack" and hits:
                before = attack_boards.get(unit.uid, start)
                players = before.living(Side.PLAYER)
                counts["A9"].add(any(
                    (target := before.units.get(h["target"])) is not None and target.alive
                    and target.defn.category is not Category.HEAVY and is_lone(target, players) for h in hits))
        cannons = [u for u in present_end if u.defn.category is Category.CANNON]
        for unit in living_end:
            dist = after_near.get(unit.cell)
            if unit.defn.category is Category.HEAVY and cannons and dist is not None and ongoing:
                cannon_dist = [after_near[c.cell] for c in cannons if c.cell in after_near]
                if cannon_dist:
                    counts["A5"].add(dist <= min(cannon_dist))
            if unit.defn.category is Category.CANNON and ongoing:
                counts["A8"].add(any(manhattan(unit.cell, p.cell) == 1 for p in end.living(Side.PLAYER)))

        # ---- B
        # 설계 §4.2는 "교전 전"만이었으나 측정 판은 모두 1라운드에 교전해 모든 턴 끝으로 센다(PS-0 기록).
        # 도중에 끝난 턴은 줄을 다 세우기 전이라 세지 않는다(H1).
        if living_end and ongoing:
            # 무리 중심은 이 턴에 행동할 수 있었던 유닛으로 잡는다: 방금 온 증원은 본진 옆에 놓여(AI의 선택이 아님)
            # 중심을 뒤로 끌어 뭉침을 나쁘게 보이게 한다. 이웃(B2)·대포 목록(A5)에는 넣는다.
            center = cluster_center(u.cell for u in living_end)     # 판 평가 뭉침(:j)과 같은 함수(성격 세팅 계획 TP-1)
            counts["B1"].add(statistics.mean(manhattan(u.cell, center) for u in living_end), weight=1.0)
            if faced:
                for unit in living_end:
                    counts["B2"].add(unit.cell in threat and is_lone(unit, present_end))     # "홀로" = analysis.LONE_RADIUS
        if wave is not None:              # B7: 첫 교전 다음 적 턴
            members, struck = wave
            counts["B7"].add(len(struck | (attackers & members)) / len(members), weight=1.0)
            wave = None
        if first:
            # 도중에 끝난 턴이면 차례가 오지 않은 유닛은 분모에서 뺀다(H1)
            alive = [u for u in start.living(Side.ENEMY) if u.defn.can_attack and u.uid in actable
                     and (ongoing or u.uid in attackers or u.uid in movers)]
            if alive:
                counts["B3"].add(len(attackers & {u.uid for u in alive}) / len(alive), weight=1.0)
                members = {u.uid for u in alive}
                wave = (members, attackers & members)
            first_engagement_done = True
        if turn_engaged and ongoing:
            counts["B4"].add(len(attackers) == 1 and bool(declined))
        if faced and not entry_done:      # B6: 처음 위협 칸에서 턴을 끝낸 턴(위협 칸 = 턴을 넘긴 뒤 판의 플레이어 도달 표)
            standing = [u for u in handed.living(Side.ENEMY) if u.uid in actable]
            inside = [u for u in standing if u.cell in threat]
            if inside:
                counts["B6"].add(len(inside) / len(standing), weight=1.0)
                entry_done = True
        if turn_engaged:                  # B8: 플레이어 유닛을 맞힌 공격(자폭은 대상을 고른 것이 아니라 뺀다)
            targets = [hit for entry in attacks if entry["type"] == "attack"
                       for hit in [_player_targets(start, entry)] if hit]
            if len(targets) >= 2:
                tally = Counter(uid for hit in targets for uid in hit)
                counts["B8"].add(max(tally.values()) / len(targets), weight=1.0)

        # ---- C (턴을 넘긴 뒤 판에서: 적의 재생·표식 만료·보호막 채우기가 끝난 상태, M4)
        if faced:
            for unit in handed.living(Side.ENEMY):
                if unit.uid not in actable:
                    continue
                exposed = kill_threatened(handed, unit, player_reach)
                counts["C2"].add(exposed)
                counts["C2a" if unit.uid in attackers else "C2n"].add(exposed)
                if unit.uid not in attackers and (not exposed or had_safe_cell(start, handed, unit, player_reach)):
                    counts["C2v"].add(exposed)
            for unit in start.living(Side.ENEMY):
                last = handed.units[unit.uid]
                if unit.uid in actable and last.alive and unit.hp <= HURT_RATIO * unit.max_hp:
                    counts["C3"].add(last.cell not in threat)
            for entry in attacks:
                last = handed.units.get(entry["uid"])
                if last is None or not last.alive:
                    continue
                killed = any(h.get("killed") for h in entry.get("hits", []))
                counts["C4"].add(kill_threatened(handed, last, player_reach) and not killed)

    if wave is not None:                  # B7: 첫 교전 뒤 적 턴이 없었으면 그 턴만
        members, struck = wave
        counts["B7"].add(len(struck) / len(members), weight=1.0)
    if final is None and turns:
        final = turns[-1].after
    if final is not None and turns:
        exposure = Counter(u.defn.category for turn in turns for u in turn.start.living(Side.ENEMY))
        hits, total = _player_hits_by_category(final)
        exposed = sum(exposure.values())
        for name, category in (("A11", Category.HEAVY), ("A12", Category.CANNON)):
            if total and exposure[category]:
                counts[name].add(float(hits[category]), weight=total * exposure[category] / exposed)
        dealt, received = _exchange(final)
        if received > 0:
            counts["C5"].add(dealt, weight=received)
    enemies_total = len(initial.living(Side.ENEMY)) + int(record["enemy_spawned"])
    counts["C1"].add(float(record["enemy_units_lost"]), weight=float(enemies_total))
    if turns:
        counts["C1t"].add(float(record["enemy_units_lost"]), weight=float(len(turns)))
    row = {"turns": len(turns), "idle_turns": idle_turns, "attacks": attack_count, "streak": longest_streak}
    for name, count in counts.items():
        row[f"{name}_num"] = round(count.num, 4)
        row[f"{name}_den"] = round(count.den, 4)
    row["Astar"] = role_score(counts)
    return row


def _player_targets(start: BattleState, entry: dict) -> set[int]:
    """공격 사건 하나가 맞힌 플레이어 유닛."""
    found = set()
    for hit in entry.get("hits", []):
        target = start.units.get(hit["target"]) if hit.get("kind", "unit") == "unit" else None
        if target is not None and target.side is Side.PLAYER:
            found.add(hit["target"])
    return found


def _self_harm(start: BattleState, segment: list[dict]) -> bool:
    """D5: 적 턴 사건 중 적 공격이 같은 편 유닛에 피해를 줬거나(보호막에 막힌 것도) 적 유닛이 떨어졌나.
    자폭(self_destruct)은 사망 특성이라 AI의 선택이 아니어서 세지 않는다(설계 EV5)."""
    for entry in segment:
        actor = start.units.get(entry.get("uid"))
        if actor is None or actor.side is not Side.ENEMY:
            continue
        if entry["type"] == "fall":
            return True
        if entry["type"] != "attack":
            continue
        for hit in entry.get("hits", []):
            target = start.units.get(hit["target"]) if hit.get("kind", "unit") == "unit" else None
            if target is not None and target.side is Side.ENEMY and hit.get("damage", 0) > 0:
                return True
    return False


def _count_back_and_forth(count: Count, segment: list[dict], actable: set[int], attackers: set[int],
                          last_moves: dict[int, tuple], index: int) -> None:
    """D6: 그 턴 자기 이동을 앞 턴 이동과 이어 본다. 앞 턴과 이번 턴 모두 공격하지 않았고, 이번 이동이 앞 이동 끝 칸에서
    시작했고(사이에 밀려나지 않음), 앞 이동이 2걸음 이상이면 센다. 이번 이동 끝이 앞 이동 처음 칸에서 1걸음 안이면 왕복."""
    own: dict[int, tuple] = {}
    for entry in segment:
        if entry["type"] != "move" or not entry.get("path") or entry["uid"] not in actable:
            continue
        path = [tuple(cell) for cell in entry["path"]]
        origin, walked = (own[entry["uid"]][0], own[entry["uid"]][2]) if entry["uid"] in own else (path[0], 0)
        own[entry["uid"]] = (origin, path[-1], walked + len(path) - 1)
    for uid in list(last_moves):
        if uid not in own:
            del last_moves[uid]        # 이번 턴에 움직이지 않았으면 이어짐이 끊긴다
    for uid, (origin, finish, walked) in own.items():
        attacked = uid in attackers
        previous = last_moves.get(uid)
        if (previous is not None and previous[3] == index - 1 and not attacked and previous[1] == origin
                and previous[2] >= 2):
            count.add(manhattan(finish, previous[0]) <= 1)
        if attacked:
            last_moves.pop(uid, None)
        else:
            last_moves[uid] = (origin, finish, walked, index)


def _event_hits(entry: dict) -> list[dict]:
    if entry["type"] in ("attack", "self_destruct"):
        return entry.get("hits", [])
    if entry["type"] == "kill_chain" and entry.get("hit"):
        return [entry["hit"]]
    return []


def _hit_unit(final: BattleState, hit: dict) -> Unit | None:
    """맞음 기록의 대상 유닛. 자폭 맞음에는 kind 칸이 없어 구조물 번호와 겹칠 수 있으므로 이름까지 맞춰 본다."""
    if hit.get("kind", "unit") != "unit":
        return None
    unit = final.units.get(hit.get("target"))
    return unit if unit is not None and unit.name == hit.get("name", unit.name) else None


def _player_hits_by_category(final: BattleState) -> tuple[Counter, int]:
    """A11·A12: 플레이어 턴의 플레이어 공격(attack)이 적 유닛을 맞힌 수, 카테고리별과 전체. 턴은 turn_begin의 side로 가른다."""
    side, hits, total = None, Counter(), 0
    for entry in final.log:
        if entry["type"] == "turn_begin":
            side = entry["side"]
            continue
        if entry["type"] != "attack" or side != Side.PLAYER.value:
            continue
        actor = final.units.get(entry.get("uid"))
        if actor is None or actor.side is not Side.PLAYER:
            continue
        for hit in entry.get("hits", []):
            target = _hit_unit(final, hit)
            if target is not None and target.side is Side.ENEMY:
                hits[target.defn.category] += 1
                total += 1
    return hits, total


def _exchange(final: BattleState) -> tuple[float, float]:
    """C5: (적이 플레이어 유닛에 준 정규화 피해, 받은 정규화 피해). 공격·처치 연쇄·자폭 모두(계획 TP-5), 같은 편 피해는 뺀다.
    정규화 = 맞기 전·후 체력 차이 ÷ 최대 체력(남은 체력까지만)."""
    dealt = received = 0.0
    for entry in final.log:
        actor = final.units.get(entry.get("uid"))
        if actor is None:
            continue
        for hit in _event_hits(entry):
            target = _hit_unit(final, hit)
            if target is None or target.side is actor.side or "hp" not in hit or not target.max_hp:
                continue
            amount = (hit["hp"][0] - hit["hp"][1]) / target.max_hp
            if actor.side is Side.ENEMY:
                dealt += amount
            else:
                received += amount
    return dealt, received


def _following_knockbacks(segment: list[dict], attack: dict) -> list[dict]:
    """그 공격 사건 바로 뒤에 붙은 넉백·낙하 사건(다음 공격·이동 전까지)."""
    found, started = [], False
    for entry in segment:
        if entry is attack:
            started = True
            continue
        if not started:
            continue
        if entry["type"] in ("knockback", "fall"):
            found.append(entry)
            continue
        break
    return found


def role_score(counts: dict[str, Count]) -> float | None:
    """A*: 카테고리마다 역할 지표(작을수록 좋은 것은 1 − 값) 평균, 그것을 카테고리끼리 평균(설계 §4.1)."""
    scores = []
    for parts in ROLE_PARTS.values():
        values = []
        for name in parts:
            value = counts[name].value
            if value is None:
                continue
            values.append(value if METRICS[name][0] > 0 else 1 - value)
        if values:
            scores.append(sum(values) / len(values))
    return round(sum(scores) / len(scores), 4) if scores else None


# ---------------------------------------------------------------- 파일·폴더
def game_key(actions: list[dict]) -> str:
    """같은 판은 같은 열쇠(점검 R1: 씨앗이 달라도 같은 판이 되풀이되는 조합을 하나로 세려고).
    행동 기록과 사건 기록(마지막 항목의 log)을 함께 넣는다: 행동이 같아도 난수 결과가 다르면 다른 판이다(검토 L1)."""
    return hashlib.md5(json.dumps(actions, sort_keys=True).encode("utf-8")).hexdigest()[:12]


def analyze_file(path: str) -> dict:
    data = json.loads(Path(path).read_text(encoding="utf-8"))
    record, actions = data["record"], data["actions"]
    initial = initial_state(record)
    try:
        turns, all_steps, final = replay_steps(initial, actions[:-1])
    except RuleError:
        return {"file": path, "same": False, "row": None}
    if not same_log(final, actions[-1]["log"]):
        return {"file": path, "same": False, "row": None}
    row = {"file": Path(path).name, "stage": record["stage"], "seed": record["seed"],
           "enemy": _short(record["enemy"]), "player": _short(record["player"]), "outcome": record["outcome"],
           "rounds": record["rounds"], "game": game_key(actions)}
    row.update(battle_metrics(initial, turns, all_steps, record, final))
    return {"file": path, "same": True, "row": row}


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="저장된 전투 기록에서 적 AI 플레이 성격 지표를 센다")
    parser.add_argument("folders", nargs="+", type=Path, help="run.py --log 결과 폴더")
    parser.add_argument("--jobs", type=int, default=5)
    parser.add_argument("--out", type=Path, default=None)
    args = parser.parse_args(argv)
    files = [str(p) for p in battle_files(args.folders)]
    started = time.perf_counter()
    with Pool(args.jobs) as pool:
        results = pool.map(analyze_file, files, chunksize=4)
    rows = [r["row"] for r in results if r["same"]]
    mismatch = [r["file"] for r in results if not r["same"]]
    out = args.out or RESULTS / datetime.now(timezone.utc).strftime("%Y%m%dT%H%M%SZ")
    out.mkdir(parents=True, exist_ok=True)
    if rows:
        with open(out / "battles.csv", "w", encoding="utf-8-sig", newline="") as f:
            writer = csv.DictWriter(f, fieldnames=list(rows[0]))
            writer.writeheader()
            writer.writerows(rows)
    (out / "mismatch.json").write_text(json.dumps(mismatch, ensure_ascii=False, indent=1), encoding="utf-8")
    (out / "run.json").write_text(json.dumps({"folders": [str(f) for f in args.folders], "battles": len(files),
                                              "same": len(rows), "seconds": round(time.perf_counter() - started, 1)},
                                             ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"판 {len(files)}: 다시 돌린 기록이 같음 {len(rows)}, 다름 {len(mismatch)} "
          f"({time.perf_counter() - started:.1f}초)")
    print(f"결과: {out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
