"""역할 정적형·집단 돌입형 성격 세팅(설계 docs/2026-12-02-enemy-personas-role-and-rush-design.md, 계획 PA-a·PA-b).

손 판은 test_sim_rules.battle()로 만든다(players[0]이 메인). 적 유닛은 전투 시작 판에서 Deferred이므로, 적 편의
뭉침·전열처럼 "이번 턴에 행동할 수 있는 유닛"을 보는 항은 적 턴으로 넘긴 판(to_enemy_turn)에서 잰다.
유닛 값(공격력·HP·카테고리)은 tests/pinned_units.py로 고정된 값이다.
"""

from __future__ import annotations

from dataclasses import replace
from pathlib import Path
import sys
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT))

from test_sim_rules import battle, to_enemy_turn, unit_named  # noqa: E402
from test_sim_playstyle import turn_of  # noqa: E402
from sim.analysis import LONE_RADIUS, cluster_center, is_lone  # noqa: E402
from sim.assets import Category  # noqa: E402
from sim.evaluate import Evaluator, PlannerConfig  # noqa: E402
from sim.analysis import Option  # noqa: E402
from sim.planner import PlannerPolicy, planner_from_name  # noqa: E402
from sim.playstyle import METRICS, ROLE_PARTS, Count, battle_metrics, role_score  # noqa: E402
from sim.playstyle_compare import compare, profile  # noqa: E402
from sim.assets import TerrainKind  # noqa: E402
from sim.look import side_by_side  # noqa: E402
from sim.render import render_state  # noqa: E402
from sim.rules import Attack, Move, reachable  # noqa: E402
from sim.state import ActionUse  # noqa: E402
from sim.targeting import Side  # noqa: E402

BASE = "plan4:g1:l1:i0.25:v1:b1"


class SharedHelperTests(unittest.TestCase):
    """TP-1: 무리 중심·"홀로"는 판 평가와 지표 도구가 같은 함수를 쓴다."""

    def test_cluster_center_is_median_of_each_axis(self):
        self.assertEqual(cluster_center([(0, 0), (4, 2), (2, 8)]), (2, 2))
        self.assertEqual(cluster_center([(0, 0), (4, 4)]), (4, 4))     # 짝수 개면 위쪽 가운데 값(지표 B1과 같음)
        with self.assertRaises(ValueError):
            cluster_center([])

    def test_lone_means_no_other_unit_within_radius(self):
        self.assertEqual(LONE_RADIUS, 2)
        state = battle([("Unit_Akimbo", (4, 4)), ("Unit_Cowboy", (6, 4)), ("Unit_ShotGun", (0, 0))], [("Unit_Demon", (8, 8))])
        players = state.living(Side.PLAYER)
        self.assertFalse(is_lone(unit_named(state, "Unit_Akimbo"), players))    # Cowboy가 2걸음
        self.assertTrue(is_lone(unit_named(state, "Unit_ShotGun"), players))
        unit_named(state, "Unit_Cowboy").cell = (7, 4)                          # 3걸음이면 홀로
        self.assertTrue(is_lone(unit_named(state, "Unit_Akimbo"), players))


