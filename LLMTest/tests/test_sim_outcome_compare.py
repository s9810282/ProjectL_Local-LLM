"""승패 짝 비교 도구(sim/outcome_compare.py). 계획 docs/2026-12-02-first-move-sensitive-measurement-plan.md MS-a Ta.3."""

from __future__ import annotations

import csv
import json
from math import comb
from pathlib import Path
import random
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from sim import outcome_compare as oc  # noqa: E402

FIELDS = ["stage", "seed", "player", "enemy", "outcome", "planner"]


def write_run(root: Path, name: str, enemy: str, outcomes: dict, planner: dict | None = None) -> None:
    """outcomes: (판, 씨앗, 플레이어) → 결과 글자(E 적 승 / P 플레이어 승 / T 시간 초과)."""
    folder = root / name
    folder.mkdir(parents=True)
    words = {"E": "enemy_win", "P": "player_win", "T": "timeout"}
    with (folder / "battles.csv").open("w", newline="", encoding="utf-8-sig") as handle:
        writer = csv.DictWriter(handle, fieldnames=FIELDS)
        writer.writeheader()
        for (stage, seed, player), code in outcomes.items():
            writer.writerow({"stage": stage, "seed": seed, "player": player, "enemy": enemy, "outcome": words[code],
                             "planner": json.dumps((planner or {}).get((stage, seed, player), {}))})


def table(spec: dict) -> dict:
    """{(판, 플레이어): "씨앗 차례 결과 글자"} → {(판, 씨앗, 플레이어): 글자}."""
    return {(stage, seed, player): code for (stage, player), codes in spec.items() for seed, code in enumerate(codes)}


class FlipTests(unittest.TestCase):
    def test_exact_small_cases(self):
        self.assertEqual(oc.flip_p([1, 1, 1]), 2 / 8)       # 합 ±3·±1 중 |합| ≥ 3은 둘
        self.assertEqual(oc.flip_p([2, 1]), 2 / 4)          # 합 3, 1, −1, −3
        self.assertEqual(oc.flip_p([0, 1, 1]), oc.flip_p([1, 1]))   # 0은 뒤집어도 같다
        self.assertEqual(oc.flip_p([1, 1]), 2 / 4)
        self.assertEqual(oc.flip_p([]), 1.0)
        self.assertEqual(oc.flip_p([0, 0]), 1.0)

    def test_matches_monte_carlo(self):
        rng = random.Random(7)
        values = [rng.randint(-8, 8) for _ in range(45)]
        exact = oc.flip_p(values)
        trials = 100_000
        observed = abs(sum(values))
        hits = sum(abs(sum(v if rng.random() < 0.5 else -v for v in values)) >= observed for _ in range(trials))
        self.assertAlmostEqual(exact, hits / trials, delta=0.01)

    def test_sign_p(self):
        self.assertEqual(oc.sign_p(0, 5), 2 / 32)
        self.assertEqual(oc.sign_p(1, 1), 1.0)
        self.assertEqual(oc.sign_p(0, 0), 1.0)
        self.assertAlmostEqual(oc.sign_p(4, 20), 2 * sum(comb(24, i) for i in range(5)) / 2 ** 24)


