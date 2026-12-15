"""F2의 선이 어느 만한 차이인지 가늠한다(참고. 이 값을 보고 선을 고치지 않는다. 설계 §10.5).

9B 지휘관 본 측정(2026-12-10, 씨앗 26 ~ 33, 360판씩)에 저장된 값에서 같은 법으로 흔들림을 내고, 있는 성격과 복제가 몇 지표에서 다른지 센다.
새 판을 두지 않는다. 사용(LLMTest에서): python results/playstyle/20261215_pbb/line_check.py
"""
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))

import sieve  # noqa: E402

DATA = Path("results/playstyle/20261210_cmd9bm/values")
PREFIX = "20261210T121300Z_cmd9bm_"
RUNS = {"reck": "무모(잃는 것 × 0.5 · 전진 × 1.5)", "caut": "신중(잃는 것 × 1.5 · 전진 × 0.7)", "game": "복제"}


def main() -> None:
    for name in ("tac", *RUNS):
        if not (DATA / f"ps_{name}" / "battles.csv").exists() or not (DATA / f"k_{name}.csv").exists():
            raise SystemExit(f"저장된 값이 없습니다: {name}")
    tac = sieve.rb.Run("tac", PREFIX + "tac", DATA, None)
    seeds = sorted({key[1] for key in tac.outcome})
    swing = {m: statistics.stdev([sieve.value(tac, m, seed) for seed in seeds]) for m in sieve.METRICS}
    print(f"씨앗 {seeds[0]} ~ {seeds[-1]}, {len(tac.outcome)}판씩\n")
    print("| 설정 | " + " | ".join(f"{m} {label}" for m, label in sieve.METRICS.items()) + " | 선을 넘은 지표 | F2 |")
    print("|---|" + "---|" * (len(sieve.METRICS) + 2))
    print("| 기준 룰의 값(흔들림) | " + " | ".join(f"{sieve.value(tac, m):.3f} ({swing[m]:.4f})" for m in sieve.METRICS) + " | | |")
    for name, label in RUNS.items():
        run = sieve.rb.Run(name, PREFIX + name, DATA, None)
        gaps = {m: (sieve.value(run, m) - sieve.value(tac, m)) / swing[m] for m in sieve.METRICS}
        over = [m for m, gap in gaps.items() if abs(gap) > sieve.TIMES]
        print(f"| {label} | " + " | ".join(f"{gap:+.1f}배" for gap in gaps.values()) + f" | {', '.join(over) or '없음'} | {'다르다' if len(over) >= sieve.NEEDED else '다르지 않다'} |")


if __name__ == "__main__":
    main()
