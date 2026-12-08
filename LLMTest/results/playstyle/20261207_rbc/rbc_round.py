"""기준 줄 값 정하기의 한 축(계획 TP-21): 값마다의 판에서 품질 조건을 보고, 미리 적은 규칙으로 값을 고른다.

사용(LLMTest에서):
  python results/playstyle/20261207_rbc/rbc_round.py <축 이름> <가운데 값의 꼬리표> <복제 접두> <꼬리표>=<접두> [...]
    접두 = results/sim 아래 폴더 이름의 앞부분(예: 20261207T010203Z_rbc_l50). 접두_g* 폴더를 모두 읽는다.
하는 일
  값마다 성격 지표 재집계(sim.playstyle)와 새 값 세기(rb_metrics.py count)를 돌린다. 이미 있으면 다시 돌리지 않는다.
고르는 규칙(재기 전에 적은 것, 계획 TP-21)
  ① 칠 수 있는데 안 침 D1 ≤ 0.15 · 제자리 D2 < 0.10 · 칠 수 없을 때 접근 D3 ≥ 0.75
  ② 적 승 수가 복제의 같은 판보다 6판 넘게 적지 않다
  를 지키는 값 가운데 (K1 ÷ 복제의 K1 + K2 ÷ 복제의 K2) ÷ 2 가 가장 낮은 값.
  가운데 값이 조건을 지키고 가장 낮은 값과의 차이가 0.03 안이면 가운데 값을 고른다. 지키는 값이 없으면 고르지 않는다.
"""
import csv
import json
import os
from pathlib import Path
import subprocess
import sys

HERE = Path(__file__).resolve().parent
RBA = HERE.parent / "20261206_rba" / "rb_metrics.py"
sys.stdout.reconfigure(encoding="utf-8")
ENV = {**os.environ, "PYTHONIOENCODING": "utf-8"}
LINES = {"D1": 0.15, "D2": 0.10, "D3": 0.75}
WIN_SLACK = 6
CLOSE = 0.03


def folders_of(prefix):
    found = sorted(p for p in Path("results/sim").glob(prefix + "_g*") if p.is_dir())
    if not found:
        raise SystemExit(f"결과 폴더가 없습니다: results/sim/{prefix}_g*")
    return found


def read_csv(path):
    with Path(path).open(encoding="utf-8-sig", newline="") as handle:
        return list(csv.DictReader(handle))


def measure(tag, prefix):
    folders = folders_of(prefix)
    battles = [row for folder in folders for row in read_csv(folder / "battles.csv")]
    style = HERE / f"ps_{tag}"
    if not (style / "battles.csv").exists():
        subprocess.run([sys.executable, "-m", "sim.playstyle", *map(str, folders), "--jobs", "4", "--out", str(style)],
                       check=True, env=ENV, stdout=subprocess.DEVNULL)
    counted = HERE / f"k_{tag}.csv"
    if not counted.exists():
        subprocess.run([sys.executable, str(RBA), "count", prefix, "--out", str(counted), "--jobs", "4"],
                       check=True, env=ENV, stdout=subprocess.DEVNULL)
    rows, k_rows = read_csv(style / "battles.csv"), read_csv(counted)
    same = json.loads((style / "run.json").read_text(encoding="utf-8"))

    def pooled(source, num, den):
        top, bottom = sum(float(r[num]) for r in source), sum(float(r[den]) for r in source)
        return top / bottom if bottom else None

    return {
        "tag": tag, "battles": len(battles), "wins": sum(r["outcome"] == "enemy_win" for r in battles),
        "timeouts": sum(r["outcome"] == "timeout" for r in battles), "same": f"{same['same']}/{same['battles']}",
        "replay": sum(int(r["replay_same"]) for r in k_rows),
        "D1": pooled(rows, "D1_num", "D1_den"), "D2": pooled(rows, "D2_num", "D2_den"),
        "D3": pooled(rows, "D3_num", "D3_den"),
        "K1": pooled(k_rows, "multi", "attacks"), "K2": pooled(k_rows, "lethal_cannon", "ends_cannon"),
        "hold": sum(float(r["enemy_hold_ratio"]) for r in battles) / len(battles),
    }


def main():
    axis, center, game_prefix, *items = sys.argv[1:]
    game = measure("game", game_prefix)
    found = [measure(*item.split("=", 1)) for item in items]
    print(f"# {axis} — 값마다 {found[0]['battles']}판(조정용 씨앗), 복제 {game['battles']}판")
    print("\n| 값 | 판 | 적 승 | 시간 초과 | D1 안 침 | D2 제자리 | D3 접근 | K1 함께 맞음 | K2 포병 노출 | 복제 대비(K1·K2 평균) | 조건 |")
    print("|---|---|---|---|---|---|---|---|---|---|---|")
    fmt = lambda v: "—" if v is None else f"{v:.3f}"     # noqa: E731
    print(f"| 복제 game | {game['battles']} | {game['wins']} | {game['timeouts']} | {fmt(game['D1'])} | {fmt(game['D2'])} | "
          f"{fmt(game['D3'])} | {fmt(game['K1'])} | {fmt(game['K2'])} | 1.00 | (기준) |")
    for row in found:
        failed = []
        if row["D1"] is None or row["D1"] > LINES["D1"]:
            failed.append("D1")
        if row["D2"] is None or row["D2"] >= LINES["D2"]:
            failed.append("D2")
        if row["D3"] is None or row["D3"] < LINES["D3"]:
            failed.append("D3")
        if row["wins"] < game["wins"] - WIN_SLACK:
            failed.append("승")
        if row["timeouts"]:
            failed.append("시간 초과")
        row["failed"] = failed
        row["score"] = (row["K1"] / game["K1"] + row["K2"] / game["K2"]) / 2
        print(f"| {row['tag']} | {row['battles']} | {row['wins']} | {row['timeouts']} | {fmt(row['D1'])} | {fmt(row['D2'])} | "
              f"{fmt(row['D3'])} | {fmt(row['K1'])} | {fmt(row['K2'])} | {row['score']:.2f} | "
              f"{'지킴' if not failed else '어김: ' + '·'.join(failed)} |")
    print(f"\n- 다시 돌린 기록이 저장 기록과 같은 판: " + ", ".join(f"{r['tag']} {r['same']}" for r in [game, *found]))
    print(f"- 적 턴마다 아무것도 안 한 유닛의 몫(판 평균): " + ", ".join(f"{r['tag']} {r['hold']:.3f}" for r in [game, *found]))
    passed = [row for row in found if not row["failed"]]
    if not passed:
        print("\n**고르지 않는다: 조건을 지키는 값이 없다.** 멈추고 보고한다.")
        return 1
    best = min(passed, key=lambda r: r["score"])
    middle = next((row for row in passed if row["tag"] == center), None)
    chosen = middle if middle is not None and middle["score"] - best["score"] <= CLOSE else best
    why = ("가운데 값이 조건을 지키고 가장 낮은 값과 0.03 안" if chosen is middle and chosen is not best
           else "조건을 지키는 값 가운데 가장 낮다")
    print(f"\n**고른 값: {chosen['tag']}** ({why}. 가장 낮은 값 {best['tag']} {best['score']:.2f}"
          + (f", 가운데 값 {middle['tag']} {middle['score']:.2f}" if middle is not None else ", 가운데 값은 조건을 어김") + ")")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
