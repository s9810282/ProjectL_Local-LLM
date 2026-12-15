"""각본 무리가 무엇을 썼나: 계획, 조건, 같은 각본, 예시를 베낀 것, 저장된 적 턴에서 조건이 맞는 몫. 새 판을 두지 않는다.

사용(LLMTest에서): python results/playstyle/20261215_pbc/books_count.py <이름>=<폴더> [<이름>=<폴더> …]
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.path.insert(0, str(Path.cwd()))
sys.stdout.reconfigure(encoding="utf-8")

from sim.tac_play import FACTS, holds_true, order_text, read_facts  # noqa: E402

KOREAN = {"assault": "돌입", "regroup": "집결", "withdraw": "후퇴", "lure": "유인", "guard": "본진 지키기"}
EXAMPLE = {"when": [["round", ">=", 19], ["ownUnits", "==", 2]], "plan": [{"order": "regroup", "ready": 4}, {"order": "guard"}]}
BOARDS = [Path(f"results/playstyle/20261211_cmdplan/order_boards_{part}.jsonl") for part in ("tune", "gate")]


def words(play: dict) -> str:
    return " → ".join(KOREAN[step["order"]] for step in play["plan"])


def top(items: Counter, count: int = 6) -> str:
    return ", ".join(f"{key} {value}" for key, value in items.most_common(count))


def main() -> None:
    rows = [json.loads(line) for path in BOARDS for line in path.read_text(encoding="utf-8").splitlines()]
    turns = [read_facts(row["situation"], row["formation"]) for row in rows]
    for item in sys.argv[1:]:
        name, folder = item.split("=", 1)
        books = {path.stem: json.loads(path.read_text(encoding="utf-8")) for path in sorted(Path(folder).glob("*.json"))}
        plays = [play for book in books.values() for play in book["plays"]]
        seen, same = {}, []
        for stem, book in books.items():
            key = json.dumps(book["plays"], sort_keys=True)
            if key in seen:
                same.append(f"{stem} = {seen[key]}")
            seen.setdefault(key, stem)
        shares = [sum(holds_true(play["when"], facts) for facts in turns) / len(turns) for play in plays]
        fits = [sum(any(holds_true(play["when"], facts) for play in book["plays"]) for facts in turns) / len(turns) for book in books.values()]
        print(f"## {name} — 묶음 {len(books)}개, 각본 {len(plays)}개\n")
        print(f"- 각본 수: {dict(sorted(Counter(len(b['plays']) for b in books.values()).items()))}, 계획 길이: "
              f"{dict(sorted(Counter(len(p['plan']) for p in plays).items()))}, 조건 수: {dict(sorted(Counter(len(p['when']) for p in plays).items()))}")
        print(f"- 많이 쓴 계획: {top(Counter(words(p) for p in plays), 10)}")
        print(f"- 첫 각본의 계획: {top(Counter(words(b['plays'][0]) for b in books.values()), 8)}")
        print(f"- 쓴 명령: {top(Counter(KOREAN[s['order']] for p in plays for s in p['plan']))}")
        print(f"- 쓴 사실: {top(Counter(c[0] for p in plays for c in p['when']), 12)}")
        print(f"- 내용이 똑같은 묶음: {len(same)} ({', '.join(same) or '없음'})")
        print(f"- 예시의 조건이나 계획을 그대로 쓴 각본: 조건 {sum(p['when'] == EXAMPLE['when'] for p in plays)}, 계획 {sum(p['plan'] == EXAMPLE['plan'] for p in plays)}")
        print(f"- 저장된 적 턴 391개에서 한 번도 안 맞는 각본 {sum(s == 0 for s in shares)}/{len(plays)} ({sum(s == 0 for s in shares) / len(plays):.0%}), "
              f"열에 아홉 넘게 늘 맞는 각본 {sum(s > .9 for s in shares)}, 묶음마다 어느 각본이든 맞는 적 턴의 가운데값 {sorted(fits)[len(fits) // 2]:.0%}\n")


if __name__ == "__main__":
    main()
