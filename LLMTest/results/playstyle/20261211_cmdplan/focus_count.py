"""여러 턴 계획 설계의 근거 둘째: "노릴 상대의 순서"가 계획의 말로 쓸 만한가를 저장된 기록에서 센다.

읽기만 한다. LLM을 부르지 않고 새 판을 두지 않는다. 기준 tac의 본 측정 기록(씨앗 26~29, 적 턴이 많은 스테이지 열)을 다시 돌려
적 턴이 시작할 때의 판마다 유닛별 후보를 기준 계수로 한 번 매긴다(상황판 situation()과 같은 방법. 턴 시작 판에서 본 값이라
앞 유닛이 움직인 뒤의 값과는 조금 다르다).

  자리    한 적 턴에 칠 수 있는 상대가 몇 명인가(고를 것이 있는가)
  지금    지금 룰은 한 상대에게 모으는가, 이어지는 적 턴에도 같은 상대를 치는가(아무 계획이 없을 때의 이어짐)
  여지    한 상대를 정해 주면 유닛의 수가 얼마나 달라지는가(눈에 보일 만한가)

사용(LLMTest에서): python results/playstyle/20261211_cmdplan/focus_count.py
"""
from collections import Counter, defaultdict
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.main_focus import initial_state  # noqa: E402
from sim.playstyle import replay_steps  # noqa: E402
from sim.tac_ai import Option, TacPolicy, _Context, class_reach  # noqa: E402
from sim.targeting import Side  # noqa: E402

SIM = Path("results/sim")
PREFIX = "20261210T121300Z_cmd9bm_tac"
STAGES = ("P22", "P23", "P24", "P26", "P29", "P30", "P31", "P32", "P33", "P34")     # 적 턴의 가운데값이 5 이상인 스테이지
SEEDS = (26, 27, 28, 29)


def share(part: float, whole: float) -> str:
    return f"{part}/{whole} ({part / whole:.1%})" if whole else "0/0"


def damage_by_target(turn) -> Counter:
    """그 적 턴에 적이 상대 유닛마다 준 피해."""
    found = Counter()
    for entry in turn.segment:
        unit = turn.start.units.get(entry.get("uid"))
        if entry["type"] != "attack" or unit is None or unit.side is not Side.ENEMY:
            continue
        for hit in entry["hits"]:
            if hit.get("kind", "unit") == "unit" and turn.end.units[hit["target"]].side is Side.PLAYER:
                found[hit["target"]] += hit["damage"]
    return found


def main() -> None:
    policy = TacPolicy()
    hittable, two_up = Counter(), Counter()
    turns_seen = pairs = same = alive_pairs = same_alive = 0
    top_share = []
    kinds = Counter()
    units = can_hit = already = change = 0
    best = Counter()
    battles = 0
    switch_dead = switch_alive = 0
    reach_next = reach_total = 0
    for folder in sorted(p for p in SIM.glob(PREFIX + "_g*") if p.is_dir()):
        for path in sorted((folder / "battles").glob("*.json")):
            stage, _, player, seed = path.stem.split("__")
            if stage[-3:] not in STAGES or int(seed) not in SEEDS:
                continue
            battles += 1
            data = json.loads(path.read_text(encoding="utf-8"))
            turns, _, _ = replay_steps(initial_state(data["record"]), data["actions"][:-1])
            victims = []
            for turn in turns:
                state = turn.start
                turns_seen += 1
                policy.begin_battle(int(seed))
                reaches = class_reach(state, Side.PLAYER)
                by_target = defaultdict(set)
                rule_hits: dict[int, set] = {}
                for unit in sorted(state.living(Side.ENEMY), key=lambda u: u.uid):
                    options = [o for o in policy.options(_Context(policy, state, unit, reaches)) if o.allowed]
                    rule = min(options, key=Option.order)
                    rule_hits[unit.uid] = {hit[0] for hit in rule.facts["hits"]}
                    for option in options:
                        for target, _, _ in option.facts["hits"]:
                            if target in state.units and state.units[target].side is Side.PLAYER:
                                by_target[target].add(unit.uid)
                hittable[len(by_target)] += 1
                two_up[sum(len(uids) >= 2 for uids in by_target.values())] += 1
                for target, uids in by_target.items():
                    units += len(state.living(Side.ENEMY))
                    can_hit += len(uids)
                    hits_it = sum(target in rule_hits[uid] for uid in uids)
                    already += hits_it
                    change += len(uids) - hits_it
                dealt = damage_by_target(turn)
                if dealt:
                    top, amount = max(dealt.items(), key=lambda item: (item[1], -item[0]))
                    top_share.append(amount / sum(dealt.values()))
                    kinds["main" if state.units[top].is_main else state.units[top].defn.category.name.lower()] += 1
                    victims.append((top, turn))
                else:
                    victims.append((None, turn))
            for (a, before), (b, after) in zip(victims, victims[1:]):
                if a is None or b is None:
                    continue
                pairs += 1
                same += a == b
                if after.start.units[a].alive:
                    alive_pairs += 1
                    same_alive += a == b
    print(f"## 노릴 상대의 순서를 계획의 말로 쓸 수 있나 (기준 tac {battles}판, 적 턴 {turns_seen}개. 스테이지 {' '.join(STAGES)} × 상대 셋 × 씨앗 26~29)\n")
    print("- 한 적 턴에 칠 수 있는 상대 유닛의 수 → 적 턴: " + ", ".join(f"{k}명 {v}" for k, v in sorted(hittable.items()))
          + f". 둘 이상에서 고를 수 있는 턴 {share(sum(v for k, v in hittable.items() if k >= 2), turns_seen)}")
    print("- 우리 유닛 둘 이상이 함께 칠 수 있는 상대의 수 → 적 턴: " + ", ".join(f"{k}명 {v}" for k, v in sorted(two_up.items())))
    print(f"- 지금 룰: 친 턴에 가장 많이 맞은 상대가 받은 피해의 몫 평균 {sum(top_share) / len(top_share):.1%} (턴 {len(top_share)}개). "
          "그 상대의 병종: " + ", ".join(f"{k} {v}" for k, v in kinds.most_common()))
    print(f"- 지금 룰: 이어진 두 적 턴에서 가장 많이 맞은 상대가 같음 {share(same, pairs)}. 앞 턴의 상대가 아직 살아 있는 쌍만 세면 {share(same_alive, alive_pairs)}")
    print(f"- 한 상대를 정해 주면: 적 턴 × 칠 수 있는 상대마다, 그 상대를 칠 수 있는 유닛 {share(can_hit, units)}. "
          f"그 가운데 지금 룰이 이미 그 상대를 치려는 것 {share(already, can_hit)}, 수가 바뀌는 것 {share(change, can_hit)}")


if __name__ == "__main__":
    main()
