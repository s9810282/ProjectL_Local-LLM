"""눈 질문 1의 확인: P30(상대 plan8:c1, 씨앗 1) 첫 적 턴에 기병 #3이 기병 #2 옆 칸을 고를 때, 포병의 3×3(조준 칸 + 둘레 여덟 칸)이
어떻게 세어졌는지 본다. 그 결정의 후보 전부를 다시 매겨 찍는다. 값 판정이 아니다.

사용(LLMTest에서): python results/playstyle/20261207_rbd/rbd_scene_p30.py
"""
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim import tac_ai  # noqa: E402
from sim.assets import GameAssets  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.player import deployment, make_player_policy  # noqa: E402
from sim.render import STATE_LEGEND, render_state  # noqa: E402
from sim.rules import EndTurn, apply, start_battle  # noqa: E402
from sim.state import new_battle  # noqa: E402
from sim.targeting import Side  # noqa: E402

SEEN = {}


def spy(original):
    def decide(self, state, unit, reaches, keep):
        if state.round == 1 and unit.uid == 3 and "options" not in SEEN:
            context = tac_ai._Context(self, state, unit, reaches)
            SEEN["options"] = self.options(context)
            SEEN["state"] = state
            SEEN["rates"] = (context.together_rate, tac_ai.TOGETHER_CHANCE, tac_ai.TOGETHER_CAP)
        return original(self, state, unit, reaches, keep)
    return decide


def main():
    tac_ai.TacPolicy._decide = spy(tac_ai.TacPolicy._decide)
    assets = GameAssets()
    stage = assets.stage("Combat_LD_P30")
    loadout = assets.player_loadout()
    state = start_battle(new_battle(stage, loadout, deployment(stage, loadout), seed=1))
    policies = {Side.PLAYER: make_player_policy("plan8:c1"), Side.ENEMY: make_enemy_policy("tac")}
    for policy in policies.values():
        policy.begin_battle(1)
    while state.outcome is None and not (state.round == 2 and state.turn_side is Side.PLAYER):
        state = apply(state, policies[state.turn_side].act(state))
    board = SEEN["state"]
    print("# P30 · 상대 plan8:c1 · 씨앗 1 — 첫 적 턴, 기병 #3이 고르기 직전의 판 (기병 #2는 (7, 8)로 이미 움직였다)")
    print(STATE_LEGEND)
    for line in render_state(board):
        print(line)
    for unit in board.living():
        print(f"- {'상대' if unit.side is Side.PLAYER else '적'} {unit.defn.name}#{unit.uid} 칸 {unit.cell} 체력 {unit.hp}/{unit.max_hp}")
    rate, chance, cap = SEEN["rates"]
    print(f"\n함께 맞음 항 = min({cap}, 더 잃는 값 × {chance}%) × {rate}% (μ 100 × 기병 줄 150)")
    options = [o for o in SEEN["options"] if o.attack is None and o.allowed]
    print(f"\n기병 #3의 후보 {len(options)}개(공격 없는 것) — 점수 높은 순")
    print("| 칸 | 합 | 다음 턴 | 잃는 것 | 함께 맞음 | 전진 | 함께 덮이는 제 편 | 다음 턴에 칠 수 있나 |")
    print("|---|---|---|---|---|---|---|---|")
    for o in sorted(options, key=tac_ai.Option.order):
        t = o.terms
        print(f"| {o.cell} | {o.total} | {t['next']} | {t['loss']} | {t['together']} | {t['advance']} | {o.facts['shared']} | "
              f"{'예' if o.facts['strikeNext'] else '아니오'} |")
    strike = [o for o in options if o.facts["strikeNext"]]
    apart = [o for o in strike if o.facts["shared"] == 0]
    print(f"\n- 다음 턴에 칠 수 있는 칸 {len(strike)}개: {sorted(o.cell for o in strike)}")
    print(f"- 그 가운데 다른 제 편과 한 3×3에 들지 않는 칸 {len(apart)}개: {sorted(o.cell for o in apart)}")
    best = min(options, key=tac_ai.Option.order)
    alone = [o for o in options if o.facts["shared"] == 0]
    if alone:
        other = min(alone, key=tac_ai.Option.order)
        print(f"- 고른 칸 {best.cell}(합 {best.total}) 대 함께 덮이지 않는 가장 좋은 칸 {other.cell}(합 {other.total}): 차이 {best.total - other.total}‰")


if __name__ == "__main__":
    main()
