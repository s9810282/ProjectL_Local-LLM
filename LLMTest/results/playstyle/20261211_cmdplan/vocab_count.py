"""여러 턴 계획 설계의 근거 셋째: 계획의 말(어휘)마다 유닛의 수가 얼마나 달라지는가를 같은 판에서 센다.

읽기만 한다. LLM을 부르지 않고 새 판을 두지 않는다. 기준 tac의 본 측정 기록(씨앗 26~29, 적 턴이 많은 스테이지 열)을 다시 돌려
적 턴이 시작할 때의 판마다, 유닛마다 "기준이 고를 수"와 "그 말을 들었을 때 고를 수"를 견준다. 앞 유닛이 움직인 뒤의 판은 보지 않는다.

견주는 말
  무모 · 신중    지금 있는 작전(계수만 바뀐다)
  상대 T 노리기  T를 맞히는 후보가 있으면 그 가운데 최고점. 없으면 다른 상대를 치는 후보를 포함해 지금 점수대로 고르되,
                 다가가는 걸음과 다음 턴 값은 T만 본다. 살아 있는 상대마다 한 번씩 세어 평균을 낸다
  자리 지키기    움직이지 않는다. 지금 칸에서 칠 수 있으면 친다

사용(LLMTest에서): python results/playstyle/20261211_cmdplan/vocab_count.py
"""
from collections import Counter, defaultdict
from dataclasses import replace
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(Path(__file__).resolve().parent))
sys.stdout.reconfigure(encoding="utf-8")

from focus_count import PREFIX, SEEDS, SIM, STAGES  # noqa: E402
from sim.main_focus import initial_state  # noqa: E402
from sim.playstyle import replay_steps  # noqa: E402
from sim.tac_ai import Option, TacPolicy, _Context, class_reach  # noqa: E402
from sim.targeting import Side  # noqa: E402


def allowed(policy, context) -> list:
    options = [o for o in policy.options(context) if o.allowed]
    wins = [o for o in options if o.win]
    return wins or options


def pick(options: list):
    return min(options, key=Option.order)


def act(option) -> tuple:
    return option.cell, str(option.attack.aim) if option.attack is not None else None


def main() -> None:
    policy = TacPolicy()
    base_config = policy.config
    cells, acts, hits, total = Counter(), Counter(), Counter(), Counter()
    turn_same, turns = Counter(), Counter()
    battles = 0
    for folder in sorted(p for p in SIM.glob(PREFIX + "_g*") if p.is_dir()):
        for path in sorted((folder / "battles").glob("*.json")):
            stage, _, _, seed = path.stem.split("__")
            if stage[-3:] not in STAGES or int(seed) not in SEEDS:
                continue
            battles += 1
            data = json.loads(path.read_text(encoding="utf-8"))
            replayed, _, _ = replay_steps(initial_state(data["record"]), data["actions"][:-1])
            for turn in replayed:
                state = turn.start
                policy.begin_battle(int(seed))
                reaches = class_reach(state, Side.PLAYER)
                foes = [u.uid for u in sorted(state.living(Side.PLAYER), key=lambda u: u.uid)]
                base, other = {}, defaultdict(dict)
                for unit in sorted(state.living(Side.ENEMY), key=lambda u: u.uid):
                    policy.config = base_config
                    options = allowed(policy, _Context(policy, state, unit, reaches))
                    base[unit.uid] = pick(options)
                    other["자리 지키기"][unit.uid] = pick([o for o in options if o.path is None or o.win])
                    for name, persona in (("무모", "reckless"), ("신중", "cautious")):
                        policy.config = replace(base_config, persona=persona)
                        other[name][unit.uid] = pick(allowed(policy, _Context(policy, state, unit, reaches)))
                    policy.config = base_config
                    for target in foes:
                        context = _Context(policy, state, unit, reaches)
                        context.steps = {target: context.steps.get(target, {})}
                        narrowed = allowed(policy, context)
                        on_it = [o for o in narrowed if any(hit[0] == target for hit in o.facts["hits"])]
                        other[f"T{target}"][unit.uid] = pick(on_it or narrowed)
                aimed = Counter(hit[0] for o in base.values() for hit in o.facts["hits"] if hit[0] in foes)
                focus = max(aimed, key=lambda uid: (aimed[uid], -uid)) if aimed else None
                for name, chosen in other.items():
                    labels = [name]
                    if name[0] == "T":
                        labels = ["상대 하나 노리기(살아 있는 상대 모두의 평균)"]
                        if focus is not None and int(name[1:]) != focus:
                            labels.append("상대 하나 노리기(지금 룰이 가장 많이 겨눈 상대가 아닐 때)")
                    for label in labels:
                        turns[label] += 1
                        turn_same[label] += all(act(chosen[uid]) == act(base[uid]) for uid in base)
                        for uid in base:
                            total[label] += 1
                            cells[label] += chosen[uid].cell != base[uid].cell
                            acts[label] += act(chosen[uid]) != act(base[uid])
                            hits[label] += ({h[0] for h in chosen[uid].facts["hits"]} != {h[0] for h in base[uid].facts["hits"]})
    print(f"## 계획의 말마다 유닛의 수가 얼마나 달라지나 (기준 tac {battles}판의 적 턴 시작 판, 유닛마다 기준의 수와 견줌)\n")
    print("| 말 | 견준 유닛 | 서는 칸이 다름 | 칸이나 조준이 다름 | 맞히는 상대가 다름 | 모든 유닛의 수가 기준과 같은 턴 |")
    print("|---|---|---|---|---|---|")
    for label in sorted(total, key=lambda item: acts[item] / total[item]):
        n = total[label]
        print(f"| {label} | {n} | {cells[label] / n:.1%} | {acts[label] / n:.1%} | {hits[label] / n:.1%} | {turn_same[label] / turns[label]:.1%} |")


if __name__ == "__main__":
    main()
