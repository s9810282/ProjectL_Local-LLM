"""게임 AI의 조정 값만 고친 설정들 가운데 하나를 고른다(측정 문서 docs/2026-12-08-game-ai-values-only-measurement.md §2).

사용(LLMTest에서): python results/playstyle/20261208_gv/gv_pick.py <도장>_gv1 [<옛 복제 접두>]
  접두_<꼬리표>_g* 폴더의 battles.csv를 읽는다. 옛 복제 접두를 주면 game의 판마다 결과(승패, 라운드)가 그 기록과 같은지 센다.
고르는 규칙(재기 전에 적은 것): 바꾼 여섯 설정 가운데 시간 초과가 없고 적 승이 가장 많은 것. 같으면 plan8:c1 상대의 적 승이 많은 것,
그래도 같으면 아래 ORDER에서 앞쪽(게임 값에 가까운 것).
"""
from collections import Counter
import csv
from pathlib import Path
import sys

sys.stdout.reconfigure(encoding="utf-8")
ORDER = ["t50", "t100", "t200", "def", "dt100", "dt200"]
VALUES = {"game": "20 · 20 · 200", "t50": "20 · 50 · 200", "t100": "20 · 100 · 200", "t200": "20 · 200 · 200",
          "def": "50 · 50 · 50", "dt100": "50 · 100 · 50", "dt200": "50 · 200 · 50"}
SIM = Path("results/sim")


def rows(prefix: str) -> list[dict]:
    found = []
    for folder in sorted(SIM.glob(prefix + "_g*")):
        if folder.is_dir():
            with (folder / "battles.csv").open(encoding="utf-8-sig", newline="") as source:
                found.extend(csv.DictReader(source))
    return found


def main() -> None:
    stamp = sys.argv[1]
    table = {}
    for tag in ["game", *ORDER]:
        games = rows(f"{stamp}_{tag}")
        outcomes = Counter(row["outcome"] for row in games)
        wins = outcomes["enemy_win"]
        timeouts = len(games) - outcomes["enemy_win"] - outcomes["player_win"]
        hard = sum(1 for row in games if row["outcome"] == "enemy_win" and row["player"].endswith("plan8:c1"))
        table[tag] = {"games": len(games), "wins": wins, "hard": hard, "timeouts": timeouts, "outcomes": dict(outcomes),
                      "enemy": sorted({row["enemy"] for row in games})}
    print("| 꼬리표 | 목숨값 · 위협 회피 · 다음 턴 접근 | 판 | 적 승 | plan8:c1 상대 적 승 | 시간 초과 | 적 이름 |")
    print("|---|---|---:|---:|---:|---:|---|")
    for tag, item in table.items():
        print(f"| {tag} | {VALUES[tag]} | {item['games']} | {item['wins']} | {item['hard']} | {item['timeouts']} | "
              f"{' '.join(item['enemy'])} |")
    allowed = [tag for tag in ORDER if table[tag]["games"] and table[tag]["timeouts"] == 0]
    if allowed:
        best = max(allowed, key=lambda tag: (table[tag]["wins"], table[tag]["hard"], -ORDER.index(tag)))
        print(f"\n고른 것: {best} ({VALUES[best]}) — 적 승 {table[best]['wins']}/{table[best]['games']}")
    else:
        print("\n조건을 지키는 설정이 없다(고르지 않는다).")
    if len(sys.argv) > 2:
        key = lambda row: (row["stage"], row["seed"], row["player"])
        old = {key(row): (row["outcome"], row["rounds"]) for row in rows(sys.argv[2])}
        new = {key(row): (row["outcome"], row["rounds"]) for row in rows(f"{stamp}_game")}
        same = sum(1 for k, value in new.items() if old.get(k) == value)
        print(f"\n옛 출력 확인: game의 판마다 결과(승패 · 라운드)가 {sys.argv[2]}와 같은 판 {same}/{len(new)} (옛 기록 {len(old)}판)")


if __name__ == "__main__":
    main()
