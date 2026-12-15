"""PB-a의 옛 출력 확인: 각본이 빈 묶음이면 기준 룰 tac과 수가 같은가, 있던 정책 이름들의 수가 그대로인가.

저장된 판 기록을 지금 코드로 다시 두어 행동 하나까지 견준다. 새 판을 재는 것이 아니다. LLM은 쓰지 않는다.
- 빈 묶음 · 조건이 절대 맞지 않는 묶음: 9B 본 측정(2026-12-10)의 tac 기록, 씨앗 26 × 상대 셋 × 스테이지 열다섯 = 45판씩
- 있던 이름들: 저장 기록마다 스테이지 열다섯(있는 것만) × 상대 rush · plan8:c1 × 씨앗 하나

사용(LLMTest에서): python results/playstyle/20261215_pba/old_output.py [--jobs 4]
"""
import argparse
import json
from multiprocessing import Pool
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

SIM = Path("results/sim")
TAC = "20261210T121300Z_cmd9bm_tac_g*"
EMPTY = {"aim": "빈 묶음", "plays": []}
# 사실은 적 턴마다 읽지만 한 번도 맞지 않는다(라운드는 1 ~ 20, 두 조건이 서로 어긋난다)
NEVER = {"aim": "맞지 않는 묶음", "plays": [{"when": [["round", "<=", 1], ["round", ">=", 2]], "plan": [{"order": "withdraw", "ready": 4}]}]}
BOOKS = {"빈 묶음": EMPTY, "맞지 않는 묶음": NEVER}
# 보이는 이름 → (폴더 무늬, 적 이름, 씨앗, 상대들)
BOTH, THREE = ("rush", "plan8-c1"), ("rush", "plan8-c1", "plan8-r0-c1")
RUNS = {
    "빈 묶음": (TAC, "tac", 26, THREE),
    "맞지 않는 묶음": (TAC, "tac", 26, THREE),
    "tac": (TAC, "tac", 26, BOTH),
    "tac:reckless": ("20261210T121300Z_cmd9bm_reck_g*", "tac:reckless", 26, BOTH),
    "tac:cautious": ("20261210T121300Z_cmd9bm_caut_g*", "tac:cautious", 26, BOTH),
    "tac:cmd:rule3": ("20261210T121300Z_cmd9bm_rule_g*", "tac:cmd:rule3", 26, BOTH),
    "tac:cmd:table": ("20261210T121300Z_cmd9bm_table_g*", "tac:cmd:table", 26, BOTH),
    "tac:cmd:rand": ("20261210T121300Z_cmd9bm_rand_g*", "tac:cmd:rand", 26, BOTH),
    "tac:band100:rule:reckless": ("20261208T160916Z_rbe3_rreck_g*", "tac:band100:rule:reckless", 24, BOTH),
    "tac:plan:rule": ("20261211T123901Z_mtb_ref_g*", "tac:plan:rule", 141, BOTH),
    "tac:plan:fix:hold-P1": ("20261211T121102Z_mta_hold", "tac:plan:fix:hold-P1", 139, BOTH),
    "game": ("20261210T121300Z_cmd9bm_game_g*", "game", 26, BOTH),
}


def again(job: tuple[str, str, str]) -> dict:
    label, name, path = job
    from sim.assets import GameAssets
    from sim.enemy import make_enemy_policy
    from sim.player import make_player_policy
    from sim.run import run_battle
    from sim.tac_play import TacPlayPolicy
    data = json.loads(Path(path).read_text(encoding="utf-8"))
    record = data["record"]
    assets = GameAssets()
    policy = TacPlayPolicy(BOOKS[label], label="tac:play:check") if label in BOOKS else make_enemy_policy(name)
    if label.startswith("tac:cmd:"):
        # 지휘관의 난수(rand)와 스테이지 표(table)는 판 이름을 읽는다(sim/run.py가 실행 폴더와 함께 알려 준다). 폴더 없이 이름만 준다
        policy._stage, policy._player = record["stage"], record["player"].removeprefix("player-")
    found, actions = run_battle(assets.stage(record["stage"]), assets, make_player_policy(record["player"].removeprefix("player-")),
                                policy, int(record["seed"]), 20, True)
    same = json.loads(json.dumps(actions)) == data["actions"] and (found.outcome, found.rounds) == (record["outcome"], record["rounds"])
    turns = found.planner["enemy"]["play"]["turns"] if label in BOOKS else None
    started = found.planner["enemy"]["play"]["started"] if label in BOOKS else None
    moves = sum(entry.get("side") == "enemy" and entry["action"]["type"] != "end_turn" for entry in actions[:-1])
    return {"label": label, "path": path, "same": same, "moves": moves, "turns": turns, "started": started}


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--jobs", type=int, default=4)
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    jobs = []
    for label, (pattern, name, seed, players) in RUNS.items():
        found = [str(path) for player in players
                 for path in sorted(SIM.glob(f"{pattern}/battles/*__{name.replace(':', '-')}__{player}__{seed}.json"))]
        if not found:
            raise SystemExit(f"저장 기록을 찾지 못했습니다: {label}")
        jobs += [(label, name, path) for path in found]
    with Pool(args.jobs) as pool:
        rows = pool.map(again, jobs, chunksize=1)
    print("# 옛 출력 확인 — 저장된 판 기록과 지금 코드의 수(행동 하나까지)\n")
    print("| 설정 | 견준 저장 기록 | 판 | 수가 모두 같음 | 적이 둔 수 | 시작한 각본 |\n|---|---|---|---|---|---|")
    for label, (pattern, name, seed, _) in RUNS.items():
        mine = [row for row in rows if row["label"] == label]
        started = sum(row["started"] for row in mine) if label in BOOKS else "—"
        print(f"| {label} | {name}, 씨앗 {seed} | {len(mine)} | {sum(row['same'] for row in mine)} | {sum(row['moves'] for row in mine)} | {started} |")
    for row in rows:
        if not row["same"]:
            print("- 다름:", row["label"], row["path"])


if __name__ == "__main__":
    main()
