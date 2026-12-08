"""시간 초과가 난 판 진단 2: 지정한 라운드의 적 턴(또는 플레이어 턴)에서, 적 유닛마다 남은 상대 유닛을 칠 수 있는 칸이
판에 있는지(유닛을 칸마다 세워 엔진에 물음)와 이번 턴에 갈 수 있는 칸을 본다. 플레이어 턴이면 상대 정책의 선택을 본다.

사용(LLMTest에서): python results/playstyle/20261207_rbc/rbc_stall_cells.py <스테이지> <적 이름> <상대> <씨앗> <라운드> enemy|player
"""
import sys
from pathlib import Path
sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")
from sim.assets import GameAssets
from sim.enemy import make_enemy_policy
from sim.player import deployment, make_player_policy
from sim.rules import EndTurn, apply, legal_attacks, reachable, start_battle, can_move
from sim.run import MAX_ACTIONS_PER_TURN
from sim.state import new_battle
from sim.targeting import Side

stage_name, enemy_name, player_name, seed, stop, stop_side = sys.argv[1], sys.argv[2], sys.argv[3], int(sys.argv[4]), int(sys.argv[5]), sys.argv[6]
assets = GameAssets(); stage = assets.stage(stage_name); loadout = assets.player_loadout()
state = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=seed))
pol = {Side.PLAYER: make_player_policy(player_name), Side.ENEMY: make_enemy_policy(enemy_name)}
for p in pol.values(): p.begin_battle(seed)
n = 0
want = Side.ENEMY if stop_side == "enemy" else Side.PLAYER
while state.outcome is None and not (state.round == stop and state.turn_side is want):
    a = pol[state.turn_side].act(state); n += 1
    if n > MAX_ACTIONS_PER_TURN and not isinstance(a, EndTurn): a = EndTurn()
    state = apply(state, a)
    if isinstance(a, EndTurn): n = 0
print("round", state.round, state.turn_side.name)
if want is Side.ENEMY:
    target = [u for u in state.living(Side.PLAYER)][0]
    occupied = {u.cell for u in state.living()}
    for unit in state.living(Side.ENEMY):
        d = unit.defn
        cells = []
        for x in range(stage.width):
            for y in range(stage.height):
                if (x, y) in occupied and (x, y) != unit.cell: continue
                w = state.clone(); me = w.units[unit.uid]; me.cell = (x, y)
                try:
                    shots = legal_attacks(w, me)
                except Exception as e:
                    continue
                if any(h.kind == "unit" and h.target == target.uid for _, plan in shots for h in plan.hits):
                    cells.append((x, y))
        print(f"{d.name}#{unit.uid} 병종 {d.category.name} 이동 {d.move} — {target.defn.name}{target.cell}를 칠 수 있는 칸(벽·지형 무시하고 세워 봄): {cells}")
        print("   갈 수 있는 칸:", sorted(reachable(state, unit)) if can_move(state, unit) else [])
else:
    for unit in state.living(Side.PLAYER):
        print(unit.defn.name, unit.cell, "hp", unit.hp, "갈 수 있는 칸", sorted(reachable(state, unit)))
        print("  제자리 조준", [(str(a.aim), [(h.kind, h.target) for h in plan.hits]) for a, plan in legal_attacks(state, unit)])
        print("  rush의 선택:", pol[Side.PLAYER].act(state))
