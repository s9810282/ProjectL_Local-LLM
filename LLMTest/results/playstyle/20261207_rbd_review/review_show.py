"""까닭 없는 움직임 검토: 사례 하나를 글자 판으로 본다(검토하는 쪽이 읽는 용도. 사용자에게 보일 그림은 페이지로 만든다).

사용(LLMTest에서): python results/playstyle/20261207_rbd_review/review_show.py <units jsonl> <판> <상대> <씨앗> <라운드> <유닛 번호> [--turns N]
- 그 유닛 턴의 적 턴 시작 판(유닛 번호까지), 그 적 턴의 적 행동, 그 유닛의 결정 자료(새 룰이면 항별 점수)를 찍는다.
- --turns N이면 그 턴부터 N개 적 턴의 그 유닛 행동도 이어서 찍는다.
"""
from __future__ import annotations

import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

from sim.assets import TerrainKind  # noqa: E402
from sim.main_focus import initial_state  # noqa: E402
from sim.playstyle import replay_steps  # noqa: E402
from sim.render import UNIT_MARK  # noqa: E402
from sim.targeting import Side  # noqa: E402

RESULTS = Path.cwd() / "results" / "sim"
PATTERNS = {"tac": "20261207T101937Z_rbd_tac_g*", "game": "20261202T000516Z_ms_game_g*",
            "tac:reckless": "20261207T101937Z_rbd_reckless_g*", "tac:cautious": "20261207T101937Z_rbd_cautious_g*"}
MARK = {TerrainKind.WALL: "##", TerrainKind.CLIFF: "vv"}


def tag(unit) -> str:
    mark = UNIT_MARK.get(unit.defn.category, "?")
    return f"{mark.upper() if unit.side is Side.PLAYER else mark}{unit.uid}"


def board_lines(state, focus=None) -> list[str]:
    stage = state.board.stage
    grid = {}
    for placement in stage.terrain:
        kind = placement.terrain.kind
        grid[placement.cell] = MARK.get(kind, {"WEAK_GROUND": "~~", "TORNADO": "@@", "HIGH_GROUND": "^^"}.get(kind.name, "??"))
    for cell in state.cliffs:
        grid[cell] = "vv"
    for structure in state.structures.values():
        if structure.alive:
            for cell in structure.cells:
                grid[cell] = "QQ"
    for unit in state.living():
        grid[unit.cell] = tag(unit) + ("*" if focus == unit.uid else "")
    header = "    " + "".join(f"{x:<4}" for x in range(stage.width))
    lines = [header]
    for y in range(stage.height - 1, -1, -1):
        lines.append(f"{y:>2}  " + "".join(f"{grid.get((x, y), '.'):<4}" for x in range(stage.width)))
    return lines


def find_file(enemy: str, stage: str, player: str, seed: int) -> Path:
    name = f"Combat_LD_{stage}__*__{player.replace(':', '-')}__{seed}.json"
    found = sorted(p for folder in sorted(RESULTS.glob(PATTERNS[enemy])) if folder.is_dir()
                   for p in (folder / "battles").glob(name))
    if len(found) != 1:
        raise SystemExit(f"기록이 {len(found)}개입니다: {name}")
    return found[0]


def load_turns(enemy: str, stage: str, player: str, seed: int):
    data = json.loads(find_file(enemy, stage, player, seed).read_text(encoding="utf-8"))
    turns, steps, _ = replay_steps(initial_state(data["record"]), data["actions"][:-1])
    return data["record"], turns


