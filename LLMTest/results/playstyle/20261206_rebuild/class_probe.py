"""병종 수준으로 줄여도 어림이 맞는가 (2026-12-06, 사용자 지시 "모든 공격 꼴과 특성이 아니라 병종 특성만"의 확인. 판정 아님, 읽기만 한다).

risk_probe.py는 상대 유닛마다 그 유닛의 실제 공격 규칙(모양·각도·끌어오기·번짐)으로 "이동해서 닿는 칸"을 만들었다.
이 도구는 같은 판·같은 유닛에 **병종 수준**의 도달을 따로 만들어 둘을 나란히 견준다.

병종 수준의 도달(유닛의 공격 꼴과 특성은 보지 않는다)
  쓰는 것   유닛의 기본 수치(이동력·사거리·공격력·방어·체력, 포병의 번짐 비율)와 병종이 정하는 것:
            이동력(병종 설정), 기병의 도약, 병종 상성, 포병의 규칙(바로 옆은 못 쏨 · 벽을 넘겨 쏨 · 둘레로 번짐)
  닿는 칸   그 유닛이 걸어서(기병은 넘어서) 설 수 있는 칸에서, 사거리 안(가로·세로·대각 거리)의 칸.
            포병이 아니면 벽에 가린 칸은 뺀다. 포병은 거리 2 이상만, 그리고 그 둘레 한 칸에 번짐 비율로.
  안 쓰는 것 공격 모양(직선·부채꼴·앞쪽만), 끌어오기의 추가 사거리, 유닛 특성(넉백·표식·재생·보호막 등)
함께 맞음(병종 수준): 상대 **포병**의 한 방(조준 칸 + 둘레 한 칸)이 함께 덮는 우리 다른 유닛 수. 부채꼴 같은 유닛별 꼴은 세지 않는다.

사용(LLMTest에서): python results/playstyle/20261206_rebuild/class_probe.py <씨앗> [상대,상대]
"""
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")

import risk_probe as rp  # noqa: E402
from sim.assets import Category, GameAssets  # noqa: E402
from sim.game_ai import GameAIPolicy  # noqa: E402
from sim.player import deployment, make_player_policy  # noqa: E402
from sim.rules import EndTurn, apply, common_damage, hit_damage, legal_attacks, reachable, start_battle  # noqa: E402
from sim.run import DEFAULT_STAGES, MAX_ACTIONS_PER_TURN  # noqa: E402
from sim.state import ActionUse, new_battle  # noqa: E402
from sim.targeting import Side  # noqa: E402

RING = [(dx, dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1) if (dx, dy) != (0, 0)]


def _spots(state, unit):
    """그 유닛이 다음 자기 턴에 설 수 있는 칸(제자리 + 걸어서 가는 칸). 이동 규칙은 엔진 그대로(기병의 도약 포함)."""
    probe = state.clone()
    probe.turn_side = unit.side
    mover = probe.units[unit.uid]
    mover.use = ActionUse.AVAILABLE
    mover.statuses.pop("moved", None)
    return [unit.cell, *reachable(probe, mover)]


def class_reach(state):
    """(도달 표, 포병의 한 방 묶음). 도달 표 = 상대 유닛마다 닿는 칸 → 적용 비율."""
    board, walls = state.board, state.board.walls
    tables, sets = {}, set()
    for unit in state.living(Side.PLAYER):
        if not unit.defn.can_attack or unit.statuses.get("disarm", 0) > 0:
            continue
        reach = unit.defn.attack_range
        cannon = unit.defn.category is Category.CANNON
        direct = set()
        for sx, sy in _spots(state, unit):
            for dx in range(-reach, reach + 1):
                for dy in range(-reach, reach + 1):
                    distance = max(abs(dx), abs(dy))
                    if distance == 0 or (cannon and distance <= 1):
                        continue
                    cell = (sx + dx, sy + dy)
                    if not board.inside(cell) or walls.occupies(cell):
                        continue
                    if not cannon and walls.blocks((sx, sy), cell):
                        continue
                    direct.add(cell)
        table = {cell: 100 for cell in direct}
        if cannon:
            splash = unit.defn.targeting.splash_percent
            for cx, cy in direct:
                blast = {(cx, cy)}
                for dx, dy in RING:
                    near = (cx + dx, cy + dy)
                    if board.inside(near) and not walls.occupies(near):
                        blast.add(near)
                        if near not in table:
                            table[near] = splash
                sets.add(frozenset(blast))
        tables[unit.uid] = table
    return tables, list(sets)


