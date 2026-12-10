"""상대 턴 예측 관문 실험(PR-a)의 기준선 값. 설계 docs/2026-12-10-llm-opponent-turn-prediction-gate-design.md §2.4 · §3 · §6.

pred_collect.py가 남긴 판 파일을 읽어 기준선 K0~K4의 맞힘 비율과 PA를 낸다. LLM은 쓰지 않는다.

  쓸 수 있는 판   = 우리 유닛이 둘 이상인 판
  가를 수 있는 판 = 그 가운데 맞은 유닛과 맞지 않은 유닛이 모두 있는 판. 주 지표는 이 판에서만 센다
  맞힘 비율       = 가를 수 있는 판 가운데, 기준선의 값이 가장 큰 유닛이 실제로 맞은 판의 비율.
                   동점이면 동점 유닛 가운데 맞은 유닛의 비율을 그 판의 점수로 준다(무작위로 깼을 때의 기댓값)
  판 안 짝 맞힘   = 같은 판의 (맞은 유닛, 안 맞은 유닛) 짝에서 맞은 쪽의 값이 더 큰 비율. 동점은 0.5

  K0 무작위            그 판의 맞은 유닛 비율(계산값)
  K1 닿는 상대 수       reach
  K2 새 룰의 손실 어림   lost
  K3 지난 턴을 센 보정   lost × (그 병종이 이 판(전투)에서 닿았을 때 맞은 횟수 + 1) ÷ (닿은 횟수 + 2)
  K4 상대 모델로 둬 봄   model(smart로 둬 본 뒤 잃은 체력 몫). 아무도 안 맞으면 K2의 값을 쓴다
  주 기준선 = K1~K4 가운데 맞힘 비율이 가장 높은 것(같으면 번호가 작은 것). PA = 그 값이 90% 미만.

사용(LLMTest에서): python results/playstyle/20261210_pred/pred_report.py <판 파일> [...]
"""
from collections import defaultdict
from pathlib import Path
import json
import statistics
import sys

sys.stdout.reconfigure(encoding="utf-8")

NAMES = {"K0": "K0 무작위", "K1": "K1 닿는 상대 수", "K2": "K2 새 룰의 손실 어림", "K3": "K3 지난 턴을 센 보정",
         "K4": "K4 상대 모델로 둬 봄"}
PA_LINE = 0.90


def load(paths):
    boards = []
    for path in paths:
        with Path(path).open(encoding="utf-8") as handle:
            boards += [json.loads(line) for line in handle if line.strip()]
    return boards


def add_values(boards):
    """판마다 유닛에 K1~K4의 값을 붙인다. K3은 같은 전투의 앞선 판(우리 유닛이 하나뿐인 판 포함)에서 센다."""
    battles = defaultdict(list)
    for board in boards:
        battles[(board["seed"], board["stage"], board["player"])].append(board)
    for rows in battles.values():
        rows.sort(key=lambda b: b["turn"])
        reached, struck = defaultdict(int), defaultdict(int)
        for board in rows:
            model_any = any(u["model"] > 0 for u in board["units"])
            board["modelAny"] = model_any
            for unit in board["units"]:
                kind = unit["kind"]
                unit["K1"] = unit["reach"]
                unit["K2"] = unit["lost"]
                unit["K3"] = unit["lost"] * (struck[kind] + 1) / (reached[kind] + 2)
                unit["K4"] = unit["model"] if model_any else unit["lost"]
            for unit in board["units"]:
                if unit["reach"] > 0:
                    reached[unit["kind"]] += 1
                    struck[unit["kind"]] += unit["hit"]
    return battles


def usable(board):
    return len(board["units"]) >= 2


def informative(board):
    hits = sum(u["hit"] for u in board["units"])
    return usable(board) and 0 < hits < len(board["units"])


def credit(board, key):
    """그 기준선이 고른 유닛이 맞았나(동점이면 기댓값)."""
    if key == "K0":
        return sum(u["hit"] for u in board["units"]) / len(board["units"])
    top = max(u[key] for u in board["units"])
    tied = [u for u in board["units"] if u[key] == top]
    return sum(u["hit"] for u in tied) / len(tied)


def concordance(boards, key):
    won = pairs = 0.0
    for board in boards:
        hit = [u for u in board["units"] if u["hit"]]
        miss = [u for u in board["units"] if not u["hit"]]
        for a in hit:
            for b in miss:
                pairs += 1
                won += 1.0 if a[key] > b[key] else 0.5 if a[key] == b[key] else 0.0
    return won / pairs if pairs else float("nan")


def rate(boards, key):
    return statistics.fmean(credit(b, key) for b in boards) if boards else float("nan")


def table(title, groups, keys):
    print(f"\n**{title}**\n")
    print("| 나눔 | 가를 수 있는 판 | " + " | ".join(keys) + " |")
    print("|---|---|" + "---|" * len(keys))
    for label, rows in groups:
        if not rows:
            print(f"| {label} | 0 | " + " | ".join("—" for _ in keys) + " |")
            continue
        print(f"| {label} | {len(rows)} | " + " | ".join(f"{rate(rows, k):.1%}" for k in keys) + " |")


