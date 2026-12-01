"""시뮬레이터 S-d: 게임 적 AI(Utility 세션) 이식. 부품마다 게임 규칙을 확인한다."""

from __future__ import annotations

from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT))

from test_sim_rules import battle, to_enemy_turn, unit_named  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.game_ai import (EngagementField, GameAIPolicy, _Decision, attack_candidates, blast_value,  # noqa: E402
                         precise_benefit, rough_benefit, threat_field)
from sim.rules import Attack, EndTurn, Move, apply  # noqa: E402
from sim.targeting import Side  # noqa: E402


class ThreatFieldTests(unittest.TestCase):
    def test_cell_keeps_the_strongest_single_hit_not_the_sum(self):
        # (4,4)에는 Akimbo(공 10, 사거리 2)와 Sniper(공 5, 사거리 4)가 모두 닿는다. 게임은 가장 센 10만 남긴다.
        state = battle([("Unit_Akimbo", (4, 2)), ("Unit_Sniper", (0, 0))], [("Unit_Demon", (8, 8))])
        self.assertEqual(threat_field(state)[(4, 4)], 10)

    def test_only_current_positions_count(self):
        # Akimbo는 이동력 3 + 사거리 2지만 위협 필드는 지금 자리에서만 본다.
        state = battle([("Unit_Akimbo", (0, 0))], [("Unit_Demon", (8, 8))])
        self.assertNotIn((4, 0), threat_field(state))


    def test_pull_range_is_not_a_threat(self):
        # Cowboy(사거리 1, 끌어오기 +2): 조준은 3칸까지 고를 수 있지만 위협 필드는 공통 사거리(1)까지만 센다.
        state = battle([("Unit_Akimbo", (0, 0)), ("Unit_Cowboy", (4, 2))], [("Unit_Demon", (8, 8))])
        field = threat_field(state)
        self.assertIn((4, 3), field)
        self.assertNotIn((4, 4), field)
        self.assertNotIn((4, 5), field)


class EngagementFieldTests(unittest.TestCase):
    def test_leap_crosses_allies_without_extra_cost(self):
        # 적 기병(Gravekeeper)은 도약이라 아군이 선 칸을 지나도 비용이 더 들지 않는다(일반 유닛은 +2, 위 시험).
        blocked = to_enemy_turn(battle([("Unit_Akimbo", (4, 4))], [("Unit_Gravekeeper", (0, 4)), ("Unit_Demon", (1, 4))]))
        free = to_enemy_turn(battle([("Unit_Akimbo", (4, 4))], [("Unit_Gravekeeper", (0, 4)), ("Unit_Demon", (8, 8))]))
        costs = [EngagementField(s, unit_named(s, "Unit_Gravekeeper")).costs[(0, 4)] for s in (blocked, free)]
        self.assertEqual(costs[0], costs[1])

    def test_origin_on_collapsing_ground_is_not_an_attack_position(self):
        # 다음 진입에 무너질 약한 지반(한도 2, 이미 1번) 위에 선 Demon: Akimbo가 사거리 안이어도 그 칸은 공격 위치(비용 0)가 아니다.
        from sim.assets import TerrainKind
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 3))], [("Unit_Demon", (4, 4))],
                                     terrain=[(TerrainKind.WEAK_GROUND, (4, 4))]))
        demon = unit_named(state, "Unit_Demon")
        self.assertTrue(EngagementField(state, demon).is_attack_position((4, 4)))
        state.weak_entries[(4, 4)] = 1
        self.assertFalse(EngagementField(state, demon).is_attack_position((4, 4)))

    def test_leaping_enemy_lands_past_a_blocker(self):
        # 벽과 Demon에 갇힌 Gravekeeper(도약)는 Demon(4,5)을 넘어 (4,4)에 내릴 수 있다. 유닛이 선 칸에는 못 내린다.
        from sim.assets import TerrainKind
        walls = [(TerrainKind.WALL, cell) for cell in ((3, 5), (3, 6), (3, 7), (4, 7), (5, 7), (5, 6), (5, 5))]
        state = to_enemy_turn(battle([("Unit_Akimbo", (0, 0))], [("Unit_Gravekeeper", (4, 6)), ("Unit_Demon", (4, 5))],
                                     terrain=walls))
        landings = _Decision(state, GameAIPolicy())._landings(unit_named(state, "Unit_Gravekeeper"))
        self.assertIn((4, 4), landings)
        self.assertNotIn((4, 5), landings)
        self.assertEqual(landings[(4, 4)], ((4, 6), (4, 5), (4, 4)))

    def test_passing_an_ally_costs_three(self):
        # Demon (0,4) → 목표 Akimbo (4,4). 바로 가면 3칸이지만 (1,4)에 아군이 있어, 그 칸을 지나면 1+3+1 = 5,
        # 돌아가면 (0,5)→(1,5)→(2,5)→(3,5) 4칸. 그래서 비용은 4.
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 4))], [("Unit_Demon", (0, 4)), ("Unit_Demon", (1, 4))]))
        actor = min((u for u in state.living() if u.name == "Unit_Demon"), key=lambda u: u.cell)
        self.assertEqual(EngagementField(state, actor).costs[(0, 4)], 4)
        open_state = to_enemy_turn(battle([("Unit_Akimbo", (4, 4))], [("Unit_Demon", (0, 4))]))
        self.assertEqual(EngagementField(open_state, unit_named(open_state, "Unit_Demon")).costs[(0, 4)], 3)

    def test_next_turn_needs_cost_within_move_range(self):
        # Demon 이동력 3. 목표 Akimbo(HP 30, 방어 무시 공통 피해 8 → 266‰)
        state = to_enemy_turn(battle([("Unit_Akimbo", (5, 4))], [("Unit_Demon", (0, 4))]))
        field = EngagementField(state, unit_named(state, "Unit_Demon"))
        self.assertEqual(field.costs[(0, 4)], 4)
        self.assertEqual(field.next_turn((0, 4)), 0)          # 4 > 3
        self.assertEqual(field.next_turn((1, 4)), 266)        # 3 ≤ 3


