"""시간 초과가 난 판을 다시 돌려, 멈춘 턴에 양쪽이 무엇을 할 수 있었는지 본다(값 정하기와 무관한 진단).

사용(LLMTest에서): python results/playstyle/20261207_rbc/rbc_stall.py <스테이지> <적 이름> <상대> <씨앗> <멈출 라운드>
지정한 라운드의 적 턴이 시작될 때 판을 찍는다: 유닛 자리와 체력, 유닛마다 엔진이 주는 이동 칸 수와 공격 조준 수,
적 유닛마다 "가만히 있을 때 칠 수 있는 대상"과 "한 번 움직여 칠 수 있는 대상".
"""
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import deployment, make_player_policy  # noqa: E402
from sim.render import STATE_LEGEND, render_state  # noqa: E402
from sim.rules import EndTurn, Move, apply, can_attack, can_move, legal_attacks, reachable, start_battle  # noqa: E402
from sim.run import MAX_ACTIONS_PER_TURN  # noqa: E402
from sim.state import new_battle  # noqa: E402
from sim.targeting import Side  # noqa: E402


def victims(state, unit):
    """엔진이 주는 조준마다 맞는 대상(이름, 남은 체력)."""
    found = set()
    for _, plan in legal_attacks(state, unit):
        for hit in plan.hits:
            target = state.units.get(hit.target) if hit.kind == "unit" else None
            if target is not None and target.side is not unit.side:
                found.add(f"{target.defn.name}#{target.uid}(체력 {target.hp})")
    return sorted(found)


def main():
    stage_name, enemy_name, player_name, seed, stop = sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4]), int(sys.argv[5])
    assets = GameAssets()
    stage = assets.stage(stage_name)
    loadout = assets.player_loadout()
    state = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=seed))
    policies = {Side.PLAYER: make_player_policy(player_name), Side.ENEMY: make_enemy_policy(enemy_name)}
    for policy in policies.values():
        policy.begin_battle(seed)
    turn_actions = 0
    while state.outcome is None and not (state.round == stop and state.turn_side is Side.ENEMY):
        action = policies[state.turn_side].act(state)
        turn_actions += 1
        if turn_actions > MAX_ACTIONS_PER_TURN and not isinstance(action, EndTurn):
            action = EndTurn()
        state = apply(state, action)
        if isinstance(action, EndTurn):
            turn_actions = 0
    print(f"# {stage_name} · 적 {enemy_name} · 상대 {player_name} · 씨앗 {seed} — {state.round}라운드 적 턴 시작, 결과 {state.outcome}")
    print(STATE_LEGEND)
    for line in render_state(state):
        print(line)
    for side in (Side.PLAYER, Side.ENEMY):
        for unit in state.living(side):
            moves = reachable(state, unit) if can_move(state, unit) else {}
            shots = legal_attacks(state, unit) if can_attack(state, unit) else []
            print(f"- {side.name} {unit.defn.name}#{unit.uid} 칸 {unit.cell} 체력 {unit.hp}/{unit.max_hp} · 움직일 수 있나 "
                  f"{can_move(state, unit)}(칸 {len(moves)}) · 칠 수 있나 {can_attack(state, unit)}(조준 {len(shots)}) · "
                  f"상태 {sorted(unit.statuses) or '없음'} · 쓴 행동 {unit.use.name}")
    print("\n적 유닛마다 칠 수 있는 대상")
    for unit in state.living(Side.ENEMY):
        now = victims(state, unit) if can_attack(state, unit) else []
        after = set()
        if can_move(state, unit):
            for cell, path in reachable(state, unit).items():
                try:
                    world = apply(state, Move(unit.uid, tuple(path)))
                except Exception as error:   # noqa: BLE001
                    after.add(f"(이동 오류 {type(error).__name__})")
                    continue
                me = world.units[unit.uid]
                if can_attack(world, me):
                    after.update(victims(world, me))
        print(f"- {unit.defn.name}#{unit.uid} 칸 {unit.cell}: 제자리 {now or '없음'} · 한 번 움직여 {sorted(after) or '없음'}")


if __name__ == "__main__":
    main()
