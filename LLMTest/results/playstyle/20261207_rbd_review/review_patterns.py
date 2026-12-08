"""까닭 없는 움직임 검토: 새 룰의 추린 유닛 턴을 결정 자료로 꼴마다 가르고, (가)(나)(다)로 묶는다.

사용(LLMTest에서): python results/playstyle/20261207_rbd_review/review_patterns.py <출력 폴더> <units jsonl(새 룰)> [...]
출력: <출력 폴더>/patterns_<이름>.md, patterns_<이름>.json, cases_<이름>.jsonl

가르는 기준(이 검토가 정한 것. 판정 선이 아니다):
  (가) 판을 보면 까닭이 보이는 것   (나) 저울·규칙으로는 까닭이 있지만 판만 보면 보이지 않는 것   (다) 결함이나 빈틈으로 보이는 것
꼴은 위에서부터 먼저 맞는 것 하나로 정한다.
"""
from __future__ import annotations

from collections import Counter, defaultdict
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))

from review_count import KINDS, KIND_NAME, CAT_NAME, first_decision, flags, why  # noqa: E402

# 꼴 → (묶음, 이름, 한 줄 설명)
PATTERNS = {
    "X1": ("다", "헛된 다음 턴 기대",
           "다음 턴 항이 상대 유닛이 선 칸을 지나가는 길로 걸음을 세어, 실제로는 갈 수 없는 공격 칸을 '다음 턴에 칠 수 있다'로 보았다. "
           "상대 유닛이 길을 막는 것으로 다시 세면 다른 수를 둔다"),
    "X2": ("다", "대치(같은 유닛이 세 턴 넘게 이어서 안 침)",
           "칠 수 있는 공격이 있는데 같은 유닛이 세 적 턴 이상 이어서 치지 않았다. 유닛마다 '들어가면 나만 맞는다'로 보고 아무도 들어가지 않는다"),
    "C2": ("다", "제 편이 길을 막아 선 제자리",
           "공격 칸으로 가는 다음 걸음에 제 편 유닛이 서 있고 다른 길은 돌아가는 길이라 전진 항이 깎여 제자리가 된다(걸음 지도가 유닛을 지나간다)"),
    "C4": ("다", "길에 상대가 서 있어 선 제자리",
           "공격 칸으로 가는 다음 걸음에 상대 유닛이 서 있다(공격 칸이 상대 너머에 있다). 돌아가는 길은 전진 항이 깎여 제자리가 된다"),
    "A0": ("나", "제 편·본진에 번짐이 걸려 안 쏨",
           "상대를 맞히는 조준이 모두 제 편 유닛이나 본진도 함께 맞혀서 조건(F1)으로 빠졌다. 지표(D1)는 본진에 번지는 조준을 '칠 수 있었다'로 센다"),
    "A1": ("나", "칠 수 있었는데 잃는 것이 더 커서 안 침",
           "공격 칸에 서면 다음 상대 턴에 잃을 값(λ를 곱한 것)이 얻는 것 + 공격 의지보다 커서, 닿지 않는 칸에 서거나 물러났다"),
    "A2": ("나", "다음 턴의 더 값진 대상을 보고 이번 공격을 건너뜀",
           "이번에 칠 수 있는 대상보다 다음 턴에 칠 수 있는 대상(주로 잡을 수 있는 대상)의 값 × γ가 더 커서 그쪽 자리를 골랐다. 걸음은 실제로 닿는다"),
    "A9": ("나", "칠 수 있었는데 안 침(그 밖)", "함께 맞음·병종 자리 등 다른 항으로 공격 후보가 밀렸다"),
    "B1n": ("나", "옆의 상대를 두고 다른 상대 쪽으로 감",
            "두 걸음 안에 상대가 있지만 그 상대를 칠 수 있는 칸이 멀거나 없어서(앞쪽만 치는 꼴 등), 칠 수 있는 칸이 가까운 다른 상대 쪽으로 갔다"),
    "B1": ("가", "칠 수 있는 칸 쪽으로 돌아감",
           "가장 가까운 상대에게서 걸음 수로는 멀어졌지만 공격 칸까지의 걸음은 줄었다(벽·낭떠러지를 돌아가는 길, 포병의 사거리 자리)"),
    "B2": ("가", "닿는 곳에서 빠짐(잡힐 수 있었거나 다쳤거나 포병)",
           "이번 턴에 칠 수 있는 상대가 없고, 상대가 닿는 칸에서 덜 닿는 칸으로 옮겼다. 그 자리에서 잡힐 수 있었거나 체력이 절반 이하거나 포병이다"),
    "B2n": ("나", "잡힐 위험이 없는데 닿는 곳에서 빠짐",
            "이번 턴에 칠 수 있는 상대가 없고 닿는 상대가 있는 칸에서 물러났다. 다치지 않았고 그 자리에서 잡힐 수도 없었다(포병 아님)"),
    "B3": ("나", "동점으로 정해진 물러남", "멀어지지 않는 후보와 점수가 같았고 동점 규칙이 멀어지는 칸을 골랐다"),
    "B4": ("나", "물러남(그 밖)", "다음 턴·병종 자리 등의 항으로 멀어지는 칸이 더 높았다. 닿는 상대는 줄지 않았다"),
    "C1": ("나", "칠 수 있는 칸이 판에 없어 선 제자리",
           "살아 있는 상대 누구에 대해서도 '거기 서면 칠 수 있는 칸'이 판에 없다(앞쪽만 치는 유닛, 상대가 벽 아래에 섬). 가장 가까운 상대 옆에 붙어 선다"),
    "C3": ("가", "공격 칸에 서 있지만 쏠 조준이 제 편에 걸림",
           "포병이 사거리 안에 서 있는데 상대를 맞히는 조준이 모두 제 편에 번진다(제 편이 상대에게 붙어 싸우는 중)"),
    "C5": ("가", "닿지 않는 곳에서 기다림(다음 턴에 칠 수 있음)",
           "이번 턴에는 어디로 가도 칠 수 없고, 지금 자리에서 다음 턴에 칠 수 있다. 더 다가가면 닿는 상대가 늘어난다"),
    "C6": ("나", "제자리(그 밖)", "옮겨도 점수가 같거나 낮았다. 이번 턴에 칠 수 없었고 다음 턴에도 칠 자리가 아니다"),
    "D1": ("가", "자리를 옮긴 상대를 쫓아간 되돌림", "앞 턴에 간 길을 되돌아왔지만 이번 이동으로 가장 가까운 상대에 가까워졌다(상대가 자리를 옮겼다)"),
    "D2": ("나", "되돌림(그 밖)", "앞 턴의 이동을 되돌렸고 가까워지지도 않았다"),
}
STREAK = 3
MOVE = {"MAIN": 3, "RIDER": 4, "HEAVY": 3, "CANNON": 2, "BOSS": 3}     # 병종이 정하는 이동력(설계 §5.1)


