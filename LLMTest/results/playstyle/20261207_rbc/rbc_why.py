"""λ 축이 품질 조건을 못 지킨 까닭 보기(계획 TP-21의 "지키는 값이 없으면 멈추고 보고"에 붙이는 진단. 판정 아님).

새 룰을 조정용 씨앗으로 돌리면서, 아직 움직이지 않은 유닛의 결정마다 후보 전체를 보고 센다. 정책 코드는 바꾸지 않는다.
  1. 칠 수 있는 후보(조건을 지난, 상대를 맞히는 조준)가 있었는데 치지 않은 결정: 가장 좋은 치는 후보와 고른 후보의 항별 차이
  2. 제자리를 고른 결정: 점수가 같은 다른 칸이 있었나(동점), 더 다가가는 칸이 있었나

사용(LLMTest에서): python results/playstyle/20261207_rbc/rbc_why.py <적 이름> <씨앗> [상대,상대]
"""
from collections import Counter, defaultdict
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import make_player_policy  # noqa: E402
from sim.run import DEFAULT_STAGES, run_battle  # noqa: E402
from sim.state import ActionUse  # noqa: E402

LABEL = {"cannon": "포병", "heavy": "중장", "rider": "기병", "main": "메인 직군"}
TERMS = ("gain", "next", "loss", "together", "advance", "place")


def watch(policy, found):
    original = policy._record

    def record(state, unit, pool, rule, chosen, how, win):
        original(state, unit, pool, rule, chosen, how, win)
        if unit.use is not ActionUse.AVAILABLE or win:
            return
        strikes = [o for o in pool if o.attack is not None]
        best_strike = min(strikes, key=lambda o: o.order()) if strikes else None
        hold = chosen.path is None and chosen.attack is None
        row = {"kind": unit.defn.category.name.lower(), "could": best_strike is not None,
               "struck": chosen.attack is not None, "hold": hold, "moved": chosen.path is not None,
               "hp": unit.hp / unit.max_hp}
        if best_strike is not None and chosen.attack is None:
            row["gap"] = chosen.total - best_strike.total
            row["delta"] = {t: best_strike.terms[t] - chosen.terms[t] for t in TERMS}
            row["strike_lethal"] = best_strike.facts["lethal"]
            row["strike_reach"] = best_strike.facts["reach"]
            row["chosen_reach"] = chosen.facts["reach"]
            row["strike_moves"] = best_strike.path is not None
        if hold:
            row["tie"] = any(o is not chosen and o.total == chosen.total for o in pool)
            row["closer"] = any(o.terms["advance"] > 0 for o in pool)
            row["only"] = len(pool) == 1
        found.append(row)

    policy._record = record


def main():
    enemy_name, seed = sys.argv[1], int(sys.argv[2])
    players = sys.argv[3].split(",") if len(sys.argv) > 3 else ["rush", "plan8:c1"]
    assets = GameAssets()
    found, outcomes = [], Counter()
    for stage in DEFAULT_STAGES:
        for player in players:
            policy = make_enemy_policy(enemy_name)
            watch(policy, found)
            record, _ = run_battle(assets.stage(stage), assets, make_player_policy(player), policy, seed)
            outcomes[record.outcome] += 1
            if record.outcome == "timeout":
                print(f"- 시간 초과: {stage} · {player}")
    print(f"# {enemy_name}, 씨앗 {seed}, 상대 {', '.join(players)}, {sum(outcomes.values())}판 {dict(outcomes)}")
    print(f"- 아직 움직이지 않은 유닛의 결정 {len(found)}개(이기는 수는 뺌)")

    could = [r for r in found if r["could"]]
    passed = [r for r in could if not r["struck"]]
    print(f"\n## 1 칠 수 있었는데 치지 않은 결정: {len(passed)}/{len(could)} = {len(passed) / len(could):.1%}")
    print("\n| 병종 | 칠 수 있던 결정 | 치지 않음 | 그 가운데 제자리 | 치는 칸이 잡힐 수 있는 칸 | 고른 칸은 닿는 상대 0 |")
    print("|---|---|---|---|---|---|")
    for kind, label in LABEL.items():
        a = [r for r in could if r["kind"] == kind]
        b = [r for r in passed if r["kind"] == kind]
        if a:
            share = lambda rows, test: f"{sum(test(r) for r in rows) / len(rows):.0%}" if rows else "—"   # noqa: E731
            print(f"| {label} | {len(a)} | {len(b)} ({len(b) / len(a):.0%}) | {share(b, lambda r: r['hold'])} | "
                  f"{share(b, lambda r: r['strike_lethal'])} | {share(b, lambda r: r['chosen_reach'] == 0)} |")
    if passed:
        print("\n가장 좋은 치는 후보 − 고른 후보(평균, ‰. 음수면 치는 쪽이 그 항에서 손해):")
        print("| 항 | " + " | ".join(TERMS) + " | 합 |\n|---|" + "---|" * (len(TERMS) + 1))
        print("| 평균 | " + " | ".join(f"{statistics.fmean(r['delta'][t] for r in passed):+.0f}" for t in TERMS)
              + f" | {-statistics.fmean(r['gap'] for r in passed):+.0f} |")
        gaps = [r["gap"] for r in passed]
        cuts = (50, 100, 200, 400)
        print("\n치는 후보가 고른 후보에 못 미친 폭: " + ", ".join(
            f"{cut}‰ 안 {sum(g <= cut for g in gaps) / len(gaps):.0%}" for cut in cuts) + f" (중앙값 {statistics.median(gaps):.0f}‰)")

    holds = [r for r in found if r["hold"]]
    print(f"\n## 2 제자리를 고른 결정: {len(holds)}/{len(found)} = {len(holds) / len(found):.1%}")
    print("\n| 병종 | 결정 | 제자리 | 그 가운데 점수가 같은 다른 후보가 있음 | 다가가는 칸이 있었음 | 후보가 제자리뿐 | 칠 수 있었음 |")
    print("|---|---|---|---|---|---|---|")
    for kind, label in LABEL.items():
        a = [r for r in found if r["kind"] == kind]
        b = [r for r in holds if r["kind"] == kind]
        if a:
            share = lambda rows, key: f"{sum(r[key] for r in rows) / len(rows):.0%}" if rows else "—"   # noqa: E731
            print(f"| {label} | {len(a)} | {len(b)} ({len(b) / len(a):.0%}) | {share(b, 'tie')} | {share(b, 'closer')} | "
                  f"{share(b, 'only')} | {share(b, 'could')} |")


if __name__ == "__main__":
    main()
