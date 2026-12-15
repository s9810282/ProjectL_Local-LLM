"""돌입 턴에서 칠 수 있던 유닛이 쳤나 — 유닛 순서를 고치기 전(pba)과 뒤(pba2)를 견준다. 새 판을 두지 않는다.

턴이 시작할 때 이번 턴에 칠 수 있던 유닛(수는 사실 canAttack과 같다)과 그 턴에 실제로 친 유닛을 맞댄다.
못 친 까닭은 그 유닛이 마지막으로 움직이기 직전의 판에서 본다: 그때는 이미 칠 수 없었나(앞 유닛의 수가 막았거나 대상이 쓰러졌다).

사용(LLMTest에서): python results/playstyle/20261215_pba/assault_count.py <도장_접두> [<도장_접두> …] [--jobs 4]
"""
import argparse
from collections import Counter
import json
from multiprocessing import Pool
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

SIM = Path("results/sim")
BOOKS = ("lure_assault", "regroup_assault", "withdraw_regroup", "guard_or_lure")


def battle(path_text: str) -> Counter:
    from sim.main_focus import initial_state
    from sim.playstyle import replay_steps
    from sim.rules import Attack
    from sim.state import ActionUse
    from sim.tac_ai import TacPolicy, _Context, class_reach
    from sim.targeting import Side
    path = Path(path_text)
    data = json.loads(path.read_text(encoding="utf-8"))
    record = data["record"]
    key = (record["stage"], record["player"].removeprefix("player-"), record["seed"])
    rows = [json.loads(line) for line in (path.parent.parent / "tac_play.jsonl").read_text(encoding="utf-8").splitlines()]
    assault = {row["round"]: row for row in rows if (row["stage"], row["player"], row["seed"]) == key and row["order"] == "assault"}
    turns, all_steps, _ = replay_steps(initial_state(record), data["actions"][:-1])
    base, count = TacPolicy(), Counter()
    for turn, steps in zip(turns, all_steps):
        if turn.round not in assault:
            continue
        reaches = class_reach(turn.start, Side.PLAYER)
        could = {u.uid for u in turn.start.living(Side.ENEMY) if u.use is ActionUse.AVAILABLE
                 and any(o.allowed and o.facts["hits"] for o in base.options(_Context(base, turn.start, u, reaches)))}
        assert len(could) == assault[turn.round]["facts"]["canAttack"]
        struck = {action.uid for _, action in steps if isinstance(action, Attack)}
        count["turns"] += 1
        count["could"] += len(could)
        count["did"] += len(could & struck)
        count["nobody"] += bool(could) and not struck
        count["able_turns"] += bool(could)
        count["late"] += len(struck - could)
        for uid in could - struck:
            count["missed_" + turn.start.units[uid].defn.category.name] += 1
    return count


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("prefixes", nargs="+")
    parser.add_argument("--jobs", type=int, default=4)
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    print("| 판 | 돌입 턴 | 칠 수 있던 유닛 | 그 가운데 친 유닛 | 칠 수 있었는데 아무도 안 친 턴 | 못 친 유닛(포병 · 기병 · 메인 · 중장) |\n|---|---|---|---|---|---|")
    for prefix in args.prefixes:
        paths = [str(path) for book in BOOKS for path in sorted(SIM.glob(f"{prefix}_{book}_g*/battles/*.json"))]
        with Pool(args.jobs) as pool:
            c = sum(pool.map(battle, paths, chunksize=1), Counter())
        missed = " · ".join(str(c["missed_" + name]) for name in ("CANNON", "RIDER", "MAIN", "HEAVY"))
        print(f"| {prefix} ({len(paths)}판) | {c['turns']} | {c['could']} | {c['did']} ({c['did'] / c['could']:.0%}) "
              f"| {c['nobody']}/{c['able_turns']} | {missed} |")


if __name__ == "__main__":
    main()
