"""까닭 없는 움직임 검토(2026-12-07, 눈 질문 4)의 추림 도구.

저장된 판 기록을 처음부터 다시 돌려 적 턴마다 적 유닛 하나하나(유닛 턴)의 사실을 한 줄씩 낸다.
- 유닛 턴 = 그 적 턴에 행동할 수 있던 적 유닛 하나(방금 온 증원 제외, 차례가 오기 전에 전투가 끝난 유닛 제외).
- 기계적으로 추리는 넷: 물러남(공격 없이 가장 가까운 상대에게서 멀어짐), 제자리(움직일 수 있는데 이동도 공격도 안 함),
  되돌림(앞 턴의 이동을 되돌림), 안 침(상대만 맞히는 조준이 있었는데 공격 안 함).
- 새 룰(tac) 기록이면 같은 판을 정책에 다시 물어(그림자 실행) 유닛 결정마다 후보 전부에서 고른 것과 견줄 것을 뽑는다.
  정책이 낸 행동이 저장된 행동과 다르면 그 판은 "다름"으로 적고 결정 자료를 싣지 않는다.
읽기만 한다. sim/ 코드는 바꾸지 않는다.

사용(LLMTest에서): python results/playstyle/20261207_rbd_review/review_scan.py <이름> <results/sim 아래 폴더 무늬> <출력 jsonl> [--jobs N]
"""
from __future__ import annotations

import json
from multiprocessing import Pool
from pathlib import Path
import sys
import time

sys.path.insert(0, str(Path.cwd()))

from sim.analysis import distance_field  # noqa: E402
from sim.main_focus import action_from_json, initial_state, same_log  # noqa: E402
from sim.playstyle import (ATTACK_TYPES, declined_attackers, kill_threatened, manhattan, reach_table,  # noqa: E402
                           replay_steps)
from collections import deque  # noqa: E402

from sim.rules import EndTurn, Move, can_attack, has_trait, legal_attacks, reachable  # noqa: E402
from sim.state import ActionUse  # noqa: E402
from sim.targeting import Side  # noqa: E402

RESULTS = Path.cwd() / "results" / "sim"


def enemy_only_shot(board, actor) -> bool:
    """그 판에서 그 유닛이 제자리에서 상대 유닛만 맞히는 조준이 있나(sim/playstyle.py can_hit_opponent의 안쪽과 같은 물음)."""
    if board.outcome is not None or not can_attack(board, actor):
        return False
    for _, plan in legal_attacks(board, actor):
        sides = [board.units[h.target].side for h in plan.hits if h.kind == "unit"]
        if any(side is not actor.side for side in sides) and not any(side is actor.side for side in sides):
            return True
    return False


def walk_blocked(state, sources, blocked) -> dict:
    """sources에서 퍼뜨린 걸음 수. sim/analysis.py distance_field와 같되 blocked 칸(상대 유닛이 선 칸)은 지나가지 못한다."""
    board = state.board
    structures = {c for s in state.structures.values() if s.alive for c in s.cells}
    dist = {cell: 0 for cell in sources if board.inside(cell)}
    queue = deque(dist)
    while queue:
        cell = queue.popleft()
        for dx, dy in ((0, 1), (1, 0), (0, -1), (-1, 0)):
            nxt = (cell[0] + dx, cell[1] + dy)
            if (nxt in dist or not board.inside(nxt) or state.blocks_entry(nxt) or nxt in structures
                    or nxt in blocked):
                continue
            dist[nxt] = dist[cell] + 1
            queue.append(nxt)
    return dist


def brief(option) -> dict | None:
    if option is None:
        return None
    facts = option.facts
    return {"cell": list(option.cell), "move": option.path is not None, "attack": option.attack is not None,
            "aim": (list(option.attack.aim) if isinstance(option.attack.aim, tuple) else option.attack.aim)
            if option.attack is not None else None,
            "total": option.total, "terms": option.terms, "steps": option.steps if option.steps < (1 << 19) else None,
            "reach": facts.get("reach"), "lost": facts.get("lost"), "lethal": facts.get("lethal"),
            "shared": facts.get("shared"), "strikeNext": facts.get("strikeNext"), "hits": facts.get("hits")}


