"""곁 확인 — 미리 적은 판정이 아니다. 9B와 4B의 가름 실험 출력을 나란히 읽는다(새로 묻지 않는다).

사용(LLMTest에서): python results/playstyle/20261210_cmd9b/cmd9b_extra.py <이름=관문 폴더> [<이름=관문 폴더> ...]
- 순서마다의 답의 분포, 채택된 답과 실제로 두게 되는 작전(갈리면 기준)이 조건문 · 표와 같은 비율,
  상황의 갈래(메인을 칠 수 있음 / 쓰러뜨릴 수 있음 / 칠 수만 있음 / 칠 수 없음)마다 채택된 답.
"""
from collections import Counter
import json
from pathlib import Path
import sys

sys.stdout.reconfigure(encoding="utf-8")

DOCTRINES = ("aggressive", "balanced", "defensive")
SHORT = {"aggressive": "무모", "balanced": "기준", "defensive": "신중"}


def kind(view: dict) -> str:
    turn = view["thisTurn"]
    if turn["canAttackMain"] > 0:
        return "메인을 칠 수 있음"
    if turn["canKill"] > 0:
        return "쓰러뜨릴 수 있음(메인은 못 침)"
    if turn["canAttack"] > 0:
        return "칠 수만 있음"
    return "칠 수 없음"


def spread(counter: Counter) -> str:
    return " · ".join(f"{SHORT[d]} {counter[d]}" for d in DOCTRINES)


def report(name: str, folder: Path) -> None:
    lists = {row["list"]: row for row in map(json.loads, (folder / "lists.jsonl").read_text(encoding="utf-8").splitlines())}
    picks = [json.loads(line) for line in (folder / "picks.jsonl").read_text(encoding="utf-8").splitlines()]
    adopted = [p for p in picks if p["how"] == "adopted"]
    print(f"\n## {name} — 상황판 {len(picks)}개, 채택 {len(adopted)}개({len(adopted) / len(picks):.3f})")
    for order in ("fwd", "rev"):
        answers = Counter(o["doctrine"] for p in picks for o in p["orders"] if o["order"] == order and o["doctrine"])
        print(f"- {'정해진' if order == 'fwd' else '뒤집은'} 순서의 답: {spread(answers)}")
    print(f"- 채택된 답: {spread(Counter(p['doctrine'] for p in adopted))}")
    print(f"- 실제로 두게 되는 작전(갈리면 기준): {spread(Counter(p['doctrine'] for p in picks))}")
    for label, pick in (("조건문 1", lambda row: row["rules"]["1"]), ("조건문 2", lambda row: row["rules"]["2"]),
                        ("조건문 3", lambda row: row["rules"]["3"]), ("스테이지 표", lambda row: row["table"])):
        same_adopted = sum(p["doctrine"] == pick(lists[p["list"]]) for p in adopted)
        same_played = sum(p["doctrine"] == pick(lists[p["list"]]) for p in picks)
        print(f"- {label}과 같은 작전: 채택된 답 {same_adopted}/{len(adopted)} = {same_adopted / max(1, len(adopted)):.3f} · "
              f"두게 되는 작전 {same_played}/{len(picks)} = {same_played / len(picks):.3f}")
    print("- 상황의 갈래마다 채택된 답(괄호는 그 갈래의 상황판 수와 갈린 수):")
    for group in ("메인을 칠 수 있음", "쓰러뜨릴 수 있음(메인은 못 침)", "칠 수만 있음", "칠 수 없음"):
        mine = [p for p in picks if kind(lists[p["list"]]["situation"]) == group]
        took = Counter(p["doctrine"] for p in mine if p["how"] == "adopted")
        split = sum(p["how"] != "adopted" for p in mine)
        print(f"  - {group}({len(mine)}개, 갈림 {split}): {spread(took)}")
    print("- 조건문 1이 고르는 작전마다 채택된 답:")
    for rule in DOCTRINES:
        took = Counter(p["doctrine"] for p in adopted if lists[p["list"]]["rules"]["1"] == rule)
        print(f"  - 조건문 1 = {SHORT[rule]}: {spread(took)}")


def main() -> int:
    for arg in sys.argv[1:]:
        name, _, folder = arg.partition("=")
        report(name, Path(folder))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
