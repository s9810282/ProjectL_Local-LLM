"""MT-b 관문의 곁 확인. 미리 적은 판정이 아니다(값을 본 뒤에 셈). 판정은 plan_gate.py report.

사용(LLMTest에서): python results/playstyle/20261211_cmdplan/plan_extra.py <접두> <기준 판 접두>
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path(__file__).resolve().parent))

from plan_gate import HERE, KO, battles, broken, folders, ident, jsonl, pct, sign_p, valid_forecast, wins  # noqa: E402
from sim.tac_plan import HOLD, rule_plan  # noqa: E402


def main_row(row):
    return next((t for t in row["targets"] if t["kind"] == "main"), None)


def nearest(row):
    return min(row["targets"], key=lambda t: (t["steps"] is None, t["steps"] or 0, t["id"]))["id"]


def most(row, key):
    can = [t for t in row["targets"] if t["canHit"] > 0]
    return min(can, key=key)["id"] if can else nearest(row)


def most_first(row):
    """잡을 수 있으면 잡는다(메인 먼저, 다음은 체력이 많은 쪽). 아니면 메인을 칠 수 있을 때 메인. 아니면 가장 많이 칠 수 있는 상대. 없으면 가장 가까운 상대."""
    kill = [t for t in row["targets"] if t["canKill"] and t["canHit"]]
    if kill:
        return min(kill, key=lambda t: (t["kind"] != "main", -t["hp"], t["id"]))["id"]
    if main_row(row) and main_row(row)["canHit"]:
        return main_row(row)["id"]
    return most(row, lambda t: (-t["canHit"], t["hp"], t["id"]))


ONE_LINERS = {
    "늘 메인": lambda row: "P1",
    "가장 가까운 상대": nearest,
    "칠 수 있으면 메인, 아니면 가장 많이 칠 수 있는 상대, 없으면 가장 가까운 상대":
        lambda row: "P1" if main_row(row)["canHit"] else most(row, lambda t: (-t["canHit"], t["hp"], t["id"])),
    "잡을 수 있으면 그 상대, 아니면 위의 줄": most_first,
}


def main() -> None:
    prefix, reference = sys.argv[1], sys.argv[2]
    found = battles(prefix)
    none = {line["key"]: line for line in jsonl(HERE / f"{prefix}_none.jsonl")}
    rows = [row for turns in found.values() for row in turns]
    many = [row for row in rows if len(row["targets"]) >= 2]
    print("# 곁 확인 — 미리 적은 판정이 아니다\n")
    print(f"- 살아 있는 상대가 메인 하나뿐인 적 턴: {pct(len(rows) - len(many), len(rows))}. 이 턴에는 노릴 상대가 하나라 예고가 저절로 맞는다.")
    both = [(row, none[ident(row)]) for row in rows if row["how"] == "adopted" and none[ident(row)]["how"] == "adopted"]
    two = [(row, alone) for row, alone in both if len(row["targets"]) >= 2]
    print(f"- 같은 판에서 기억 있는 답과 기억을 지운 답의 이번 턴 명령이 같음: {pct(sum(r['step'] == a['step'] for r, a in both), len(both))}, "
          f"상대가 둘 이상인 턴만 {pct(sum(r['step'] == a['step'] for r, a in two), len(two))}")

    kept, twin, higher, lower = Counter(), Counter(), 0, 0
    cells, switches = Counter(), Counter()
    for turns in found.values():
        mine, other, last, last_alone = Counter(), Counter(), None, None
        for row in turns:
            alone = none[ident(row)]
            before = turns[row["turn"] - 1] if row["turn"] else None
            if len(row["targets"]) >= 2 and row["forecast"] is not None and valid_forecast(row) and row["how"] == "adopted":
                mine["all"] += 1
                mine["kept"] += row["step"] == row["forecast"]
                state = "깬" if broken(row, before) else "멀쩡한"
                cells[state, "all"] += 1
                cells[state, "kept"] += row["step"] == row["forecast"]
            said = none[ident(before)]["plan"] if before else []
            said = said[1] if len(said) > 1 else None
            alive = {t["id"] for t in row["targets"]} | {HOLD}
            if len(row["targets"]) >= 2 and said in alive and alone["how"] == "adopted":
                other["all"] += 1
                other["kept"] += alone["step"] == said
            if alone["how"] == "adopted":
                if last_alone is not None and alone["step"] != last_alone:
                    switches["all"] += 1
                    switches["said"] += said == alone["step"]
                last_alone = alone["step"]
        kept.update(mine)
        twin.update(other)
        if mine["all"] and other["all"]:
            a, b = mine["kept"] / mine["all"], other["kept"] / other["all"]
            higher, lower = higher + (a > b), lower + (a < b)
    print(f"- 상대가 둘 이상인 턴만 센 지킴: 기억 있는 9B {pct(kept['kept'], kept['all'])} · 기억을 지운 9B {pct(twin['kept'], twin['all'])} "
          f"(판마다 높은 {higher} · 낮은 {lower}, p {sign_p(higher, lower):.3f})")
    print(f"  - 멀쩡한 예고 {pct(cells['멀쩡한', 'kept'], cells['멀쩡한', 'all'])} · 판이 깬 예고 {pct(cells['깬', 'kept'], cells['깬', 'all'])}")
    print(f"- 기억을 지운 9B의 명령이 앞 턴과 바뀐 턴 가운데, 앞 턴의 답이 미리 적어 둔 것 {pct(switches['said'], switches['all'])}")

    print("\n## 명령을 무엇으로 설명할 수 있나 (채택된 턴)\n\n| 조건문 | 모든 턴 | 상대가 둘 이상인 턴 |\n|---|---|---|")
    ours = {}
    for turns in found.values():
        held = None
        for row in turns:
            plan = rule_plan(row["situation"], row["targets"], held)
            held = plan[0] if plan[0] != HOLD else held
            ours[ident(row)] = plan[0]
    adopted = [row for row in rows if row["how"] == "adopted"]
    for name, rule in {"미리 쓴 네 줄(노리던 상대를 기억)": lambda row: ours[ident(row)], **ONE_LINERS}.items():
        wide = [rule(row) == row["step"] for row in adopted]
        narrow = [rule(row) == row["step"] for row in adopted if len(row["targets"]) >= 2]
        print(f"| {name} | {pct(sum(wide), len(wide))} | {pct(sum(narrow), len(narrow))} |")

    print("\n## 고른 명령과 판의 사정 (채택된 턴, 상대가 둘 이상)\n")
    facts = Counter()
    for row in adopted:
        if len(row["targets"]) < 2 or row["step"] == HOLD:
            continue
        mine = next(t for t in row["targets"] if t["id"] == row["step"])
        some = any(t["canHit"] > 0 for t in row["targets"])
        facts["all"] += 1
        facts["이번 턴에 칠 수 있는 상대를 골랐다"] += mine["canHit"] > 0
        facts["칠 수 있는 상대가 있는데 칠 수 없는 상대를 골랐다"] += some and mine["canHit"] == 0
        facts["칠 수 있는 상대가 없었다"] += not some
    for name, count in facts.items():
        if name != "all":
            print(f"- {name}: {pct(count, facts['all'])}")
    picks = Counter(step for row in rows for pick in row["picks"] if pick for step in pick)
    first = Counter(pick[0] for row in rows for pick in row["picks"] if pick)
    print(f"- 두 순서의 답에 적힌 대열 좁히기: 첫 칸 {first[HOLD]}번, 세 칸 모두 {picks[HOLD]}번 (적힌 칸 {sum(picks.values())}개)")
    print("- 첫 적 턴의 계획: " + ", ".join(f"{' → '.join(KO[s].split()[0] for s in plan) or '갈림'} {n}" for plan, n in
          Counter(tuple(turns[0]["plan"]) for turns in found.values()).most_common(6)))
    print("\n## 기준 tac과 얼마나 다르게 뒀나 (같은 판 · 같은 씨앗)\n")
    same, until = 0, Counter()
    for folder in folders(prefix):
        for path in sorted((folder / "battles").glob("*.json")):
            other = next(p for f in folders(reference) for p in [f / "battles" / path.name.replace("tac-plan-llm", "tac")] if p.exists())
            mine, base = (json.loads(p.read_text(encoding="utf-8"))["actions"][:-1] for p in (path, other))
            same += mine == base
            where = next((a["round"] for a, b in zip(mine, base) if a != b), None)
            until["끝까지 같음" if mine == base else f"{where}라운드에 갈림"] += 1
    print(f"- 처음부터 끝까지 한 수도 다르지 않은 판: {pct(same, len(found))}")
    print("- 처음 갈린 때: " + ", ".join(f"{k} {v}판" for k, v in sorted(until.items())))
    print("\n## 적 승 (참고)\n")
    wins([prefix, reference])


if __name__ == "__main__":
    main()