def pattern_of(row: dict, mark: dict, decision: dict, reason: dict) -> str:
    chosen, stay = decision["chosen"], decision["stay"]
    recount, ahead = decision.get("recount"), decision.get("ahead")
    if recount is not None and recount["changes"]:
        return "X1"
    if mark["decline"]:
        if decision["best_attack"] is None:
            return "A0"
        cause = reason.get("cause")
        if cause in ("loss", "together"):
            return "A1"
        if cause == "next":
            return "A2"
        return "A9"
    if mark["retreat"]:
        closer_to_attack = (chosen["steps"] is not None and stay is not None and stay["steps"] is not None
                            and chosen["steps"] < stay["steps"])
        if closer_to_attack:
            return "B1n" if (row["mn_from"] is not None and row["mn_from"] <= 2) else "B1"
        cause = reason.get("cause")
        less_reach = stay is not None and (chosen["reach"] or 0) < (stay["reach"] or 0)
        if cause in ("loss", "together") or less_reach:
            # 보이는 까닭: 그 자리에서 잡힐 수 있었거나, 이미 다쳤거나(체력 절반 이하), 거리를 두는 병종(포병)이다
            seen = row["kill_from"] or row["hp"] * 2 <= row["max"] or row["cat"] == "CANNON"
            return "B2" if seen else "B2n"
        if cause == "동점":
            return "B3"
        return "B4"
    if mark["hold"]:
        if decision["toward"]:
            return "C1"
        # 길이 막힌 제자리: 공격 칸이 한 번의 이동보다 멀어서 다가가야 하는데(전진 항이 걸린다) 다음 걸음이 막혀 있다
        far = (decision.get("here_steps") or 0) > MOVE.get(row["cat"], 3)
        if far and ahead is not None and ahead["free"] == 0 and ahead["own"] > 0:
            return "C2"
        if far and ahead is not None and ahead["free"] == 0 and ahead["foe"] > 0:
            return "C4"
        if decision.get("here_steps") == 0:
            return "C3"
        if chosen["terms"].get("next", 0) > 0:
            return "C5"
        return "C6"
    return "D1" if (row["dn_to"] is not None and row["dn_from"] is not None and row["dn_to"] < row["dn_from"]) else "D2"


def load(path: Path) -> list[dict]:
    return [json.loads(line) for line in path.read_text(encoding="utf-8").splitlines() if line]


def streaks(rows: list[dict]) -> set:
    """같은 유닛이 STREAK개 이상의 이어진 적 턴에서 '안 침'이었던 유닛 턴의 열쇠(판 파일, 유닛, 턴 번호)."""
    by: dict = defaultdict(list)
    for row in rows:
        if flags(row)["decline"]:
            by[(row["file"], row["uid"])].append(row["turn"])
    found = set()
    for (name, uid), turns in by.items():
        turns.sort()
        run = [turns[0]]
        for turn in turns[1:] + [None]:
            if turn is not None and turn == run[-1] + 1:
                run.append(turn)
                continue
            if len(run) >= STREAK:
                found.update((name, uid, t) for t in run)
            run = [turn]
    return found


