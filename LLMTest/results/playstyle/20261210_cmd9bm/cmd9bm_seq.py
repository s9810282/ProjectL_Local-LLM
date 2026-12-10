"""9B 지휘관 본 측정의 곁 확인(판정 아님, 값을 본 뒤에 셈): 작전이 턴 사이에 어떻게 이어지는가.

물음(12-10 사용자): 승패가 아니라 2~3턴에 걸친 일관된 전술이 나왔는가.
이 도구가 답하는 것은 그 가운데 "고른 작전의 줄"뿐이다. 유닛이 판 위에서 실제로 어떻게 움직였는지는 보지 않는다.
저장된 기록(tac_cmd.jsonl)만 읽는다.

사용(LLMTest에서): python results/playstyle/20261210_cmd9bm/cmd9bm_seq.py <이름>=<접두> [...]
"""
from collections import Counter, defaultdict
import json
from pathlib import Path
import sys

sys.stdout.reconfigure(encoding="utf-8")
SIM = Path("results/sim")
KO = {"aggressive": "무모", "balanced": "기준", "defensive": "신중"}
ORDER = ("aggressive", "balanced", "defensive")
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


def battles_of(prefix: str) -> list[list[dict]]:
    """판마다 적 턴의 줄(라운드 순)."""
    groups = defaultdict(list)
    for folder in sorted(p for p in SIM.glob(prefix + "_g*") if p.is_dir()):
        path = folder / "tac_cmd.jsonl"
        if not path.exists():
            continue
        for line in path.read_text(encoding="utf-8").splitlines():
            if line.strip():
                row = json.loads(line)
                groups[(row["stage"], row["player"], row["seed"])].append(row)
    return [sorted(rows, key=lambda r: r["round"]) for _, rows in sorted(groups.items())]


def shape(sequences: list[list[str]]) -> dict:
    pairs = same = triples = back = 0
    runs = []
    moves = Counter()
    for seq in sequences:
        for a, b in zip(seq, seq[1:]):
            pairs += 1
            same += a == b
            moves[(a, b)] += 1
        for a, b, c in zip(seq, seq[1:], seq[2:]):
            triples += 1
            back += a == c and a != b
        length = 0
        for index, item in enumerate(seq):
            length += 1
            if index + 1 == len(seq) or seq[index + 1] != item:
                runs.append(length)
                length = 0
    return {"pairs": pairs, "same": same, "triples": triples, "back": back, "runs": runs, "moves": moves}


def line(label: str, info: dict) -> str:
    runs = info["runs"]
    return (f"| {label} | {info['pairs']} | {info['same']} ({info['same'] / info['pairs']:.1%}) | "
            f"{sum(runs) / len(runs):.2f} | {info['back']}/{info['triples']} ({info['back'] / info['triples']:.1%}) |")


def squeeze(seq: list[str]) -> str:
    out = []
    for item in seq:
        if not out or out[-1] != item:
            out.append(item)
    return " → ".join(KO[item] for item in out)


def main() -> None:
    runs = [item.split("=", 1) for item in sys.argv[1:]]
    data = {name: battles_of(prefix) for name, prefix in runs}

    print("## 턴 사이의 이어짐 (고른 작전의 줄)\n")
    print("- 같은 작전이 이어진 쌍 = 이웃한 두 적 턴의 작전이 같은 것. 되돌아간 셋 = 이웃한 세 적 턴이 가 → 나 → 가인 것.\n")
    print("| 줄 | 이웃한 쌍 | 같은 작전이 이어진 쌍 | 한 작전이 이어진 길이의 평균(턴) | 되돌아간 셋 |")
    print("|---|---|---|---|---|")
    for name, _ in runs:
        battles = data[name]
        if not battles:
            continue
        print(line(f"{name}: 둔 작전", shape([[row["doctrine"] for row in rows] for rows in battles])))
        print(line(f"{name}: 같은 상황에 세 줄 규칙을 적용", shape([[SIMPLE[category(row["situation"])] for row in rows] for rows in battles])))
        print(line(f"{name}: 상황 갈래 자체", shape([[category(row["situation"]) for row in rows] for rows in battles])))

    for name, _ in runs:
        battles = data[name]
        if not battles:
            continue
        info = shape([[row["doctrine"] for row in rows] for rows in battles])
        print(f"\n### {name}: 앞 턴의 작전 → 이번 턴의 작전 (쌍 {info['pairs']}개)\n")
        print("| 앞 턴 \\ 이번 턴 | 무모 | 기준 | 신중 |")
        print("|---|---|---|---|")
        for a in ORDER:
            print(f"| {KO[a]} | " + " | ".join(str(info["moves"][(a, b)]) for b in ORDER) + " |")

    for name, _ in runs:
        battles = data[name]
        if not battles or name != "llm":
            continue
        print(f"\n### {name}: 판 하나의 작전 줄 (이어진 같은 작전은 하나로 줄임, 판 {len(battles)}개)\n")
        print("| 작전 줄 | 판 |")
        print("|---|---|")
        shapes = Counter(squeeze([row["doctrine"] for row in rows]) for rows in battles)
        for text, count in shapes.most_common(12):
            print(f"| {text} | {count} |")
        print(f"| (그 밖 {len(shapes) - min(12, len(shapes))}가지) | {sum(shapes.values()) - sum(c for _, c in shapes.most_common(12))} |")

        # 이번 턴의 답이 앞 턴에 기대는가: 화면이 글자까지 같은 적 턴끼리 답이 갈린 적이 있는가
        by_screen = defaultdict(set)
        screens_prev = defaultdict(set)
        for rows in battles:
            previous = "(첫 턴)"
            for row in rows:
                key = json.dumps(row["situation"], sort_keys=True, ensure_ascii=False)
                by_screen[key].add(row["doctrine"])
                screens_prev[key].add(previous)
                previous = row["doctrine"]
        repeated = [key for key, prevs in screens_prev.items() if len(prevs) > 1]
        split = [key for key in repeated if len(by_screen[key]) > 1]
        print(f"\n- 서로 다른 화면 {len(by_screen)}가지. 앞 턴의 작전이 서로 달랐는데 같은 화면이 다시 나온 것 {len(repeated)}가지, "
              f"그 가운데 답이 갈린 것 {len(split)}가지.")

        # 신중으로 물러 있다가 무모로 들어간 판
        hold_then_charge = 0
        cause = Counter()
        for rows in battles:
            seq = [row["doctrine"] for row in rows]
            found = False
            for index in range(len(seq) - 1):
                if seq[index] == "defensive" and "aggressive" in seq[index + 1:index + 3]:
                    found = True
                    step = index + 1 + seq[index + 1:index + 3].index("aggressive")
                    cause[(category(rows[index]["situation"]), category(rows[step]["situation"]))] += 1
                    break
            hold_then_charge += found
        print(f"- 신중을 둔 뒤 두 턴 안에 무모를 둔 판: {hold_then_charge}/{len(battles)}")
        for (before, after), count in cause.most_common(6):
            print(f"  - 신중 때의 갈래 '{before}' → 무모 때의 갈래 '{after}': {count}판")


if __name__ == "__main__":
    main()
