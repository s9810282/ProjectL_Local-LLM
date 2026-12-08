"""까닭 없는 움직임 검토: 추린 유닛 턴을 세고(설정·상대·판·병종별), 새 룰이면 결정 자료로 까닭을 가른다.

사용(LLMTest에서): python results/playstyle/20261207_rbd_review/review_count.py <출력 폴더> <units jsonl> [...]
출력: <출력 폴더>/counts.json, counts.md, flagged_<이름>.jsonl(추린 유닛 턴. 새 룰의 꼴 나누기는 review_patterns.py)
판정 선과 견주지 않는다. 무엇이 얼마나, 왜 보이는지만 낸다.
"""
from __future__ import annotations

from collections import Counter, defaultdict
import json
from pathlib import Path
import sys

KINDS = ("retreat", "hold", "undo", "decline")
KIND_NAME = {"retreat": "물러남", "hold": "제자리", "undo": "되돌림", "decline": "안 침"}
CAT_NAME = {"MAIN": "메인 직군", "RIDER": "기병", "HEAVY": "중장", "CANNON": "포병", "BOSS": "보스"}
TERMS = ("gain", "will", "next", "loss", "together", "advance", "place")
TERM_NAME = {"gain": "얻는 것", "will": "공격 의지", "next": "다음 턴", "loss": "잃는 것", "together": "함께 맞음",
             "advance": "전진", "place": "병종 자리"}


def flags(row: dict) -> dict:
    """유닛 턴 하나의 기계적 표지."""
    quiet = not row["acted"]
    # 거리는 그 유닛이 행동한 순간에 살아 있던 상대까지의 걸음이다(같은 턴에 앞 유닛이 가까운 상대를 잡았으면 뺀다).
    measured = row["dn_from"] is not None and row["dn_to"] is not None
    hold = quiet and not row["moved"] and row["ongoing"] and row["alive_end"]
    return {
        "retreat": quiet and row["moved"] and measured and row["dn_to"] > row["dn_from"],
        "hold": hold and row["could_move"] and row["room"] > 0,
        "hold_stuck": hold and not (row["could_move"] and row["room"] > 0),
        "undo": row["undo"],
        "decline": row["declined"] and row["can_attack"],
        "decline_still": row["declined_still"] and row["can_attack"],
        "sidestep": quiet and row["moved"] and measured and row["dn_to"] == row["dn_from"],
    }


def decline_streaks(rows: list[dict], least: int = 3) -> int:
    """같은 유닛이 least개 이상의 이어진 적 턴에서 '안 침'이었던 유닛 턴 수(대치를 설정끼리 견주려고)."""
    by: dict = defaultdict(list)
    for row in rows:
        if flags(row)["decline"]:
            by[(row["file"], row["uid"])].append(row["turn"])
    total = 0
    for turns in by.values():
        turns.sort()
        run = 1
        for before, after in zip(turns, turns[1:] + [None]):
            if after is not None and after == before + 1:
                run += 1
                continue
            if run >= least:
                total += run
            run = 1
    return total


def quiet_turns(rows: list[dict]) -> tuple[int, int]:
    """(적 턴 수, 그 가운데 적 유닛이 하나도 공격하지 않았고 칠 수 있던 유닛은 있던 적 턴 수)."""
    turns: dict = defaultdict(lambda: [False, False])
    for row in rows:
        seen = turns[(row["file"], row["turn"])]
        seen[0] = seen[0] or row["acted"]
        seen[1] = seen[1] or flags(row)["decline"]
    return len(turns), sum(1 for acted, declined in turns.values() if not acted and declined)


def first_decision(row: dict) -> dict | None:
    for decision in row.get("decisions") or []:
        if not decision["moved"]:
            return decision
    return None


def delta(chosen: dict, other: dict) -> dict:
    return {term: chosen["terms"].get(term, 0) - other["terms"].get(term, 0) for term in TERMS}


def why(row: dict, mark: dict) -> dict:
    """새 룰의 결정 자료로 까닭을 읽는다: 고른 후보가 '자연스러워 보였을 후보'를 어느 항으로 얼마나 이겼나.

    견줄 후보: 안 침 → 가장 좋은 공격 후보. 물러남 → 멀어지지 않는 가장 좋은 조용한 후보.
    제자리 → 가장 좋은 이동 후보(상대 쪽으로 가까워지는 것이 있으면 그것).
    """
    decision = first_decision(row)
    if decision is None:
        return {"cause": "결정 자료 없음"}
    chosen = decision["chosen"]
    out = {"ties": decision["ties"], "tie_cells": decision["tie_cells"], "toward": decision["toward"],
           "chosen_total": chosen["total"], "chosen_terms": chosen["terms"]}
    if mark["decline"]:
        other, label = decision["best_attack"], "가장 좋은 공격 후보"
    elif mark["retreat"]:
        other, label = decision["best_not_back"], "멀어지지 않는 가장 좋은 후보"
    elif mark["hold"]:
        other, label = decision["best_closer"] or decision["best_moving"], "가장 좋은 이동 후보"
    else:
        other, label = decision["best_not_back"], "멀어지지 않는 가장 좋은 후보"
    out["against"] = label
    if other is None:
        out["cause"] = "견줄 후보 없음"
        return out
    diff = delta(chosen, other)
    margin = chosen["total"] - other["total"]
    out.update({"margin": margin, "diff": diff, "other": other})
    if margin == 0:
        out["cause"] = "동점"
        return out
    plus = {term: value for term, value in diff.items() if value > 0}
    out["cause"] = max(plus, key=plus.get) if plus else "?"
    return out


