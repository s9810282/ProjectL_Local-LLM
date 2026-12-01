"""턴 계획 AI T-a: 판 평가 항목마다 손 계산."""

from __future__ import annotations

from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT))

from test_sim_rules import ASSETS, battle, unit_named  # noqa: E402
from sim.evaluate import WIN, Evaluator, PlannerConfig  # noqa: E402
from sim.player import deployment  # noqa: E402
from sim.rules import start_battle  # noqa: E402
from sim.state import Outcome, new_battle  # noqa: E402
from sim.targeting import Side  # noqa: E402


class AssetTests(unittest.TestCase):
    # 아래 둘은 실제 P20 시작 판(지금 에셋, 유닛 값 고정 안 함)으로 잰다. 2026-11-27 Project_L CronicleDevelop
    # 20649fe65 에셋으로 다시 손 계산했다(그 전: 플레이어 1590, 적 유닛 878, 증원 8마리 745).
    def test_p20_start_assets(self):
        # 플레이어: Akimbo 10×30×3 = 900, Cowboy 13×17 = 221, ShotGun 7×25 = 175, Ballista 15×15 = 225 → 1521
        # 적 유닛: Gravekeeper 12×17 = 204, Demon 7×20 = 140(게임에서는 자폭 악마 에셋이 표의 일반 악마로 풀린다), Cannon 13×15 = 195 → 539
        # 본진 값 = 539(시작 적 전력), 증원 UndeadHeavy 1마리 전력 7×25 = 175 × 0.5 = 87.5 → 적 자산 1165.5
        stage = ASSETS.stage("Combat_LD_P20")
        loadout = ASSETS.player_loadout()
        state = start_battle(new_battle(stage, loadout, deployment(stage, loadout)))
        evaluator = Evaluator(state)
        self.assertEqual(evaluator.assets(state, Side.PLAYER), 1521)
        self.assertEqual(evaluator.hq_value, 539)
        self.assertEqual(evaluator.assets(state, Side.ENEMY), 539 + 539 + 87.5)

    def test_headquarters_and_pool_drop_with_damage(self):
        stage = ASSETS.stage("Combat_LD_P20")
        loadout = ASSETS.player_loadout()
        state = start_battle(new_battle(stage, loadout, deployment(stage, loadout)))
        evaluator = Evaluator(state)
        hq = next(iter(state.structures.values()))
        hq.hp = 15                                 # 본진 체력 30의 절반 → 본진 값 539 × 15/30 = 269.5
        self.assertEqual(evaluator.assets(state, Side.ENEMY), 539 + 269.5 + 87.5)
        hq.hp = 0                                  # 본진이 무너지면 증원 몫도 사라진다
        self.assertEqual(evaluator.assets(state, Side.ENEMY), 539)


