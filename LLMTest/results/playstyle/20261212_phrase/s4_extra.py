"""S4(득실 먼저 적기) 곁 값 — 판정 아님(2026-12-12).

1. 두 순서에서 위험(danger) · 기회(opening) 글이 얼마나 같은가, 그리고 그것이 첫 명령의 일치와 어떻게 이어지나
2. 일치한 판의 명령이 판의 사정에 따라 갈리나
3. 몇 판을 나란히

사용(LLMTest에서): python results/playstyle/20261212_phrase/s4_extra.py
"""
from collections import Counter
import difflib
import json
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_order import WORDS, word  # noqa: E402

KO = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}
PATH = Path("results/playstyle/20261212_phrase/answers_s4.jsonl")


def fields(answer: dict) -> dict:
    try:
        return json.loads(answer["content"])
    except (json.JSONDecodeError, TypeError):
        return {}


def ratio(a: str, b: str) -> float:
    return difflib.SequenceMatcher(None, a, b).ratio()


def main() -> None:
    rows = [json.loads(line) for line in PATH.read_text(encoding="utf-8").splitlines() if line.strip()]
    print(f"# S4 곁 값 — {PATH.name} (상황판 {len(rows)}개)\n")
    print("## 1 두 순서의 위험 · 기회 글\n")
    for key in ("danger", "opening", "outline"):
        same = sum(fields(r["answers"][0]).get(key) == fields(r["answers"][1]).get(key) for r in rows)
        sims = [ratio(fields(r["answers"][0]).get(key, ""), fields(r["answers"][1]).get(key, "")) for r in rows]
        print(f"- {key}: 글자까지 같은 판 {same}/{len(rows)}, 닮음 가운데값 {statistics.median(sims):.2f}")
    both_same = [r for r in rows if all(fields(r["answers"][0]).get(k) == fields(r["answers"][1]).get(k) for k in ("danger", "opening"))]
    other = [r for r in rows if r not in both_same]
    for name, group in (("위험 · 기회가 두 순서에서 글자까지 같은 판", both_same), ("그 밖의 판", other)):
        agree = sum(r["how"] == "adopted" for r in group)
        print(f"- {name} {len(group)}개: 첫 명령 일치 {agree}/{len(group)}" + (f" = {agree / len(group):.1%}" if group else ""))
    print("\n## 2 일치한 판의 명령 — 판의 사정별\n")
    adopted = [r for r in rows if r["how"] == "adopted"]
    print("| 판의 사정 | 일치한 판 | " + " | ".join(KO[w] for w in WORDS) + " |\n|---|---|" + "---|" * len(WORDS))
    for name, cond in (("본진에 닿는 상대가 있다", lambda r: bool(r["formation"]["playersThatCanReachHeadquarters"])),
                       ("본진에 닿는 상대가 없다", lambda r: not r["formation"]["playersThatCanReachHeadquarters"]),
                       ("메인을 칠 수 있다", lambda r: r["situation"]["thisTurn"]["canAttackMain"] > 0),
                       ("다음 턴에 잡힐 수 있는 유닛이 있다", lambda r: r["situation"]["nextPlayerTurn"]["canDie"] > 0),
                       ("아무도 칠 수 없다", lambda r: r["situation"]["thisTurn"]["canAttack"] == 0)):
        mine = [r for r in adopted if cond(r)]
        c = Counter(word(r["plan"][0]) for r in mine)
        print(f"| {name} | {len(mine)} | " + " | ".join(str(c[w]) for w in WORDS) + " |")
    print("\n- 일치한 판의 계획(낱말): " + ", ".join(f"{' → '.join(KO[word(s)] for s in p)} ({n})"
                                         for p, n in Counter(tuple(r["plan"]) for r in adopted).most_common(6)))
    print("\n## 3 나란히 — 일치한 판 셋, 갈린 판 셋\n")
    for label, group in (("일치", adopted[:3]), ("갈림", [r for r in rows if r["how"] == "disagree"][:3])):
        for r in group:
            print(f"- [{label}] {r['stage']} {r['round']}라운드")
            for a in r["answers"]:
                f = fields(a)
                print(f"  - {'정해진' if a['order'] == 'fwd' else '뒤집은'} {a['plan']} | 위험: {f.get('danger', '')} | 기회: {f.get('opening', '')}")


if __name__ == "__main__":
    main()
