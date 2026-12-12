"""여러 턴 계획 설계(docs/2026-12-11-commander-multi-turn-plan-design.md)의 근거를 저장된 기록에서 센다.

읽기만 한다. LLM을 부르지 않고 새 판을 두지 않는다. 9B 지휘관의 본 측정(씨앗 26~33, 360판)의 기록을 쓴다.

  room   판마다 적 턴이 몇 개인가, 처음 몇 턴이 "칠 수 없다"인가(계획이 들어갈 자리)
  first  첫 적 턴은 설정이 달라도 같은 판에서 시작한다. 기준 · 무모 · 신중이 그 턴을 얼마나 다르게 두는가

사용(LLMTest에서): python results/playstyle/20261211_cmdplan/room_count.py
"""
from collections import Counter, defaultdict
import json
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.playstyle import replay_steps  # noqa: E402
from sim.main_focus import initial_state  # noqa: E402
from sim.state import ActionUse  # noqa: E402
from sim.targeting import Side  # noqa: E402

SIM = Path("results/sim")
LLM = "20261210T102530Z_cmd9bm_llm"
RULES = {"기준": "20261210T121300Z_cmd9bm_tac", "무모": "20261210T121300Z_cmd9bm_reck", "신중": "20261210T121300Z_cmd9bm_caut"}


def command_rows(prefix: str) -> dict:
    groups = defaultdict(list)
    for folder in sorted(p for p in SIM.glob(prefix + "_g*") if p.is_dir()):
        for line in (folder / "tac_cmd.jsonl").read_text(encoding="utf-8").splitlines():
            row = json.loads(line)
            groups[(row["stage"], row["player"], row["seed"])].append(row)
    return {key: sorted(rows, key=lambda r: r["round"]) for key, rows in sorted(groups.items())}


def share(part: int, whole: int) -> str:
    return f"{part}/{whole} ({part / whole:.1%})" if whole else "0/0"


def room() -> None:
    battles = command_rows(LLM)
    turns = sorted(len(rows) for rows in battles.values())
    print(f"## 계획이 들어갈 자리 (9B 지휘관의 본 측정 {len(battles)}판, 적 턴 {sum(turns)}개)\n")
    print(f"- 판당 적 턴: 평균 {sum(turns) / len(turns):.1f}, 가운데값 {turns[len(turns) // 2]}, "
          f"3턴 이상인 판 {share(sum(n >= 3 for n in turns), len(turns))}, 5턴 이상 {share(sum(n >= 5 for n in turns), len(turns))}")
    opening = Counter()
    idle_runs = Counter()
    share_first = Counter()
    by_stage = defaultdict(list)
    for (stage, _, _), rows in battles.items():
        can = [row["situation"]["thisTurn"]["canAttack"] for row in rows]
        lead = next((i for i, n in enumerate(can) if n > 0), len(can))
        opening[lead] += 1
        by_stage[stage].append(lead)
        run = 0
        for n in can + [1]:
            if n == 0:
                run += 1
            elif run:
                idle_runs[run] += 1
                run = 0
        own = rows[0]["situation"]["own"]["units"]
        share_first["none" if can[0] == 0 else "part" if can[0] * 3 < own * 2 else "most"] += 1
    total = len(battles)
    print("- 첫 적 턴에 칠 수 있는 우리 유닛: 하나도 없음 " + share(share_first["none"], total)
          + " · 셋에 둘이 안 됨 " + share(share_first["part"], total) + " · 셋에 둘 이상 " + share(share_first["most"], total))
    print("- 처음부터 '칠 수 없다'가 이어진 적 턴 수 → 판: " + ", ".join(f"{k}턴 {v}판" for k, v in sorted(opening.items())))
    print("- 판 도중까지 합쳐 '칠 수 없다'가 이어진 길이 → 횟수: " + ", ".join(f"{k}턴 {v}번" for k, v in sorted(idle_runs.items())))
    long = [stage.replace("Combat_LD_", "") for stage, leads in sorted(by_stage.items()) if min(leads) >= 2]
    counts = defaultdict(list)
    for (stage, _, _), rows in battles.items():
        counts[stage.replace("Combat_LD_", "")].append(len(rows))
    print("- 스테이지마다 적 턴 수의 가운데값(24판씩): " + ", ".join(
        f"{stage} {statistics.median(values):g}" for stage, values in sorted(counts.items())))
    print("- 24판 모두 처음 두 턴 이상 칠 수 없는 스테이지: " + (", ".join(long) or "없음"))
    print()