class RushKnobTests(unittest.TestCase):
    """PA-a 집단 돌입형: 뭉침 :j(TP-3), 홀로 노출 :u(TP-4)."""

    def test_cohesion_penalty(self):
        # Demon 셋 (0,8)·(4,8)·(8,8) → 중심 (4,8), 중심까지 4·0·4걸음 → 2걸음 넘는 몫 2 + 0 + 2 = 4 × 걸음 벌점 10 × j
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))],
                                     [("Unit_Demon", (0, 8)), ("Unit_Demon", (4, 8)), ("Unit_Demon", (8, 8))]))
        self.assertEqual(Evaluator(state, PlannerConfig(cohesion=1)).cohesion_penalty(state, Side.ENEMY), 40)
        self.assertEqual(Evaluator(state, PlannerConfig(cohesion=0.5)).cohesion_penalty(state, Side.ENEMY), 20)
        self.assertEqual(Evaluator(state).cohesion_penalty(state, Side.ENEMY), 0)

    def test_cohesion_ignores_fresh_reinforcements(self):
        # 방금 들어온 유닛(Deferred)은 무리에서 뺀다(지표 B1과 같음): 남은 둘 (0,8)·(4,8) → 중심 (4,8), 4걸음 → 2 × 10
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))],
                                     [("Unit_Demon", (0, 8)), ("Unit_Demon", (4, 8)), ("Unit_Demon", (8, 8))]))
        next(u for u in state.living(Side.ENEMY) if u.cell == (8, 8)).use = ActionUse.DEFERRED
        self.assertEqual(Evaluator(state, PlannerConfig(cohesion=1)).cohesion_penalty(state, Side.ENEMY), 20)

    def test_lone_exposure_scales_risk_of_lone_units(self):
        # Demon → 홀로 선 Akimbo: 위험 210(test_sim_evaluate와 같은 판) × (1 + u)
        state = battle([("Unit_Akimbo", (4, 1))], [("Unit_Demon", (4, 4))])
        self.assertEqual(Evaluator(state, PlannerConfig(lone_exposure=1)).risk(state, Side.PLAYER), 420)
        # Cowboy가 옆에 있으면 Akimbo는 홀로가 아니다: 그대로 210
        state = battle([("Unit_Akimbo", (4, 1)), ("Unit_Cowboy", (3, 1))], [("Unit_Demon", (4, 4))])
        self.assertEqual(Evaluator(state, PlannerConfig(lone_exposure=1)).risk(state, Side.PLAYER), 210)


