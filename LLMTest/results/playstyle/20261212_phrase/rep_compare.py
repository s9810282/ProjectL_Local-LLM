"""흔들림 재기 — 같은 S4 두 순서 관문을 두 번 물은 답을 견준다(설계 §10.5, 판정 아님).

사용(LLMTest에서): python results/playstyle/20261212_phrase/rep_compare.py
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path.cwd() / "results/playstyle/20261212_phrase"))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_order import word  # noqa: E402
from phrase_gate import best_line  # noqa: E402

D = Path("results/playstyle/20261212_phrase")
KO = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}


def load(name: str) -> dict:
    rows = [json.loads(line) for line in (D / name).read_text(encoding="utf-8").splitlines() if line.strip()]
    return {(r["stage"], r["player"], r["seed"], r["round"]): r for r in rows}


def pct(part: int, whole: int) -> str:
    return f"{part}/{whole} = {part / whole:.1%}" if whole else "0/0"


def first(answer: dict) -> str | None:
    return word(answer["plan"][0]) if answer["plan"] else None


def main() -> None:
    one, two = load("answers_s4.jsonl"), load("answers_s4_rep.jsonl")
    shuffle = load("answers_s4_shuffle.jsonl")
    keys = [k for k in one if k in two]
    pairs = [(one[k]["answers"][i], two[k]["answers"][i]) for k in keys for i in (0, 1)]
    print("# 흔들림 재기 — S4 두 순서 관문 두 번\n")
    print(f"판 {len(keys)}개, 답 {len(pairs)}개(판마다 정해진 · 뒤집은 순서)\n")
    print("## 답 하나하나\n")
    print(f"- 첫 명령 낱말이 같음: {pct(sum(first(a) == first(b) for a, b in pairs), len(pairs))}")
    print(f"- 계획 전체(N까지)가 같음: {pct(sum(a['plan'] == b['plan'] for a, b in pairs), len(pairs))}")
    print(f"- 답 글이 글자까지 같음: {pct(sum(a['content'] == b['content'] for a, b in pairs), len(pairs))}")
    for i, name in ((0, "정해진"), (1, "뒤집은")):
        same = sum(first(one[k]["answers"][i]) == first(two[k]["answers"][i]) for k in keys)
        print(f"  - {name} 순서만: 첫 명령이 같음 {pct(same, len(keys))}")
    changed = Counter((KO.get(first(a), "-"), KO.get(first(b), "-")) for a, b in pairs if first(a) != first(b))
    print("- 첫 명령이 바뀐 짝(1회 → 2회): " + (", ".join(f"{x} → {y} {n}" for (x, y), n in changed.most_common()) or "없음"))
    three = sum(first(one[k]["answers"][0]) == first(two[k]["answers"][0]) == first(shuffle[k]["answers"][0]) for k in keys if k in shuffle)
    print(f"- 정해진 순서의 답을 세 번(두 순서 관문 1회 · 2회, 순서 섞기 회전 0) 받아 첫 명령이 모두 같은 판: {pct(three, len(keys))}")
    print("\n## 판 단위\n")
    same_how = sum(one[k]["how"] == two[k]["how"] for k in keys)
    print(f"- 두 순서의 일치 여부(채택 · 갈림)가 두 실행에서 같은 판: {pct(same_how, len(keys))}")
    flips = Counter((one[k]["how"], two[k]["how"]) for k in keys if one[k]["how"] != two[k]["how"])
    print("- 바뀐 판: " + (", ".join(f"{x} → {y} {n}" for (x, y), n in flips.items()) or "없음"))
    print("\n| 실행 | M1 두 순서 일치 | M2 가장 많은 명령 | M3 한 줄 룰 | 가장 잘 맞는 한 줄 |\n|---|---|---|---|---|")
    for name, data in (("1회(answers_s4)", one), ("2회(answers_s4_rep)", two)):
        rows = list(data.values())
        adopted = [r for r in rows if r["how"] == "adopted"]
        counts = Counter(word(r["plan"][0]) for r in adopted)
        top = max(counts.values(), default=0)
        hit, line = best_line(adopted)
        print(f"| {name} | {pct(len(adopted), len(rows))} | {pct(top, len(adopted))} | {pct(hit, len(adopted))} | {line} |")


if __name__ == "__main__":
    main()
