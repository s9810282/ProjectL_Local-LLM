"""사용자가 본 것(2026-12-06): P30에서 플레이어의 포격 한 번에 적 유닛 여럿이 함께 맞는다. 지금 구조에는 병종 특성이 없다.
이 도구는 두 가지를 센다(판정 아님, 읽기만 한다).
  multi  <접두> [...]  저장된 전투 기록에서 플레이어의 공격 한 번에 적 유닛이 둘 이상 / 셋 이상 맞은 횟수
  room   <씨앗>        복제를 돌려, 허용 범위(Δ 80) 안 후보들 사이에 "그 칸에서 같은 공격에 함께 맞는 우리 유닛 수"가
                      갈리는 결정이 얼마나 되는지(성격이나 병종 특성으로 고를 자리가 있나)
"함께 맞는 수" = 그 칸에 닿는 플레이어 공격 하나(지금 자리에서, 위협 필드와 같은 범위 규칙)가 덮는 우리 다른 유닛 수의 최댓값.
사용(LLMTest에서): python results/playstyle/20261206_class/blast_probe.py multi <접두>... | room <씨앗>"""
from collections import Counter, defaultdict
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import ChoiceMode, GameAssets  # noqa: E402
from sim.game_ai import GameAIPolicy  # noqa: E402
from sim.player import deployment, make_player_policy  # noqa: E402
from sim.rules import (RuleError, attack_aims, attack_range, coverage_parts, policy_of, pull_extra,  # noqa: E402
                       start_battle)
from sim.run import DEFAULT_STAGES, run_battle  # noqa: E402
from sim.state import new_battle  # noqa: E402
from sim.targeting import Side, base_contains  # noqa: E402

DELTA = 80
KIND = (("Cannon", "포병"), ("Heavy", "중장"), ("Gravekeeper", "기병"), ("Demon", "메인 직군"))


def kind(name):
    return next((k for key, k in KIND if key in name), "기타")


def multi(prefixes):
    assets = GameAssets()
    loadout = assets.player_loadout()
    sides = {}

    def players_of(stage, seed):
        if (stage, seed) not in sides:
            definition = assets.stage(stage)
            state = start_battle(new_battle(definition, loadout, deployment(definition, loadout), seed=seed))
            sides[(stage, seed)] = {u.uid for u in state.units.values() if u.side is Side.PLAYER}
        return sides[(stage, seed)]

    for prefix in prefixes:
        attacks = two = three = 0
        by = Counter()
        for folder in sorted(Path("results/sim").glob(prefix + "_g*")):
            for path in (folder / "battles").glob("*.json"):
                stage, _, _, seed = path.stem.split("__")
                if int(seed) not in (0, 1):
                    continue
                players = players_of(stage, int(seed))        # 증원은 모두 적 편이다
                side = None
                for entry in json.loads(path.read_text(encoding="utf-8"))["actions"][-1]["log"]:
                    if entry["type"] == "turn_begin":
                        side = entry["side"]
                    elif entry["type"] == "attack" and side == "player":
                        hit = sum(1 for h in entry["hits"] if h.get("kind", "unit") == "unit" and h["target"] not in players)
                        attacks += 1
                        two += hit >= 2
                        three += hit >= 3
                        if hit >= 2:
                            by[entry.get("unit", "?")] += 1
        print(f"- {prefix}: 플레이어의 공격 {attacks} · 적 유닛 둘 이상이 맞음 {two} ({two / attacks:.1%}) · 셋 이상 {three} · 쏜 유닛 {dict(by)}")


def shared_blast(world, actor_uid):
    """actor가 지금 서 있는 칸에 닿는 플레이어 공격 하나가 함께 덮는 우리 다른 유닛 수의 최댓값."""
    actor = world.units[actor_uid]
    others = {u.cell for u in world.living(actor.side) if u.uid != actor_uid}
    best = 0
    for unit in world.living(actor.side.other):
        if not unit.defn.can_attack or "disarm" in unit.statuses:
            continue
        policy = policy_of(unit)
        method, basic = unit.defn.targeting, attack_range(world, unit)
        beyond = method.choice is ChoiceMode.SINGLE and pull_extra(unit) > 0
        for aim in attack_aims(world, unit):
            if beyond and not base_contains(method.shape, basic, aim[0] - unit.cell[0], aim[1] - unit.cell[1]):
                continue
            try:
                primary, direct, extra = coverage_parts(world, unit, aim)
            except RuleError:
                continue
            covered = set(direct)
            if extra and primary is not None:
                occupant, structure = world.unit_at(primary), world.structure_at(primary)
                eligible = ((occupant is not None and occupant.side is not unit.side)
                            or (structure is not None and structure.side is not unit.side))
                if policy.allows_empty_single or eligible:
                    covered |= set(extra)
            if actor.cell in covered:
                best = max(best, len(others & covered))
    return best


class Spy(GameAIPolicy):
    def __init__(self):
        super().__init__()
        self.found = []          # (GameAIPolicy가 rows를 쓰므로 다른 이름)

    def choose(self, decision, actor, field, hold, options, kept):
        chosen = super().choose(decision, actor, field, hold, options, kept)
        if kept:
            top = max(o.total for o in kept)

            def value(option):
                if option.kind == "attack":
                    return shared_blast(decision.state, actor.uid)
                return shared_blast(decision._relocated(actor, option.endpoint), actor.uid)

            values = {id(o): value(o) for o in options}
            band = [o for o in kept if o.total >= top - DELTA]
            self.found.append({"kind": kind(actor.name), "rule": values[id(chosen)],
                              "band": [values[id(o)] for o in band], "kept": [values[id(o)] for o in kept],
                              "options": [values[id(o)] for o in options]})
        return chosen


def room(seed):
    assets = GameAssets()
    rows = []
    for stage in DEFAULT_STAGES:
        for player in ("plan8:c1", "rush"):
            spy = Spy()
            run_battle(assets.stage(stage), assets, make_player_policy(player), spy, seed)
            rows += spy.found
    print(f"복제 30판(씨앗 {seed}), 수를 둔 결정 {len(rows)}개")

    def line(label, subset):
        n = len(subset)
        exposed = sum(r["rule"] >= 1 for r in subset)
        out = [f"- {label}: 결정 {n} · 룰이 둔 칸이 다른 우리 유닛과 함께 맞는 칸 {exposed} ({exposed / n:.1%})"]
        for name, field in (("허용 범위(Δ 80)", "band"), ("바닥을 지난 후보 전체", "kept"), ("후보 전체", "options")):
            differs = sum(len(set(r[field])) >= 2 for r in subset)
            better = sum(min(r[field]) < r["rule"] for r in subset)
            out.append(f"{name}: 함께 맞는 수가 갈림 {differs / n:.1%}, 룰이 둔 칸보다 덜 함께 맞는 후보가 있음 {better / n:.1%}")
        print(" · ".join(out))

    line("전체", rows)
    for _, k in KIND:
        subset = [r for r in rows if r["kind"] == k]
        if subset:
            line(k, subset)


if __name__ == "__main__":
    if len(sys.argv) >= 3 and sys.argv[1] == "multi":
        multi(sys.argv[2:])
    elif len(sys.argv) == 3 and sys.argv[1] == "room":
        room(int(sys.argv[2]))
    else:
        print(__doc__)
