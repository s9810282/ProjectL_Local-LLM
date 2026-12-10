"""9B 지휘관 본 측정의 곁 표(판정 아님): 설정별 스테이지별 · 상대별 적 승, LLM 지휘관의 적 턴당 LLM 시간.

값 도구(rbm_report.py)가 찍지 않는 것만 찍는다. 저장된 판 기록(battles.csv)만 읽는다.
사용(LLMTest에서): python results/playstyle/20261210_cmd9bm/cmd9bm_extra.py <이름>=<접두> [...]
"""
from collections import Counter
import csv
import json
from pathlib import Path
import sys

sys.stdout.reconfigure(encoding="utf-8")
SIM = Path("results/sim")


def rows_of(prefix: str) -> list[dict]:
    rows = []
    for folder in sorted(p for p in SIM.glob(prefix + "_g*") if p.is_dir()):
        with (folder / "battles.csv").open(encoding="utf-8-sig", newline="") as handle:
            rows += list(csv.DictReader(handle))
    return rows


def main() -> None:
    runs = [item.split("=", 1) for item in sys.argv[1:]]
    data = {name: rows_of(prefix) for name, prefix in runs}
    names = [name for name, _ in runs]
    stages = sorted({row["stage"] for rows in data.values() for row in rows})
    players = sorted({row["player"] for rows in data.values() for row in rows})

    print("## 스테이지별 적 승 (스테이지마다 24판)\n")
    print("| 스테이지 | " + " | ".join(names) + " |")
    print("|---|" + "---|" * len(names))
    for stage in stages:
        cells = [sum(row["outcome"] == "enemy_win" for row in data[name] if row["stage"] == stage) for name in names]
        print(f"| {stage.removeprefix('Combat_LD_')} | " + " | ".join(map(str, cells)) + " |")
    print("| 합 | " + " | ".join(str(sum(row["outcome"] == "enemy_win" for row in data[name])) for name in names) + " |")

    print("\n## 상대별 적 승 (상대마다 120판)\n")
    print("| 상대 | " + " | ".join(names) + " |")
    print("|---|" + "---|" * len(names))
    for player in players:
        cells = [sum(row["outcome"] == "enemy_win" for row in data[name] if row["player"] == player) for name in names]
        print(f"| {player.removeprefix('player-')} | " + " | ".join(map(str, cells)) + " |")

    print("\n## 결과 분포\n")
    for name in names:
        print(f"- {name}: {dict(Counter(row['outcome'] for row in data[name]))}, 판 {len(data[name])}")

    for name in names:
        cmds = [json.loads(row["planner"]).get("enemy", {}).get("cmd") for row in data[name] if row.get("planner")]
        cmds = [cmd for cmd in cmds if cmd and "llm_seconds" in cmd]
        if not cmds:
            continue
        turns = sum(cmd["turns"] for cmd in cmds)
        seconds = sum(cmd["llm_seconds"] for cmd in cmds)
        if seconds > 0:
            print(f"\n- {name}: 적 턴 {turns}개, LLM 시간 합 {seconds:.0f}초 → 적 턴당 평균 {seconds / turns:.2f}초"
                  f"(저장한 답에서 읽은 요청은 0초로 들어간다)")

    print("\n## 둔 작전을 상황 갈래별로 (기록 tac_cmd.jsonl, 관문의 곁 확인과 같은 갈래)\n")
    print("세 줄 규칙 = 본체를 칠 수 있거나 잡을 수 있으면 무모, 칠 수만 있으면 기준, 칠 수 없으면 신중.\n")
    for name, prefix in runs:
        turns = []
        for folder in sorted(p for p in SIM.glob(prefix + "_g*") if p.is_dir()):
            path = folder / "tac_cmd.jsonl"
            if path.exists():
                turns += [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]
        if not turns:
            continue
        table = {label: Counter() for label in CATEGORY}
        same = 0
        for turn in turns:
            label = category(turn["situation"])
            table[label][turn["doctrine"]] += 1
            same += turn["doctrine"] == SIMPLE[label]
        print(f"### {name} (적 턴 {len(turns)}개)\n")
        print("| 갈래 | 적 턴 | 무모 | 기준 | 신중 |")
        print("|---|---|---|---|---|")
        for label in CATEGORY:
            count = table[label]
            print(f"| {label} | {sum(count.values())} | {count['aggressive']} | {count['balanced']} | {count['defensive']} |")
        print(f"\n- 세 줄 규칙과 같은 적 턴: {same}/{len(turns)} = {same / len(turns):.1%}\n")


CATEGORY = ("본체를 칠 수 있다", "잡을 수 있다(본체는 못 침)", "칠 수만 있다", "칠 수 없다")
SIMPLE = dict(zip(CATEGORY, ("aggressive", "aggressive", "balanced", "defensive")))


def category(situation: dict) -> str:
    now = situation["thisTurn"]
    if now["canAttackMain"]:
        return CATEGORY[0]
    if now["canKill"]:
        return CATEGORY[1]
    if now["canAttack"]:
        return CATEGORY[2]
    return CATEGORY[3]


if __name__ == "__main__":
    main()
