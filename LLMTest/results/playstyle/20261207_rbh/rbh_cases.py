"""고침 한 바퀴(계획 TP-31의 3): 이미 본 검증용 씨앗(0~7)의 사례를 고친 룰로 다시 돌려 본다. 보고이고 판정이 아니다.

  1) 본 측정(§7.6)에서 시간 초과가 난 여덟 판이 끝나는가
  2) 검토의 사례: P34 · rush · 씨앗 1에서 중장 4번이 2~3라운드에 옆의 상대를 치는가

사용(LLMTest에서): python results/playstyle/20261207_rbh/rbh_cases.py
"""
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import run_battle  # noqa: E402

TIMEOUTS = [("tac", "P30", "plan8:c1", 3),
            ("tac:reckless", "P24", "plan8:c1", 7), ("tac:reckless", "P33", "plan8:r0:c1", 2),
            ("tac:cautious", "P22", "plan8:r0:c1", 5), ("tac:cautious", "P24", "plan8:c1", 7),
            ("tac:cautious", "P26", "rush", 7), ("tac:cautious", "P30", "plan8:c1", 7),
            ("tac:cautious", "P33", "plan8:c1", 5)]


def main():
    assets = GameAssets()
    print("# 고친 룰로 다시 돌린 사례 (이미 본 검증용 씨앗, 보고)\n")
    print("## 1 본 측정에서 시간 초과가 났던 여덟 판\n")
    print("| 설정 | 판 | 상대 | 씨앗 | 고치기 전 | 고친 뒤 | 라운드 | 가만히 있은 유닛의 몫 |\n|---|---|---|---|---|---|---|---|")
    for enemy, stage, player, seed in TIMEOUTS:
        record, _ = run_battle(assets.stage("Combat_LD_" + stage), assets, make_player_policy(player),
                               make_enemy_policy(enemy), seed)
        print(f"| `{enemy}` | {stage} | `{player}` | {seed} | 시간 초과 | {record.outcome} | {record.rounds} | "
              f"{record.enemy_hold_ratio} |", flush=True)

    print("\n## 2 P34 · rush · 씨앗 1 — 중장 4번의 처음 네 라운드\n")
    record, actions = run_battle(assets.stage("Combat_LD_P34"), assets, make_player_policy("rush"),
                                 make_enemy_policy("tac"), 1, keep_actions=True)
    side, rnd = None, 0
    for entry in actions[-1]["log"]:
        if entry["type"] == "turn_begin":
            side, rnd = entry["side"], entry["round"]
            continue
        if side != "enemy" or rnd > 4 or entry.get("uid") != 4:
            continue
        if entry["type"] == "move":
            print(f"- {rnd}라운드 이동 {entry['path'][0]} → {entry['path'][-1]}")
        elif entry["type"] == "attack":
            hits = ", ".join(f"{h['name']} {h['damage']}{'(쓰러짐)' if h.get('killed') else ''}" for h in entry["hits"])
            print(f"- {rnd}라운드 공격 → {hits}")
    print(f"- 판의 결과: {record.outcome}, {record.rounds}라운드 (고치기 전: 2~3라운드에 공격 없이 기다림)")


if __name__ == "__main__":
    main()
