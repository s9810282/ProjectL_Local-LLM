"""여러 턴 계획의 판을 저장한 답만으로 다시 두어 수가 저장 기록과 같은지 본다. 실행기를 띄우지 않는다. 승패는 찍지 않는다.

사용(LLMTest에서): LLM_RUNNER_CONFIG=config/llm_runner.9b.json python results/playstyle/20261211_cmdplan/plan_replay.py <접두> [--jobs 4]
"""
import argparse
import json
from multiprocessing import Pool
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))


def replay(path: str) -> dict:
    from sim.assets import GameAssets
    from sim.llm_policy import AnswerCache, LlamaLibRunner
    from sim.player import make_player_policy
    from sim.run import run_battle
    from sim.tac_llm import cache_path
    from sim.tac_plan import planner_from_name

    class CacheOnly(LlamaLibRunner):
        missed = 0

        def ask(self, system, user, schema):
            CacheOnly.missed += 1
            return {"ok": False, "kind": "runner", "error": "저장한 답에 없다", "ms": 0}

    data = json.loads(Path(path).read_text(encoding="utf-8"))
    record = data["record"]
    runner = CacheOnly()
    policy = planner_from_name(record["enemy"].removeprefix("enemy-"), runner=runner, cache=AnswerCache(cache_path(runner.identity)))
    assets = GameAssets()
    again, actions = run_battle(assets.stage(record["stage"]), assets, make_player_policy(record["player"].removeprefix("player-")),
                                policy, int(record["seed"]), 20, True)
    same = json.loads(json.dumps(actions)) == data["actions"] and (again.outcome, again.rounds) == (record["outcome"], record["rounds"])
    return {"path": path, "same": same, "missed": CacheOnly.missed, "cached": policy.plan_stats["cached"]}


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("prefix")
    parser.add_argument("--jobs", type=int, default=4)
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    sim = Path("results/sim")
    folders = [sim / args.prefix] if (sim / args.prefix).is_dir() else sorted(p for p in sim.glob(args.prefix + "_g*") if p.is_dir())
    paths = sorted(str(p) for folder in folders for p in (folder / "battles").glob("*.json"))
    with Pool(args.jobs) as pool:
        rows = pool.map(replay, paths, chunksize=1)
    print(f"{args.prefix}: 저장한 답만으로 다시 둔 수가 저장 기록과 같음 {sum(r['same'] for r in rows)}/{len(rows)} · "
          f"저장한 답에서 읽은 요청 {sum(r['cached'] for r in rows)} · 저장한 답에 없던 요청 {sum(r['missed'] for r in rows)}")
    for row in rows:
        if not row["same"]:
            print("  다름:", row["path"])


if __name__ == "__main__":
    main()
