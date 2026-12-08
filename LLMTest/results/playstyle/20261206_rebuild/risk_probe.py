"""룰 AI 다시 짜기 설계(docs/2026-12-06-rule-ai-rebuild-design.md)의 설계 전 조사. 판정 아님, 읽기만 한다.

복제(지금 게임 AI)를 조정용 씨앗으로 돌리면서 두 가지를 센다. 엔진·정책 코드는 바꾸지 않는다.

조사 1 — 위험 어림이 실제로 맞은 것과 맞는가 (적 턴이 끝난 판마다, 살아 있는 적 유닛마다)
  어림 넷을 만들고, 이어진 플레이어 턴에 그 유닛이 실제로 잃은 체력(최대 체력의 몫)과 견준다.
    M0 복제의 위협      지금 자리에서 닿는 가장 센 한 방(이동 없음, 방어·상성 없음). 복제의 위협 필드 그대로
    M1 닿는 상대의 합   이동해서 닿는 상대마다 예상 피해(상성·방어 포함)를 모두 더함(남은 체력까지)
    M2 같은 몫         상대는 유닛마다 한 번만 친다. 그 상대가 닿는 우리 유닛(과 본진) 수로 나눈 몫만 더함
    M3 값 몫           M2의 몫을 "그 상대가 그 대상을 쳤을 때 깎는 체력 몫(+ 잡으면 0.5)"에 비례하게
  플레이어 턴 도중에 전투가 끝난 턴은 뺀다(플레이어가 공격을 다 쓰지 않았다).

조사 2 — 같은 것을 얻으면서 덜 잃는 칸이 있었나 (복제가 수를 둔 결정마다, 아직 이동할 수 있던 유닛)
  설 수 있는 칸(제자리 + 갈 수 있는 칸) 전체에 가중치 없이 사실만 매긴다.
    얻는 것   그 칸에서의 가장 좋은 공격이 상대에게서 깎는 체력 몫의 합(잡으면 +0.5, 제 편을 맞히는 조준은 뺀다)
    잃는 것   M2(같은 몫)로 어림한 다음 플레이어 턴의 손실
    함께 맞음 그 칸을 덮는 상대 범위 공격 하나(이동해서)가 함께 덮는 우리 다른 유닛 수의 최댓값
  복제가 둔 칸보다 "얻는 것은 같거나 크고, 잃는 것이 0.10 이상 작은" 칸이 있었는지를 센다(가중치와 무관한 견줌).

사용(LLMTest에서): python results/playstyle/20261206_rebuild/risk_probe.py <씨앗> [상대,상대]
출력: risk_seed112.txt(첫 실행), risk_seed112_r2.txt(같은 도구를 다시 돌린 것. 값이 모두 같다),
      risk_seed112_r3.txt(병종별 표에 M3 열을 더해 다시 돌린 것. 나머지 값은 같아야 한다)
"""
from collections import defaultdict
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import ChoiceMode, GameAssets  # noqa: E402
from sim.evaluate import Evaluator  # noqa: E402
from sim.game_ai import GameAIPolicy, threat_field  # noqa: E402
from sim.player import deployment, make_player_policy  # noqa: E402
from sim.rules import (EndTurn, Hit, RuleError, apply, attack_aims, common_damage, coverage_parts,  # noqa: E402
                       hit_damage, legal_attacks, reachable, start_battle)
from sim.run import DEFAULT_STAGES, MAX_ACTIONS_PER_TURN  # noqa: E402
from sim.state import ActionUse, new_battle  # noqa: E402
from sim.targeting import Side  # noqa: E402

KIND = (("Cannon", "포병"), ("Heavy", "중장"), ("Gravekeeper", "기병"), ("Rider", "기병"), ("Demon", "메인 직군"))
KINDS = ("포병", "중장", "기병", "메인 직군")
KILL_BONUS = 0.5
EDGE = 0.10          # "덜 잃는다"로 세는 차이(최대 체력의 몫)


def kind(name):
    return next((k for key, k in KIND if key in name), "기타")


