"""성격을 판마다 따로 본다(2026-12-07, 사용자 눈 점검 "P30에서는 성격 차이가 안 보인다, 대체로는 보인다"의 확인).

미리 적은 판정이 아니라 보고다. 판정 선(P1·P3)은 값 도구 rb_report.py가 낸다.
  1) 그림 페이지의 네 판(상대 plan8:c1, 씨앗 1): 처음 네 적 턴마다 무모·신중의 수가 새 기준과 같은가
  2) 15판 각각(판마다 상대 셋 × 씨앗 여덟 = 24판):
     - 첫 적 턴에서 새 기준과 다른 수를 둔 유닛 결정의 비율(시작 판이 같은 판만, 값 도구의 P1과 같은 방법)
     - 처음 네 적 턴의 수가 새 기준과 모두 같은 판의 수, 처음 갈리는 적 턴
     - 태도 지표(노출 C2 · 칠 수 없을 때 접근 D3 · 교전 뒤 후퇴 B5 · 적 턴당 잃은 적 C1t)를 판마다 모은 값

사용(LLMTest에서): python results/playstyle/20261207_rbd/rbd_persona_by_stage.py <자료 폴더> <그림 JSON> tac=<접두> reckless=<접두> cautious=<접두>
"""
from collections import Counter, defaultdict
import json
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(HERE.parent / "20261207_rbc"))
sys.stdout.reconfigure(encoding="utf-8")

import rb_report as rr  # noqa: E402
from sim.playstyle_compare import pooled  # noqa: E402

TURNS = 4
METRICS = (("C2", "노출"), ("D3", "칠 수 없을 때 접근"), ("B5", "교전 뒤 후퇴"), ("C1t", "적 턴당 잃은 적"))
LABEL = {"tac": "새 기준", "reckless": "무모", "cautious": "신중"}


def enemy_turns(data):
    """처음 네 적 턴마다 적이 둔 수(이동의 끝 칸, 공격의 조준과 맞은 대상)."""
    turns, where = [], None
    for entry in data["actions"][-1]["log"]:
        if entry["type"] == "turn_begin":
            where = None
            if entry["side"] == "enemy" and len(turns) < TURNS:
                where = []
                turns.append(where)
            elif entry["side"] == "enemy":
                break
            continue
        if where is None:
            continue
        if entry["type"] == "move" and entry.get("path"):
            where.append(("move", entry["uid"], tuple(entry["path"][-1])))
        elif entry["type"] == "attack":
            aim = entry.get("aim")
            where.append(("attack", entry["uid"], tuple(aim) if isinstance(aim, list) else aim,
                          tuple(sorted(h["target"] for h in entry.get("hits", [])))))
    return turns


def first_split(base, other):
    """처음 네 적 턴 가운데 수가 처음 갈리는 턴(1~4). 모두 같으면 None."""
    for index in range(TURNS):
        a = base[index] if index < len(base) else None
        b = other[index] if index < len(other) else None
        if a != b:
            return index + 1
    return None