class Shadow:
    """새 룰 정책을 같은 판에 다시 묻고, 결정마다 후보 전부에서 견줄 것을 뽑는다."""

    def __init__(self, name: str, seed: int):
        from sim.tac_ai import Option, tac_from_name
        self.order = Option.order
        self.policy = tac_from_name(name)
        self.policy.begin_battle(seed)
        self.found: list[dict] = []
        self.near: dict = {}
        self.context = None
        inner_options = self.policy.options

        def options(context):
            self.context = context
            return inner_options(context)

        self.policy.options = options
        self.policy._record = self.record

    def record(self, state, unit, pool, rule, chosen, how, win) -> None:
        ranked = sorted(pool, key=self.order)
        near, here = self.near, self.near.get(unit.cell)
        first = lambda test: next((o for o in ranked if test(o)), None)     # noqa: E731
        closer = lambda o: here is not None and near.get(o.cell) is not None and near[o.cell] < here    # noqa: E731
        not_back = lambda o: here is not None and near.get(o.cell) is not None and near[o.cell] <= here  # noqa: E731
        top = ranked[0].total
        tied = [o for o in ranked if o.total == top]
        context = self.context
        # ---- 다음 턴 항을 "상대 유닛이 선 칸은 지나가지 못한다"로 다시 센 것(도약하는 기병은 그대로)
        recount = None
        if context is not None and context.steps and not has_trait(unit, "Leap"):
            blocked = {u.cell for u in context.opponents}
            real = {target: walk_blocked(state, [c for c, d in steps.items() if d == 0], blocked)
                    for target, steps in context.steps.items()}
            rate = self.policy.config.next_turn

            def real_next(option) -> int:
                gone = {hit[0] for hit in option.facts.get("hits", []) if hit[2] and hit[0] in context.strike}
                best = max((context.strike[target] for target, steps in real.items()
                            if target not in gone and steps.get(option.cell, 1 << 30) <= context.move), default=0)
                return min(best, 1000) * rate // 100

            fixed = {id(o): o.total - o.terms["next"] + real_next(o) for o in pool}
            again = min(pool, key=lambda o: (-fixed[id(o)], *self.order(o)[1:]))
            recount = {"chosen_next": chosen.terms["next"], "chosen_next_real": real_next(chosen),
                       "changes": again is not chosen,
                       "again": {**brief(again), "total_real": fixed[id(again)], "next_real": real_next(again)}
                       if again is not chosen else None}
        # ---- 공격 칸으로 가는 다음 걸음을 누가 막고 있나(제자리 결정을 읽을 때 쓴다)
        ahead = None
        here_steps = context.nearest(unit.cell) if context is not None else None
        if here_steps:
            own = {u.cell for u in context.others}
            foe = {u.cell for u in context.opponents}
            around = [(unit.cell[0] + dx, unit.cell[1] + dy) for dx, dy in ((0, 1), (1, 0), (0, -1), (-1, 0))]
            around = [c for c in around if (context.nearest(c) is not None and context.nearest(c) < here_steps)]
            ahead = {"own": sum(c in own for c in around), "foe": sum(c in foe for c in around),
                     "free": sum(c not in own and c not in foe for c in around)}
        self.found.append({
            "round": state.round, "uid": unit.uid, "moved": unit.use is ActionUse.MOVED, "how": how, "win": win,
            "options": len(pool), "cells": len({o.cell for o in pool}),
            "ties": len(tied), "tie_cells": len({o.cell for o in tied}),
            "toward": context is not None and context.toward is not None,
            "has_attack_cells": context is not None and any(context.steps.values()),
            "loss_rate": context.loss_rate if context is not None else None,
            "recount": recount, "ahead": ahead, "here_steps": here_steps,
            "chosen": brief(chosen),
            "stay": brief(first(lambda o: o.path is None and o.attack is None)),
            "best_attack": brief(first(lambda o: o.attack is not None)),
            "best_still_attack": brief(first(lambda o: o.attack is not None and o.path is None)),
            "best_quiet": brief(first(lambda o: o.attack is None)),
            "best_closer": brief(first(lambda o: o.attack is None and closer(o))),
            "best_not_back": brief(first(lambda o: o.attack is None and not_back(o))),
            "best_moving": brief(first(lambda o: o.attack is None and o.path is not None)),
        })


def same_action(a, b) -> bool:
    return type(a) is type(b) and a == b


