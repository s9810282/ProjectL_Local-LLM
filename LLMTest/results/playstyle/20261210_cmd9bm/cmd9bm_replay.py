"""9B 지휘관 본 측정의 기록 확인: LLM 지휘관의 판을 **저장한 답만으로** 다시 두어 수가 저장 기록과 같은지 본다.

유닛별 구조의 도구(results/playstyle/20261208_rbe/rbe_replay.py)와 같은 방식이고, 정책만 지휘관(sim/tac_cmd.py)이다.
실행기를 띄우지 않는다. 저장한 답에 없는 화면이 나오면 그 요청은 실패로 돌아가 기준 작전이 놓이고, 그 수를 센다
(0이어야 한다. 0이 아니면 측정 때의 답이 저장되지 않았거나 화면이 달라진 것이다).
값은 찍지 않는다. 찍는 것은 판 수, 수가 같은 판 수, 저장한 답에 없던 요청 수뿐이다.

사용(LLMTest에서): LLM_RUNNER_CONFIG=<측정 때의 실행기 설정> python results/playstyle/20261210_cmd9bm/cmd9bm_replay.py <접두> [--jobs 4]
  접두 = results/sim 아래 폴더 이름의 앞부분(접두_g* 폴더의 battles/*.json을 모두 다시 둔다).
"""
import argparse
import json
from multiprocessing import Pool
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))

SIM = Path("results/sim")


def replay(path_text: str) -> dict:
    from sim.assets import GameAssets
    from sim.llm_policy import AnswerCache, LlamaLibRunner
    from sim.player import make_player_policy
    from sim.run import run_battle
    from sim.tac_cmd import commander_from_name
    from sim.tac_llm import cache_path

    class CacheOnly(LlamaLibRunner):
        """실행기를 띄우지 않는다. 저장한 답에 없는 요청은 실패로 돌려주고 센다."""
        missed = 0

        def ask(self, system, user, schema):
            CacheOnly.missed += 1
            return {"ok": False, "kind": "runner", "error": "저장한 답에 없다", "ms": 0}

    data = json.loads(Path(path_text).read_text(encoding="utf-8"))
    record = data["record"]
    runner = CacheOnly()
    policy = commander_from_name(record["enemy"].removeprefix("enemy-"), runner=runner,
                                 cache=AnswerCache(cache_path(runner.identity)))
    assets = GameAssets()
    again, actions = run_battle(assets.stage(record["stage"]), assets,
                                make_player_policy(record["player"].removeprefix("player-")), policy, int(record["seed"]),
                                20, True)
    same = (json.loads(json.dumps(actions)) == data["actions"]
            and (again.outcome, again.rounds) == (record["outcome"], record["rounds"]))
    return {"path": path_text, "same": same, "missed": CacheOnly.missed, "cached": policy.cmd_stats["cached"],
            "model": runner.identity["model"]}


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("prefix")
    parser.add_argument("--jobs", type=int, default=4)
    args = parser.parse_args()
    sys.stdout.reconfigure(encoding="utf-8")
    folders = [SIM / args.prefix] if (SIM / args.prefix).is_dir() else sorted(SIM.glob(args.prefix + "_g*"))
    paths = sorted(str(p) for folder in folders if folder.is_dir() for p in (folder / "battles").glob("*.json"))
    if not paths:
        raise SystemExit(f"판 기록이 없습니다: results/sim/{args.prefix}_g*")
    with Pool(args.jobs) as pool:
        rows = pool.map(replay, paths)
    different = [row["path"] for row in rows if not row["same"]]
    print(f"{args.prefix}: 판 {len(rows)}개 · 저장한 답만으로 다시 둔 수가 저장 기록과 같음 {len(rows) - len(different)}/{len(rows)} · "
          f"저장한 답에서 읽은 요청 {sum(row['cached'] for row in rows)} · 저장한 답에 없던 요청 {sum(row['missed'] for row in rows)} · "
          f"모델 {rows[0]['model'][:19]}")
    for path in different[:10]:
        print("  다름:", path)


if __name__ == "__main__":
    main()