class CompareTests(unittest.TestCase):
    def setUp(self):
        self._dir = tempfile.TemporaryDirectory()
        self.root = Path(self._dir.name)

    def tearDown(self):
        self._dir.cleanup()

    def test_counts_clusters_and_verdict(self):
        base = table({("S1", "player-a"): "PPP", ("S1", "player-b"): "PPP",
                      ("S2", "player-a"): "PPP", ("S2", "player-b"): "EEE"})
        new = table({("S1", "player-a"): "EEE", ("S1", "player-b"): "PTP",
                     ("S2", "player-a"): "PPP", ("S2", "player-b"): "PEE"})
        write_run(self.root, "base_g1", "enemy-x", base)
        write_run(self.root, "new_g1", "enemy-y", new)
        b, b_enemy = oc.load(["base_g*"], self.root)
        n, n_enemy = oc.load(["new_g*"], self.root)
        self.assertEqual((b_enemy, n_enemy), ("enemy-x", "enemy-y"))
        res = oc.compare(b, n)
        self.assertEqual((res["pairs"], res["better"], res["worse"]), (12, 4, 1))
        self.assertEqual(res["nets"], {("S1", "player-a"): 3, ("S1", "player-b"): 1,
                                       ("S2", "player-a"): 0, ("S2", "player-b"): -1})
        self.assertEqual((res["cluster_better"], res["cluster_worse"]), (2, 1))
        self.assertEqual(res["cluster_p"], oc.flip_p([3, 1, -1]))
        self.assertEqual(res["stage_p"], oc.flip_p([4, -1]))
        self.assertEqual(res["loo_p"], max(oc.flip_p([-1]), oc.flip_p([3, 1])))
        self.assertEqual(res["verdict"], "판정 못함")
        # 기준 셋 다 씨앗과 무관(S1 a·b, S2 a, S2 b), 새는 S1 a·S2 a, 둘 다는 S1 a·S2 a
        self.assertEqual(res["invariant"], (4, 2, 2))
        self.assertEqual(res["invariant_diffs"], (3, 5))
        self.assertEqual(res["enemy_win"][1]["player-a"], [3, 6])

    def test_player_filter(self):
        write_run(self.root, "base_g1", "enemy-x", table({("S1", "player-a"): "PP", ("S1", "player-b"): "PP"}))
        write_run(self.root, "new_g1", "enemy-y", table({("S1", "player-a"): "EE", ("S1", "player-b"): "PP"}))
        b, _ = oc.load(["base_g1"], self.root)
        n, _ = oc.load(["new_g1"], self.root)
        self.assertEqual(oc.compare(b, n, "a")["better"], 2)
        self.assertEqual(oc.compare(b, n, "player-b")["better"], 0)

    def test_verdict_text(self):
        self.assertEqual(oc.verdict(0.01, 0.02), "뚜렷")
        self.assertEqual(oc.verdict(0.01, 0.2), "뚜렷(판 하나에 기댐)")
        self.assertEqual(oc.verdict(0.01, None), "뚜렷")
        self.assertEqual(oc.verdict(0.05, 0.01), "판정 못함")

    def test_rejects_two_enemies_and_duplicates(self):
        write_run(self.root, "mix_g1", "enemy-x", table({("S1", "player-a"): "P"}))
        write_run(self.root, "mix_g2", "enemy-y", table({("S2", "player-a"): "P"}))
        with self.assertRaises(ValueError):
            oc.load(["mix_g*"], self.root)
        write_run(self.root, "dup_g1", "enemy-x", table({("S1", "player-a"): "P"}))
        write_run(self.root, "dup_g2", "enemy-x", table({("S1", "player-a"): "E"}))
        with self.assertRaises(ValueError):
            oc.load(["dup_g*"], self.root)
        with self.assertRaises(ValueError):
            oc.load(["nothing_*"], self.root)

    def test_tie_stats(self):
        outcomes = table({("S1", "player-a"): "PP"})
        planner = {("S1", 0, "player-a"): {"player": {"plans": 5, "ties": 2, "tie_changes": 1}},
                   ("S1", 1, "player-a"): {"player": {"plans": 4, "ties": 1, "tie_changes": 0}}}
        write_run(self.root, "base_g1", "enemy-x", outcomes)
        write_run(self.root, "new_g1", "enemy-y", outcomes, planner)
        b, _ = oc.load(["base_g1"], self.root)
        n, _ = oc.load(["new_g1"], self.root)
        base_ties, new_ties = oc.compare(b, n)["ties"]
        self.assertEqual(base_ties, {})
        self.assertEqual(new_ties, {"player-a": [9, 3, 1]})

    def test_read_list(self):
        path = self.root / "list.tsv"
        path.write_text("이름\t기준\t새\t플레이어\n# 설명\nA\tx_g*, y_g*\tz_g*\t\nB\tx_g*\tz_g*\tplan8\n", encoding="utf-8")
        self.assertEqual(oc.read_list(path), [("A", ["x_g*", "y_g*"], ["z_g*"], None),
                                              ("B", ["x_g*"], ["z_g*"], "plan8")])


if __name__ == "__main__":
    unittest.main()