class RiskOpportunityTests(unittest.TestCase):
    def test_risk_of_one_attacker_on_main(self):
        # Demon(공 8) → Akimbo(방 5): 8×95/100 = 7. 메인 손실 = 7 × 공격력 10 × 3 = 210
        state = battle([("Unit_Akimbo", (4, 1))], [("Unit_Demon", (4, 4))])
        self.assertEqual(Evaluator(state).risk(state, Side.PLAYER), 210)

    def test_focus_fire_sums_and_caps_at_full_power(self):
        # Demon 둘이 Sniper(HP 10, 방 5)를 칠 수 있다: 7 + 7 = 14 ≥ 10 → Sniper 전력 전부 5 × 10 = 50.
        # (메인 Akimbo는 멀리 두고, Demon은 메인 900보다 Sniper를 고른다 — 메인에 닿지 않는다)
        state = battle([("Unit_Akimbo", (0, 0)), ("Unit_Sniper", (6, 4))],
                       [("Unit_Demon", (6, 7)), ("Unit_Demon", (8, 6))])
        self.assertEqual(Evaluator(state).risk(state, Side.PLAYER), 50)

    def test_opportunity_is_best_strike_next_turn(self):
        # Akimbo(공 10, 이동 3, 사거리 2) → Demon(방 3): 10×97/100 = 9 → Demon이 잃는 전력 9 × 8 = 72
        state = battle([("Unit_Akimbo", (4, 0))], [("Unit_Demon", (4, 5))])
        gain, penalty = Evaluator(state).opportunity(state, Side.PLAYER)
        self.assertEqual((gain, penalty), (72, 0))

    def test_player_counts_headquarters_as_a_target(self):
        # Cowboy(공 10)가 본진에 닿는다: 본진 값 × 10/30. 본진 값 = 시작 적 전력(Demon 160) → 160 × 10/30
        state = battle([("Unit_Akimbo", (0, 0)), ("Unit_Cowboy", (4, 2))], [("Unit_Demon", (0, 8))], hq=(4, 4))
        evaluator = Evaluator(state)
        target, damage, value = evaluator._best_strike(state, unit_named(state, "Unit_Cowboy"),
                                                       evaluator._targets(state, Side.PLAYER), own=True)
        self.assertEqual((target.name, damage), ("Structure_Headquarters", 10))
        self.assertAlmostEqual(value, 160 * 10 / 30)

    def test_step_penalty_when_nothing_in_reach(self):
        # Akimbo (0,0) → Demon (8,8) 옆 칸까지 15걸음, 이동 3 + (사거리 2 − 1) = 4 → 넘는 걸음 11 × 10 = 110
        state = battle([("Unit_Akimbo", (0, 0))], [("Unit_Demon", (8, 8))])
        self.assertEqual(Evaluator(state).opportunity(state, Side.PLAYER), (0.0, 110.0))

    def test_disarmed_opponent_is_no_threat(self):
        state = battle([("Unit_Akimbo", (4, 1))], [("Unit_Demon", (4, 4))])
        unit_named(state, "Unit_Demon").statuses["disarm"] = 1
        self.assertEqual(Evaluator(state).risk(state, Side.PLAYER), 0)


class MarkTests(unittest.TestCase):
    """평가식 맞추기 설계 AL3: 표식(약점 노출)은 걸린 쪽의 턴 끝에 사라진다. 그래서 다음 턴 예상 피해(위험·기회)에는
    넣지 않고, 이번 턴 공격의 점수(strike_value)에는 넣는다."""

    def setUp(self):
        # Akimbo(공 10, 사거리 2) → Demon: 표식이 없으면 9, 있으면(+30%) 11
        self.state = battle([("Unit_Akimbo", (4, 1))], [("Unit_Demon", (4, 3))])
        self.akimbo = unit_named(self.state, "Unit_Akimbo")
        self.demon = unit_named(self.state, "Unit_Demon")

    def mark(self):
        self.demon.statuses.update(mark=1, mark_pct=30)

    def test_next_turn_estimate_ignores_mark(self):
        plain = Evaluator.estimate(self.state, self.akimbo, self.demon, 100)
        opportunity = Evaluator(self.state).opportunity(self.state, Side.PLAYER)
        self.mark()
        self.assertEqual(Evaluator.estimate(self.state, self.akimbo, self.demon, 100), plain)
        self.assertGreater(Evaluator.estimate(self.state, self.akimbo, self.demon, 100, mark=True), plain)
        self.assertEqual(Evaluator(self.state).opportunity(self.state, Side.PLAYER), opportunity)

    def test_this_turn_strike_counts_mark(self):
        def strike():
            evaluator = Evaluator(self.state)
            return evaluator.strike_value(self.state, self.akimbo, self.akimbo.cell,
                                          evaluator._targets(self.state, Side.PLAYER))
        plain = strike()
        self.mark()
        self.assertGreater(strike(), plain)


class TotalTests(unittest.TestCase):
    def test_total_combines_terms(self):
        state = battle([("Unit_Akimbo", (4, 1))], [("Unit_Demon", (4, 4))])
        config = PlannerConfig(fear=0.5, opportunity=0.5)
        parts = Evaluator(state, config).breakdown(state, Side.PLAYER)
        expected = parts["assets"] - parts["opponentAssets"] - 0.5 * parts["risk"] + 0.5 * parts["opportunity"] \
            - parts["stepPenalty"]
        self.assertAlmostEqual(parts["total"], expected)

    def test_outcome_is_infinite(self):
        state = battle([("Unit_Akimbo", (4, 1))], [("Unit_Demon", (4, 4))])
        state.outcome = Outcome.ENEMY_WIN
        evaluator = Evaluator(state)
        self.assertEqual((evaluator.value(state, Side.ENEMY), evaluator.value(state, Side.PLAYER)), (WIN, -WIN))


if __name__ == "__main__":
    unittest.main()
