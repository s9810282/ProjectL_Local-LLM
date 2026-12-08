"""RB-i(씨앗 8~15)의 시간 초과 판을 저장 기록에서 찾아 마지막 장면을 적는다. 보고이고 판정이 아니다.

값 도구(rb_report.py)를 돌린 뒤에만 쓴다(눈 점검 뒤). 저장된 기록만 읽고, 판을 다시 돌려 저장 기록과 같은지 확인한다(sim.look).
판마다: 설정 · 판 · 상대 · 씨앗, 양쪽이 마지막으로 공격한 라운드, 마지막 적 턴이 끝난 판, 마지막 다섯 적 턴의 적 행동.

사용(LLMTest에서): python results/playstyle/20261207_rbi/rbi_timeouts.py <측정 접두> <복제 접두>
"""
import csv
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim import look  # noqa: E402
from sim.render import render_state  # noqa: E402
from sim.targeting import Side  # noqa: E402

LAST = 5


def battles(pattern):
    rows = []
    for folder in sorted(look.RESULTS.glob(pattern)):
        if not folder.is_dir():
            continue
        with (folder / "battles.csv").open(encoding="utf-8-sig", newline="") as handle:
            rows += [(folder, row) for row in csv.DictReader(handle)]
    return rows


def last_attack_rounds(path):
    """(플레이어가 마지막으로 공격한 라운드, 적이 마지막으로 공격한 라운드). 없으면 0."""
    last = {"player": 0, "enemy": 0}
    for step in json.loads(path.read_text(encoding="utf-8"))["actions"][:-1]:
        if step["action"]["type"] in ("attack", "self_destruct"):
            last[step["side"]] = max(last[step["side"]], step["round"])
    return last["player"], last["enemy"]


def living(state, side):
    units = sorted((u for u in state.living() if u.side is side), key=lambda u: u.uid)
    return ", ".join(f"{look.label(u)} {u.defn.category.name} {u.cell} 체력 {u.hp}/{u.max_hp}" for u in units) or "없음"


def main():
    prefix, replica = sys.argv[1], sys.argv[2]
    configs = [("game", f"{replica}_game_g*"), ("tac", f"{prefix}_tac_g*"), ("reckless", f"{prefix}_reckless_g*"),
               ("cautious", f"{prefix}_cautious_g*"), ("c0", f"{prefix}_c0_g*"), ("k0", f"{prefix}_k0_g*")]
    print("# RB-i의 시간 초과 판 (씨앗 8~15, 보고)\n")
    print("| 설정 | 판 | 시간 초과 | 판 · 상대 · 씨앗 |\n|---|---|---|---|")
    found = []
    for name, pattern in configs:
        rows = battles(pattern)
        out = [(folder, row) for folder, row in rows if row["outcome"] == "timeout"]
        found += [(name, folder, row) for folder, row in out]
        cases = " / ".join(f"{row['stage'].replace('Combat_LD_', '')} · `{row['player'].replace('player-', '')}` · {row['seed']}"
                           for _, row in out) or "-"
        print(f"| {name} | {len(rows)} | {len(out)} | {cases} |")
    for name, folder, row in found:
        stage, player, seed = row["stage"], row["player"].replace("player-", ""), int(row["seed"])
        path = look.find_battle(look.RESULTS, folder.name, stage, player, seed)
        record, turns = look.enemy_turns(path, 10 ** 6)
        player_last, enemy_last = last_attack_rounds(path)
        end = turns[-1][2]
        print(f"\n## {name} — {stage.replace('Combat_LD_', '')} · `{player}` · 씨앗 {seed}\n")
        print(f"- 라운드 {record['rounds']}, 플레이어가 잃은 유닛 {record['player_units_lost']}, 적이 잃은 유닛 {record['enemy_units_lost']}, "
              f"상대 메인 체력 {record['main_hp']}, 우리 본진 체력 {record['hq_hp']}, 가만히 있은 유닛의 몫 {record['enemy_hold_ratio']}")
        print(f"- 마지막으로 공격한 라운드: 플레이어 {player_last}, 적 {enemy_last}")
        print(f"- 마지막 적 턴이 끝난 뒤 살아 있는 플레이어 유닛: {living(end, Side.PLAYER)}")
        print(f"- 살아 있는 적 유닛: {living(end, Side.ENEMY)}")
        print(f"- 마지막 {LAST}개 적 턴의 적 행동:")
        for rnd, start, _, segment in turns[-LAST:]:
            print(f"  - {rnd}라운드: " + ("; ".join(look.describe(start, segment)) or "행동 없음"))
        print("\n```")
        for line in render_state(end):
            print(line)
        print("```", flush=True)


if __name__ == "__main__":
    main()
