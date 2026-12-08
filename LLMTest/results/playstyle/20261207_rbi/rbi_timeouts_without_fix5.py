"""RB-i(씨앗 8~15)에서 시간 초과가 난 판을 고침 5(계획 TP-32) 없이 다시 돌려 본다. 보고이고 판정이 아니다.

고침 5를 끄는 법: 칠 수 있는 칸이 없는 유닛의 걸음 지도를 기다리는 칸이 아니라 상대 유닛의 칸에서 퍼뜨린다(고치기 전과 같다).
코드는 고치지 않고 이 실행 안에서만 `_Context._waiting_cells`를 바꿔 낀다.
바꿔 낀 것이 고치기 전과 같은지 먼저 확인한다: 무모 · P33 · plan8:r0:c1 · 씨앗 2는 고침 4 뒤에 시간 초과였다(계획 §7.7).

사용(LLMTest에서): python results/playstyle/20261207_rbi/rbi_timeouts_without_fix5.py
"""
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim import tac_ai  # noqa: E402
from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import run_battle  # noqa: E402

CHECK = ("tac:reckless", "P33", "plan8:r0:c1", 2)
CASES = [("tac", "P32", "plan8:c1", 13), ("tac", "P33", "plan8:c1", 8),
         ("tac:reckless", "P26", "plan8:c1", 10), ("tac:reckless", "P34", "plan8:c1", 11),
         ("tac:cautious", "P30", "rush", 15), ("tac:cautious", "P30", "plan8:c1", 12),
         ("tac:cautious", "P33", "plan8:c1", 14)]


def run(assets, enemy, stage, player, seed):
    record, _ = run_battle(assets.stage("Combat_LD_" + stage), assets, make_player_policy(player),
                           make_enemy_policy(enemy), seed)
    return record


def main():
    assets = GameAssets()
    with_fix = {case: run(assets, *case) for case in [CHECK] + CASES}
    tac_ai._Context._waiting_cells = lambda self: [unit.cell for unit in self.opponents]
    without = {case: run(assets, *case) for case in [CHECK] + CASES}
    print("# RB-i의 시간 초과 판을 고침 5 없이 다시 돌림 (보고)\n")
    check = without[CHECK]
    print(f"- 바꿔 낀 것의 확인: `{CHECK[0]}` · {CHECK[1]} · `{CHECK[2]}` · 씨앗 {CHECK[3]} — 고침 5 없이 {check.outcome} {check.rounds}라운드"
          f"(계획 §7.7의 기록: 시간 초과), 고침 5로 {with_fix[CHECK].outcome} {with_fix[CHECK].rounds}라운드(§7.8의 기록: enemy_win 15라운드)\n")
    print("| 설정 | 판 | 상대 | 씨앗 | 고침 5(측정한 룰) | 라운드 | 고침 5 없이 | 라운드 |\n|---|---|---|---|---|---|---|---|")
    for case in CASES:
        enemy, stage, player, seed = case
        print(f"| `{enemy}` | {stage} | `{player}` | {seed} | {with_fix[case].outcome} | {with_fix[case].rounds} | "
              f"{without[case].outcome} | {without[case].rounds} |")


if __name__ == "__main__":
    main()