class RoleKnobTests(unittest.TestCase):
    """PA-b 역할 정적형: 역할 배수 :x(TP-4·TP-6), 전열 :h(TP-7), 별동대 :z(TP-8)."""

    def fear(self, name: str, x: float) -> float:
        state = battle([("Unit_Akimbo", (0, 0)), (name, (6, 4))], [("Unit_Demon", (6, 6))])
        return Evaluator(state, PlannerConfig(role_weight=x)).risk(state, Side.PLAYER)

    def test_role_fear_multiplier(self):
        # 겁 배수: HEAVY 0.5, CANNON 1.5, RIDER 1. x만큼 섞는다(1 + x × (배수 − 1))
        self.assertEqual((self.fear("Unit_ShotGun", 0), self.fear("Unit_ShotGun", 1)), (49, 24.5))
        self.assertEqual(self.fear("Unit_ShotGun", 0.5), 49 * 0.75)
        self.assertEqual((self.fear("Unit_Ballista", 0), self.fear("Unit_Ballista", 1)), (91, 136.5))
        self.assertEqual(self.fear("Unit_Cowboy", 1), self.fear("Unit_Cowboy", 0))

    def test_role_chance_multiplier_before_pooling(self):
        # Akimbo(MAIN) → Demon 기회 72(test_sim_evaluate와 같은 판). 기회 배수 1.5: 모으기를 끄면 값에, 켜면 피해 9 × 1.5 = 13.5에
        # (Demon HP 20보다 작아 13.5 × 공격력 8 = 108). 둘 다 108
        state = battle([("Unit_Akimbo", (4, 0))], [("Unit_Demon", (4, 5))])
        for pooled in (0, 1):
            off = Evaluator(state, PlannerConfig(pooled_chance=pooled)).opportunity(state, Side.PLAYER)
            on = Evaluator(state, PlannerConfig(pooled_chance=pooled, role_weight=1)).opportunity(state, Side.PLAYER)
            self.assertEqual((off, on), ((72, 0), (108, 0)))

    def test_front_line(self):
        # UndeadHeavy 전력 6 × 35 = 210. Akimbo까지 걷는 거리가 CANNON 이하면 210 × 10% × h
        ahead = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_UndeadHeavy", (4, 4)), ("Unit_UndeadCannon", (4, 7))]))
        self.assertEqual(Evaluator(ahead, PlannerConfig(front_line=1)).front_line_value(ahead, Side.ENEMY), 21)
        level = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_UndeadHeavy", (4, 5)), ("Unit_UndeadCannon", (2, 3))]))
        self.assertEqual(Evaluator(level, PlannerConfig(front_line=2)).front_line_value(level, Side.ENEMY), 42)   # 같은 거리도 앞
        behind = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_UndeadHeavy", (4, 8)), ("Unit_UndeadCannon", (4, 5))]))
        self.assertEqual(Evaluator(behind, PlannerConfig(front_line=1)).front_line_value(behind, Side.ENEMY), 0)
        alone = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_UndeadHeavy", (4, 4))]))
        self.assertEqual(Evaluator(alone, PlannerConfig(front_line=1)).front_line_value(alone, Side.ENEMY), 0)  # CANNON 없음

    def test_detachment_targets_are_lone_non_heavy(self):
        # Akimbo 홀로, Cowboy·ShotGun은 붙어 있음 → Akimbo만. ShotGun이 홀로여도 HEAVY라 빠진다
        state = battle([("Unit_Akimbo", (8, 0)), ("Unit_Cowboy", (0, 0)), ("Unit_ShotGun", (1, 0))],
                       [("Unit_Gravekeeper", (0, 8))])
        evaluator = Evaluator(state, PlannerConfig(detachment=1))
        self.assertEqual([u.name for u in evaluator.detachment_targets(state, Side.ENEMY)], ["Unit_Akimbo"])
        unit_named(state, "Unit_Cowboy").cell = (4, 4)
        self.assertEqual(sorted(u.name for u in evaluator.detachment_targets(state, Side.ENEMY)), ["Unit_Akimbo", "Unit_Cowboy"])

    def test_detachment_distance_for_idle_rider(self):
        # Gravekeeper(RIDER, 이동 4, 사거리 1)가 아무도 못 친다. 끄면 가까운 Cowboy 쪽 (0,1)까지 7걸음 → 넘는 3 × 10 = 30,
        # 켜면 홀로 선 Akimbo 쪽 (8,1)까지 15걸음 → 넘는 11 × 10 = 110
        state = battle([("Unit_Akimbo", (8, 0)), ("Unit_Cowboy", (0, 0)), ("Unit_ShotGun", (1, 0))],
                       [("Unit_Gravekeeper", (0, 8))])
        self.assertEqual(Evaluator(state).opportunity(state, Side.ENEMY), (0, 30))
        self.assertEqual(Evaluator(state, PlannerConfig(detachment=1)).opportunity(state, Side.ENEMY), (0, 110))

    def test_detachment_value(self):
        # Gravekeeper가 홀로 선 Akimbo를 칠 수 있다: 대상만 놓고 고른 가장 좋은 공격의 값 330 × z
        state = battle([("Unit_Akimbo", (4, 2)), ("Unit_ShotGun", (0, 0))], [("Unit_Gravekeeper", (4, 5))])
        self.assertEqual(Evaluator(state, PlannerConfig(detachment=1)).detachment_value(state, Side.ENEMY), 330)
        self.assertEqual(Evaluator(state, PlannerConfig(detachment=0.5)).detachment_value(state, Side.ENEMY), 165)
        # ShotGun이 옆에 오면 Akimbo는 홀로가 아니다(ShotGun은 HEAVY라 대상 아님) → 0
        unit_named(state, "Unit_ShotGun").cell = (4, 1)
        self.assertEqual(Evaluator(state, PlannerConfig(detachment=1)).detachment_value(state, Side.ENEMY), 0)

    def test_detachment_step_targets_keep_fallen_with_anchor(self):
        # 계획 시작 판에서 홀로 선 Cowboy를 잡았다: VF1을 켜면 시작 판 칸에 남는다(잡아도 거리 벌점이 늘지 않게)
        base = battle([("Unit_Akimbo", (0, 0)), ("Unit_ShotGun", (0, 1)), ("Unit_Cowboy", (8, 0))], [("Unit_Gravekeeper", (0, 8))])
        after = base.clone()
        unit_named(after, "Unit_Cowboy").hp = 0
        anchored = Evaluator(base, PlannerConfig(detachment=1, step_anchor=1))
        self.assertEqual([(u.name, u.cell) for u in anchored.detachment_step_targets(after, Side.ENEMY)], [("Unit_Cowboy", (8, 0))])
        self.assertEqual(Evaluator(base, PlannerConfig(detachment=1)).detachment_step_targets(after, Side.ENEMY), [])