def scan_file(path: str) -> dict:
    data = json.loads(Path(path).read_text(encoding="utf-8"))
    record, actions = data["record"], data["actions"]
    initial = initial_state(record)
    turns, all_steps, final = replay_steps(initial, actions[:-1])
    if not same_log(final, actions[-1]["log"]):
        return {"file": path, "same": False, "rows": [], "shadow": None}
    enemy_name = record["enemy"].replace("enemy-", "")
    shadow = Shadow(enemy_name, record["seed"]) if enemy_name.split(":")[0] == "tac" else None
    shadow_ok = shadow is not None
    rows = []
    engaged = False
    history: dict[int, dict] = {}       # 유닛마다 바로 앞 적 턴의 자기 이동(되돌림을 보려고)
    for index, (turn, steps) in enumerate(zip(turns, all_steps)):
        start, end, segment = turn.start, turn.end, turn.segment
        ongoing = end.outcome is None
        # ---- 그림자 실행: 저장된 적 행동마다 정책에 묻는다. 턴을 넘기는 호출에서 제자리 결정이 나온다.
        decisions: dict[int, list] = {}
        if shadow_ok:
            shadow.near = distance_field(start, [u.cell for u in start.living(Side.PLAYER)])
            mark = len(shadow.found)
            try:
                for board, action in steps:
                    if not same_action(shadow.policy.act(board), action):
                        shadow_ok = False
                        break
                if shadow_ok and ongoing and not isinstance(shadow.policy.act(end), EndTurn):
                    shadow_ok = False
            except Exception:    # noqa: BLE001
                shadow_ok = False
            if shadow_ok:
                for found in shadow.found[mark:]:
                    decisions.setdefault(found["uid"], []).append(found)

        attacks = [e for e in segment if e["type"] in ATTACK_TYPES]
        attackers = {e["uid"] for e in attacks}
        own_moves: dict[int, list] = {}
        for entry in segment:
            if entry["type"] == "move" and entry.get("path"):
                own_moves.setdefault(entry["uid"], []).append([tuple(c) for c in entry["path"]])
        actable = {u.uid for u in start.living(Side.ENEMY) if u.use is not ActionUse.DEFERRED}
        declined = declined_attackers(turn, steps, attackers)
        if attacks:
            engaged = True
        moment = {}                      # 유닛이 처음 행동한 순간의 판
        for board, action in steps:
            if action.uid not in moment:
                moment[action.uid] = board
        players = start.living(Side.PLAYER)
        near = distance_field(start, [u.cell for u in players])
        table = reach_table(start, Side.PLAYER)
        for unit in start.living(Side.ENEMY):
            if unit.uid not in actable:
                continue
            last = end.units[unit.uid]
            moves = own_moves.get(unit.uid, [])
            moved = bool(moves)
            acted = unit.uid in attackers
            waiting = not ongoing and not acted and not moved
            finish = moves[-1][-1] if moves else unit.cell
            walked = sum(len(p) - 1 for p in moves)
            before = moment.get(unit.uid, end)
            at_moment = before.units[unit.uid]
            could_move = unit.defn.can_move and unit.defn.move > 0 and "bind" not in unit.statuses
            room = len(reachable(before, at_moment)) if (could_move and at_moment.alive and before.outcome is None
                                                         and at_moment.use is ActionUse.AVAILABLE) else 0
            placed_start = unit
            placed_end = last if last.alive else None

            def threat(cell):
                """턴 시작 판의 상대 도달 표로: 그 칸에 닿는 상대 수, 그 칸에서 잡힐 수 있나."""
                reachers = sum(1 for cells in table.values() if cells.get(cell, 0) > 0)
                probe = start.clone()
                probe.units[unit.uid].cell = cell
                return reachers, kill_threatened(probe, probe.units[unit.uid], table)

            # 그 유닛이 행동한 순간에 살아 있던 상대까지의 걸음(같은 턴에 앞 유닛이 가까운 상대를 잡았으면 그 상대는 뺀다)
            seen = [p for p in before.living(Side.PLAYER)]
            near_now = distance_field(before, [p.cell for p in seen])
            thr_start, kill_start = threat(unit.cell)
            thr_end, kill_end = threat(finish) if finish != unit.cell else (thr_start, kill_start)
            hits = []
            for entry in attacks:
                if entry["uid"] != unit.uid:
                    continue
                for hit in entry.get("hits", []):
                    target = start.units.get(hit["target"]) if hit.get("kind", "unit") == "unit" else None
                    hits.append({"target": hit["target"], "kind": hit.get("kind", "unit"),
                                 "own": target is not None and target.side is Side.ENEMY,
                                 "killed": bool(hit.get("killed")), "damage": hit.get("damage", 0)})
            previous = history.get(unit.uid)
            undo = d6 = False
            if (previous is not None and previous["index"] == index - 1 and moved and not acted
                    and not previous["acted"] and previous["finish"] == unit.cell and previous["walked"] >= 1):
                back = manhattan(finish, previous["origin"])
                undo = back <= 1 and back < manhattan(unit.cell, previous["origin"])
                d6 = previous["walked"] >= 2 and back <= 1
            row = {
                "file": Path(path).name, "stage": record["stage"].replace("Combat_LD_", ""), "seed": record["seed"],
                "player": record["player"].replace("player-", ""), "enemy": enemy_name, "outcome": record["outcome"],
                "rounds": record["rounds"], "round": turn.round, "turn": index, "uid": unit.uid, "unit": unit.name,
                "cat": unit.defn.category.name, "hp": unit.hp, "max": unit.max_hp,
                "from": list(unit.cell), "to": list(finish), "end_cell": list(last.cell), "alive_end": last.alive,
                "moved": moved, "walked": walked, "acted": acted, "hits": hits, "waiting": waiting, "ongoing": ongoing,
                "can_attack": unit.defn.can_attack, "disarm": "disarm" in unit.statuses,
                "could_move": could_move, "room": room, "engaged": engaged,
                "d_from": near.get(unit.cell), "d_to": near.get(finish),
                "m_from": min((manhattan(unit.cell, p.cell) for p in players), default=None),
                "m_to": min((manhattan(finish, p.cell) for p in players), default=None),
                "dn_from": near_now.get(unit.cell), "dn_to": near_now.get(finish),
                "mn_from": min((manhattan(unit.cell, p.cell) for p in seen), default=None),
                "mn_to": min((manhattan(finish, p.cell) for p in seen), default=None),
                "declined": unit.uid in declined,
                "declined_still": (not acted and at_moment.alive and enemy_only_shot(before, at_moment)),
                "thr_from": thr_start, "thr_to": thr_end, "kill_from": kill_start, "kill_to": kill_end,
                "undo": undo, "d6": d6,
                "prev": ({"from": list(previous["origin"]), "to": list(previous["finish"])}
                         if previous is not None and previous["index"] == index - 1 else None),
                "decisions": decisions.get(unit.uid) if shadow_ok else None,
            }
            rows.append(row)
            if moved:
                history[unit.uid] = {"index": index, "origin": unit.cell, "finish": finish, "walked": walked,
                                     "acted": acted}
            else:
                history.pop(unit.uid, None)
    return {"file": path, "same": True, "rows": rows, "shadow": shadow_ok if shadow is not None else None}