def snapshot(state):
    """적이 턴을 넘긴 직후 판에서 적 유닛마다, 두 가지 도달(유닛별 실제 규칙 / 병종 수준)로 만든 어림."""
    exact_tables, exact_sets = rp.reach_tables(state), rp.area_sets(state)
    class_tables, class_sets = class_reach(state)
    rows = {}
    for unit in state.living(Side.ENEMY):
        other_cells = [u.cell for u in state.living(Side.ENEMY) if u.uid != unit.uid]
        row = {"kind": rp.kind(unit.name), "hp": unit.hp, "max": unit.max_hp}
        for tag, tables, sets in (("x", exact_tables, exact_sets), ("c", class_tables, class_sets)):
            others = rp.options_of(state, tables, skip_uid=unit.uid)
            total, equal, valued, reachers = rp.losses(state, tables, others, unit.uid, unit.cell)
            row.update({f"m3{tag}": valued, f"m2{tag}": equal, f"reach{tag}": reachers,
                        f"lethal{tag}": total >= unit.hp / unit.max_hp - 1e-9 and reachers > 0,
                        f"shared{tag}": rp.shared(sets, unit.cell, other_cells)})
        rows[unit.uid] = row
    return rows


class Spy(GameAIPolicy):
    """결정마다 설 수 있는 칸 전체에 사실을 매긴다. 잃는 것과 함께 맞음을 두 가지 도달로 따로."""

    def __init__(self):
        super().__init__()
        self.found = []

    def choose(self, decision, actor, field, hold, options, kept):
        chosen = super().choose(decision, actor, field, hold, options, kept)
        if chosen is None or field is None:
            return chosen
        state = decision.state
        models = {"x": (rp.reach_tables(state), rp.area_sets(state)), "c": class_reach(state)}
        others = {tag: rp.options_of(state, tables, skip_uid=actor.uid) for tag, (tables, _) in models.items()}
        other_cells = [u.cell for u in state.living(actor.side) if u.uid != actor.uid]
        rows = {}
        for cell in [actor.cell] + [c for c in decision._landings(actor) if not decision._collapses(c)]:
            world = decision._relocated(actor, cell)
            me = world.units[actor.uid]
            gain, common = 0.0, common_damage(me)
            for _, plan in legal_attacks(world, me):
                value, hit_ally, hit_any = 0.0, False, False
                for hit in plan.hits:
                    if hit.kind != "unit":
                        continue
                    target = world.units[hit.target]
                    if target.side is actor.side:
                        hit_ally = True
                        break
                    damage = hit_damage(world, me, hit, common)
                    value += min(damage, target.hp) / target.max_hp + (rp.KILL_BONUS if damage >= target.hp else 0)
                    hit_any = True
                if not hit_ally and hit_any:
                    gain = max(gain, value)
            row = {"gain": gain, "steps": field.costs.get(cell) if not field.truncated else None}
            for tag, (tables, sets) in models.items():
                _, equal, valued, _ = rp.losses(world, tables, others[tag], actor.uid, cell)
                row[f"loss{tag}"] = valued
                row[f"shared{tag}"] = rp.shared(sets, cell, other_cells)
            rows[cell] = row
        at = chosen.endpoint if chosen.kind == "move" else actor.cell
        self.found.append({"kind": rp.kind(actor.name), "at": at, "rows": rows,
                           "strikes": chosen.kind == "attack" or chosen.facts.get("followup", 0) > 0})
        return chosen


def play(stage, assets, player_name, seed, max_rounds=20):
    loadout = assets.player_loadout()
    state = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=seed))
    spy = Spy()
    policies = {Side.PLAYER: make_player_policy(player_name), Side.ENEMY: spy}
    for policy in policies.values():
        policy.begin_battle(seed)
    samples, pending, mark, turn_actions = [], None, 0, 0
    while state.outcome is None and state.round <= max_rounds:
        side = state.turn_side
        action = policies[side].act(state)
        turn_actions += 1
        if turn_actions > MAX_ACTIONS_PER_TURN and not isinstance(action, EndTurn):
            action = EndTurn()
        state = apply(state, action)
        if not isinstance(action, EndTurn):
            continue
        turn_actions = 0
        if side is Side.ENEMY and state.outcome is None:
            pending, mark = snapshot(state), len(state.log)
        elif side is Side.PLAYER and pending is not None:
            if state.outcome is None:
                together, by_cannon = set(), set()
                for entry in state.log[mark:]:
                    if entry["type"] == "attack":
                        victims = [h["target"] for h in entry["hits"] if h.get("kind") == "unit" and h["target"] in pending]
                        if len(victims) >= 2:
                            together.update(victims)
                            if state.units[entry["uid"]].defn.category is Category.CANNON:
                                by_cannon.update(victims)
                for uid, row in pending.items():
                    after = max(0, state.units[uid].hp)
                    row["actual"] = (row["hp"] - after) / row["max"]
                    row["killed"] = after <= 0
                    row["together"] = uid in together
                    row["together_cannon"] = uid in by_cannon
                    samples.append(row)
            pending = None
    return samples, spy.found