class BreakdownTests(unittest.TestCase):
    """끄면 옛 판 값과 내역 그대로, 켜면 내역 칸과 합(TP-2)."""

    def state(self):
        return to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_UndeadHeavy", (4, 5)), ("Unit_UndeadCannon", (2, 3))]))

    def test_off_is_unchanged(self):
        state = self.state()
        parts = Evaluator(state, PlannerConfig()).breakdown(state, Side.ENEMY)
        self.assertEqual(sorted(parts), ["assets", "goalStep", "goalTogether", "opponentAssets", "opportunity",
                                         "risk", "stepPenalty", "total"])

    def test_on_adds_terms_to_total(self):
        # 전열 21 더함, 뭉침 20 뺌(HEAVY (4,5)·CANNON (2,3) → 중심 (4,5), CANNON 4걸음 → 2 × 10)
        state = self.state()
        off = Evaluator(state, PlannerConfig()).breakdown(state, Side.ENEMY)
        on = Evaluator(state, PlannerConfig(front_line=1, cohesion=1)).breakdown(state, Side.ENEMY)
        self.assertEqual((on["frontLine"], on["cohesion"], on["detachment"]), (21, 20, 0))
        self.assertAlmostEqual(on["total"], off["total"] + 21 - 20)

    def test_deep_breakdown_needs_lookahead(self):
        state = self.state()
        with self.assertRaises(ValueError):
            Evaluator(state, PlannerConfig(cohesion=1)).deep_breakdown(state, Side.ENEMY, 1)


class DetachmentMetricTests(unittest.TestCase):
    """TP-9: 지표 A9(RIDER 공격 중, 맞은 플레이어가 공격 직전에 홀로 선 HEAVY 아닌 유닛인 비율), A*의 RIDER 몫."""

    RECORD = {"enemy_spawned": 0, "enemy_units_lost": 0}

    def row(self, players, target_name, with_step=True):
        state = to_enemy_turn(battle(players, [("Unit_Gravekeeper", (4, 3))]))
        rider = unit_named(state, "Unit_Gravekeeper")
        target = unit_named(state, target_name)
        segment = [{"type": "attack", "uid": rider.uid, "hits": [{"kind": "unit", "target": target.uid, "killed": False}]}]
        steps = [(state, Attack(rider.uid, target.cell))] if with_step else []
        return battle_metrics(state, [turn_of(state, state, segment)], [steps], self.RECORD)

    def test_lone_non_heavy_target_counts(self):
        row = self.row([("Unit_Akimbo", (4, 2)), ("Unit_ShotGun", (0, 0))], "Unit_Akimbo")
        self.assertEqual((row["A9_num"], row["A9_den"]), (1, 1))

    def test_target_with_neighbor_or_heavy_does_not(self):
        near = self.row([("Unit_Akimbo", (4, 2)), ("Unit_Cowboy", (5, 2))], "Unit_Akimbo")
        self.assertEqual((near["A9_num"], near["A9_den"]), (0, 1))
        heavy = self.row([("Unit_Akimbo", (0, 0)), ("Unit_ShotGun", (4, 2))], "Unit_ShotGun")
        self.assertEqual((heavy["A9_num"], heavy["A9_den"]), (0, 1))

    def test_hand_made_segment_falls_back_to_turn_start(self):
        row = self.row([("Unit_Akimbo", (4, 2)), ("Unit_ShotGun", (0, 0))], "Unit_Akimbo", with_step=False)
        self.assertEqual((row["A9_num"], row["A9_den"]), (1, 1))

    def test_role_score_uses_a9_for_rider(self):
        self.assertEqual(ROLE_PARTS[Category.RIDER], ("A9",))
        counts = {name: Count() for name in METRICS if name != "Astar"}
        counts["A3"], counts["A9"] = Count(1, 1), Count(1, 4)     # 넉백은 A*에 들지 않는다
        self.assertEqual(role_score(counts), 0.25)


