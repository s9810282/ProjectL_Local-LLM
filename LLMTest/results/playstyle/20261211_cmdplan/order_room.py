"""명령문 정리(docs/2026-12-11-commander-order-vocabulary.md)의 근거: 적 턴마다 명령을 쪼갤 여지가 있는가. 읽기만 한다. LLM 없음.

9B가 둔 본 40판(씨앗 141 · 142)의 적 턴 시작 판 315개에서 센다.
사용(LLMTest에서): python results/playstyle/20261211_cmdplan/order_room.py <본 40판 접두>
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.analysis import distance_field  # noqa: E402
from sim.main_focus import initial_state  # noqa: E402
from sim.playstyle import replay_steps  # noqa: E402
from sim.rules import reachable  # noqa: E402
from sim.state import ActionUse  # noqa: E402
from sim.tac_ai import TacPolicy, _Context, class_reach  # noqa: E402
from sim.targeting import Side  # noqa: E402


def share(part, whole):
    return f"{part}/{whole} ({part / whole:.0%})"


def main() -> None:
    units, kinds, roles = Counter(), Counter(), Counter()
    count = Counter()
    for folder in sorted(p for p in Path("results/sim").glob(sys.argv[1] + "_g*") if p.is_dir()):
        for path in sorted((folder / "battles").glob("*.json")):
            data = json.loads(path.read_text(encoding="utf-8"))
            turns, _, _ = replay_steps(initial_state(data["record"]), data["actions"][:-1])
            for turn in turns:
                state = turn.start
                count["turns"] += 1
                all_units = state.living(Side.ENEMY)
                ready = [u for u in all_units if u.use is ActionUse.AVAILABLE]
                names = {u.defn.category.name.lower() for u in ready}
                units[len(ready)] += 1
                roles[len(names)] += 1
                for name in names:
                    kinds[name] += 1
                count["newcomer"] += len(all_units) > len(ready)
                count["four"] += len(all_units) >= 4
                count["more_to_come"] += len(all_units) < 4 and sum(state.reinforcement_pool.values()) > 0
                reaches = class_reach(state, Side.PLAYER)
                danger = set().union(*(set(r.cells) for r in reaches)) if reaches else set()
                inside = [u for u in ready if u.cell in danger]
                can_leave = [u for u in inside if any(c not in danger for c in reachable(state, u))]
                count["inside"] += len(inside)
                count["ready"] += len(ready)
                count["leave"] += len(can_leave)
                count["withdraw_all"] += bool(ready) and len(can_leave) == len(inside) and bool(inside)
                # 유인: 중장(또는 메인 직군) 하나가 닿는 자리에 서고, 다른 유닛 하나 이상이 닿지 않는 칸에 설 수 있다
                sturdy = [u for u in ready if u.defn.category.name in ("HEAVY", "MAIN")]
                safe = [u for u in ready if u.cell not in danger or u in can_leave]
                bait = [u for u in sturdy if u.cell in danger or any(c in danger for c in reachable(state, u))]
                count["lure"] += any(any(o is not b for o in safe) for b in bait)
                policy = TacPolicy()
                can = 0
                for u in ready:
                    can += any(o.allowed and o.facts["hits"] for o in policy.options(_Context(policy, state, u, reaches)))
                count["nobody"] += can == 0
                count["few"] += 0 < can < len(ready)
                count["everyone"] += can == len(ready) and can > 0
                near = distance_field(state, [u.cell for u in state.living(Side.PLAYER)])
                depth = [near[u.cell] for u in ready if u.cell in near]
                count["spread"] += len(depth) >= 2 and max(depth) - min(depth) >= 4
    n = count["turns"]
    print(f"## 명령을 쪼갤 여지 (9B가 둔 본 40판의 적 턴 {n}개)\n")
    print("- 이번 턴에 행동할 수 있는 우리 유닛 수 → 적 턴: " + ", ".join(f"{k}명 {v}" for k, v in sorted(units.items())))
    print(f"  - 셋 이상인 턴 {share(sum(v for k, v in units.items() if k >= 3), n)}, 둘 이상 {share(sum(v for k, v in units.items() if k >= 2), n)}")
    print("- 그 유닛들의 병종 가짓수 → 적 턴: " + ", ".join(f"{k}가지 {v}" for k, v in sorted(roles.items())))
    print("- 그 병종이 있는 턴: " + ", ".join(f"{k} {share(v, n)}" for k, v in kinds.most_common()))
    print(f"- 우리 유닛이 넷보다 적고 남은 증원이 있다(턴을 넘기면 하나 온다): {share(count['more_to_come'], n)}")
    print(f"- 적 턴이 시작할 때 막 온 유닛까지 넷 이상: {share(count['four'], n)}, 막 와서 아직 행동하지 못하는 유닛이 있다(한 턴 기다리면 함께 움직인다): {share(count['newcomer'], n)}")
    print(f"- 상대가 다음 턴에 닿는 자리에 선 유닛 {share(count['inside'], count['ready'])}, 그 가운데 한 번 이동으로 벗어날 수 있는 유닛 {share(count['leave'], count['inside'])}")
    print(f"- 닿는 자리의 유닛이 모두 벗어날 수 있는 턴(온전한 후퇴): {share(count['withdraw_all'], n)}")
    print(f"- 유인을 할 수 있는 턴(튼튼한 유닛 하나는 닿는 자리, 다른 유닛 하나 이상은 닿지 않는 자리): {share(count['lure'], n)}")
    print(f"- 칠 수 있는 유닛: 아무도 없음 {share(count['nobody'], n)}, 일부만 {share(count['few'], n)}, 모두 {share(count['everyone'], n)}")
    print(f"- 앞뒤로 네 걸음 넘게 벌어진 턴: {share(count['spread'], n)}")


if __name__ == "__main__":
    main()
