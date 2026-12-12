"""A의 곁 값(판정 아님, 2026-12-12): 일치가 판을 읽어서인지, 한 명령을 늘 높게 매겨서인지. 정의 순서가 점수를 옮기는지.

사용(LLMTest에서): python results/playstyle/20261212_fix9b/a_extra.py
"""
from collections import Counter, defaultdict
import json
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_order import WORDS, word  # noqa: E402

D = Path("results/playstyle/20261212_fix9b")
KO = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}


def load(name: str) -> dict:
    rows = [json.loads(line) for line in (D / f"answers_{name}.jsonl").read_text(encoding="utf-8").splitlines() if line.strip()]
    return {(r["stage"], r["player"], r["seed"], r["round"]): r for r in rows}


def winner(row: dict) -> str:
    return max((s["expected"], word(s["order"])) for s in row["scored"])[1]


def main() -> None:
    fwd, rev = load("a_fwd"), load("a_rev")
    keys = list(fwd)
    print("# A의 곁 값 — 일치의 속과 정의 순서의 끌림\n")
    for name, data in (("정순(정의: 돌입 → … → 본진 지키기)", fwd), ("역순(정의: 본진 지키기 → … → 돌입)", rev)):
        count = Counter(winner(data[k]) for k in keys)
        means = defaultdict(list)
        for k in keys:
            for s in data[k]["scored"]:
                means[word(s["order"])].append(s["expected"])
        print(f"- {name}: 1위 " + ", ".join(f"{KO[w]} {count[w]}" for w in WORDS if count[w])
              + " · 평균 기대 점수 " + ", ".join(f"{KO[w]} {statistics.mean(means[w]):.2f}" for w in WORDS if means[w]))
    same = [k for k in keys if winner(fwd[k]) == winner(rev[k])]
    both_guard = sum(winner(fwd[k]) == "guard" for k in same)
    print(f"\n- 두 판의 1위가 같은 판 {len(same)}개 가운데 둘 다 본진 지키기 {both_guard}개, 그 밖 {len(same) - both_guard}개")
    split = Counter((KO[winner(fwd[k])], KO[winner(rev[k])]) for k in keys if winner(fwd[k]) != winner(rev[k]))
    print("- 갈린 짝(정순 → 역순): " + ", ".join(f"{a} → {b} {n}" for (a, b), n in split.most_common()))
    safe = [k for k in keys if not fwd[k]["formation"]["playersThatCanReachHeadquarters"]]
    print(f"- 본진에 닿는 상대가 없는 판 {len(safe)}개에서 본진 지키기가 1위: 정순 {sum(winner(fwd[k]) == 'guard' for k in safe)}, 역순 {sum(winner(rev[k]) == 'guard' for k in safe)}")
    print("\n## 본진에 닿는 상대가 없는 판에서 본진 지키기에 붙은 이유(정순, 앞에서 여섯)\n")
    shown = 0
    for k in safe:
        for s in fwd[k]["scored"]:
            if s["order"] == "guard" and shown < 6:
                threatened = fwd[k]["situation"].get("objective") or {}
                print(f"- {k[0]} {k[3]}라운드, 점수 {s['score']}(기대 {s['expected']:.2f}), objective.threatened = {threatened.get('threatened')}: {s['why']}")
                shown += 1


if __name__ == "__main__":
    main()
