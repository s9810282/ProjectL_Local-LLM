"""K2 곁 값(판정 아님, 2026-12-12): 두 순서에서 9B가 판을 읽은 글("read")이 얼마나 같은가, 그리고 몇 개를 나란히 보인다.

사용(LLMTest에서): python results/playstyle/20261212_sizecheck/read_compare.py results/playstyle/20261212_sizecheck/answers_k2_9b_read.jsonl
"""
import difflib
import json
from pathlib import Path
import sys

sys.stdout.reconfigure(encoding="utf-8")


def main() -> None:
    rows = [json.loads(line) for line in Path(sys.argv[1]).read_text(encoding="utf-8").splitlines() if line.strip()]
    pairs = [(r, r["answers"][0].get("read", ""), r["answers"][1].get("read", "")) for r in rows]
    same = sum(1 for _, a, b in pairs if a == b)
    ratios = sorted(difflib.SequenceMatcher(None, a, b).ratio() for _, a, b in pairs)
    print(f"# 두 순서의 read 글 (적 턴 {len(rows)}개)\n")
    print(f"- 글자까지 같음: {same}/{len(rows)}")
    print(f"- 닮음(difflib 비율) 가운데값 {ratios[len(ratios) // 2]:.2f}, 아래 4분위 {ratios[len(ratios) // 4]:.2f}, 위 4분위 {ratios[3 * len(ratios) // 4]:.2f}")
    print("\n## 여섯 개를 나란히 (앞에서부터 15개 걸러)\n")
    for r, a, b in pairs[::15]:
        print(f"- {r['stage']} {r['round']}라운드")
        for answer in r["answers"]:
            print(f"  - {'정해진' if answer['order'] == 'fwd' else '뒤집은'} 순서 {answer['plan']}: {answer.get('read', '')}")


if __name__ == "__main__":
    main()