def main():
    paths = sys.argv[1:]
    boards = load(paths)
    battles = add_values(boards)
    good = [b for b in boards if usable(b)]
    clear = [b for b in good if informative(b)]
    units = [u for b in good for u in b["units"]]
    print(f"# 기준선 값 — 판 파일 {', '.join(Path(p).name for p in paths)}")
    print(f"- 전투 {len(battles)}판(판이 하나라도 남은 것), 판 {len(boards)}개, 쓸 수 있는 판(우리 유닛 둘 이상) {len(good)}개, "
          f"가를 수 있는 판 {len(clear)}개({len(clear) / len(good):.1%})")
    none = sum(1 for b in good if not any(u["hit"] for u in b["units"]))
    every = sum(1 for b in good if all(u["hit"] for u in b["units"]))
    print(f"- 가를 수 없는 판: 아무도 안 맞음 {none}개, 모두 맞음 {every}개")
    print(f"- 유닛 {len(units)}개: 맞음 {sum(u['hit'] for u in units) / len(units):.1%}, "
          f"쓰러짐 {sum(u['killed'] for u in units) / len(units):.1%}, "
          f"잃은 체력 몫 평균 {statistics.fmean(u['actual'] for u in units):.3f}")
    odd = sum(1 for u in units if u["hit"] != u["targeted"])
    print(f"- '체력이 줄었다'와 '공격의 대상이 됐다'가 다른 유닛 {odd}개"
          f"(대상이 됐지만 체력이 안 준 것 {sum(1 for u in units if u['targeted'] and not u['hit'])}, "
          f"대상이 아닌데 체력이 준 것 {sum(1 for u in units if u['hit'] and not u['targeted'])})")

    print("\n**닿는 상대 수별 (쓸 수 있는 판의 유닛)** — 설계 전 조사의 눈금(7 · 40 · 61 · 82%)과 견줄 것\n")
    print("| 닿는 상대 | 유닛 | 맞음 | 쓰러짐 | 잃은 체력 몫 | 손실 어림 lost ‰ 평균 |")
    print("|---|---|---|---|---|---|")
    for count in range(5):
        rows = [u for u in units if min(u["reach"], 4) == count]
        if rows:
            print(f"| {count}{'명 이상' if count == 4 else '명'} | {len(rows)} | {sum(u['hit'] for u in rows) / len(rows):.1%} | "
                  f"{sum(u['killed'] for u in rows) / len(rows):.1%} | {statistics.fmean(u['actual'] for u in rows):.3f} | "
                  f"{statistics.fmean(u['lost'] for u in rows):.0f} |")

    keys = ["K0", "K1", "K2", "K3", "K4"]
    print("\n## 기준선 (가를 수 있는 판)\n")
    print("| 기준선 | 맞힘 비율 | 판 안 짝 맞힘 |")
    print("|---|---|---|")
    for key in keys:
        pair = "—" if key == "K0" else f"{concordance(clear, key):.3f}"
        print(f"| {NAMES[key]} | {rate(clear, key):.1%} | {pair} |")
    fallback = sum(1 for b in clear if not b["modelAny"])
    print(f"\n- K4에서 상대 모델이 아무도 맞히지 않아 K2의 값을 쓴 판: {fallback} / {len(clear)}")
    same = sum(1 for b in clear if credit(b, "K2") == credit(b, "K3"))
    print(f"- K2와 K3의 점수가 같은 판: {same} / {len(clear)}")

    players = sorted({b["player"] for b in clear})
    table("상대별", [(p, [b for b in clear if b["player"] == p]) for p in players], keys)
    table("적 턴 순서별", [("첫 적 턴 뒤", [b for b in clear if b["turn"] == 1]),
                          ("둘째", [b for b in clear if b["turn"] == 2]),
                          ("셋째 이후", [b for b in clear if b["turn"] >= 3])], keys)
    sizes = sorted({min(len(b["units"]), 6) for b in clear})
    table("우리 유닛 수별", [(f"{n}{'기 이상' if n == 6 else '기'}", [b for b in clear if min(len(b["units"]), 6) == n])
                            for n in sizes], keys)

    best = max(["K1", "K2", "K3", "K4"], key=lambda k: (round(rate(clear, k), 6), -int(k[1])))
    value = rate(clear, best)
    print(f"\n## 주 기준선과 PA\n")
    print(f"- 주 기준선: **{NAMES[best]}** (맞힘 비율 {value:.1%})")
    print(f"- PA(주 기준선의 맞힘 비율이 {PA_LINE:.0%} 미만): **{'넘음' if value < PA_LINE else '못 넘음 — LLM을 돌리기 전에 멈추고 여쭌다'}**")
    print(f"- 주 기준선이 틀린 몫(LLM에게 남는 자리): {1 - value:.1%} (가를 수 있는 판 {len(clear)}개 가운데 {(1 - value) * len(clear):.1f}개)")


if __name__ == "__main__":
    main()