def report(samples, found):
    actual = [s["actual"] for s in samples]
    print(f"\n## 1 위험 어림 — 유닛별 실제 규칙 대 병종 수준 (적 턴 끝의 적 유닛 {len(samples)}개)")
    print(f"- 실제: 잃은 체력 몫 평균 {statistics.fmean(actual):.3f}")
    print("\n| 어림(값 몫) | 평균 어림 | 평균 절대 오차 | 상관 |\n|---|---|---|---|")
    for tag, label in (("x", "유닛별 실제 공격 규칙"), ("c", "병종 수준")):
        predicted = [s[f"m3{tag}"] for s in samples]
        error = statistics.fmean(abs(p - a) for p, a in zip(predicted, actual))
        print(f"| {label} | {statistics.fmean(predicted):.3f} | {error:.3f} | {rp.pearson(predicted, actual):.2f} |")
    same = sum(s["reachx"] == s["reachc"] for s in samples)
    more = sum(s["reachc"] > s["reachx"] for s in samples)
    print(f"\n- 닿는 상대 수가 두 방법에서 같은 유닛 {same / len(samples):.1%}, 병종 수준이 더 많게 센 유닛 {more / len(samples):.1%}, "
          f"더 적게 센 유닛 {(len(samples) - same - more) / len(samples):.1%}")

    for tag, label in (("x", "유닛별 실제 공격 규칙"), ("c", "병종 수준")):
        print(f"\n**이동해서 닿는 상대 수 — {label}**\n\n| 구간 | 유닛 | 맞음 | 잃은 체력 몫 | 쓰러짐 |\n|---|---|---|---|---|")
        for count in range(5):
            rows = [s for s in samples if min(s[f"reach{tag}"], 4) == count]
            if rows:
                print(f"| {count}명 | {len(rows)} | {sum(r['actual'] > 0 for r in rows) / len(rows):.1%} | "
                      f"{statistics.fmean(r['actual'] for r in rows):.3f} | {sum(r['killed'] for r in rows) / len(rows):.1%} |")

    print("\n**닿는 상대의 피해 합으로 잡히는가**\n\n| 방법 | 합이 체력 이상인 유닛 | 그 가운데 쓰러짐 | 그 밖의 유닛 가운데 쓰러짐 |\n|---|---|---|---|")
    for tag, label in (("x", "유닛별 실제 공격 규칙"), ("c", "병종 수준")):
        yes = [s for s in samples if s[f"lethal{tag}"]]
        no = [s for s in samples if not s[f"lethal{tag}"]]
        print(f"| {label} | {len(yes)} | {sum(r['killed'] for r in yes) / len(yes):.1%} | {sum(r['killed'] for r in no) / len(no):.1%} |")

    print("\n**병종별 실제 ÷ 어림(값 몫)**\n\n| 병종 | 유닛 | 실제 | 유닛별 규칙 | 병종 수준 |\n|---|---|---|---|---|")
    for name in rp.KINDS:
        rows = [s for s in samples if s["kind"] == name]
        if rows:
            real = statistics.fmean(r["actual"] for r in rows)
            x, c = statistics.fmean(r["m3x"] for r in rows), statistics.fmean(r["m3c"] for r in rows)
            print(f"| {name} | {len(rows)} | {real:.3f} | {x:.3f} (실제 ÷ 어림 {real / x:.2f}) | {c:.3f} ({real / c:.2f}) |")

    print("\n**함께 맞음**\n\n| 방법 | 함께 덮이는 다른 유닛 | 유닛 | 실제로 함께 맞음 | 그 가운데 포병의 한 방에 |\n|---|---|---|---|---|")
    for tag, label in (("x", "유닛별 실제 공격 규칙(모든 범위 공격)"), ("c", "병종 수준(상대 포병만)")):
        for bucket, test in (("0", lambda v: v == 0), ("1", lambda v: v == 1), ("2 이상", lambda v: v >= 2)):
            rows = [s for s in samples if test(s[f"shared{tag}"])]
            if rows:
                print(f"| {label} | {bucket} | {len(rows)} | {sum(r['together'] for r in rows) / len(rows):.1%} | "
                      f"{sum(r['together_cannon'] for r in rows) / len(rows):.1%} |")
    hit = [s for s in samples if s["together"]]
    if hit:
        print(f"\n- 실제로 함께 맞은 유닛 {len(hit)}개 가운데 포병의 한 방에 맞은 것 {sum(s['together_cannon'] for s in hit)}개. "
              f"미리 '함께 덮일 수 있다'로 잡힌 것: 유닛별 규칙 {sum(s['sharedx'] >= 1 for s in hit) / len(hit):.1%}, "
              f"병종 수준 {sum(s['sharedc'] >= 1 for s in hit) / len(hit):.1%}")

    print(f"\n## 2 같은 것을 얻으면서 덜 잃는 칸 — 두 방법 (복제가 수를 둔 결정 {len(found)}개)")
    print("\n| 병종 | 방법 | 치는 결정 | 그런 칸이 있음(잃는 것 / 함께 맞음 / 둘 중 하나) | 못 치는 결정 | 그런 칸이 있음 |\n|---|---|---|---|---|---|")

    def stats(subset, tag, same):
        n = len(subset)
        if not n:
            return "—"
        safer = apart = both = 0
        for d in subset:
            mine = d["rows"][d["at"]]
            peers = [r for c, r in d["rows"].items() if c != d["at"] and same(d, r)]
            less = any(r[f"loss{tag}"] <= mine[f"loss{tag}"] - rp.EDGE for r in peers)
            fewer = any(r[f"shared{tag}"] < mine[f"shared{tag}"] for r in peers)
            safer += less
            apart += fewer
            both += less or fewer
        return f"{safer / n:.1%} / {apart / n:.1%} / {both / n:.1%}", both

    def as_much_gain(d, r):
        return r["gain"] >= d["rows"][d["at"]]["gain"] - 1e-9 and r["gain"] > 0

    def as_close(d, r):
        mine = d["rows"][d["at"]]["steps"]
        return mine is not None and r["steps"] is not None and r["steps"] <= mine

    for name in ("전체", *rp.KINDS):
        rows = [d for d in found if name == "전체" or d["kind"] == name]
        strikes, moves = [d for d in rows if d["strikes"]], [d for d in rows if not d["strikes"]]
        for tag, label in (("x", "유닛별 규칙"), ("c", "병종 수준")):
            a, b = stats(strikes, tag, as_much_gain), stats(moves, tag, as_close)
            total = ""
            if name == "전체" and a != "—" and b != "—":
                total = f" (합쳐서 {(a[1] + b[1]) / len(rows):.1%})"
            print(f"| {name} | {label} | {len(strikes)} | {a if a == '—' else a[0]} | {len(moves)} | {b if b == '—' else b[0]}{total} |")

    agree = same_cell = 0
    for d in found:
        for tag in ("x", "c"):
            pass
        best = {}
        for tag in ("x", "c"):
            cells = d["rows"]
            best[tag] = min(cells, key=lambda c: (cells[c][f"loss{tag}"], cells[c][f"shared{tag}"], c))
        same_cell += best["x"] == best["c"]
        agree += 1
    print(f"\n- 설 수 있는 칸 가운데 '잃는 것이 가장 작은 칸'이 두 방법에서 같은 결정: {same_cell / agree:.1%}")


def main():
    seed = int(sys.argv[1])
    players = sys.argv[2].split(",") if len(sys.argv) > 2 else ["plan8:c1", "rush"]
    assets = GameAssets()
    samples, found = [], []
    for stage in DEFAULT_STAGES:
        for player in players:
            got, decisions = play(assets.stage(stage), assets, player, seed)
            samples += got
            found += decisions
    print(f"# 복제 {len(DEFAULT_STAGES) * len(players)}판 (씨앗 {seed}, 상대 {', '.join(players)}) — 병종 수준으로 줄여도 어림이 맞는가")
    report(samples, found)


if __name__ == "__main__":
    main()