def load(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line]


def rate(part: int, whole: int) -> str:
    return f"{part} ({100 * part / whole:.1f}%)" if whole else "0"


def table(rows: list[dict], key, title: str) -> list[str]:
    groups: dict = defaultdict(list)
    for row in rows:
        groups[key(row)].append(row)
    lines = [f"| {title} | 유닛 턴 | 물러남 | 제자리 | 되돌림 | 안 침 | (그중 제자리에서 칠 수 있었음) | 넷 중 하나라도 | 옆걸음(참고) | 묶인 제자리(참고) |",
             "|---|---|---|---|---|---|---|---|---|---|"]
    for name in sorted(groups):
        group = groups[name]
        marks = [flags(row) for row in group]
        count = Counter()
        for mark in marks:
            for kind, on in mark.items():
                count[kind] += bool(on)
            count["any"] += any(mark[kind] for kind in KINDS)
        n = len(group)
        lines.append(f"| {name} | {n} | {rate(count['retreat'], n)} | {rate(count['hold'], n)} | {rate(count['undo'], n)} | "
                     f"{rate(count['decline'], n)} | {rate(count['decline_still'], n)} | {rate(count['any'], n)} | "
                     f"{rate(count['sidestep'], n)} | {rate(count['hold_stuck'], n)} |")
    return lines


def main() -> int:
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    text: list[str] = []
    counts: dict = {}
    for path in map(Path, sys.argv[2:]):
        rows = [row for row in load(path) if not row["waiting"]]
        name = rows[0]["enemy"]
        battles = len({row["file"] for row in rows})
        text += [f"## {name} — 판 {battles}, 유닛 턴 {len(rows)}", ""]
        text += table(rows, lambda r: "전체", "묶음") + [""]
        text += table(rows, lambda r: r["player"], "상대") + [""]
        text += table(rows, lambda r: r["stage"], "판") + [""]
        text += table(rows, lambda r: CAT_NAME.get(r["cat"], r["cat"]), "병종") + [""]
        streak = decline_streaks(rows)
        enemy_turns, silent = quiet_turns(rows)
        text += [f"- 같은 유닛이 세 적 턴 이상 이어서 '안 침'이었던 유닛 턴: {streak}",
                 f"- 적 턴 {enemy_turns}개 가운데, 칠 수 있는 유닛이 있었는데 아무도 공격하지 않은 적 턴: {silent}", ""]
        cases = []
        cause = {kind: Counter() for kind in KINDS}
        for row in rows:
            mark = flags(row)
            if not any(mark[kind] for kind in KINDS):
                continue
            reason = why(row, mark) if row.get("decisions") is not None else {}
            for kind in KINDS:
                if mark[kind]:
                    cause[kind][reason.get("cause", "-")] += 1
            cases.append({**{k: v for k, v in row.items() if k != "decisions"},
                          "marks": [kind for kind in KINDS if mark[kind]], "still": mark["decline_still"], "why": reason})
        if any(row.get("decisions") is not None for row in rows):
            text += ["고른 후보가 견줄 후보를 이긴 가장 큰 항(새 룰의 결정 자료):", "",
                     "| 추린 것 | " + " | ".join(f"{TERM_NAME.get(k, k)}" for k in (*TERMS, "동점", "견줄 후보 없음", "결정 자료 없음")) + " |",
                     "|---|" + "---|" * (len(TERMS) + 3)]
            for kind in KINDS:
                text.append(f"| {KIND_NAME[kind]} | " + " | ".join(str(cause[kind].get(k, 0)) for k in (*TERMS, "동점", "견줄 후보 없음", "결정 자료 없음")) + " |")
            text.append("")
        (out / f"flagged_{name.replace(':', '_')}.jsonl").write_bytes(
            "".join(json.dumps(case, ensure_ascii=False, separators=(",", ":")) + "\n" for case in cases).encode("utf-8"))
        marks = [flags(row) for row in rows]
        counts[name] = {"battles": battles, "unit_turns": len(rows),
                        **{kind: sum(bool(m[kind]) for m in marks) for kind in (*KINDS, "decline_still", "sidestep", "hold_stuck")},
                        "any": sum(any(m[kind] for kind in KINDS) for m in marks),
                        "decline_streak3": streak, "enemy_turns": enemy_turns, "silent_turns": silent,
                        "cause": {kind: dict(cause[kind]) for kind in KINDS}}
    (out / "counts.md").write_bytes(("\n".join(text) + "\n").encode("utf-8"))
    (out / "counts.json").write_bytes((json.dumps(counts, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
    sys.stdout.reconfigure(encoding="utf-8")
    print("\n".join(text))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