def main():
    data, look = Path(sys.argv[1]), Path(sys.argv[2])
    runs = {}
    for item in sys.argv[3:]:
        name, prefix = item.split("=", 1)
        runs[name] = rr.Run(name, prefix, data, None)
    tac = runs["tac"]
    personas = [runs[name] for name in ("reckless", "cautious")]
    base = tac.records()
    records = {run.name: run.records() for run in personas}

    print("# 성격을 판마다 따로 보기 — 본 측정(씨앗 0~7, 상대 rush · plan8:c1 · plan8:r0:c1)\n")
    print("## 1 그림 페이지의 네 판 (상대 plan8:c1, 씨앗 1) — 처음 네 적 턴의 수가 새 기준과 같은가\n")
    print("| 판 | 무모: 적 턴 1 · 2 · 3 · 4 | 신중: 적 턴 1 · 2 · 3 · 4 |\n|---|---|---|")
    pages = json.loads(look.read_text(encoding="utf-8"))["stages"]
    for stage in pages:
        columns = {c["label"]: c for c in stage["groups"][0]["columns"]}
        cells = []
        for label in ("무모", "신중"):
            marks = []
            for index in range(TURNS):
                a = columns["새 기준"]["turns"][index]["actions"] if index < len(columns["새 기준"]["turns"]) else None
                b = columns[label]["turns"][index]["actions"] if index < len(columns[label]["turns"]) else None
                marks.append("끝남" if a is None and b is None else "같음" if a == b else "다름")
            cells.append(" · ".join(marks))
        print(f"| {stage['stage']} | {cells[0]} | {cells[1]} |")

    stages = sorted({key[0] for key in base})
    print("\n## 2 판마다: 새 기준과 얼마나 다르게 두는가 (판마다 24판)\n")
    print("| 판 | 무모: 첫 적 턴에서 다른 유닛 결정 | 무모: 처음 네 적 턴이 모두 같은 판 | 무모: 처음 갈리는 적 턴(1 · 2 · 3 · 4) | "
          "신중: 첫 적 턴에서 다른 유닛 결정 | 신중: 처음 네 적 턴이 모두 같은 판 | 신중: 처음 갈리는 적 턴(1 · 2 · 3 · 4) |")
    print("|---|---|---|---|---|---|---|")
    totals = {run.name: Counter() for run in personas}
    quiet = []
    for stage in stages:
        cells, same_counts = [], []
        for run in personas:
            mine = {k: v for k, v in records[run.name].items() if k[0] == stage}
            ours = {k: v for k, v in base.items() if k[0] == stage}
            n, _, differ, units = rr.first_turn_difference(ours, mine)
            splits = Counter(first_split(enemy_turns(ours[k]), enemy_turns(mine[k])) for k in ours if k in mine)
            same = splits[None]
            same_counts.append(same)
            totals[run.name].update({"differ": differ, "units": units, "same": same, "battles": len(ours), "n": n})
            cells += [f"{differ}/{units} = {differ / units:.0%}" if units else "—", f"{same}/{len(ours)}",
                      " · ".join(str(splits[i]) for i in range(1, TURNS + 1))]
        if all(count >= len(ours) // 2 for count in same_counts):
            quiet.append(stage)
        print(f"| {stage.replace('Combat_LD_', '')} | " + " | ".join(cells) + " |")
    cells = []
    for run in personas:
        t = totals[run.name]
        cells += [f"{t['differ']}/{t['units']} = {t['differ'] / t['units']:.1%}", f"{t['same']}/{t['battles']}", ""]
    print("| **모두** | " + " | ".join(cells) + " |")
    print(f"\n- 무모와 신중 모두 처음 네 적 턴이 새 기준과 같은 판이 절반(12판) 이상인 판: "
          f"{', '.join(s.replace('Combat_LD_', '') for s in quiet) or '없음'}")

    print("\n## 3 판마다: 태도 지표 (새 기준 → 무모 / 신중)\n")
    print("| 판 | " + " | ".join(f"{name} {label}" for name, label in METRICS) + " |")
    print("|---|" + "---|" * len(METRICS))
    by_stage = {name: defaultdict(list) for name in runs}
    for name, run in runs.items():
        for key, row in run.style.items():
            by_stage[name][key[0]].append(row)
    moved = {name: Counter() for name, _ in METRICS}
    for stage in stages:
        cells = []
        for name, _ in METRICS:
            values = [pooled(by_stage[run][stage], name) for run in ("tac", "reckless", "cautious")]
            cells.append(f"{rr.fmt(values[0])} → {rr.fmt(values[1])} / {rr.fmt(values[2])}")
            if None not in values:
                up_r, up_c = values[1] - values[0], values[2] - values[0]
                moved[name]["반대"] += up_r * up_c < 0
                moved[name]["같은 쪽"] += up_r * up_c > 0
                moved[name]["한쪽이 그대로"] += up_r * up_c == 0
        print(f"| {stage.replace('Combat_LD_', '')} | " + " | ".join(cells) + " |")
    cells = []
    for name, _ in METRICS:
        values = [pooled(list(runs[run].style.values()), name) for run in ("tac", "reckless", "cautious")]
        cells.append(f"{rr.fmt(values[0])} → {rr.fmt(values[1])} / {rr.fmt(values[2])}")
    print("| **모두** | " + " | ".join(cells) + " |")
    print("\n- 무모와 신중이 새 기준에서 반대쪽으로 움직인 판의 수(15판 가운데): "
          + ", ".join(f"{label} {moved[name]['반대']}(같은 쪽 {moved[name]['같은 쪽']})" for name, label in METRICS))


if __name__ == "__main__":
    main()