# ---------------------------------------------------------------- 공통: 상대의 도달과 예상 피해
def reach_tables(state):
    """플레이어 유닛마다 (이동해서) 공격이 닿는 칸 → 적용 비율. 계획 AI·성격 지표가 쓰는 도달 표 그대로다."""
    evaluator = Evaluator(state)
    return {u.uid: evaluator.reach(u, u.cell) for u in state.living(Side.PLAYER)
            if u.defn.can_attack and u.statuses.get("disarm", 0) <= 0}


def damage_to(world, attacker_uid, victim_uid, percent):
    """world 판에서 그 상대가 그 유닛을 percent 비율로 맞혔을 때의 피해(상성·방어·지형)."""
    attacker = world.units[attacker_uid]
    role = "primary" if percent >= 100 else "additional"
    return hit_damage(world, attacker, Hit("unit", victim_uid, role, percent, attacker.cell), attacker.attack, mark=False)


def options_of(world, tables, skip_uid=None):
    """상대 유닛마다 닿는 대상과 그 값: {상대: {대상: 값}}. 대상 = 우리 유닛 번호 또는 "hq".
    값 = 깎는 체력 몫(+ 잡으면 KILL_BONUS). skip_uid는 빼고 센다."""
    result = {}
    for attacker_uid, cells in tables.items():
        attacker = world.units[attacker_uid]
        found = {}
        for unit in world.living(Side.ENEMY):
            percent = cells.get(unit.cell, 0)
            if unit.uid == skip_uid or percent <= 0:
                continue
            damage = damage_to(world, attacker_uid, unit.uid, percent)
            found[unit.uid] = min(damage, unit.hp) / unit.max_hp + (KILL_BONUS if damage >= unit.hp else 0)
        for structure in world.structures.values():
            if structure.alive and structure.side is Side.ENEMY and any(cells.get(c, 0) > 0 for c in structure.cells):
                found["hq"] = min(attacker.attack, structure.hp) / structure.max_hp + \
                    (KILL_BONUS if attacker.attack >= structure.hp else 0)
        result[attacker_uid] = found
    return result


def losses(world, tables, others, me_uid, cell):
    """me가 cell에 설 때의 손실 어림 (M1 합, M2 같은 몫, M3 값 몫, 닿는 상대 수). 몫은 최대 체력 기준.
    others = options_of(…, skip_uid=me)."""
    me = world.units[me_uid]
    total = equal = valued = 0.0
    reachers = 0
    for attacker_uid, cells in tables.items():
        percent = cells.get(cell, 0)
        if percent <= 0:
            continue
        reachers += 1
        damage = damage_to(world, attacker_uid, me_uid, percent)
        lost = min(damage, me.hp) / me.max_hp
        mine = lost + (KILL_BONUS if damage >= me.hp else 0)
        rest = others[attacker_uid]
        total += lost
        equal += lost / (1 + len(rest))
        valued += lost * mine / (mine + sum(rest.values())) if mine > 0 else 0.0
    cap = me.hp / me.max_hp
    return min(total, cap), min(equal, cap), min(valued, cap), reachers


def area_sets(state):
    """상대의 범위 공격(번짐이 있거나 한 번에 여러 칸을 덮는 조준)이 이동해서 덮을 수 있는 칸 묶음들."""
    sets = []
    for unit in state.living(Side.PLAYER):
        method = unit.defn.targeting
        if not unit.defn.can_attack or unit.statuses.get("disarm", 0) > 0:
            continue
        if method.splash_percent <= 0 and method.choice is ChoiceMode.SINGLE:
            continue
        probe = state.clone()
        probe.turn_side = Side.PLAYER
        mover = probe.units[unit.uid]
        mover.use = ActionUse.AVAILABLE
        mover.statuses.pop("moved", None)
        for spot in [unit.cell, *reachable(probe, mover)]:
            mover.cell = spot
            for aim in attack_aims(probe, mover):
                try:
                    _, direct, extra = coverage_parts(probe, mover, aim)
                except RuleError:
                    continue
                cells = frozenset(direct | extra)
                if len(cells) >= 2:
                    sets.append(cells)
    return list(set(sets))


def shared(sets, cell, other_cells):
    best = 0
    for cells in sets:
        if cell in cells:
            best = max(best, sum(1 for c in other_cells if c in cells))
    return best