class QuickMoveTests(unittest.TestCase):
    """계획 §7.5 결정(12-02 사용자 "넣고 PA-d 진행"): 이동만 하는 후보 점수에도 성격 항을 유닛 하나 몫으로 건다."""

    def score(self, state, name, cell, config):
        unit = unit_named(state, name)
        paths = reachable(state, unit)
        policy = PlannerPolicy(Side.ENEMY, config)
        option = Option(unit.uid, Move(unit.uid, paths[cell]), None)
        return policy._quick_move_score(state, unit, option, Evaluator(state, config, Side.ENEMY))

    def test_front_line_share(self):
        # UndeadHeavy가 CANNON보다 Akimbo에 가까운 칸으로: 끈 점수에 전력 210 × 10% = 21을 더한다
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))], [("Unit_UndeadHeavy", (4, 8)), ("Unit_UndeadCannon", (1, 6))]))
        self.assertEqual(self.score(state, "Unit_UndeadHeavy", (4, 5), PlannerConfig()), -47)
        self.assertEqual(self.score(state, "Unit_UndeadHeavy", (4, 5), PlannerConfig(front_line=1, lookahead=1)), -26)

    def test_rider_walks_toward_detachment_target(self):
        # 아무도 못 치는 Gravekeeper: 끄면 가까운 무리(Cowboy·ShotGun) 쪽 (2,6)이 낫고(걸음 6 → −30, Akimbo 쪽 (6,6)은 7 → −35),
        # 켜면 거리를 홀로 선 Akimbo까지로 잰다((2,6)은 11 → −55, (6,6)은 7 → −35)
        state = to_enemy_turn(battle([("Unit_Akimbo", (8, 0)), ("Unit_Cowboy", (0, 0)), ("Unit_ShotGun", (1, 0))],
                                     [("Unit_Gravekeeper", (4, 8))]))
        off = [self.score(state, "Unit_Gravekeeper", c, PlannerConfig()) for c in ((2, 6), (6, 6))]
        on = [self.score(state, "Unit_Gravekeeper", c, PlannerConfig(detachment=1, lookahead=1)) for c in ((2, 6), (6, 6))]
        self.assertEqual((off, on), ([-30, -35], [-55, -35]))

    def test_cohesion_share(self):
        # Demon 셋 (0,8)·(4,8)·(8,8)에서 (8,8)의 Demon이 제자리 근처 (8,6)으로 가면 무리 중심 (4,8)까지 6걸음 → 넘는 4 × 10 × j
        state = to_enemy_turn(battle([("Unit_Akimbo", (4, 0))],
                                     [("Unit_Demon", (0, 8)), ("Unit_Demon", (4, 8)), ("Unit_Demon", (8, 8))]))
        demon = next(u for u in state.living(Side.ENEMY) if u.cell == (8, 8))
        moved = replace(demon, cell=(8, 6))
        share = Evaluator(state, PlannerConfig(cohesion=1, lookahead=1), Side.ENEMY).persona_move_share(state, moved, Side.ENEMY)
        self.assertEqual(share, -40)


