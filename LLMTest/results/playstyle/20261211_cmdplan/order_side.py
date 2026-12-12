"""MT-e 곁 값(판정 아님, 2026-12-12): 순서마다 따로 본 첫 명령, 목록의 첫 명령을 고른 몫, 메인을 칠 수 있는 턴과 아닌 턴의 일치.

사용(LLMTest에서): python results/playstyle/20261211_cmdplan/order_side.py <order_gate.py ask의 출력>
"""
from collections import Counter, defaultdict
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_cmd import ORDERS  # noqa: E402
from sim.tac_order import WORDS, orders_for, word  # noqa: E402

KO = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}


def pct(part: int, whole: int) -> str:
    return f"{part}/{whole} = {part / whole:.1%}" if whole else "0/0"


def main() -> None:
    rows = [json.loads(line) for line in Path(sys.argv[1]).read_text(encoding="utf-8").splitlines() if line.strip()]
    print(f"# 곁 값 — {sys.argv[1]} (적 턴 {len(rows)}개)\n")
    for place, name in enumerate(ORDERS):
        picked = [r for r in rows if r["answers"][place]["plan"]]
        listed = 0
        groups = defaultdict(Counter)
        for r in picked:
            plan, lst = r["answers"][place]["plan"], orders_for(r["formation"])
            if name == "rev":
                lst = lst[::-1]
            listed += word(plan[0]) == word(lst[0])
            hq = r["formation"]["playersThatCanReachHeadquarters"]
            groups["본진에 닿는 상대: 있음" if hq else "본진에 닿는 상대: 없음" if hq == 0 else "본진 없음"][word(plan[0])] += 1
            groups["메인을 칠 수 있다" if r["situation"]["thisTurn"]["canAttackMain"] else "메인을 칠 수 없다"][word(plan[0])] += 1
        multi = sum(len(r["answers"][place]["plan"]) >= 2 for r in picked)
        print(f"## {'정해진' if name == 'fwd' else '뒤집은'} 순서\n")
        print(f"- 목록의 첫 명령을 첫 명령으로 고름: {pct(listed, len(picked))}")
        print(f"- 명령 둘 이상의 계획: {pct(multi, len(picked))}")
        print("- 많이 나온 계획(낱말만): " + ", ".join(f"{' → '.join(KO[w] for w in plan)} ({n})" for plan, n in
                                         Counter(tuple(word(s) for s in r["answers"][place]["plan"]) for r in picked).most_common(6)))
        print("\n| 판의 사정 | 적 턴 | " + " | ".join(KO[w] for w in WORDS) + " |\n|---|---|" + "---|" * len(WORDS))
        for key in sorted(groups):
            print(f"| {key} | {sum(groups[key].values())} | " + " | ".join(str(groups[key][w]) for w in WORDS) + " |")
        print()
    print("## 두 순서가 첫 명령에서 같은 몫(C1을 판의 사정으로 나눔)\n")
    for label, test in (("메인을 칠 수 있다", True), ("메인을 칠 수 없다", False)):
        mine = [r for r in rows if bool(r["situation"]["thisTurn"]["canAttackMain"]) == test]
        print(f"- {label}: {pct(sum(r['how'] == 'adopted' for r in mine), len(mine))}")
    same = sum(1 for r in rows if r["answers"][0]["plan"] is not None and r["answers"][0]["plan"] == r["answers"][1]["plan"])
    print(f"- 계획 전체(N까지)가 같음: {pct(same, len(rows))}")


if __name__ == "__main__":
    main()
