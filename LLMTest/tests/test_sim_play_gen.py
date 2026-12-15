"""무작위 작전 각본(sim/play_gen.py)의 시험. 설계 docs/2026-12-15-llm-playbook-generation-design.md §10.5, Phase PB-b."""

from __future__ import annotations

from collections import Counter
import json
from pathlib import Path
import random
import sys
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT))

from sim.play_gen import dump, main, random_book, random_books, sequences  # noqa: E402
from sim.tac_order import WORDS  # noqa: E402
from sim.tac_play import COMPARE, FACTS, TacPlayPolicy, check, load_book  # noqa: E402


class GeneratorTests(unittest.TestCase):
    def test_every_sequence_is_allowed_and_none_is_missing(self):
        self.assertEqual([len(sequences(n)) for n in (1, 2, 3)], [5, 16, 48])
        for length in (1, 2, 3):
            for words in sequences(length):
                plan = [{"order": w, "ready": 2} if w in ("regroup", "withdraw") else {"order": w} for w in words]
                self.assertEqual(check({"aim": "x", "plays": [{"when": [["round", ">=", 1]], "plan": plan}]}), [], words)

    def test_all_books_pass_the_check(self):
        for book in random_books(500, 7):
            self.assertEqual(check(book), [])

    def test_the_same_seed_gives_the_same_books(self):
        self.assertEqual(random_books(5, 3), random_books(5, 3))
        self.assertNotEqual(random_books(5, 3), random_books(5, 4))
        self.assertEqual(random_books(5, 3), random_books(9, 3)[:5])

    def test_the_draw_covers_the_whole_grammar(self):
        books = random_books(3000, 11)
        plays = [play for book in books for play in book["plays"]]
        sizes = Counter(len(book["plays"]) for book in books)
        lengths = Counter(len(play["plan"]) for play in plays)
        counts = Counter(len(play["when"]) for play in plays)
        for found, kinds in ((sizes, 4), (lengths, 3), (counts, 3)):       # 저마다 고르게
            self.assertEqual(len(found), kinds)
            self.assertLess(max(found.values()) / min(found.values()), 1.2)
        self.assertEqual({step["order"] for play in plays for step in play["plan"]}, set(WORDS))
        conditions = [c for play in plays for c in play["when"]]
        self.assertEqual({c[1] for c in conditions}, set(COMPARE))
        for name, (_, low, high) in FACTS.items():
            values = [c[2] for c in conditions if c[0] == name]
            self.assertEqual((min(values), max(values)), (low, high), name)

    def test_the_shape_can_follow_another_group(self):
        rng = random.Random(1)
        books = [random_book(rng, sizes=[2], lengths=[1, 3, 3]) for _ in range(300)]
        self.assertEqual({len(book["plays"]) for book in books}, {2})
        lengths = Counter(len(play["plan"]) for book in books for play in book["plays"])
        self.assertEqual(set(lengths), {1, 3})
        self.assertGreater(lengths[3], lengths[1])

    def test_files_round_trip_and_are_never_overwritten(self):
        book = random_book(random.Random(5), sizes=[3])
        self.assertEqual(json.loads(dump(book).decode("utf-8")), book)
        with tempfile.TemporaryDirectory() as folder:
            out = Path(folder) / "books"
            self.assertEqual(main(["--count", "3", "--seed", "9", "--out", str(out)]), 0)
            names = sorted(path.name for path in out.iterdir())
            self.assertEqual(names, ["r01.json", "r02.json", "r03.json"])
            self.assertNotIn(b"\r", (out / "r01.json").read_bytes())
            self.assertEqual([load_book(out / name) for name in names], random_books(3, 9))
            TacPlayPolicy(load_book(out / "r01.json"))
            with self.assertRaises(SystemExit):
                main(["--count", "3", "--seed", "9", "--out", str(out)])


if __name__ == "__main__":
    unittest.main()
