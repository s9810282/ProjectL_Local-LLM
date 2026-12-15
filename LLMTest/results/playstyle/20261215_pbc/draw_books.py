"""L에 견줄 무작위 무리를 뽑는다(PB-c의 C4 · C8). 설계 docs/2026-12-15-llm-playbook-generation-design.md §5 · §10.7.

  R   (--kind uniform)  같은 문법에서 고르게. 각본 수와 계획 길이만 검사를 지난 L의 목록에서 뽑는다. G2가 견주는 무리다
  R′  (--kind seen)     R과 같은데 조건의 수를 "저장된 적 턴에 실제로 나온 값"에서 뽑는다. 참고 무리다(G2에 쓰지 않는다)

사용(LLMTest에서): python results/playstyle/20261215_pbc/draw_books.py --like <L 각본 폴더> --kind uniform|seen --seed N --prefix r --out <폴더>
"""
import argparse
from collections import Counter
import json
from pathlib import Path
import random
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.play_gen import dump, random_book  # noqa: E402
from sim.tac_play import FACTS, check, read_facts  # noqa: E402

BOARDS = [Path(f"results/playstyle/20261211_cmdplan/order_boards_{part}.jsonl") for part in ("tune", "gate")]


def seen_values() -> dict[str, list[int]]:
    """사실마다 저장된 적 턴 391개에 나온 값(나온 만큼 자주 뽑힌다)."""
    rows = [json.loads(line) for path in BOARDS for line in path.read_text(encoding="utf-8").splitlines()]
    facts = [read_facts(row["situation"], row["formation"]) for row in rows]
    return {name: [f[name] for f in facts if f[name] is not None] for name in FACTS}


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--like", type=Path, required=True)
    parser.add_argument("--kind", choices=("uniform", "seen"), required=True)
    parser.add_argument("--seed", type=int, required=True)
    parser.add_argument("--count", type=int, default=40)
    parser.add_argument("--prefix", required=True)
    parser.add_argument("--out", type=Path, required=True)
    args = parser.parse_args()
    if args.out.exists():
        raise SystemExit(f"이미 있습니다(덮어쓰지 않습니다): {args.out}")
    like = [json.loads(path.read_text(encoding="utf-8")) for path in sorted(args.like.glob("*.json"))]
    sizes = [len(book["plays"]) for book in like]
    lengths = [len(play["plan"]) for book in like for play in book["plays"]]
    rng = random.Random(args.seed)
    books = [random_book(rng, sizes=sizes, lengths=lengths) for _ in range(args.count)]
    if args.kind == "seen":
        values = seen_values()
        for book in books:
            for play in book["plays"]:
                for condition in play["when"]:
                    condition[2] = rng.choice(values[condition[0]])
    args.out.mkdir(parents=True)
    for number, book in enumerate(books, 1):
        if check(book):
            raise SystemExit(f"문법에 맞지 않는 각본: {check(book)}")
        (args.out / f"{args.prefix}{number:02d}.json").write_bytes(dump(book))
    show = lambda items: " · ".join(f"{k}: {v / sum(items.values()):.0%}" for k, v in sorted(items.items()))
    print(f"본보기 {len(like)}개의 각본 수 {show(Counter(sizes))} / 계획 길이 {show(Counter(lengths))}")
    print(f"뽑은 {len(books)}개의 각본 수 {show(Counter(len(b['plays']) for b in books))} / 계획 길이 "
          f"{show(Counter(len(p['plan']) for b in books for p in b['plays']))} → {args.out}")


if __name__ == "__main__":
    main()
