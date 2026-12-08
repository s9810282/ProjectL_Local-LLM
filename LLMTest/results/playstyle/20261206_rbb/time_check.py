"""새 룰(tac)이 판을 끝까지 두는지와 계산 시간(계획 RB-b의 b5). 측정이 아니라 돌려 보기다(조정용 씨앗 113, 세 판).

적 정책의 act에 걸린 시간만 따로 잰다(플레이어 쪽 계획 AI의 시간은 뺀다). 복제(game)를 같은 판에서 나란히 잰다.
승패는 읽지 않는다.

사용(LLMTest에서): python results/playstyle/20261206_rbb/time_check.py
"""
from pathlib import Path
import sys
import time

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import run_battle  # noqa: E402

STAGES, PLAYER, SEED = ("Combat_LD_P22", "Combat_LD_P30", "Combat_LD_P34"), "plan8:c1", 113


class Timed:
    """정책을 감싸 act에 걸린 시간과 부른 횟수를 센다."""

    def __init__(self, policy):
        self.policy, self.seconds, self.calls, self.slowest = policy, 0.0, 0, 0.0
        self.name = policy.name

    def __getattr__(self, name):
        return getattr(self.policy, name)

    def act(self, state):
        started = time.perf_counter()
        try:
            return self.policy.act(state)
        finally:
            spent = time.perf_counter() - started
            self.seconds += spent
            self.calls += 1
            self.slowest = max(self.slowest, spent)


def main():
    assets = GameAssets()
    print("| 판 | 적 | 끝까지 | 라운드 | 적 행동 수 | 적 계산 시간(초) | 행동당(ms) | 가장 긴 한 번(ms) | 제자리 비율 | 이상 |")
    print("|---|---|---|---|---|---|---|---|---|---|")
    for stage in STAGES:
        for enemy in ("game", "tac", "tac:reckless", "tac:cautious"):
            policy = Timed(make_enemy_policy(enemy))
            record, _ = run_battle(assets.stage(stage), assets, make_player_policy(PLAYER), policy, SEED)
            odd = [note for note in record.anomalies if "엔진이 모르는 특성" not in note]
            print(f"| {stage[-3:]} | {enemy} | {'예' if record.outcome != 'timeout' else '시간 초과'} | {record.rounds} | "
                  f"{policy.calls} | {policy.seconds:.2f} | {1000 * policy.seconds / max(1, policy.calls):.1f} | "
                  f"{1000 * policy.slowest:.0f} | {record.enemy_hold_ratio:.2f} | {len(odd)} |")


if __name__ == "__main__":
    main()
