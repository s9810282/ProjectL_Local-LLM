"""플레이어 계획 AI 동점 깨기 `:c1`과 판 시작 알림. 설계 docs/2026-12-01-first-move-sensitive-measurement-design.md MS2,
계획 docs/2026-12-02-first-move-sensitive-measurement-plan.md MS-c Tc.4."""

from __future__ import annotations

from pathlib import Path
import sys
from types import SimpleNamespace
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "tests"))
sys.path.insert(0, str(ROOT))

from test_sim_rules import ASSETS, battle  # noqa: E402
from sim.enemy import make_enemy_policy  # noqa: E402
from sim.planner import TIE_EPSILON, planner_from_name, tie_seed  # noqa: E402
from sim.policy import Policy  # noqa: E402
from sim.rules import EndTurn  # noqa: E402
from sim.run import run_battle  # noqa: E402
from sim.targeting import Side  # noqa: E402


def ranked(*totals):
    """깊은 평가 순위 목록 대역: (판 대신 이름, 내역). 이미 큰 차례로 준다."""
    return [(f"n{i}", {"total": total}) for i, total in enumerate(totals)]


class NameTests(unittest.TestCase):
    def test_reads_c(self):
        self.assertEqual(planner_from_name(Side.PLAYER, "plan8:c1").config.seeded_ties, 1)
        self.assertEqual(planner_from_name(Side.PLAYER, "plan8:r0:c1").config.seeded_ties, 1)
        self.assertEqual(planner_from_name(Side.PLAYER, "plan8").config.seeded_ties, 0)
        self.assertEqual(planner_from_name(Side.PLAYER, "plan8:c1").name, "player-plan8:c1")

    def test_rejects_bad_values_and_enemy(self):
        with self.assertRaises(ValueError):
            planner_from_name(Side.PLAYER, "plan8:c2")
        with self.assertRaises(ValueError):
            planner_from_name(Side.ENEMY, "plan4:c1")
        planner_from_name(Side.ENEMY, "plan4:c0")      # 끈 것은 받는다


class PickTests(unittest.TestCase):
    def policy(self, name, seed=0):
        policy = planner_from_name(Side.PLAYER, name)
        policy.begin_battle(seed)
        policy.stats.plans = 1
        return policy

    def test_off_keeps_the_first_and_counts_the_tie(self):
        policy = self.policy("plan8")
        items = ranked(5.0, 5.0, 5.0, 3.0)
        self.assertIs(policy._pick_deep(items, SimpleNamespace(round=1)), items[0])
        self.assertEqual((policy.stats.ties, policy.stats.tie_changes), (1, 0))

    def test_no_tie_is_not_counted(self):
        policy = self.policy("plan8:c1")
        items = ranked(5.0, 4.0, 3.0)
        self.assertIs(policy._pick_deep(items, SimpleNamespace(round=1)), items[0])
        self.assertEqual(policy.stats.ties, 0)

    def test_tiny_difference_is_a_tie(self):
        policy = self.policy("plan8")
        policy._pick_deep(ranked(5.0, 5.0 - TIE_EPSILON / 2, 4.5), SimpleNamespace(round=1))
        self.assertEqual(policy.stats.ties, 1)

    def test_on_picks_among_the_tied_by_seed(self):
        picks = []
        for seed in range(40):
            policy = self.policy("plan8:c1", seed)
            items = ranked(5.0, 5.0, 5.0, 3.0)
            first = policy._pick_deep(items, SimpleNamespace(round=1))
            again = self.policy("plan8:c1", seed)._pick_deep(items, SimpleNamespace(round=1))
            self.assertIs(first, again)                 # 같은 씨앗이면 같은 것
            self.assertIn(first, items[:3])             # 낮은 값 후보는 고르지 않는다
            self.assertEqual(policy.stats.tie_changes, int(first is not items[0]))
            picks.append(items.index(first))
        self.assertEqual(set(picks), {0, 1, 2})         # 씨앗에 따라 갈린다

    def test_seed_mixes_round_side_and_plan(self):
        state = SimpleNamespace(round=1)
        seeds = {tie_seed(0, state, Side.PLAYER, 1), tie_seed(1, state, Side.PLAYER, 1),
                 tie_seed(0, SimpleNamespace(round=2), Side.PLAYER, 1), tie_seed(0, state, Side.ENEMY, 1),
                 tie_seed(0, state, Side.PLAYER, 2)}
        self.assertEqual(len(seeds), 5)

    def test_on_without_battle_seed_stops(self):
        state = battle([("Unit_Sniper", (0, 0)), ("Unit_Akimbo", (1, 3))], [("Unit_Demon", (5, 6))], size=(7, 7))
        with self.assertRaises(ValueError):
            planner_from_name(Side.PLAYER, "plan2:c1").act(state)


class BattleStartTests(unittest.TestCase):
    def test_run_battle_tells_both_policies_the_seed(self):
        seen = []

        class Spy(Policy):
            name = "spy"

            def begin_battle(self, seed):
                seen.append(seed)

            def act(self, state):
                return EndTurn()

        run_battle(ASSETS.stage("Combat_LD_P20"), ASSETS, Spy(), Spy(), seed=5, max_rounds=1)
        self.assertEqual(seen, [5, 5])

    def test_same_seed_same_battle(self):
        stage = ASSETS.stage("Combat_LD_P20")
        runs = [run_battle(stage, ASSETS, planner_from_name(Side.PLAYER, "plan2:n2:c1"), make_enemy_policy("greedy"),
                           seed=3, max_rounds=2, keep_actions=True) for _ in range(2)]
        (first, first_log), (second, second_log) = runs
        self.assertEqual(first_log, second_log)
        self.assertEqual((first.outcome, first.rounds), (second.outcome, second.rounds))
        self.assertIn("ties", first.planner["player"])


if __name__ == "__main__":
    unittest.main()
