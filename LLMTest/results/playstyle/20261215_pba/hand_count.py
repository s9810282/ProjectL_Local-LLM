"""PB-a 손 각본의 판에서 센다: 각본이 시작된 판, 끝까지 간 판, 명령마다 유닛이 실제로 어디에 섰나. 새 판을 두지 않는다.

판 기록(battles/*.json)을 다시 돌려 적 턴의 시작과 끝 판을 얻고, 명령은 tac_play.jsonl에서 읽는다.
"닿는다"는 병종 수준의 도달(sim/tac_ai.class_reach)이다. 턴 끝의 값은 적이 턴을 끝내기 직전의 판에서 잰다.

사용(LLMTest에서): python results/playstyle/20261215_pba/hand_count.py <도장_접두> [--jobs 4]      예: 20261215T021000Z_pba
"""
import argparse
from collections import Counter, defaultdict
import json
from multiprocessing import Pool
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

SIM = Path("results/sim")
BOOKS = ("lure_assault", "regroup_assault", "withdraw_regroup", "guard_base", "guard_or_lure")
KOREAN = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}
END = {"ready": "조건이 됨", "limit": "두 턴이 지남", "cannot": "둘 수 없음", "next": "다른 각본으로 바뀜", "battle": "전투가 끝남"}


def battle(job: tuple[str, str]) -> dict:
    from sim.analysis import distance_field
    from sim.main_focus import initial_state, same_log
    from sim.playstyle import replay_steps
    from sim.rules import Attack
    from sim.state import ActionUse
    from sim.tac_ai import class_reach
    from sim.tac_play import RING
    from sim.targeting import Side
    book, path_text = job
    path = Path(path_text)
    data = json.loads(path.read_text(encoding="utf-8"))
    record = data["record"]
    turns, all_steps, final = replay_steps(initial_state(record), data["actions"][:-1])
    same = same_log(final, data["actions"][-1]["log"])
    player = record["player"].removeprefix("player-")
    rows = {}
    if book != "tac":
        for line in (path.parent.parent / "tac_play.jsonl").read_text(encoding="utf-8").splitlines():
            row = json.loads(line)
            if (row["stage"], row["player"], row["seed"]) == (record["stage"], player, record["seed"]):
                rows[row["round"]] = row
    count = defaultdict(Counter)

    def reached(state) -> dict:
        reaches = class_reach(state, Side.PLAYER)
        return {u.uid: sum(u.cell in reach.cells for reach in reaches) for u in state.living(Side.ENEMY)}

    for turn, steps in zip(turns, all_steps):
        row = rows.get(turn.round)
        word = row["order"].split(" ")[0] if row and row["order"] else "base"
        mine = count[word]
        ready = [u for u in turn.start.living(Side.ENEMY) if u.use is ActionUse.AVAILABLE]
        before, after = reached(turn.start), reached(turn.end)
        left = [u for u in ready if u.uid in after]
        struck = {action.uid for _, action in steps if isinstance(action, Attack)}
        mine["turns"] += 1
        mine["units"] += len(left)
        mine["inBefore"] += sum(before[u.uid] > 0 for u in left)
        mine["inAfter"] += sum(after[u.uid] > 0 for u in left)
        mine["struck"] += len(struck)
        mine["could"] += row["facts"]["canAttack"] if row else 0
        mine["moved"] += sum(turn.end.units[u.uid].cell != u.cell for u in left)
        base = [cell for s in turn.start.structures.values() if s.alive for cell in s.cells]
        home = distance_field(turn.start, base)
        mine["ringBefore"] += sum(home.get(u.cell, 99) <= RING for u in left)
        mine["ringAfter"] += sum(home.get(turn.end.units[u.uid].cell, 99) <= RING for u in left)
        if word == "withdraw":
            gone = [u for u in left if before[u.uid] > 0]
            mine["got_out"] += sum(after[u.uid] == 0 for u in gone)
            mine["was_in"] += len(gone)
            for u in gone:
                step = home.get(turn.end.units[u.uid].cell, 99) - home.get(u.cell, 99)
                mine["closer" if step < 0 else "farther" if step > 0 else "level"] += 1
        if word == "lure":
            others = [u for u in left if u.uid != row["bait"]]
            mine["bait_shown"] += after.get(row["bait"], 0) > 0
            mine["hidden"] += sum(after[u.uid] == 0 for u in others)
            mine["others"] += len(others)
            mine["clean"] += after.get(row["bait"], 0) > 0 and all(after[u.uid] == 0 for u in others)
            came = turn.after.units[row["bait"]].hp < turn.end.units[row["bait"]].hp if row["bait"] in turn.end.units else False
            mine["bait_hit"] += came
    summary = record["planner"]["enemy"].get("play")
    return {"book": book, "path": path_text, "stage": record["stage"], "player": player, "outcome": record["outcome"],
            "rounds": record["rounds"], "same": same, "play": summary, "count": {key: dict(value) for key, value in count.items()}}