def first_turn(path: Path) -> dict:
    """첫 적 턴: 시작 판의 열쇠, 유닛마다 (끝난 칸, 친 조준), 턴이 끝난 판의 값."""
    data = json.loads(path.read_text(encoding="utf-8"))
    turns, steps, _ = replay_steps(initial_state(data["record"]), data["actions"][:-1])
    turn = turns[0]
    start = turn.start
    key = json.dumps([(u.uid, u.cell, u.hp) for u in sorted(start.living(), key=lambda u: u.uid)])
    ready = [u.uid for u in start.living(Side.ENEMY) if u.use is ActionUse.AVAILABLE]
    attacks = {}
    for state, action in steps[0]:
        if hasattr(action, "aim"):
            attacks[action.uid] = action.aim
    ends = {uid: turn.end.units[uid].cell for uid in ready if turn.end.units[uid].alive}
    foes = [u.cell for u in turn.end.living(Side.PLAYER)]
    foes0 = [u.cell for u in start.living(Side.PLAYER)]

    def gap(cell, cells):
        return min(abs(cell[0] - c[0]) + abs(cell[1] - c[1]) for c in cells)

    moved = {uid: gap(start.units[uid].cell, foes0) - gap(cell, foes0) for uid, cell in ends.items()} if foes0 else {}
    return {"key": key, "ready": ready, "attacks": attacks, "ends": ends, "moved": moved,
            "can": None, "foes": len(foes)}


def first() -> None:
    from sim.rules import reachable  # noqa: F401  (엔진이 읽히는지 먼저 본다)
    command = command_rows(LLM)
    found = {name: {} for name in RULES}
    for name, prefix in RULES.items():
        for folder in sorted(p for p in SIM.glob(prefix + "_g*") if p.is_dir()):
            for path in sorted((folder / "battles").glob("*.json")):
                stage, _, player, seed = path.stem.split("__")
                found[name][(stage, player, int(seed))] = first_turn(path)
    keys = sorted(set.intersection(*(set(rows) for rows in found.values())))
    same_start = [key for key in keys if len({found[name][key]["key"] for name in RULES}) == 1]
    print(f"## 첫 적 턴을 작전마다 얼마나 다르게 두는가 (같은 판에서 시작한 {len(same_start)}/{len(keys)}판)\n")
    groups = {"모든 판": same_start, "칠 수 없는 첫 턴": [], "칠 수 있는 첫 턴": []}
    for stage, player, seed in same_start:
        row = command[(stage, player.replace("-", ":"), seed)][0]
        groups["칠 수 없는 첫 턴" if row["situation"]["thisTurn"]["canAttack"] == 0 else "칠 수 있는 첫 턴"].append((stage, player, seed))
    print("| 판 | 판 수 | 작전 | 친 유닛 / 행동할 수 있는 유닛 | 상대 쪽으로 간 칸(유닛 평균) | 기준과 끝난 칸이 다른 유닛 | 기준과 첫 턴이 통째로 같은 판 |")
    print("|---|---|---|---|---|---|---|")
    for label, chosen in groups.items():
        for name in RULES:
            hit = ready = moved = count = differ = compared = same = 0
            for key in chosen:
                mine, base = found[name][key], found["기준"][key]
                ready += len(mine["ready"])
                hit += len(mine["attacks"])
                moved += sum(mine["moved"].values())
                count += len(mine["moved"])
                both = set(mine["ends"]) & set(base["ends"])
                compared += len(both)
                differ += sum(mine["ends"][uid] != base["ends"][uid] for uid in both)
                same += mine["ends"] == base["ends"] and mine["attacks"] == base["attacks"]
            print(f"| {label} | {len(chosen)} | {name} | {share(hit, ready)} | {moved / count if count else 0:.2f} | "
                  f"{'—' if name == '기준' else share(differ, compared)} | {'—' if name == '기준' else share(same, len(chosen))} |")
    print()


if __name__ == "__main__":
    room()
    first()