class CandidateAndAssessmentTests(unittest.TestCase):
    def test_kill_bonus_only_in_precise_assessment(self):
        # Demon(공 8) → Sniper(HP 3): 정밀 = 3/10 → 300‰ + 처치 2000, 어림 = 300‰만
        state = to_enemy_turn(battle([("Unit_Akimbo", (0, 0)), ("Unit_Sniper", (4, 3))], [("Unit_Demon", (4, 4))]))
        unit_named(state, "Unit_Sniper").hp = 3
        demon = unit_named(state, "Unit_Demon")
        after = apply(state, Attack(demon.uid, (4, 3)))
        self.assertEqual(precise_benefit(state, after), 2300)
        self.assertEqual(rough_benefit(state, demon, (4, 3)), 300)

    def test_attack_candidates_follow_target_order_and_limit(self):
        state = to_enemy_turn(battle([("Unit_Akimbo", (3, 3)), ("Unit_Sniper", (4, 3)), ("Unit_ShotGun", (5, 3))],
                                     [("Unit_Demon", (4, 4))]))
        aims = attack_candidates(state, unit_named(state, "Unit_Demon"))
        self.assertEqual(aims, [(3, 3), (4, 3), (5, 3)])     # 대상 번호(배치 순서) 순


def summed_threat(state, cell):
    """플레이어 유닛마다 따로 만든 위협 필드를 더한 값(몰아치기). 게임은 이 합이 아니라 최댓값만 본다."""
    total = 0
    for player in state.living(Side.PLAYER):
        alone = state.clone()
        for other in alone.living(Side.PLAYER):
            if other.uid != player.uid:
                other.hp = 0
        total += threat_field(alone).get(cell, 0)
    return total


