"""PR-c의 곁 확인(미리 적은 판정이 아니다). 판정은 pred_gate.py의 P0 · P1 · P2다.

1. 주 기준선을 바꿔도 같은가: 주 기준선(과 두 순서가 갈릴 때 돌아가는 답)을 K2 · K4로 바꿔 LLM 예측기와 견준다.
   주 기준선은 조정용 씨앗에서 K3으로 고정했는데, 검증용 씨앗에서는 K2 · K4가 K3보다 높았다. 그래서 본다.
2. 같은 화면이 얼마나 되나: 화면 글자가 앞선 판과 같은 판의 수(상대가 달라도 처음 몇 턴은 같은 판이 나온다).

사용(LLMTest에서): python results/playstyle/20261210_pred/pred_c_extra.py <판 파일,판 파일> <이름=답 파일,답 파일> [...]
"""
from collections import defaultdict
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from pred_gate import read_answers, sign_test  # noqa: E402
from pred_report import NAMES, add_values, credit, informative, load  # noqa: E402


def main():
    boards = load(sys.argv[1].split(","))
    add_values(boards)
    by_key = {(b["seed"], b["stage"], b["player"], b["turn"]): b for b in boards}
    for item in sys.argv[2:]:
        name, paths = item.split("=", 1)
        rows = []
        for path in paths.split(","):
            rows += read_answers(path, by_key)
        clear = [(b, o) for b, o in rows if informative(b)]
        print(f"\n# {name} (가를 수 있는 판 {len(clear)}개)")
        print("\n| 기준선(돌아가는 답도 이것) | 기준선 | LLM 예측기 | LLM 쪽이 높은 판 · 기준선 쪽이 높은 판 | 전투(LLM · 기준선) | 부호 검정 p | 씨앗별 차의 합 |")
        print("|---|---|---|---|---|---|---|")
        for key in ("K3", "K2", "K4"):
            def system(board, orders, key=key):
                if orders["fwd"]["choiceUid"] == orders["rev"]["choiceUid"]:
                    return float(next(u["hit"] for u in board["units"] if u["uid"] == orders["fwd"]["choiceUid"]))
                return credit(board, key)

            base = sum(credit(b, key) for b, _ in clear) / len(clear)
            mine = sum(system(b, o) for b, o in clear) / len(clear)
            better = sum(system(b, o) > credit(b, key) for b, o in clear)
            worse = sum(system(b, o) < credit(b, key) for b, o in clear)
            battles, seeds = defaultdict(float), defaultdict(float)
            for b, o in clear:
                diff = system(b, o) - credit(b, key)
                battles[(b["seed"], b["stage"], b["player"])] += diff
                seeds[b["seed"]] += diff
            wins = sum(v > 1e-9 for v in battles.values())
            losses = sum(v < -1e-9 for v in battles.values())
            print(f"| {NAMES[key]} | {base:.1%} | {mine:.1%} | {better} · {worse} | {wins} · {losses} | "
                  f"{sign_test(wins, losses):.3f} | " + ", ".join(f"{s}: {v:+.2f}" for s, v in sorted(seeds.items())) + " |")
        seen, repeated, repeated_clear = set(), 0, 0
        for b, o in rows:
            text = o["fwd"]["user"]
            if text in seen:
                repeated += 1
                repeated_clear += informative(b)
            seen.add(text)
        print(f"\n- 화면 글자가 앞선 판과 같은 판: {repeated} / {len(rows)} (가를 수 있는 판 가운데 {repeated_clear} / {len(clear)})")


if __name__ == "__main__":
    main()