def style_row(game: str, enemy: str = BASE, outcome: str = "player_win", **parts) -> dict:
    """성격 기록 한 줄(battles.csv 꼴). 지정하지 않은 지표는 분모 0."""
    row = {"game": game, "enemy": enemy, "Astar": "", "outcome": outcome, "turns": 4, "idle_turns": 0, "attacks": 6,
           "streak": 0}
    for name in METRICS:
        if name != "Astar":
            row[f"{name}_num"], row[f"{name}_den"] = 0, 0
    for name, (num, den) in parts.items():
        row[f"{name}_num"], row[f"{name}_den"] = num, den
    return row


NATURAL_OK = dict(D1=(0, 10), D2=(0, 10), D3=(10, 10))


class JudgingTests(unittest.TestCase):
    """PA-c: 묶음째 드러남(TP-10), 집단 돌입형 절대 기준(TP-11), 역할 정적형 판정(TP-12), 성격 프로필."""

    def test_cluster_level_needs_enough_clusters(self):
        # B1(작을수록)이 묶음마다 줄었다: 묶음 넷이면 p = 2/16, 여섯이면 2/64 < 0.05
        def judged(count):
            base = {(f"S{i}", 0, "rush"): style_row(f"b{i}", B1=(4, 1)) for i in range(count)}
            new = {(f"S{i}", 0, "rush"): style_row(f"n{i}", B1=(2, 1)) for i in range(count)}
            return compare(base, new)["metrics"]["B1"]["clusters"]

        self.assertEqual(judged(4), (4, 0, 0, 0.125))
        self.assertEqual(judged(6), (6, 0, 0, 0.03125))

    def test_cluster_pools_games_of_a_cluster(self):
        # 한 묶음(S, rush) 안의 판 둘: 기준 (1 + 1)/(2 + 2) = 0.5, 새 값 (2 + 0)/(2 + 2) = 0.5 → 같음 0
        base = {("S", 0, "rush"): style_row("b0", B3=(1, 2)), ("S", 1, "rush"): style_row("b1", B3=(1, 2))}
        new = {("S", 0, "rush"): style_row("n0", B3=(2, 2)), ("S", 1, "rush"): style_row("n1", B3=(0, 2))}
        self.assertEqual(compare(base, new)["metrics"]["B3"]["clusters"], (0, 0, 1, 1.0))

    def rush(self, higher: int, new_b3: tuple = (7, 10)):
        base = {(f"S{i:02}", 0, "rush"): style_row(f"b{i}", B1=(4, 1), B3=(5, 10), **NATURAL_OK) for i in range(15)}
        new = {(f"S{i:02}", 0, "rush"): style_row(f"n{i}", B1=(2, 1), B3=new_b3 if i < higher else (4, 10), **NATURAL_OK)
               for i in range(15)}
        return compare(base, new)["personas"]["B 집단 돌입형"]

    def test_rush_absolute_line(self):
        # 12판에서 B3 0.7(기준 0.5보다 높음), 3판에서 0.4 → 전체 (84 + 12)/150 = 0.64 ≥ 0.6, 높은 판 12/15 ≥ 12
        verdict = self.rush(12)
        self.assertEqual(verdict["absolute"][1:], (12, 12, 15))
        self.assertAlmostEqual(verdict["absolute"][0], 0.64)
        self.assertTrue(verdict["checks"][0][1])
        self.assertFalse(self.rush(11)["checks"][0][1])                 # 높은 판 11/15
        self.assertFalse(self.rush(15, new_b3=(55, 100))["checks"][0][1])   # 전체 0.55 < 0.6

    def role(self, enemy: str, a9_new: tuple):
        def rows(prefix, a5, a6, a9, name):
            return {(f"S{i}", 0, "rush"): style_row(f"{prefix}{i}", enemy=name, A1=(1, 1), A5=a5, A6=a6, A9=a9, **NATURAL_OK)
                    for i in range(6)}
        base = rows("b", (1, 2), (1, 2), (1, 2), BASE)
        new = rows("n", (2, 2), (0, 2), a9_new, enemy)
        return compare(base, new)["personas"]["A 역할 정적형"]

    def test_role_judgment(self):
        # A*(MAIN A1 1 그대로, RIDER A9, HEAVY A5·A6)가 오르고 A5·A6이 6묶음 모두 성격 쪽 → 별동대를 끈 값은 통과
        plain = self.role(BASE + ":x1:h1", (1, 2))
        self.assertEqual([label for label, _, _ in plain["checks"]], ["A5 묶음째", "A6 묶음째"])
        self.assertTrue(plain["passed"])
        # 별동대를 켠 값은 A9도 성격 쪽이어야 한다
        detached = self.role(BASE + ":x1:h1:z1", (1, 2))
        self.assertEqual([label for label, _, _ in detached["checks"]], ["A5 묶음째", "A6 묶음째", "A9 묶음째"])
        self.assertFalse(detached["passed"])
        self.assertTrue(self.role(BASE + ":x1:h1:z1", (2, 2))["passed"])

    def test_profile_table(self):
        base = {(f"S{i}", 0, "rush"): style_row(f"b{i}", outcome="enemy_win" if i < 3 else "player_win", B1=(4, 1))
                for i in range(6)}
        rush = {(f"S{i}", 0, "rush"): style_row(f"n{i}", enemy=BASE + ":j1", B1=(2, 1)) for i in range(6)}
        header, table = profile([("기준", base), ("B", rush)])
        self.assertEqual(header, ["지표", "방향", "기준", "B"])
        b1 = next(row for row in table if row[0].startswith("B1 "))
        self.assertEqual(b1[2:], ["4.000", "2.000 (-2.000▲)"])
        win = next(row for row in table if row[0].startswith("적 승률"))
        self.assertEqual(win[2:], ["0.500", "0.000"])
        self.assertEqual(sum(row[0].startswith("판정:") for row in table), 3)
        with self.assertRaises(ValueError):
            profile([("기준", base)])


