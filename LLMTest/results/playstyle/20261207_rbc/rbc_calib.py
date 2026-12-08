"""예측 항 맞추기(계획 TP-19): 새 룰(tac)의 어림이 실제와 맞는지 조정용 씨앗으로 보고, 맞출 값을 낸다. 승패는 보지 않는다.

tac을 돌리면서 적이 턴을 넘긴 판마다 적 유닛 하나하나에 **정책이 쓰는 그 계산**으로 어림을 매기고,
이어진 플레이어 턴에 실제로 일어난 일과 견준다.

  표적 보정  병종마다 (실제로 잃은 체력 몫의 평균) ÷ (표적 보정을 곱하기 전 어림의 평균). 5% 단위로 반올림.
             **닿는 상대가 있던 유닛만으로 낸다**(2026-12-07, 계획 TP-24의 3). 처음에는 모든 유닛으로 냈고,
             c1_calib_seed113.txt는 그 방법의 출력이다. 닿지 않던 유닛이 잃은 몫이 닿는 칸의 보정으로 넘어가 부풀었다.
  κ          닿는 상대의 피해 합이 체력 이상이던 유닛 가운데 쓰러진 비율. 5% 단위
  κ0         닿기는 하지만 합이 체력에 못 미치던 유닛 가운데 쓰러진 비율. 1% 단위
  ρ          상대 포병의 한 방에 다른 우리 유닛과 함께 덮일 수 있던 유닛 가운데 실제로 포병의 한 방에 함께 맞은 비율. 5% 단위
플레이어 턴 도중에 전투가 끝난 턴은 뺀다.

사용(LLMTest에서): python results/playstyle/20261207_rbc/rbc_calib.py <적 이름> <씨앗> [상대,상대]
"""
from pathlib import Path
import statistics
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim import tac_ai  # noqa: E402
from sim.assets import Category, GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import deployment, make_player_policy  # noqa: E402
from sim.rules import EndTurn, apply, start_battle  # noqa: E402
from sim.run import DEFAULT_STAGES, MAX_ACTIONS_PER_TURN  # noqa: E402
from sim.state import new_battle  # noqa: E402
from sim.targeting import Side  # noqa: E402

KINDS = {Category.CANNON: "포병", Category.RIDER: "기병", Category.HEAVY: "중장", Category.MAIN: "메인 직군"}


def snapshot(policy, state):
    """적이 턴을 넘긴 직후 판에서 적 유닛마다, 정책의 계산으로 낸 어림(표적 보정을 곱하기 전)."""
    reaches = tac_ai.class_reach(state, Side.PLAYER)
    rows = {}
    for unit in state.living(Side.ENEMY):
        if unit.defn.category not in KINDS:
            continue
        context = tac_ai._Context(policy, state, unit, reaches)
        bias = context.bias
        context.bias = 100
        _, facts = context.loss(state, unit.cell)
        _, shared = context.together(state, unit.cell)
        rows[unit.uid] = {"kind": unit.defn.category, "hp": unit.hp, "max": unit.max_hp, "raw": facts["lost"] / 1000,
                          "biased": min(unit.hp / unit.max_hp, facts["lost"] / 1000 * bias / 100),
                          "reach": facts["reach"], "lethal": facts["lethal"], "shared": shared}
    return rows


def play(stage, assets, enemy_name, player_name, seed, max_rounds=20):
    loadout = assets.player_loadout()
    state = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=seed))
    enemy = make_enemy_policy(enemy_name)
    policies = {Side.PLAYER: make_player_policy(player_name), Side.ENEMY: enemy}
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
            pending, mark = snapshot(enemy, state), len(state.log)
        elif side is Side.PLAYER and pending is not None:
            if state.outcome is None:
                by_cannon = set()
                for entry in state.log[mark:]:
                    if entry["type"] == "attack" and state.units[entry["uid"]].defn.category is Category.CANNON:
                        victims = [h["target"] for h in entry["hits"] if h.get("kind") == "unit" and h["target"] in pending]
                        if len(victims) >= 2:
                            by_cannon.update(victims)
                for uid, row in pending.items():
                    after = max(0, state.units[uid].hp)
                    row["actual"] = (row["hp"] - after) / row["max"]
                    row["killed"] = after <= 0
                    row["together"] = uid in by_cannon
                    samples.append(row)
            pending = None
    return samples


def nearest(value, unit):
    return int(round(value / unit) * unit)


