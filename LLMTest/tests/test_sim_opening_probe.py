"""첫 수 탐침 도구(sim/opening_probe.py)와 자연스러움 상대별 값(sim/playstyle_compare.py).
계획 docs/2026-12-02-first-move-sensitive-measurement-plan.md MS-d Td.2·Td.5."""

from __future__ import annotations

from pathlib import Path
import sys
from types import SimpleNamespace
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from sim.opening_probe import OpeningProbePlanner, classify, summarize  # noqa: E402
from sim.planner import planner_from_name  # noqa: E402
from sim.playstyle_compare import natural_table, player_breakdown, spread_note  # noqa: E402
from sim.targeting import Side  # noqa: E402


def ranked(*totals):
    return [(f"n{i}", {"total": total}) for i, total in enumerate(totals)]


class ProbePlannerTests(unittest.TestCase):
    def probe(self, rank, name="plan8"):
        probe = OpeningProbePlanner(planner_from_name(Side.PLAYER, name), rank)
        probe.begin_battle(0)
        return probe

    def test_changes_only_the_first_plan(self):
        probe = self.probe(2)
        items = ranked(5.0, 5.0, 4.0, 3.0)
        probe.stats.plans = 1
        self.assertIs(probe._pick_deep(items, SimpleNamespace(round=1)), items[2])
        self.assertEqual(probe.opening, {"candidates": 4, "totals": [5.0, 5.0, 4.0, 3.0], "rank_used": 2})
        probe.stats.plans = 2
        self.assertIs(probe._pick_deep(items, SimpleNamespace(round=2)), items[0])   # 그 뒤는 지금 규칙

    def test_missing_rank_uses_the_last(self):
        probe = self.probe(5)
        probe.stats.plans = 1
        items = ranked(5.0, 4.0)
        self.assertIs(probe._pick_deep(items, SimpleNamespace(round=1)), items[1])
        self.assertTrue(probe.opening["missing"])

    def test_rejects_players_it_cannot_probe(self):
        with self.assertRaises(ValueError):
            self.probe(0, "plan8:r0")
        with self.assertRaises(ValueError):
            self.probe(0, "plan8:c1")
        with self.assertRaises(ValueError):
            self.probe(-1)


class ClassifyTests(unittest.TestCase):
    def test_kinds(self):
        P, E = "player_win", "enemy_win"
        self.assertEqual(classify([P, P, P, P], [5, 5, 4, 3], [0, 1, 2, 3]), "")
        self.assertEqual(classify([P, P, E, P], [5, 5, 5, 3], [0, 1, 2, 3]), "동점 안")   # P23 모양
        self.assertEqual(classify([P, P, E, P], [5, 4, 4, 3], [0, 1, 2, 3]), "낮은 값")   # P24 모양
        self.assertEqual(classify([P, E, P, E], [5, 5, 5, 5], [0, 1, 2, 3]), "동점 안")   # P33 모양
        self.assertEqual(classify([P, E], [5, 4], [0, 1]), "낮은 값")

    def test_summarize_orders_ranks(self):
        rows = [{"stage": "S", "enemy": "base", "rank": 1, "outcome": "enemy_win", "rank_used": 1},
                {"stage": "S", "enemy": "base", "rank": 0, "outcome": "player_win", "rank_used": 0,
                 "candidates": 2, "totals": [5.0, 5.0]}]
        item = summarize(rows)[("S", "base")]
        self.assertEqual(item["outcomes"], ["player_win", "enemy_win"])
        self.assertEqual(item["kind"], "동점 안")


def style_row(stage, seed, player, num, den):
    row = {"stage": stage, "seed": str(seed), "player": player, "game": f"{stage}-{seed}-{player}"}
    for name in ("Astar",):
        row[name] = ""
    for name in ("D1", "D2", "D3"):
        row[f"{name}_num"], row[f"{name}_den"] = "0", "1"
    row["D1_num"], row["D1_den"] = str(num), str(den)
    return row


class NaturalPlayersTests(unittest.TestCase):
    def rows(self, spec):
        rows = {}
        for seed, (stage, player, num, den) in enumerate(spec):
            rows[(stage, seed, player)] = style_row(stage, seed, player, num, den)
        return rows

    def test_breakdown_and_note(self):
        rows = self.rows([("Combat_LD_P28", "player-rush", 9, 49), ("Combat_LD_P28", "player-plan8", 0, 25),
                          ("Combat_LD_P28", "player-plan8:r0", 2, 35)])
        keys = sorted(rows)
        entries = player_breakdown(rows, keys, "D1", 0.15)["P28"]
        self.assertEqual([(e[0], e[1], e[2], e[4]) for e in entries],
                         [("plan8", 0, 25, True), ("plan8:r0", 2, 35, True), ("rush", 9, 49, False)])
        self.assertEqual(spread_note(entries), "상대 하나에서만: rush")

    def test_zero_denominator_is_not_counted(self):
        rows = self.rows([("Combat_LD_P20", "player-rush", 0, 0), ("Combat_LD_P20", "player-plan8", 3, 10)])
        entries = player_breakdown(rows, sorted(rows), "D1", 0.15)["P20"]
        self.assertEqual([e[4] for e in entries], [False, None])
        self.assertEqual(spread_note(entries), "상대 하나에서만: plan8")

    def test_table_marks_only_failing_stages(self):
        rows = self.rows([("Combat_LD_P28", "player-rush", 9, 49), ("Combat_LD_P28", "player-plan8", 1, 8),
                          ("Combat_LD_P20", "player-rush", 1, 20)])     # P28 모은 값 10/57 = 0.175
        header, table = natural_table(rows)
        self.assertEqual(header[0], "스테이지")
        cells = {row[0]: row[header.index("D1 (≤ 0.15)")] for row in table}
        self.assertIn("못 넘음, 상대 하나에서만: rush", cells["P28"])
        self.assertNotIn("못 넘음", cells["P20"])


if __name__ == "__main__":
    unittest.main()
