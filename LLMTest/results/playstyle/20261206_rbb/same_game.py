"""옛 출력이 그대로인가(계획 TP-18): sim/enemy/__init__.py에 tac 갈래를 더한 뒤에도 복제(game)가 같은 수를 두는지 본다.

판마다 하나(상대 plan8:c1, 씨앗 0)를 다시 돌려, 12-02 기록(results/sim/20261202T000516Z_ms_game_g*)의 행동·사건 기록과
한 줄씩 맞댄다. 12-04 가름 실험(RA-0)과 같은 방법이다. 결과 폴더를 만들지 않고 메모리에서 견준다.

사용(LLMTest에서): python results/playstyle/20261206_rbb/same_game.py
"""
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import DEFAULT_STAGES, run_battle  # noqa: E402

PREFIX, PLAYER, SEED = "20261202T000516Z_ms_game", "plan8:c1", 0


def main():
    assets = GameAssets()
    saved = {}
    for folder in sorted(Path("results/sim").glob(PREFIX + "_g*")):
        if folder.is_dir():
            for path in (folder / "battles").glob(f"*__game__{PLAYER.replace(':', '-')}__{SEED}.json"):
                saved[path.stem.split("__")[0]] = path
    same = 0
    for stage in DEFAULT_STAGES:
        record, actions = run_battle(assets.stage(stage), assets, make_player_policy(PLAYER), make_enemy_policy("game"),
                                     SEED, keep_actions=True)
        old = json.loads(saved[stage].read_text(encoding="utf-8"))
        new_actions = json.loads(json.dumps(actions))
        equal = new_actions == old["actions"] and record.outcome == old["record"]["outcome"]
        same += equal
        print(f"{stage}: {'같음' if equal else '다름'} (행동 {len(new_actions) - 1}개, {record.outcome}, r{record.rounds})")
    print(f"\n{same}/{len(DEFAULT_STAGES)}판이 12-02 기록과 같다")
    return 0 if same == len(DEFAULT_STAGES) else 1


if __name__ == "__main__":
    raise SystemExit(main())