def main():
    enemy_name, seed = sys.argv[1], int(sys.argv[2])
    players = sys.argv[3].split(",") if len(sys.argv) > 3 else ["rush", "plan8:c1"]
    assets = GameAssets()
    samples = []
    for stage in DEFAULT_STAGES:
        for player in players:
            samples += play(assets.stage(stage), assets, enemy_name, player, seed)
    print(f"# 예측 항 맞추기 — {enemy_name}, 씨앗 {seed}, 상대 {', '.join(players)}, {len(DEFAULT_STAGES) * len(players)}판, "
          f"적 턴 끝의 적 유닛 {len(samples)}개")
    print(f"- 지금 값: 표적 보정 { {KINDS[k]: v for k, v in tac_ai.TARGET_BIAS.items()} }, κ {tac_ai.KILL_CHANCE}, "
          f"κ0 {tac_ai.KILL_CHANCE_LOW}, ρ {tac_ai.TOGETHER_CHANCE}")
    actual = [s["actual"] for s in samples]
    for key, label in (("raw", "표적 보정 전"), ("biased", "지금 값의 표적 보정을 곱한 것")):
        predicted = [s[key] for s in samples]
        error = statistics.fmean(abs(p - a) for p, a in zip(predicted, actual))
        print(f"- 깎일 몫 어림({label}): 평균 {statistics.fmean(predicted):.3f}, 실제 평균 {statistics.fmean(actual):.3f}, "
              f"평균 절대 오차 {error:.3f}")

    print("\n| 병종 | 유닛 | 닿는 상대가 있던 유닛 | 그 유닛이 실제로 잃은 체력 몫 | 어림(보정 전) | 실제 ÷ 어림 | 맞출 표적 보정 % | 지금 값 | 참고: 모든 유닛으로 낸 비율 |")
    print("|---|---|---|---|---|---|---|---|---|")
    fitted = {}
    for category, label in KINDS.items():
        rows = [s for s in samples if s["kind"] is category]
        if not rows:
            continue
        whole = statistics.fmean(r["actual"] for r in rows) / max(1e-9, statistics.fmean(r["raw"] for r in rows))
        hit = [r for r in rows if r["reach"] > 0]
        if not hit:
            continue
        real, raw = statistics.fmean(r["actual"] for r in hit), statistics.fmean(r["raw"] for r in hit)
        fitted[category] = nearest(100 * real / raw, 5) if raw else tac_ai.TARGET_BIAS.get(category, 100)
        print(f"| {label} | {len(rows)} | {len(hit)} | {real:.3f} | {raw:.3f} | {real / raw if raw else float('nan'):.2f} | "
              f"{fitted[category]} | {tac_ai.TARGET_BIAS.get(category, 100)} | {whole:.2f} |")

    lethal = [s for s in samples if s["lethal"]]
    reached = [s for s in samples if s["reach"] > 0 and not s["lethal"]]
    free = [s for s in samples if s["reach"] == 0]
    shared = [s for s in samples if s["shared"] >= 1]
    alone = [s for s in samples if s["shared"] == 0]
    rate = lambda rows, key: sum(r[key] for r in rows) / len(rows) if rows else float("nan")   # noqa: E731
    print("\n| 본 것 | 유닛 | 비율 | 맞출 값 | 지금 값 |")
    print("|---|---|---|---|---|")
    kappa, kappa_low = nearest(100 * rate(lethal, "killed"), 5), nearest(100 * rate(reached, "killed"), 1)
    rho = nearest(100 * rate(shared, "together"), 5)
    print(f"| κ: 피해 합이 체력 이상이던 유닛이 쓰러짐 | {len(lethal)} | {rate(lethal, 'killed'):.1%} | {kappa} | {tac_ai.KILL_CHANCE} |")
    print(f"| κ0: 닿지만 합이 못 미치던 유닛이 쓰러짐 | {len(reached)} | {rate(reached, 'killed'):.1%} | {kappa_low} | "
          f"{tac_ai.KILL_CHANCE_LOW} |")
    print(f"| 닿는 상대가 없던 유닛이 쓰러짐 | {len(free)} | {rate(free, 'killed'):.1%} | (0으로 둔다) | 0 |")
    print(f"| ρ: 포병의 한 방에 함께 덮일 수 있던 유닛이 그렇게 맞음 | {len(shared)} | {rate(shared, 'together'):.1%} | {rho} | "
          f"{tac_ai.TOGETHER_CHANCE} |")
    print(f"| 함께 덮일 수 없던 유닛이 포병의 한 방에 함께 맞음 | {len(alone)} | {rate(alone, 'together'):.1%} | — | — |")

    print("\n맞출 값(한 번만 고친다):")
    print(f"TARGET_BIAS = {{{', '.join(f'Category.{k.name}: {v}' for k, v in fitted.items())}}}")
    print(f"KILL_CHANCE = {kappa}\nKILL_CHANCE_LOW = {kappa_low}\nTOGETHER_CHANCE = {rho}")


if __name__ == "__main__":
    main()