def main() -> int:
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    sys.stdout.reconfigure(encoding="utf-8")
    for path in map(Path, sys.argv[2:]):
        rows = [row for row in load(path) if not row["waiting"]]
        name = rows[0]["enemy"]
        standoff = streaks(rows)
        cases, tally, by_kind, by_cat, by_player, by_stage = [], Counter(), defaultdict(Counter), defaultdict(Counter), defaultdict(Counter), defaultdict(Counter)
        recounted = Counter()
        for row in rows:
            decision = first_decision(row)
            if decision is not None and decision.get("recount") is not None:
                recount = decision["recount"]
                recounted["decisions"] += 1
                recounted["overstated"] += recount["chosen_next"] > recount["chosen_next_real"]
                recounted["changes"] += recount["changes"]
                if recount["changes"]:
                    was, now = decision["chosen"]["attack"], recount["again"]["attack"]
                    recounted[("공격" if was else "조용") + "→" + ("공격" if now else "조용")] += 1
            mark = flags(row)
            if not any(mark[kind] for kind in KINDS) or decision is None:
                continue
            reason = why(row, mark)
            code = pattern_of(row, mark, decision, reason)
            if code != "X1" and mark["decline"] and (row["file"], row["uid"], row["turn"]) in standoff:
                code = "X2"
            tally[code] += 1
            for kind in KINDS:
                if mark[kind]:
                    by_kind[code][kind] += 1
            by_cat[code][row["cat"]] += 1
            by_player[code][row["player"]] += 1
            by_stage[code][row["stage"]] += 1
            cases.append({**{k: v for k, v in row.items() if k != "decisions"}, "marks": [k for k in KINDS if mark[k]],
                          "still": mark["decline_still"], "pattern": code, "group": PATTERNS[code][0],
                          "margin": reason.get("margin"), "cause": reason.get("cause"), "diff": reason.get("diff"),
                          "chosen": decision["chosen"], "other": reason.get("other"), "stay": decision["stay"],
                          "recount": decision.get("recount"), "ahead": decision.get("ahead"), "toward": decision["toward"],
                          "ties": decision["ties"]})
        total, flagged = len(rows), len(cases)
        groups = Counter()
        for code, count in tally.items():
            groups[PATTERNS[code][0]] += count
        lines = [f"## {name} — 유닛 턴 {total}, 추린 유닛 턴 {flagged} ({100 * flagged / total:.1f}%)", "",
                 "| 묶음 | 수 | 유닛 턴 가운데 | 추린 것 가운데 |", "|---|---|---|---|"]
        for group in ("가", "나", "다"):
            lines.append(f"| ({group}) | {groups[group]} | {100 * groups[group] / total:.2f}% | {100 * groups[group] / flagged:.1f}% |")
        lines += ["", "| 묶음 | 꼴 | 수 | 물러남 | 제자리 | 되돌림 | 안 침 | 병종 | 상대 | 많이 나온 판 |", "|---|---|---|---|---|---|---|---|---|---|"]
        for code in PATTERNS:
            if not tally[code]:
                continue
            group, title, _ = PATTERNS[code]
            cats = " ".join(f"{CAT_NAME.get(c, c)} {n}" for c, n in by_cat[code].most_common())
            players = " ".join(f"{p} {n}" for p, n in sorted(by_player[code].items()))
            stages = " ".join(f"{s} {n}" for s, n in by_stage[code].most_common(4))
            lines.append(f"| ({group}) | {code} {title} | {tally[code]} | " + " | ".join(str(by_kind[code][k]) for k in KINDS)
                         + f" | {cats} | {players} | {stages} |")
        lines += ["", f"다음 턴 항을 '상대 유닛이 선 칸은 지나가지 못한다'로 다시 센 견줌(도약하는 기병 제외, 유닛의 첫 결정 {recounted['decisions']}개): "
                  f"고른 후보의 다음 턴 값이 부풀어 있던 결정 {recounted['overstated']}개, 다시 세면 다른 수를 두는 결정 {recounted['changes']}개 "
                  f"(공격→공격 {recounted['공격→공격']}, 조용→공격 {recounted['조용→공격']}, 조용→조용 {recounted['조용→조용']}, 공격→조용 {recounted['공격→조용']}). "
                  "한 결정만 다시 센 것이고 판을 다시 돌린 것이 아니다.", ""]
        label = name.replace(":", "_")
        (out / f"patterns_{label}.md").write_bytes(("\n".join(lines) + "\n").encode("utf-8"))
        (out / f"patterns_{label}.json").write_bytes((json.dumps(
            {"name": name, "unit_turns": total, "flagged": flagged, "groups": dict(groups), "patterns": dict(tally),
             "by_kind": {c: dict(v) for c, v in by_kind.items()}, "by_cat": {c: dict(v) for c, v in by_cat.items()},
             "by_player": {c: dict(v) for c, v in by_player.items()}, "by_stage": {c: dict(v) for c, v in by_stage.items()},
             "recount": {str(k): v for k, v in recounted.items()}}, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))
        (out / f"cases_{label}.jsonl").write_bytes(
            "".join(json.dumps(case, ensure_ascii=False, separators=(",", ":")) + "\n" for case in cases).encode("utf-8"))
        print("\n".join(lines))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
