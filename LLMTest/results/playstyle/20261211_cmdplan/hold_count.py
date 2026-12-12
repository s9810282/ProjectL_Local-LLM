"""자리 지키기 명령 둘(wait = 제자리, hold = 대열 좁히기)이 유닛을 어떻게 움직이는가를 같은 판에서 센다.

읽기만 한다. LLM을 부르지 않는다. 기준 tac의 본 측정 기록(씨앗 26~29, 적 턴이 많은 스테이지 열)의 첫 적 턴과 둘째 적 턴 시작 판에서,
그 턴 하나를 명령마다 끝까지 둬 본다(플레이어 턴은 두지 않는다).

사용(LLMTest에서): python results/playstyle/20261211_cmdplan/hold_count.py
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")

from focus_count import PREFIX, SEEDS, SIM, STAGES  # noqa: E402
from sim.analysis import distance_field  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.main_focus import initial_state  # noqa: E402
from sim.playstyle import replay_steps  # noqa: E402
from sim.rules import Attack, EndTurn, apply  # noqa: E402
from sim.state import ActionUse  # noqa: E402
from sim.targeting import Side  # noqa: E402

NAMES = {"기준": "tac", "제자리(wait)": "tac:plan:fix:wait", "대열 좁히기(hold)": "tac:plan:fix:hold"}


def mean(values: list) -> float:
    return sum(values) / len(values) if values else 0.0


def spread(state, uids) -> float | None:
    """우리 유닛 둘씩의 걸음 거리 평균(길이 없는 쌍은 빼고)."""
    cells = [state.units[uid].cell for uid in uids if state.units[uid].alive]
    found = [field[b] for i, a in enumerate(cells) for field in (distance_field(state, [a]),) for b in cells[i + 1:] if b in field]
    return mean(found) if found else None


def main() -> None:
    found = {name: Counter() for name in NAMES}
    before, after = {name: [] for name in NAMES}, {name: [] for name in NAMES}
    boards = 0
    for path in sorted(p for folder in SIM.glob(PREFIX + "_g*") if folder.is_dir() for p in (folder / "battles").glob("*.json")):
        stage, _, _, seed = path.stem.split("__")
        if stage[-3:] not in STAGES or int(seed) not in SEEDS:
            continue
        data = json.loads(path.read_text(encoding="utf-8"))
        turns, _, _ = replay_steps(initial_state(data["record"]), data["actions"][:-1])
        for turn in turns[:2]:
            start = turn.start
            uids = [u.uid for u in start.living(Side.ENEMY) if u.use is ActionUse.AVAILABLE]
            if len(uids) < 2:
                continue
            boards += 1
            foes = [u.cell for u in start.living(Side.PLAYER)]
            depth = distance_field(start, foes)
            for name, enemy in NAMES.items():
                policy = make_enemy_policy(enemy)
                policy.begin_battle(int(seed))
                state, hits = start, set()
                while state.outcome is None:
                    action = policy.act(state)
                    if isinstance(action, EndTurn):
                        break
                    if isinstance(action, Attack):
                        hits.add(action.uid)
                    state = apply(state, action)
                count = found[name]
                count["attacked"] += len(hits)
                for uid in uids:
                    old, new = start.units[uid].cell, state.units[uid].cell
                    if not state.units[uid].alive or old not in depth or new not in depth:
                        continue
                    count["units"] += 1
                    count["moved"] += old != new
                    count["nearer"] += depth[new] < depth[old]
                    count["away"] += depth[new] > depth[old]
                    total = lambda cell: sum(abs(cell[0] - f[0]) + abs(cell[1] - f[1]) for f in foes)
                    count["back"] += total(new) > total(old)
                a, b = spread(start, uids), spread(state, uids)
                if a is not None and b is not None:
                    before[name].append(a)
                    after[name].append(b)
    print(f"## 자리 지키기 명령 둘이 유닛을 어떻게 움직이나 (기준 tac 기록의 첫째 · 둘째 적 턴 시작 판 {boards}개)\n")
    print("| 명령 | 유닛 | 움직임 | 상대에게 가까워짐 | 상대에게서 멀어짐 | 상대 유닛들까지의 거리 합이 늚 | 친 유닛 | 우리 유닛끼리의 걸음 평균(턴 앞 → 뒤) |")
    print("|---|---|---|---|---|---|---|---|")
    for name in NAMES:
        count, n = found[name], found[name]["units"]
        print(f"| {name} | {n} | {count['moved'] / n:.1%} | {count['nearer'] / n:.1%} | {count['away'] / n:.1%} | {count['back'] / n:.1%} | {count['attacked'] / n:.1%} | "
              f"{mean(before[name]):.2f} → {mean(after[name]):.2f} |")


if __name__ == "__main__":
    main()
