"""무작위 작전 각본(PB-b): LLM이 쓴 각본과 견줄 무리를, 같은 문법(sim/tac_play.py)에서 고르게 뽑는다.

설계 docs/2026-12-15-llm-playbook-generation-design.md §5 · §10.5. 전술을 아는 척하지 않는다: 사실 · 비교 · 수 · 명령의 차례를 저마다 고르게 뽑는다.
각본 수와 계획 길이는 기본이 고르게이고, PB-c에서 LLM의 분포에 맞출 때는 그 분포(목록)를 준다.

사용(LLMTest에서): python -m sim.play_gen --count 40 --seed 20261215 --prefix r --out <폴더>
"""

from __future__ import annotations

import argparse
from itertools import product
import json
from pathlib import Path
import random
import sys

if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    __package__ = "sim"

from .tac_order import ASSAULT, COUNTED, COUNTS, LENGTH, WORDS  # noqa: E402
from .tac_play import COMPARE, FACTS, MAX_CONDITIONS, MAX_PLAYS, check  # noqa: E402

AIM = "무작위로 뽑은 각본"


def sequences(length: int) -> list[tuple[str, ...]]:
    """그 길이로 적을 수 있는 명령의 차례 전부: 돌입은 마지막에만, 같은 명령은 잇지 않는다."""
    return [words for words in product(WORDS, repeat=length)
            if ASSAULT not in words[:-1] and all(a != b for a, b in zip(words, words[1:]))]


def random_play(rng: random.Random, length: int) -> dict:
    when = []
    for _ in range(rng.randint(1, MAX_CONDITIONS)):
        name = rng.choice(list(FACTS))
        _, low, high = FACTS[name]
        when.append([name, rng.choice(list(COMPARE)), rng.randint(low, high)])
    plan = [{"order": word, "ready": rng.choice(COUNTS)} if word in COUNTED else {"order": word}
            for word in rng.choice(sequences(length))]
    return {"when": when, "plan": plan}


def random_book(rng: random.Random, sizes=range(1, MAX_PLAYS + 1), lengths=range(1, LENGTH + 1)) -> dict:
    """각본 묶음 하나. sizes = 각본 수의 분포, lengths = 계획 길이의 분포(목록에서 하나를 고르게 뽑는다. 같은 수가 여러 번 있어도 된다)."""
    sizes, lengths = list(sizes), list(lengths)
    return {"aim": AIM, "plays": [random_play(rng, rng.choice(lengths)) for _ in range(rng.choice(sizes))]}


def random_books(count: int, seed: int, **shape) -> list[dict]:
    rng = random.Random(seed)
    return [random_book(rng, **shape) for _ in range(count)]


def dump(book: dict) -> bytes:
    """사람이 읽을 수 있게 각본마다 두 줄로 쓴다."""
    plays = ",\n  ".join('{"when": ' + json.dumps(p["when"], ensure_ascii=False) + ',\n   "plan": '
                         + json.dumps(p["plan"], ensure_ascii=False) + "}" for p in book["plays"])
    return ('{"aim": ' + json.dumps(book["aim"], ensure_ascii=False) + ',\n "plays": [\n  ' + plays + "\n ]}\n").encode("utf-8")


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="무작위 작전 각본을 만든다")
    parser.add_argument("--count", type=int, required=True)
    parser.add_argument("--seed", type=int, required=True)
    parser.add_argument("--prefix", default="r")
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args(argv)
    args.out.mkdir(parents=True, exist_ok=True)
    if any(args.out.glob(f"{args.prefix}[0-9]*.json")):
        raise SystemExit(f"이미 있습니다(덮어쓰지 않습니다): {args.out}")
    for number, book in enumerate(random_books(args.count, args.seed), 1):
        refused = check(book)
        if refused:
            raise SystemExit(f"문법에 맞지 않는 각본이 나왔습니다: {refused}")
        (args.out / f"{args.prefix}{number:02d}.json").write_bytes(dump(book))
    print(f"{args.count}개 → {args.out}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
