"""고친 뒤에도 시간 초과인 두 판(이미 본 검증용 씨앗)에서 왜 아무도 치지 않는지 본다(진단, 판정 아님).

16라운드 적 턴이 시작할 때, 적 유닛마다 상대를 맞히는 후보가 몇 개이고 그 가운데 조건(F1 제 편 맞힘, F3)을 지난 것이 몇 개인지,
정책의 대치 수가 얼마인지 찍는다.

사용(LLMTest에서): python results/playstyle/20261207_rbh/rbh_stall_why.py
"""
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim import tac_ai  # noqa: E402
from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import deployment, make_player_policy  # noqa: E402
from sim.rules import EndTurn, apply, start_battle  # noqa: E402
from sim.run import MAX_ACTIONS_PER_TURN  # noqa: E402
from sim.state import new_battle  # noqa: E402
from sim.targeting import Side  # noqa: E402

CASES = [("Combat_LD_P33", "tac:reckless", "plan8:r0:c1", 2), ("Combat_LD_P24", "tac:cautious", "plan8:c1", 7)]


def main():
    assets = GameAssets()
    loadout = assets.player_loadout()
    for stage_name, enemy_name, player_name, seed in CASES:
        stage = assets.stage(stage_name)
        state = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=seed))
        enemy = make_enemy_policy(enemy_name)
        policies = {Side.PLAYER: make_player_policy(player_name), Side.ENEMY: enemy}
        for policy in policies.values():
            policy.begin_battle(seed)
        count = 0
        while state.outcome is None and not (state.round == 16 and state.turn_side is Side.ENEMY):
            action = policies[state.turn_side].act(state)
            count += 1
            if count > MAX_ACTIONS_PER_TURN and not isinstance(action, EndTurn):
                action = EndTurn()
            state = apply(state, action)
            if isinstance(action, EndTurn):
                count = 0
        print(f"# {stage_name} · 적 {enemy_name} · 상대 {player_name} · 씨앗 {seed} — 16라운드 적 턴 시작 · 정책의 대치 수 {enemy._stall}")
        reaches = tac_ai.class_reach(state, Side.PLAYER)
        for unit in state.living(Side.ENEMY):
            context = tac_ai._Context(enemy, state, unit, reaches)
            options = enemy.options(context)
            shots = [o for o in options if o.attack is not None]
            print(f"- {unit.defn.name}#{unit.uid} 칸 {unit.cell} 체력 {unit.hp}/{unit.max_hp}: 상대를 맞히는 후보 {len(shots)}개 · "
                  f"그 가운데 제 편도 맞힘 {sum(o.friendly for o in shots)}개 · 조건을 지난 것 {sum(o.allowed for o in shots)}개 · "
                  f"공격 칸이 판에 있나 {'예' if any(context.steps.values()) else '아니오'}")
        print()


if __name__ == "__main__":
    main()