def describe(start, segment) -> list[str]:
    lines = []
    for entry in segment:
        unit = start.units.get(entry.get("uid"))
        if unit is None:
            continue
        if entry["type"] == "move" and entry.get("path"):
            lines.append(f"  {tag(unit)} 이동 {tuple(entry['path'][0])}→{tuple(entry['path'][-1])}")
        elif entry["type"] in ("attack", "self_destruct"):
            hits = []
            for h in entry.get("hits", []):
                target = start.units.get(h["target"]) if h.get("kind", "unit") == "unit" else None
                name = tag(target) if target is not None else "본진"
                hits.append(f"{name}(-{h.get('damage', 0)}{'†' if h.get('killed') else ''})")
            lines.append(f"  {tag(unit)} 공격 조준 {entry.get('aim')} → {', '.join(hits) or '-'}")
        elif entry["type"] in ("knockback", "fall", "pull", "reinforce", "collapse"):
            lines.append(f"  ({entry['type']} {tag(unit)} {entry.get('path') or entry.get('cell') or ''})")
    return lines


def option_line(name: str, option: dict | None) -> str:
    if option is None:
        return f"    {name:<10} 없음"
    terms = option["terms"]
    parts = " ".join(f"{k}{v:+d}" for k, v in terms.items() if v)
    what = ("이동 " if option["move"] else "제자리 ") + str(tuple(option["cell"])) + (f" 공격 {option['aim']}" if option["attack"] else "")
    return (f"    {name:<10} {option['total']:>5}  {what:<32} [{parts}] 닿는 상대 {option['reach']}"
            f"{' 잡힐 수 있음' if option['lethal'] else ''} 함께 {option['shared']} 걸음 {option['steps']}")


def show(rows: list[dict], enemy: str, stage: str, player: str, seed: int, round_: int, uid: int, more: int = 1) -> None:
    record, turns = load_turns(enemy, stage, player, seed)
    mine = [r for r in rows if r["stage"] == stage and r["player"] == player and r["seed"] == seed and r["uid"] == uid]
    index = next(i for i, t in enumerate(turns) if t.round == round_)
    print(f"# {stage} · 적 {enemy} · 상대 {player} · 씨앗 {seed} · 결과 {record['outcome']}({record['rounds']}라운드)")
    for offset in range(more):
        if index + offset >= len(turns):
            break
        turn = turns[index + offset]
        unit = turn.start.units.get(uid)
        print(f"\n## {turn.round}라운드 적 턴 시작 판 (살핀 유닛 {tag(unit) if unit else uid}*)")
        for line in board_lines(turn.start, uid):
            print(line)
        print("  체력: " + " ".join(f"{tag(u)}={u.hp}/{u.max_hp}" for u in turn.start.living()))
        print(" 적 턴 행동:")
        for line in describe(turn.start, turn.segment):
            print(line)
        row = next((r for r in mine if r["round"] == turn.round), None)
        if row is None:
            continue
        print(f" 유닛 턴: {row['from']}→{row['to']} 이동 {row['moved']} 공격 {row['acted']} · 가장 가까운 상대까지 걸음 "
              f"{row['d_from']}→{row['d_to']} · 닿는 상대 {row['thr_from']}→{row['thr_to']} · 잡힐 수 있나 "
              f"{row['kill_from']}→{row['kill_to']} · 안 침 {row['declined']}(제자리에서 {row['declined_still']}) · "
              f"되돌림 {row['undo']} · 움직일 칸 {row['room']}")
        for decision in row.get("decisions") or []:
            print(f"  결정({'이동 뒤' if decision['moved'] else '처음'}, {decision['how']}): 후보 {decision['options']} · "
                  f"최고점 동점 {decision['ties']}개(칸 {decision['tie_cells']}) · 칠 칸 없음 {decision['toward']} · λ {decision['loss_rate']}")
            for name in ("chosen", "stay", "best_attack", "best_still_attack", "best_closer", "best_not_back", "best_moving"):
                print(option_line(name, decision[name]))


def main() -> int:
    sys.stdout.reconfigure(encoding="utf-8")
    path = Path(sys.argv[1])
    rows = [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines()]
    stage, player, seed, round_, uid = sys.argv[2], sys.argv[3], int(sys.argv[4]), int(sys.argv[5]), int(sys.argv[6])
    more = int(sys.argv[sys.argv.index("--turns") + 1]) if "--turns" in sys.argv else 1
    show(rows, rows[0]["enemy"], stage, player, seed, round_, uid, more)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