class DecisionTests(unittest.TestCase):
    def test_unit_that_can_attack_acts_first(self):
        # 번호가 앞선 Gravekeeper는 칠 게 없고, 뒤의 Demon은 지금 칠 수 있다 → Demon이 먼저 결정한다.
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 3))], [("Unit_Gravekeeper", (0, 8)), ("Unit_Demon", (4, 4))]))
        action = GameAIPolicy().act(state)
        self.assertEqual(state.units[action.uid].name, "Unit_Demon")

    def test_rough_followup_beats_attacking_now_when_previews_allowed(self):
        # 정밀 평가를 허용한 복제(game:g0, 2026-11-29 전 동작): 이동 후보의 어림 후속 공격은 방어를 빼지 않아
        # (Akimbo 8/30 = 266‰) 지금 공격의 정밀 값(방어 5 → 7/30 = 233‰)보다 크다. 상위 2개만 정밀로 다시 매기므로,
        # 나머지 어림 이동이 이긴다 → 옆 칸으로 옮긴 뒤 친다.
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 3))], [("Unit_Demon", (4, 4))]))
        policy = GameAIPolicy(precise_gate=False)
        first = policy.act(state)
        self.assertIsInstance(first, Move)
        state = apply(state, first)
        self.assertIsInstance(policy.act(state), Attack)

    def test_attacks_now_when_previews_are_blocked(self):
        # 같은 판, 지금 게임(20649fe65): 메인 Akimbo의 처치 연쇄가 평가 공백을 선언해 정밀 미리보기가 없다.
        # 지금 공격도 어림(266‰)이라 이동 뒤 공격보다 작지 않고, 같으면 공격이 이동보다 앞선다 → 바로 친다.
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 3))], [("Unit_Demon", (4, 4))]))
        policy = GameAIPolicy()
        self.assertIsInstance(policy.act(state), Attack)
        self.assertTrue(policy.last_decision["previewBlocked"])

    def test_blind_to_focus_fire(self):
        # F04b를 판 위에: Gravekeeper(HP 12)의 자리에서 가장 센 한 방은 10 < 12라 안전하다고 보지만,
        # 고른 칸에 닿는 공격을 합치면 12 이상이다(몰아치기면 죽는다).
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 3)), ("Unit_ShotGun", (5, 3)), ("Unit_Sniper", (4, 0))],
                                     [("Unit_Gravekeeper", (4, 4))]))
        keeper = unit_named(state, "Unit_Gravekeeper")
        keeper.hp = 12
        action = GameAIPolicy().act(state)
        end = action.path[-1] if isinstance(action, Move) else keeper.cell
        self.assertLess(threat_field(state).get(end, 0), 12)
        self.assertGreaterEqual(summed_threat(state, end), 12)

    def test_ends_turn_when_no_option_beats_hold(self):
        state = to_enemy_turn(battle([("Unit_Akimbo", (0, 0))], [("Unit_Stage1Boss", (8, 8))]))
        self.assertIsInstance(GameAIPolicy().act(state), EndTurn)

    def test_move_is_a_decision_of_its_own(self):
        # 이동 뒤 공격은 결정 둘: 먼저 이동, 그다음 결정에서 공격.
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 1))], [("Unit_Demon", (4, 4))]))
        policy = GameAIPolicy()
        first = policy.act(state)
        self.assertIsInstance(first, Move)
        state = apply(state, first)
        self.assertIsInstance(policy.act(state), Attack)
        self.assertEqual(policy.act(apply(state, policy.act(state))).__class__, EndTurn)


def _options(policy, state):
    """한 결정의 유닛별 후보(종류, 조준 또는 종점, 점수, 정밀 여부, 치명)."""
    policy.act(state)
    return [option for uid, entry in policy.last_decision.items() if isinstance(uid, int) for option in entry["options"]]


class PreviewGateTests(unittest.TestCase):
    """P2(2026-11-29): 평가 공백을 선언한 특성이 필드에 있으면 정밀 미리보기를 하지 않는다(CombatActionAssessment)."""

    def test_kill_chain_on_field_blocks_previews(self):
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 2)), ("Unit_Sniper", (4, 3))], [("Unit_Demon", (4, 4))]))
        options = _options(policy := GameAIPolicy(), state)
        self.assertTrue(policy.last_decision["previewBlocked"])
        self.assertTrue(options)
        self.assertFalse(any(precise for _, _, _, precise, _ in options))

    def test_no_gap_trait_allows_previews(self):
        # 메인이 Sniper(특성 없음)면 공백이 없어 지금처럼 정밀 미리보기를 한다.
        state = to_enemy_turn(battle([("Unit_Sniper", (4, 3))], [("Unit_Demon", (4, 4))]))
        options = _options(policy := GameAIPolicy(), state)
        self.assertFalse(policy.last_decision["previewBlocked"])
        self.assertTrue(any(precise for _, _, _, precise, _ in options))

    def test_gate_can_be_switched_off(self):
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 3))], [("Unit_Demon", (4, 4))]))
        options = _options(policy := GameAIPolicy(precise_gate=False), state)
        self.assertFalse(policy.last_decision["previewBlocked"])
        self.assertTrue(any(precise for _, _, _, precise, _ in options))