# ---------------------------------------------------------------- 조사 2: 결정마다
class Spy(GameAIPolicy):
    def __init__(self):
        super().__init__()
        self.found = []

    def choose(self, decision, actor, field, hold, options, kept):
        chosen = super().choose(decision, actor, field, hold, options, kept)
        if chosen is None or field is None:        # 수를 두지 않았거나 이미 움직인 유닛(공격만 남음)
            return chosen
        state = decision.state
        tables = reach_tables(state)
        sets = area_sets(state)
        others = options_of(state, tables, skip_uid=actor.uid)
        other_cells = [u.cell for u in state.living(actor.side) if u.uid != actor.uid]
        cells = [actor.cell] + [c for c in decision._landings(actor) if not decision._collapses(c)]
        rows = {}
        for cell in cells:
            world = decision._relocated(actor, cell)
            me = world.units[actor.uid]
            gain, targets = 0.0, set()
            common = common_damage(me)
            for _, plan in legal_attacks(world, me):
                value, hit_ally, hit_now = 0.0, False, set()
                for hit in plan.hits:
                    if hit.kind != "unit":
                        continue
                    target = world.units[hit.target]
                    if target.side is actor.side:
                        hit_ally = True
                        break
                    damage = hit_damage(world, me, hit, common)
                    value += min(damage, target.hp) / target.max_hp + (KILL_BONUS if damage >= target.hp else 0)
                    hit_now.add(hit.target)
                if hit_ally or not hit_now:
                    continue
                targets |= hit_now
                gain = max(gain, value)
            total, equal, valued, reachers = losses(world, tables, others, actor.uid, cell)
            rows[cell] = {"gain": gain, "targets": targets, "loss": equal, "sum": total, "reach": reachers,
                          "shared": shared(sets, cell, other_cells),
                          "steps": field.costs.get(cell) if not field.truncated else None}
        at = chosen.endpoint if chosen.kind == "move" else actor.cell
        self.found.append({"kind": kind(actor.name), "at": at, "rows": rows,
                           "strikes": chosen.kind == "attack" or chosen.facts.get("followup", 0) > 0})
        return chosen


# ---------------------------------------------------------------- 조사 1: 적 턴 끝마다
def turn_snapshot(state):
    """적이 턴을 넘긴 직후 판에서 적 유닛마다의 어림."""
    tables = reach_tables(state)
    threat = threat_field(state, Side.PLAYER)
    sets = area_sets(state)
    rows = {}
    for unit in state.living(Side.ENEMY):
        others = options_of(state, tables, skip_uid=unit.uid)
        total, equal, valued, reachers = losses(state, tables, others, unit.uid, unit.cell)
        hit0 = threat.get(unit.cell, 0)
        other_cells = [u.cell for u in state.living(Side.ENEMY) if u.uid != unit.uid]
        rows[unit.uid] = {"kind": kind(unit.name), "hp": unit.hp, "max": unit.max_hp,
                          "m0": min(hit0, unit.hp) / unit.max_hp, "m0_lethal": hit0 >= unit.hp > 0 and hit0 > 0,
                          "m1": total, "m1_lethal": total >= unit.hp / unit.max_hp - 1e-9 and reachers > 0,
                          "m2": equal, "m3": valued, "reach": reachers,
                          "shared": shared(sets, unit.cell, other_cells)}
    return rows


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
            pending, mark = turn_snapshot(state), len(state.log)
        elif side is Side.PLAYER and pending is not None:
            if state.outcome is None:        # 플레이어 턴이 끝까지 갔을 때만
                together = set()
                for entry in state.log[mark:]:
                    if entry["type"] == "attack":
                        victims = [h["target"] for h in entry["hits"] if h.get("kind") == "unit" and h["target"] in pending]
                        if len(victims) >= 2:
                            together.update(victims)
                for uid, row in pending.items():
                    after = max(0, state.units[uid].hp)
                    row["actual"] = (row["hp"] - after) / row["max"]
                    row["killed"] = after <= 0
                    row["together"] = uid in together
                    samples.append(row)
            pending = None
    return samples, spy.found


# ---------------------------------------------------------------- 출력
def pearson(xs, ys):
    if len(xs) < 2:
        return float("nan")
    mx, my = statistics.fmean(xs), statistics.fmean(ys)
    sx = sum((x - mx) ** 2 for x in xs) ** 0.5
    sy = sum((y - my) ** 2 for y in ys) ** 0.5
    return sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / (sx * sy) if sx and sy else float("nan")


