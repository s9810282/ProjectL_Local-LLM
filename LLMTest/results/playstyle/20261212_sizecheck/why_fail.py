"""27B에서도 안 된 까닭 — 저장된 답을 다시 읽어 센다(2026-12-12, 새 물음 없음).

1. 고른 명령이 목록의 몇 번째였나(순서마다, 모델마다)
2. 명령을 셋으로 묶으면(치기: 돌입 / 준비: 집결 · 후퇴 · 유인 / 지키기: 본진 지키기) 두 순서가 얼마나 같은가
3. 계획 전체의 꼴(준비 뒤에 돌입으로 끝나는가)이 두 순서에서 같은가
4. 27B가 갈린 판에서 무엇과 무엇 사이로 갈렸나
5. 두 순서의 aim이 같은 판의 사실을 짚는가(낱말 겹침)

사용(LLMTest에서): python results/playstyle/20261212_sizecheck/why_fail.py
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_order import orders_for, word  # noqa: E402

D = Path("results/playstyle/20261212_sizecheck")
RUNS = (("4B", "answers_k1_4b.jsonl"), ("9B", "answers_k0_9b.jsonl"), ("9B+read", "answers_k2_9b_read.jsonl"), ("27B", "answers_k3_27b.jsonl"))
KO = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}
GROUP = {"assault": "치기", "regroup": "준비", "withdraw": "준비", "lure": "준비", "guard": "지키기"}
WORDS_OF_BOARD = ("headquarters", "hq", "main", "heavy", "cannon", "rider", "reach", "range", "kill", "sturd", "front", "scatter", "expos", "safe")


def jsonl(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line.strip()]


def pct(part: int, whole: int) -> str:
    return f"{part}/{whole} = {part / whole:.1%}" if whole else "0/0"


def listed(row: dict, order: str) -> list[str]:
    found = orders_for(row["formation"])
    return found[::-1] if order == "rev" else found


def shape(plan: list[str]) -> str:
    groups = [GROUP[word(step)] for step in plan]
    if groups == ["치기"]:
        return "돌입만"
    if groups[-1] == "치기" and "준비" in groups:
        return "준비 → 돌입"
    if groups[0] == "지키기":
        return "지키기로 시작"
    if groups[0] == "준비":
        return "준비(돌입으로 끝나지 않음)"
    return "그 밖"


def main() -> None:
    print("# 27B에서도 안 된 까닭 — 저장된 답 다시 읽기\n")
    print("상황판 76개(씨앗 139), 지시문 v2(9B+read는 v2.read), 실행기 ollama. 새 물음 없음.\n")
    print("## 1 고른 명령이 목록의 몇 번째였나 (첫 명령 기준, 같은 낱말의 첫 자리)\n")
    print("| 모델 | 순서 | 1번째 | 2번째 | 3~5번째 | 6번째 이후 | 평균 자리 |\n|---|---|---|---|---|---|---|")
    for name, file in RUNS:
        rows = jsonl(D / file)
        for place, order in enumerate(("fwd", "rev")):
            spots = []
            for r in rows:
                plan = r["answers"][place]["plan"]
                if not plan:
                    continue
                names = [word(o) for o in listed(r, order)]
                spots.append(names.index(word(plan[0])) + 1)
            n = len(spots)
            cols = (sum(s == 1 for s in spots), sum(s == 2 for s in spots), sum(3 <= s <= 5 for s in spots), sum(s >= 6 for s in spots))
            print(f"| {name} | {'정해진' if order == 'fwd' else '뒤집은'} | " + " | ".join(pct(c, n) for c in cols) + f" | {sum(spots) / n:.1f} |")
    print("\n- 목록 길이는 판마다 7~9개다(돌입 1, 집결 · 후퇴가 N마다, 유인, 본진 지키기). 뒤집은 순서에서는 본진 지키기 · 유인이 1 · 2번째다.\n")

    print("## 2 묶어서 보면 두 순서가 얼마나 같은가\n")
    print("| 모델 | 첫 명령 낱말 같음(C1) | 묶음(치기 · 준비 · 지키기) 같음 | 계획의 꼴 같음 | 계획 전체(N까지) 같음 |\n|---|---|---|---|---|")
    for name, file in RUNS:
        rows = [r for r in jsonl(D / file) if None not in (r["answers"][0]["plan"], r["answers"][1]["plan"])]
        a = [(r["answers"][0]["plan"], r["answers"][1]["plan"]) for r in rows]
        same_word = sum(word(x[0]) == word(y[0]) for x, y in a)
        same_group = sum(GROUP[word(x[0])] == GROUP[word(y[0])] for x, y in a)
        same_shape = sum(shape(x) == shape(y) for x, y in a)
        same_all = sum(x == y for x, y in a)
        print(f"| {name} | {pct(same_word, len(a))} | {pct(same_group, len(a))} | {pct(same_shape, len(a))} | {pct(same_all, len(a))} |")
    print("\n- 계획의 꼴: 돌입만 / 준비 → 돌입 / 지키기로 시작 / 준비(돌입으로 끝나지 않음) / 그 밖.\n")

    print("## 3 계획의 꼴 (순서마다)\n")
    for name, file in RUNS:
        rows = jsonl(D / file)
        for place, order in enumerate(("fwd", "rev")):
            count = Counter(shape(r["answers"][place]["plan"]) for r in rows if r["answers"][place]["plan"])
            print(f"- {name} {'정해진' if order == 'fwd' else '뒤집은'}: " + ", ".join(f"{k} {v}" for k, v in count.most_common()))
    print()

    print("## 4 27B가 갈린 판: 정해진 순서의 첫 명령 × 뒤집은 순서의 첫 명령\n")
    rows = jsonl(D / "answers_k3_27b.jsonl")
    pairs = Counter((KO[word(r["answers"][0]["plan"][0])], KO[word(r["answers"][1]["plan"][0])]) for r in rows if r["how"] == "disagree")
    print("| 정해진 순서 | 뒤집은 순서 | 판 |\n|---|---|---|")
    for (x, y), n in pairs.most_common():
        print(f"| {x} | {y} | {n} |")
    both_prepare = sum(n for (x, y), n in pairs.items() if GROUP[next(k for k, v in KO.items() if v == x)] == "준비" == GROUP[next(k for k, v in KO.items() if v == y)])
    print(f"\n- 갈린 {sum(pairs.values())}개 가운데 두 쪽 모두 준비 명령(집결 · 후퇴 · 유인)인 판: {both_prepare}")
    print()

    print("## 5 두 순서의 aim이 같은 판의 사실을 짚는가 (27B, 낱말 겹침)\n")
    def facts(text: str) -> set[str]:
        low = text.lower()
        return {w for w in WORDS_OF_BOARD if w in low}
    for label, keep in (("두 순서가 같은 판", "adopted"), ("갈린 판", "disagree")):
        mine = [r for r in rows if r["how"] == keep]
        overlap = [len(facts(r["answers"][0]["aim"]) & facts(r["answers"][1]["aim"])) / max(1, len(facts(r["answers"][0]["aim"]) | facts(r["answers"][1]["aim"]))) for r in mine]
        print(f"- {label} {len(mine)}개: 짚은 사실 낱말의 겹침(자카드) 평균 {sum(overlap) / len(overlap):.2f}")
    print("\n### 갈린 판의 aim 여섯 개\n")
    for r in [r for r in rows if r["how"] == "disagree"][::8][:6]:
        print(f"- {r['stage']} {r['round']}라운드")
        for answer in r["answers"]:
            print(f"  - {'정해진' if answer['order'] == 'fwd' else '뒤집은'} {answer['plan']}: {answer['aim']}")


if __name__ == "__main__":
    main()
