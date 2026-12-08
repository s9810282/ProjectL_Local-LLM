"""계획 TP-33의 확인 둘. 저장된 RB-i 기록(씨앗 8~15)과 지금 코드가 두는 수를 견준다. 보고이고 판정이 아니다.

  old      : 옛 출력 확인. 저장된 `tac` 기록 가운데 씨앗 9 × 상대 rush의 15판을 지금 코드로 다시 두어 수가 모두 같은지 본다.
  pictures : 눈 점검 그림의 네 판(P22 · P25 · P30 · P34, 상대 plan8:c1, 씨앗 9)을 고침 5를 끈 설정(:w0)으로 두어,
             처음 네 라운드(그림에 실린 네 적 턴까지)의 수가 저장된 켠 쪽 기록과 같은지 세 설정으로 본다.

사용(LLMTest에서): python results/playstyle/20261208_rbj/rbj_same_moves.py <old|pictures> <측정 접두(예: 20261207T172515Z_rbi)>
"""
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim import look  # noqa: E402
from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import run_battle  # noqa: E402

SEED = 9
PICTURED = ("P22", "P25", "P30", "P34")
CONFIGS = (("tac", "tac"), ("reckless", "tac:reckless"), ("cautious", "tac:cautious"))


def saved(prefix, tag, stage, player):
    path = look.find_battle(look.RESULTS, f"{prefix}_{tag}_g*", stage, player, SEED)
    data = json.loads(path.read_text(encoding="utf-8"))
    return data["record"], data["actions"][:-1]


def played(assets, enemy, stage, player):
    record, actions = run_battle(assets.stage(stage), assets, make_player_policy(player), make_enemy_policy(enemy), SEED,
                                 keep_actions=True)
    return record, json.loads(json.dumps(actions[:-1]))        # 저장 기록과 같은 꼴(튜플 → 목록)로 맞춰 견준다


def old(prefix):
    assets = GameAssets()
    print("# 옛 출력 확인 — 저장된 `tac` 기록(씨앗 9, 상대 `rush`)과 지금 코드의 수\n")
    print("| 판 | 저장 기록 | 지금 코드 | 수가 모두 같음 |\n|---|---|---|---|")
    same = 0
    for number in range(20, 35):
        stage = f"Combat_LD_P{number}"
        record, before = saved(prefix, "tac", stage, "rush")
        again, now = played(assets, "tac", stage, "rush")
        equal = before == now and (record["outcome"], record["rounds"]) == (again.outcome, again.rounds)
        same += equal
        print(f"| P{number} | {record['outcome']} {record['rounds']}라운드, 수 {len(before)}개 | "
              f"{again.outcome} {again.rounds}라운드, 수 {len(now)}개 | {'예' if equal else '**아니오**'} |", flush=True)
    print(f"\n- 같은 판: {same}/15")


def pictures(prefix):
    assets = GameAssets()
    print("# 그림의 네 판 — 고침 5를 켠 저장 기록과 끈 설정(`:w0`)의 수 (상대 `plan8:c1`, 씨앗 9)\n")
    print("| 설정 | 판 | 켠 쪽(저장) | 끈 쪽 | 처음 네 라운드의 수가 같음 | 판 전체의 수가 같음 |\n|---|---|---|---|---|---|")
    for tag, enemy in CONFIGS:
        for short in PICTURED:
            stage = "Combat_LD_" + short
            record, before = saved(prefix, tag, stage, "plan8:c1")
            again, now = played(assets, enemy + ":w0", stage, "plan8:c1")
            early = [a for a in before if a["round"] <= 4] == [a for a in now if a["round"] <= 4]
            print(f"| `{enemy}` | {short} | {record['outcome']} {record['rounds']}라운드 | {again.outcome} {again.rounds}라운드 | "
                  f"{'예' if early else '**아니오**'} | {'예' if before == now else '아니오'} |", flush=True)


if __name__ == "__main__":
    {"old": old, "pictures": pictures}[sys.argv[1]](sys.argv[2])