def main() -> int:
    name, pattern, out = sys.argv[1], sys.argv[2], Path(sys.argv[3])
    jobs = int(sys.argv[sys.argv.index("--jobs") + 1]) if "--jobs" in sys.argv else 8
    files = sorted(str(p) for folder in sorted(RESULTS.glob(pattern)) if folder.is_dir()
                   for p in (folder / "battles").glob("*.json"))
    started = time.perf_counter()
    with Pool(jobs) as pool:
        results = pool.map(scan_file, files, chunksize=2)
    rows = [row for r in results for row in r["rows"]]
    lines = "".join(json.dumps(row, ensure_ascii=False, separators=(",", ":")) + "\n" for row in rows)
    out.write_bytes(lines.encode("utf-8"))
    summary = {"name": name, "pattern": pattern, "battles": len(files),
               "replay_same": sum(1 for r in results if r["same"]),
               "replay_differs": [Path(r["file"]).name for r in results if not r["same"]],
               "shadow_same": sum(1 for r in results if r["shadow"] is True),
               "shadow_differs": [Path(r["file"]).name for r in results if r["shadow"] is False],
               "unit_turns": len(rows), "seconds": round(time.perf_counter() - started, 1)}
    out.with_suffix(".run.json").write_bytes((json.dumps(summary, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
    sys.stdout.reconfigure(encoding="utf-8")
    print(json.dumps(summary, ensure_ascii=False))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
