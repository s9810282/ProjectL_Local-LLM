"""후보를 늘리면 고를 자리가 생기나(2026-12-06, 사용자 "후보 만들기를 손봄"의 설계 전 조사. 판정 아님, 읽기만 한다).

복제(게임 AI)는 이동 후보를 간이 점수 상위 여섯 칸으로 추린다. 이 도구는 복제를 돌리면서, 수를 둔 결정마다
**갈 수 있는 칸 전체**를 복제와 같은 식으로 점수 매기고 두 가지 사실을 함께 센다.
  함께 맞는 수 = 그 칸에 닿는 플레이어 공격 하나가 덮는 우리 다른 유닛 수의 최댓값(blast_probe.py와 같은 정의)
  위협        = 그 칸에서 맞을 수 있는 가장 센 한 방(복제의 위협 필드)
그리고 묻는다.
  A. 룰이 둔 칸이 "함께 맞는 칸"일 때, 덜 함께 맞는 칸이 갈 수 있는 칸 가운데 있었나. 룰 점수로 얼마나 손해인가.
  B. 룰이 둔 수가 이번 턴에 치는 수이고 그 칸에서 맞을 수 있을 때, 치면서 덜 맞는 칸이 있었나. 얼마나 손해인가.
"치는 수" = 지금 칸에서 공격하거나, 이동 뒤 공격할 수 있는 칸으로 가는 이동.
사용(LLMTest에서): python results/playstyle/20261206_class/landing_probe.py <씨앗>"""
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")

from blast_probe import KIND, kind, shared_blast  # noqa: E402
from sim.assets import GameAssets  # noqa: E402
from sim.game_ai import GameAIPolicy, terms  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import DEFAULT_STAGES, run_battle  # noqa: E402

GAPS = (0, 80, 160, 320)


class Spy(GameAIPolicy):
    def __init__(self):
        super().__init__()
        self.found = []

    def choose(self, decision, actor, field, hold, options, kept):
        chosen = super().choose(decision, actor, field, hold, options, kept)
        if chosen is None or field is None:            # 수를 두지 않았거나 이미 움직인 유닛(공격만 남음)
            return chosen
        state, weights = decision.state, decision.policy.weights_for(actor)
        beam = {o.endpoint for o in options if o.kind == "move"}
        cells = []
        for cell in decision._landings(actor):
            if decision._collapses(cell):
                continue
            moved = decision._relocated(actor, cell)
            follow = decision._followup(moved, actor.uid, field, False) if field.is_attack_position(cell) else 0
            facts = decision._position(actor, actor.hp, cell, field, 0, field.progress(actor.cell, cell), follow)
            cells.append({"total": terms(facts, weights)["total"], "shared": shared_blast(moved, actor.uid),
                          "threat": decision.threat.get(cell, 0), "strikes": follow > 0, "beam": cell in beam})
        origin = actor.cell
        strikes = chosen.kind == "attack" or chosen.facts.get("followup", 0) > 0
        where = origin if chosen.kind == "attack" else chosen.endpoint
        moved = state if chosen.kind == "attack" else decision._relocated(actor, where)
        self.found.append({"kind": kind(actor.name), "top": chosen.total, "hold": hold.total,
                           "shared": shared_blast(moved, actor.uid), "threat": decision.threat.get(where, 0),
                           "strikes": strikes, "hp": actor.hp, "dies": decision.threat.get(where, 0) >= actor.hp > 0,
                           "cells": cells})
        return chosen


def report(label, rows):
    if not rows:
        return
    count = len(rows)
    landings = statistics.mean(len(r["cells"]) for r in rows)
    passing = statistics.mean(sum(c["total"] > r["hold"] for c in r["cells"]) for r in rows)
    print(f"\n## {label}: 수를 둔 결정 {count} · 갈 수 있는 칸 평균 {landings:.1f}개(제자리보다 점수가 높은 칸 {passing:.1f}개, 복제의 이동 후보는 6개까지)")
    for title, need, better in (
            ("A 함께 맞는 칸에 섰다 → 덜 함께 맞는 칸", lambda r: r["shared"] >= 1,
             lambda r, c: c["shared"] < r["shared"] and (c["strikes"] or not r["strikes"])),
            ("B 치면서 맞을 수 있는 칸에 섰다 → 치면서 덜 맞는 칸", lambda r: r["strikes"] and r["threat"] > 0,
             lambda r, c: c["strikes"] and c["threat"] < r["threat"]),
            ("B' 치면서 잡힐 수 있는 칸에 섰다 → 치면서 안 잡히는 칸", lambda r: r["strikes"] and r["dies"],
             lambda r, c: c["strikes"] and c["threat"] < r["hp"])):
        target = [r for r in rows if need(r)]
        if not target:
            print(f"- {title}: 해당 결정 없음")
            continue
        line = [f"- {title}: 해당 결정 {len(target)} ({len(target) / count:.1%})"]
        gaps, in_beam = [], 0
        for r in target:
            good = [c for c in r["cells"] if better(r, c) and c["total"] > r["hold"]]
            if good:
                best = max(good, key=lambda c: c["total"])
                gaps.append(r["top"] - best["total"])
                in_beam += any(c["beam"] for c in good)
        line.append(f"그런 칸이 갈 수 있는 칸 가운데 있음(제자리보다 나은 것만) {len(gaps)} ({len(gaps) / len(target):.1%})")
        line.append(f"복제의 이동 후보 여섯 안에 이미 있음 {in_beam} ({in_beam / len(target):.1%})")
        for gap in GAPS:
            hit = sum(g <= gap for g in gaps)
            line.append(f"룰 최고점에서 {gap} 안 {hit} ({hit / len(target):.1%})")
        if gaps:
            line.append(f"가장 나은 그런 칸의 점수 손해 중앙값 {statistics.median(gaps):.0f}")
        print(" · ".join(line))


def main():
    seed = int(sys.argv[1])
    assets = GameAssets()
    rows = []
    for stage in DEFAULT_STAGES:
        for player in ("plan8:c1", "rush"):
            spy = Spy()
            run_battle(assets.stage(stage), assets, make_player_policy(player), spy, seed)
            rows += spy.found
    print(f"복제 30판(씨앗 {seed}). 아직 움직일 수 있던 유닛이 수를 둔 결정만 센다.")
    report("전체", rows)
    for _, name in KIND:
        report(name, [r for r in rows if r["kind"] == name])


if __name__ == "__main__":
    main()
