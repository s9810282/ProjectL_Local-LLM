"""MT-a의 옛 출력 확인: 여러 턴 계획을 더한 뒤에도 지금 있는 정책의 수가 바뀌지 않았는가.

9B 본 측정(2026-12-10)의 저장 기록에서 씨앗 26 × 상대 rush · plan8:c1 × 스테이지 열다섯을 지금 코드로 다시 두어 행동 하나까지 견준다.
기준 · 무모 · 신중은 그대로 두고, 9B 지휘관은 저장한 답만으로 둔다(실행기를 띄우지 않는다. 저장한 답에 없는 요청은 0이어야 한다).

사용(LLMTest에서): LLM_RUNNER_CONFIG=config/llm_runner.9b.json python results/playstyle/20261211_cmdplan/old_output.py [--jobs 4]
"""
import argparse
import importlib.util
import json
from multiprocessing import Pool
import os
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

SIM = Path("results/sim")
RUNS = {"tac": "20261210T121300Z_cmd9bm_tac", "tac:reckless": "20261210T121300Z_cmd9bm_reck",
        "tac:cautious": "20261210T121300Z_cmd9bm_caut", "tac:cmd:llm(9B)": "20261210T102530Z_cmd9bm_llm"}
SEED = 26
PLAYERS = ("rush", "plan8-c1")


def again(job: tuple[str, str]) -> dict:
    name, path = job
    if name.startswith("tac:cmd"):
        spec = importlib.util.spec_from_file_location("cmd9bm_replay", "results/playstyle/20261210_cmd9bm/cmd9bm_replay.py")
        tool = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(tool)
        row = tool.replay(path)
        return {"name": name, "path": path, "same": row["same"], "missed": row["missed"]}
    from sim.assets import GameAssets
    from sim.enemy import make_enemy_policy
    from sim.player import make_player_policy
    from sim.run import run_battle
    data = json.loads(Path(path).read_text(encoding="utf-8"))
    record = data["record"]
    assets = GameAssets()
    found, actions = run_battle(assets.stage(record["stage"]), assets, make_player_policy(record["player"].removeprefix("player-")),
                                make_enemy_policy(name), int(record["seed"]), 20, True)
    same = json.loads(json.dumps(actions)) == data["actions"] and (found.outcome, found.rounds) == (record["outcome"], record["rounds"])
    return {"name": name, "path": path, "same": same, "missed": 0}


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--jobs", type=int, default=4)
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    if "9b" not in os.environ.get("LLM_RUNNER_CONFIG", ""):
        raise SystemExit("LLM_RUNNER_CONFIG에 9B 설정을 주세요")
    jobs = [(name, str(path)) for name, prefix in RUNS.items() for player in PLAYERS
            for path in sorted(SIM.glob(f"{prefix}_g*/battles/*__{player}__{SEED}.json"))]
    with Pool(args.jobs) as pool:
        rows = pool.map(again, jobs, chunksize=1)
    print(f"# 옛 출력 확인 — 9B 본 측정의 저장 기록(씨앗 {SEED}, 상대 rush · plan8:c1, 스테이지 15)과 지금 코드의 수\n")
    print("| 설정 | 판 | 수가 모두 같음 | 저장한 답에 없던 요청 |\n|---|---|---|---|")
    for name in RUNS:
        mine = [row for row in rows if row["name"] == name]
        print(f"| {name} | {len(mine)} | {sum(row['same'] for row in mine)} | {sum(row['missed'] for row in mine)} |")
    for row in rows:
        if not row["same"]:
            print("- 다름:", row["path"])


if __name__ == "__main__":
    main()