def report_risk(samples):
    print(f"\n## 조사 1 — 위험 어림과 실제 손실 (적 턴 끝의 적 유닛 {len(samples)}개)")
    actual = [s["actual"] for s in samples]
    print(f"- 실제: 맞은 유닛 {sum(a > 0 for a in actual) / len(samples):.1%}, 잃은 체력 몫 평균 {statistics.fmean(actual):.3f}, "
          f"쓰러진 유닛 {sum(s['killed'] for s in samples) / len(samples):.1%}")
    print("\n| 어림 | 평균 어림 | 평균 실제 | 평균 절대 오차 | 상관 |")
    print("|---|---|---|---|---|")
    for key, label in (("m0", "M0 복제의 위협(지금 자리, 가장 센 한 방)"), ("m1", "M1 닿는 상대의 합"),
                       ("m2", "M2 같은 몫"), ("m3", "M3 값 몫")):
        predicted = [s[key] for s in samples]
        error = statistics.fmean(abs(p - a) for p, a in zip(predicted, actual))
        print(f"| {label} | {statistics.fmean(predicted):.3f} | {statistics.fmean(actual):.3f} | {error:.3f} | "
              f"{pearson(predicted, actual):.2f} |")

    def table(title, key_of, labels):
        print(f"\n{title}\n\n| 구간 | 유닛 | 맞음 | 잃은 체력 몫(평균) | 쓰러짐 |")
        print("|---|---|---|---|---|")
        groups = defaultdict(list)
        for s in samples:
            groups[key_of(s)].append(s)
        for label in labels:
            rows = groups.get(label, [])
            if not rows:
                print(f"| {label} | 0 | — | — | — |")
                continue
            print(f"| {label} | {len(rows)} | {sum(r['actual'] > 0 for r in rows) / len(rows):.1%} | "
                  f"{statistics.fmean(r['actual'] for r in rows):.3f} | {sum(r['killed'] for r in rows) / len(rows):.1%} |")

    table("**복제의 위협(M0)으로 나눔**",
          lambda s: "잡힐 수 있음" if s["m0_lethal"] else ("맞을 수 있음" if s["m0"] > 0 else "위협 0"),
          ("위협 0", "맞을 수 있음", "잡힐 수 있음"))
    table("**이동해서 닿는 상대 수로 나눔**", lambda s: f"{min(s['reach'], 4)}명", ("0명", "1명", "2명", "3명", "4명"))

    def bucket(value):
        edges = (0.0, 0.1, 0.2, 0.3, 0.5, 0.75)
        if value <= 0:
            return "0"
        for low, high in zip(edges, edges[1:]):
            if value <= high:
                return f"{low:.2f}~{high:.2f}"
        return "0.75~"

    labels = ("0", "0.00~0.10", "0.10~0.20", "0.20~0.30", "0.30~0.50", "0.50~0.75", "0.75~")
    table("**같은 몫 어림(M2)의 크기로 나눔** — 어림이 맞으면 구간과 실제 평균이 나란히 오른다", lambda s: bucket(s["m2"]), labels)
    table("**값 몫 어림(M3)의 크기로 나눔**", lambda s: bucket(s["m3"]), labels)
    table("**닿는 상대의 합(M1)으로 잡힐 수 있는가**",
          lambda s: "합으로 잡힘" if s["m1_lethal"] else ("닿음" if s["reach"] else "안 닿음"), ("안 닿음", "닿음", "합으로 잡힘"))

    print("\n**병종별**\n\n| 병종 | 유닛 | 합으로 잡힐 수 있는 칸에 섬 | 실제로 쓰러짐 | 맞음 | 잃은 체력 몫 | M2 평균 | M3 평균 |")
    print("|---|---|---|---|---|---|---|---|")
    for name in KINDS:
        rows = [s for s in samples if s["kind"] == name]
        if rows:
            print(f"| {name} | {len(rows)} | {sum(r['m1_lethal'] for r in rows) / len(rows):.1%} | "
                  f"{sum(r['killed'] for r in rows) / len(rows):.1%} | {sum(r['actual'] > 0 for r in rows) / len(rows):.1%} | "
                  f"{statistics.fmean(r['actual'] for r in rows):.3f} | {statistics.fmean(r['m2'] for r in rows):.3f} | "
                  f"{statistics.fmean(r['m3'] for r in rows):.3f} |")

    print("\n**함께 맞음: 턴을 마친 칸에서 상대 범위 공격 하나가 함께 덮을 수 있던 우리 다른 유닛 수**\n")
    print("| 함께 덮이는 다른 유닛 | 유닛 | 실제로 다른 유닛과 한 공격에 함께 맞음 |")
    print("|---|---|---|")
    for label, test in (("0", lambda v: v == 0), ("1", lambda v: v == 1), ("2 이상", lambda v: v >= 2)):
        rows = [s for s in samples if test(s["shared"])]
        if rows:
            print(f"| {label} | {len(rows)} | {sum(r['together'] for r in rows) / len(rows):.1%} |")