class SelfDestructPositionTests(unittest.TestCase):
    """P1(2026-11-29): 자폭 보유자의 이동 위치 항(EnemySelfDestructPosition). 자폭 Demon 공 10, 단계 1 → 50% → 폭발 피해 5."""

    def test_blast_value_by_hand(self):
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 3))], [("Unit_Demon_SelfDestruct", (4, 4))]))
        bomber = unit_named(state, "Unit_Demon_SelfDestruct")
        # Akimbo(HP 30)만 둘레에: 5 × 1000 / 30 = 166‰. 보통 25% → 41, 잡힐 칸 75% → 124(상한 60·250 밑).
        self.assertEqual(blast_value(state, bomber, (4, 4), False), 41)
        self.assertEqual(blast_value(state, bomber, (4, 4), True), 124)
        self.assertEqual(blast_value(state, bomber, (8, 8), False), 0)       # 둘레에 아무도 없음

    def test_blast_value_caps_and_counts_allies_three_times(self):
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 3)), ("Unit_Sniper", (5, 5))],
                                     [("Unit_Demon_SelfDestruct", (4, 4))]))
        bomber = unit_named(state, "Unit_Demon_SelfDestruct")
        # Akimbo 166 + Sniper(HP 10) 500 = 666 → 25% 166 → 상한 60, 75% 499 → 상한 250
        self.assertEqual(blast_value(state, bomber, (4, 4), False), 60)
        self.assertEqual(blast_value(state, bomber, (4, 4), True), 250)
        crowded = to_enemy_turn(battle([("Unit_Akimbo", (4, 3))],
                                       [("Unit_Demon_SelfDestruct", (4, 4)), ("Unit_Demon", (3, 4))]))
        bomber = unit_named(crowded, "Unit_Demon_SelfDestruct")
        # 같은 편 Demon(HP 20) 250 × −3 = −750, Akimbo 166 → 합이 음수라 0
        self.assertEqual(blast_value(crowded, bomber, (4, 4), False), 0)

    def test_final_move_term_is_zero_when_previews_blocked(self):
        # 처치 연쇄가 있으면 다른 유닛 배치를 투영하지 못해(worldUnresolved) 최종 이동 점수의 항은 0, 간이 점수에만 든다.
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 2))], [("Unit_Demon_SelfDestruct", (4, 5))]))
        decision = _Decision(state, GameAIPolicy())
        bomber = unit_named(state, "Unit_Demon_SelfDestruct")
        field = EngagementField(state, bomber)
        hold = blast_value(state, bomber, bomber.cell, False)
        moves = decision._moves(bomber, field, [8], hold)
        self.assertTrue(moves)
        self.assertTrue(all(m.detail["selfDestructPosition"] == 0 for m in moves))

    def test_final_move_term_counts_when_not_blocked(self):
        # 메인이 Sniper면 막히지 않아 어림 이동에도 종점 값 − 제자리 값이 든다. (4,4)는 Sniper(4,3) 옆이라 둘레 값이 있다.
        state = to_enemy_turn(battle([("Unit_Sniper", (4, 2))], [("Unit_Demon_SelfDestruct", (4, 5))]))
        decision = _Decision(state, GameAIPolicy())
        bomber = unit_named(state, "Unit_Demon_SelfDestruct")
        field = EngagementField(state, bomber)
        moves = decision._moves(bomber, field, [0], blast_value(state, bomber, bomber.cell, False))   # 예산 0 = 어림만
        near = [m for m in moves if max(abs(m.endpoint[0] - 4), abs(m.endpoint[1] - 2)) == 1]
        self.assertTrue(near)
        sniper = unit_named(state, "Unit_Sniper")
        for move in near:
            lethal = threat_field(state).get(move.endpoint, 0) >= bomber.hp
            expected = blast_value(state, bomber, move.endpoint, lethal) - blast_value(state, bomber, bomber.cell, False)
            self.assertEqual(move.detail["selfDestructPosition"], expected)
            self.assertGreater(expected, 0, (move.endpoint, sniper.cell))

    def test_policy_names(self):
        self.assertEqual(make_enemy_policy("game").name, "enemy-game-asset")
        self.assertEqual(make_enemy_policy("game:g0").name, "enemy-game-asset:g0")
        self.assertEqual(make_enemy_policy("game:g0:s0").name, "enemy-game-asset:g0:s0")
        self.assertFalse(make_enemy_policy("game:s0").self_destruct)
        with self.assertRaises(ValueError):
            make_enemy_policy("game:x1")


if __name__ == "__main__":
    unittest.main()
