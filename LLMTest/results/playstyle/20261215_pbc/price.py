"""PB-c의 함께 보고할 것(설계 §6): 후보마다의 (다름, 승수), 떨어진 까닭의 분포, 무리마다의 값. 판정이 아니다.

"다름"을 한 수로 만드는 법은 설계에 없다. 결과를 본 뒤에 정했으므로 그림에만 쓴다:
  다름 = F2의 일곱 지표에서 |각본 - 기준 룰| / 기준 룰의 씨앗 사이 흔들림(line.json)을 구해 평균한 것(흔들림의 배수)
사용(LLMTest에서): python results/playstyle/20261215_pbc/price.py  → price.json, price.txt
"""
from collections import Counter
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
PBB = HERE.parent / "20261215_pbb"
sys.stdout.reconfigure(encoding="utf-8")
GROUPS = [("L", "9B가 쓴 각본", HERE / "main_l.json", "151~158"), ("R", "무작위(고르게)", HERE / "main_r.json", "151~158"),
          ("S", "무작위(실제로 나온 수)", HERE / "main_s.json", "151~158"), ("H", "손 각본", PBB / "main_h.json", "143~150")]


def rank(values: list[float]) -> list[float]:
    order = sorted(range(len(values)), key=values.__getitem__)
    out = [0.0] * len(values)
    at = 0
    while at < len(order):
        end = at
        while end + 1 < len(order) and values[order[end + 1]] == values[order[at]]:
            end += 1
        for place in range(at, end + 1):
            out[order[place]] = (at + end) / 2
        at = end + 1
    return out


def spearman(a: list[float], b: list[float]) -> float:
    a, b = rank(a), rank(b)
    ma, mb = sum(a) / len(a), sum(b) / len(b)
    top = sum((x - ma) * (y - mb) for x, y in zip(a, b))
    return top / (sum((x - ma) ** 2 for x in a) * sum((y - mb) ** 2 for y in b)) ** 0.5


def middle(values: list[float]) -> float:
    values = sorted(values)
    half = len(values) // 2
    return values[half] if len(values) % 2 else (values[half - 1] + values[half]) / 2


def main() -> None:
    points, lines = [], []
    for key, title, path, seeds in GROUPS:
        if not path.exists():
            lines.append(f"{title}: 아직 없음")
            continue
        found = {name: f for name, f in json.loads(path.read_text(encoding="utf-8")).items() if name not in ("tac", "game")}
        rows = [{"group": key, "name": name, "wins": f["wins"], "timeouts": f["timeouts"], "apart": round(sum(abs(g) for g in f["gaps"].values() if g is not None) / len(f["gaps"]), 2),
                 "p": round(f["vs_game"][2], 4), "better": f["vs_game"][0], "worse": f["vs_game"][1], "failed": f["f1_failed"], "differ": f["differ"], **{k: round(v, 3) for k, v in f["natural"].items()},
                 "orders": f["f3_main"]["orders"], "all": f["all"]} for name, f in found.items()]
        points += rows
        reasons = Counter(reason for row in rows for reason in row["failed"])
        alone = [f"{row['name']}({row['failed'][0]})" for row in rows if len(row["failed"]) == 1]
        wins, apart = [row["wins"] for row in rows], [row["apart"] for row in rows]
        lines.append(f"{title} {len(rows)}개(씨앗 {seeds}): 적 승 가운데 값 {middle(wins)}, {min(wins)} ~ {max(wins)} | 다름 가운데 값 {middle(apart):.1f}, {min(apart)} ~ {max(apart)}"
                     f" | 다름과 승수의 순위 상관 {spearman(apart, wins):+.2f} | 복제보다 뚜렷이 약하지는 않은 것 {sum('승패' not in row['failed'] for row in rows)}"
                     f" | 자연스러움 셋을 모두 지난 것 {sum(not {'D1', 'D2', 'D3'} & set(row['failed']) for row in rows)}"
                     f"\n  떨어진 까닭: {', '.join(f'{k} {v}' for k, v in reasons.most_common())} | 까닭이 하나뿐: {' '.join(alone) or '없음'}")
    (HERE / "price.json").write_bytes((json.dumps(points, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
    text = "\n".join(lines) + "\n"
    (HERE / "price.txt").write_bytes(text.encode("utf-8"))
    print(text)


if __name__ == "__main__":
    main()