class LookTests(unittest.TestCase):
    """Te.2 눈으로 보기: 판 상태 글자 그림(sim/render.render_state)과 나란히 놓기(sim/look.side_by_side)."""

    def test_render_state_marks(self):
        state = battle([("Unit_Akimbo", (0, 0)), ("Unit_ShotGun", (1, 0))], [("Unit_Gravekeeper", (2, 2))],
                       size=(3, 3), terrain=[(TerrainKind.WALL, (0, 2))])
        self.assertEqual(render_state(state), ["   012", " 2 #.r", " 1 ...", " 0 MH.", "   012"])

    def test_side_by_side_pads_blocks(self):
        self.assertEqual(side_by_side([["ab", "c"], ["xyz"]], gap=1), ["ab xyz", "c"])


class NameTests(unittest.TestCase):
    """TP-13: 이름 :j·:u·:x·:h·:z, 진영 공통, :l1과 함께만."""

    def test_letters(self):
        policy = planner_from_name(Side.ENEMY, BASE + ":j1:u0.5:x1:h2:z1.5")
        config = policy.config
        self.assertEqual((config.cohesion, config.lone_exposure, config.role_weight, config.front_line, config.detachment),
                         (1, 0.5, 1, 2, 1.5))
        self.assertTrue(config.persona_on)
        self.assertFalse(planner_from_name(Side.ENEMY, BASE).config.persona_on)
        self.assertEqual(planner_from_name(Side.PLAYER, "plan8:l1:j1").config.cohesion, 1)

    def test_rejects(self):
        for name in ("plan4:j1", "plan4:l0:x1", BASE + ":x1.5", BASE + ":j-1", BASE + ":z-0.5"):
            with self.subTest(name=name), self.assertRaises(ValueError):
                planner_from_name(Side.ENEMY, name)


if __name__ == "__main__":
    unittest.main()