def report_room(found):
    print(f"\n## 조사 2 — 같은 것을 얻으면서 덜 잃는 칸 (복제가 수를 둔 결정 {len(found)}개, 이동할 수 있던 유닛)")
    print(f"- 설 수 있는 칸: 평균 {statistics.fmean(len(d['rows']) for d in found):.1f}개")

    def line(label, rows):
        if not rows:
            return
        strikes = [d for d in rows if d["strikes"]]
        moves = [d for d in rows if not d["strikes"]]

        def stats(subset, same):
            """same(결정, 칸) = 그 칸이 복제가 둔 칸만큼 얻는가."""
            n = len(subset)
            if not n:
                return "—"
            spots, safer, apart, both = [], 0, 0, 0
            for d in subset:
                mine = d["rows"][d["at"]]
                peers = [r for c, r in d["rows"].items() if c != d["at"] and same(d, r)]
                spots.append(1 + len(peers))
                less = any(r["loss"] <= mine["loss"] - EDGE for r in peers)
                fewer = any(r["shared"] < mine["shared"] for r in peers)
                safer += less
                apart += fewer
                both += less or fewer
            return (f"{n}개 · 같은 만큼 얻는 칸 평균 {statistics.fmean(spots):.1f} · 잃는 것이 {EDGE:.2f} 이상 작은 칸이 있음 "
                    f"{safer / n:.1%} · 함께 맞는 수가 더 적은 칸이 있음 {apart / n:.1%} · 둘 중 하나 {both / n:.1%}")

        def as_much_gain(d, r):
            return r["gain"] >= d["rows"][d["at"]]["gain"] - 1e-9 and r["gain"] > 0

        def as_close(d, r):
            mine = d["rows"][d["at"]]["steps"]
            return mine is not None and r["steps"] is not None and r["steps"] <= mine

        print(f"- **{label}** 치는 결정: {stats(strikes, as_much_gain)}")
        print(f"  - 못 치는 결정(그만큼 다가가는 칸과 견줌): {stats(moves, as_close)}")

    line("전체", found)
    for name in KINDS:
        line(name, [d for d in found if d["kind"] == name])

    print("\n**치는 결정에서 칠 수 있는 칸과 대상의 수**\n\n| 병종 | 결정 | 칠 수 있는 칸(평균) | 칸이 둘 이상 | 칠 수 있는 대상(평균) | 대상이 둘 이상 |")
    print("|---|---|---|---|---|---|")
    for name in ("전체", *KINDS):
        rows = [d for d in found if d["strikes"] and (name == "전체" or d["kind"] == name)]
        if not rows:
            continue
        cells = [sum(1 for r in d["rows"].values() if r["gain"] > 0) for d in rows]
        targets = [len(set().union(*(r["targets"] for r in d["rows"].values()))) for d in rows]
        print(f"| {name} | {len(rows)} | {statistics.fmean(cells):.1f} | {sum(c >= 2 for c in cells) / len(rows):.1%} | "
              f"{statistics.fmean(targets):.1f} | {sum(t >= 2 for t in targets) / len(rows):.1%} |")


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
    print(f"# 복제 {len(DEFAULT_STAGES) * len(players)}판 (씨앗 {seed}, 상대 {', '.join(players)})")
    report_risk(samples)
    report_room(found)


if __name__ == "__main__":
    main()