def share(part: int, whole: int) -> str:
    return f"{part}/{whole} ({part / whole:.0%})" if whole else "0/0"


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("prefix")
    parser.add_argument("--jobs", type=int, default=4)
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    jobs = [(book, str(path)) for book in ("tac", *BOOKS) for path in sorted(SIM.glob(f"{args.prefix}_{book}_g*/battles/*.json"))]
    with Pool(args.jobs) as pool:
        rows = pool.map(battle, jobs, chunksize=1)
    print(f"# 손 각본의 판 — {args.prefix}\n")
    print(f"판 {len(rows)}개. 다시 돌린 기록이 저장 기록과 같은 판 {sum(row['same'] for row in rows)}개.\n")
    print("## 각본이 시작되고 끝까지 갔나\n")
    print("| 각본 | 판 | 시작된 판 | 끝까지 간 각본이 있는 판 | 시작한 각본 | 끝까지 간 각본 | 명령 턴의 몫 | 20라운드를 다 쓴 판 |\n|---|---|---|---|---|---|---|---|")
    for book in BOOKS:
        mine = [row for row in rows if row["book"] == book]
        plays = [row["play"] for row in mine]
        started, done = sum(p["started"] for p in plays), sum(p["done"] for p in plays)
        turns = sum(p["turns"] for p in plays)
        print(f"| {book} | {len(mine)} | {share(sum(p['started'] > 0 for p in plays), len(mine))} | {share(sum(p['done'] > 0 for p in plays), len(mine))} "
              f"| {started} | {share(done, started)} | {share(turns - sum(p['base'] for p in plays), turns)} "
              f"| {sum(row['outcome'] == 'timeout' for row in mine)} |")
    late = sum(row["outcome"] == "timeout" for row in rows if row["book"] == "tac")
    print(f"| (기준 룰 tac) | {sum(row['book'] == 'tac' for row in rows)} | — | — | — | — | — | {late} |")
    print("\n## 명령이 끝난 까닭\n")
    ends = defaultdict(Counter)
    for row in rows:
        for run in (row["play"] or {}).get("runs", []):
            for step in run["steps"]:
                ends[step["order"].split(" ")[0]][step["end"]] += 1
    print("| 명령 | 둔 횟수 | " + " | ".join(END.values()) + " |\n|---|---|" + "---|" * len(END))
    for word, name in KOREAN.items():
        print(f"| {name} | {sum(ends[word].values())} | " + " | ".join(str(ends[word][key]) for key in END) + " |")
    print("\n## 명령마다 유닛이 선 자리 (행동할 수 있었고 턴 끝까지 산 유닛)\n")
    total = defaultdict(Counter)
    for row in rows:
        for word, value in row["count"].items():
            total["tac" if row["book"] == "tac" else word].update(value)
    print("| 명령 | 적 턴 | 유닛 | 닿는 자리: 턴 시작 → 끝 | 친 유닛 | 움직인 유닛 | 본진 둘레 세 걸음 안: 시작 → 끝 |\n|---|---|---|---|---|---|---|")
    for word, name in (*KOREAN.items(), ("base", "(각본이 없는 턴)"), ("tac", "(기준 룰 tac의 판)")):
        c = total[word]
        if c["units"]:
            rate = lambda key: f"{c[key] / c['units']:.0%}"
            print(f"| {name} | {c['turns']} | {c['units']} | {rate('inBefore')} → {rate('inAfter')} | {rate('struck')} | {rate('moved')} "
                  f"| {rate('ringBefore')} → {rate('ringAfter')} |")
    c = total["assault"]
    print(f"\n- 돌입: 턴이 시작할 때 칠 수 있던 유닛 {c['could']}, 그 턴에 친 유닛 {c['struck']} ({c['struck'] / max(1, c['could']):.0%}). "
          f"각본이 없는 턴은 {total['base']['could']} 가운데 {total['base']['struck']} ({total['base']['struck'] / max(1, total['base']['could']):.0%})")
    c = total["withdraw"]
    print(f"- 후퇴: 닿는 자리에서 시작한 유닛 가운데 벗어난 유닛 {share(c['got_out'], c['was_in'])}. 그 유닛들의 본진까지 걸음: "
          f"가까워짐 {c['closer']}, 그대로 {c['level']}, 멀어짐 {c['farther']}")
    c = total["lure"]
    print(f"- 유인: 미끼가 닿는 자리에 선 턴 {share(c['bait_shown'], c['turns'])}, 나머지 가운데 닿지 않는 자리에 선 유닛 {share(c['hidden'], c['others'])}, "
          f"미끼만 닿고 나머지는 모두 숨은 턴 {share(c['clean'], c['turns'])}, 이어진 플레이어 턴에 미끼가 맞은 턴 {share(c['bait_hit'], c['turns'])}")
    print("\n## 눈 점검에 쓸 판 (미리 정한 법: 상대 plan8:c1, 스테이지 번호 순서, 끝까지 간 첫 두 판. 모자라면 시작된 판)\n")
    for book in BOOKS:
        mine = sorted((row for row in rows if row["book"] == book and row["player"] == "plan8:c1"), key=lambda row: row["stage"])
        done = [row for row in mine if row["play"]["done"]]
        rest = [row for row in mine if row["play"]["started"] and not row["play"]["done"]]
        print(f"- {book}: " + ", ".join(f"{row['stage'].replace('Combat_LD_', '')}({row['outcome']}, {row['rounds']}라운드)" for row in (done + rest)[:2]))


if __name__ == "__main__":
    main()
