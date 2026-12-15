"""PB-c의 무리 판정(G2 발명, G3 다양함)과 같은 각본 걸러내기. 선은 설계 §6, 세는 법은 §10.7에 결과를 보기 전에 적은 그대로다.

  same  <도장> --out <json> 이름…     앞의 것과 같은 각본: 내용이 똑같거나, 싼 체 45판의 적의 수가 모두 같은 것(앞의 것 하나만 남긴다)
  next  <싼 체 json> <same json>       본 체로 보낼 이름들(싼 체를 지났고 같은 각본이 아닌 것)을 한 줄로 찍는다
  judge --l <싼 체 json> <same json> <본 체 json> --r <싼 체 json> <same json> <본 체 json> --asked 40     G2와 G3
사용(LLMTest에서): python results/playstyle/20261215_pbc/verdict.py <명령> …
"""
import argparse
from itertools import combinations
import json
from math import comb
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
PBB = HERE.parent / "20261215_pbb"
sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(PBB))
sys.stdout.reconfigure(encoding="utf-8")

ALPHA = 0.05


def read(path) -> dict:
    return json.loads(Path(path).read_text(encoding="utf-8"))


def fisher(a: int, b: int, n: int, m: int) -> float:
    """a/n 대 b/m의 피셔 정확 검정(양쪽): 지금 표보다 나오기 어렵거나 같은 표의 확률을 모두 더한다."""
    whole, total = comb(n + m, a + b), a + b
    chance = {k: comb(n, k) * comb(m, total - k) / whole for k in range(max(0, total - m), min(n, total) + 1)}
    return min(1.0, sum(p for p in chance.values() if p <= chance[a] * (1 + 1e-9)))


def same(args) -> None:
    import sieve
    folders = [HERE / part for part in ("llm", "rand", "seen")]
    seen_text, seen_moves, out = {}, {}, {}
    for name in args.names:
        path = next(folder / f"{name}.json" for folder in folders if (folder / f"{name}.json").exists())
        text = json.dumps(read(path)["plays"], sort_keys=True)
        moves = json.dumps(sorted((list(key), value) for key, value in sieve.moves(sieve.SIM / f"{args.stamp}_{name}_g0").items()), ensure_ascii=False)
        twin = seen_text.get(text) or seen_moves.get(moves)
        if twin:
            out[name] = {"as": twin, "why": "내용" if text in seen_text else "수"}
        seen_text.setdefault(text, name)
        seen_moves.setdefault(moves, name)
    print(f"같은 각본 {len(out)}/{len(args.names)}: " + (", ".join(f"{k} = {v['as']}({v['why']})" for k, v in out.items()) or "없음"))
    Path(args.out).write_bytes((json.dumps(out, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))


def onward(args) -> None:
    cheap, twins = read(args.names[0]), read(args.names[1])
    print(" ".join(name for name, found in cheap.items() if found["pass"] and name not in twins))


def apart(a: dict, b: dict, line: dict) -> list[str]:
    """두 후보가 F2의 선만큼 다른 지표들."""
    return [m for m in line if abs(a["values"][m] - b["values"][m]) > line[m]["line"]]


def largest_group(names: list[str], far: set) -> list[str]:
    """어느 둘을 골라도 서로 다른, 가장 큰 무리(이름이 많아야 마흔이라 하나씩 늘려 본다)."""
    best: list[str] = []

    def grow(group: list[str], rest: list[str]) -> None:
        nonlocal best
        if len(group) > len(best):
            best = group
        for place, name in enumerate(rest):
            if len(group) + len(rest) - place <= len(best):
                return
            grow([*group, name], [other for other in rest[place + 1:] if frozenset((name, other)) in far])

    grow([], names)
    return best


def group(title: str, files: list[str], asked: int) -> dict:
    cheap, twins, main = (read(path) for path in files)
    stage = {"물음": asked, "검사를 지남": len(cheap), "싼 체를 지남": sum(f["pass"] for f in cheap.values()),
             "같은 각본을 뺌": sum(f["pass"] and n not in twins for n, f in cheap.items()),
             "F1": sum(f["f1"] for f in main.values()), "F2": sum(f["f2"] for f in main.values()), "모두": sum(f["all"] for f in main.values())}
    return {"title": title, "stage": stage, "main": main, "passed": [name for name, f in main.items() if f["all"]]}


def judge(args) -> None:
    line = read(PBB / "line.json")["metrics"]
    left, right = group("L(9B)", args.l, args.asked), group(args.other, args.r, args.asked)
    print("| 무리 | " + " | ".join(left["stage"]) + " |\n|---|" + "---|" * len(left["stage"]))
    for side in (left, right):
        print(f"| {side['title']} | " + " | ".join(str(v) for v in side["stage"].values()) + " |")
    print("(F1과 F2는 본 체에 간 것 가운데 따로 센 수)\n")
    a, b = left["stage"]["모두"], right["stage"]["모두"]
    p = fisher(a, b, args.asked, args.asked)
    print(f"**G2 발명**: 모두 지난 수 L {a}/{args.asked} 대 {args.other} {b}/{args.asked}, 피셔 정확 검정(양쪽) p = {p:.4f} → "
          f"{'넘음' if a > b and p < ALPHA else '못 넘음'}")
    for side in (left, right):
        names = side["passed"]
        far = {frozenset(pair) for pair in combinations(names, 2) if len(apart(side["main"][pair[0]], side["main"][pair[1]], line)) >= 2}
        best = largest_group(names, far)
        print(f"\n**G3 다양함** {side['title']}: 남은 {len(names)}개, 서로 다른 짝 {len(far)}/{len(names) * (len(names) - 1) // 2}, "
              f"어느 둘을 골라도 다른 가장 큰 무리 {len(best)}개({' '.join(best) or '없음'})"
              + (f" → {'넘음' if len(best) >= 3 else '못 넘음'}" if side is left else " (참고)"))


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=("same", "next", "judge"))
    parser.add_argument("names", nargs="*")
    parser.add_argument("--out")
    parser.add_argument("--l", nargs=3)
    parser.add_argument("--r", nargs=3)
    parser.add_argument("--other", default="R(고르게)")
    parser.add_argument("--asked", type=int, default=40)
    args = parser.parse_args()
    if args.command == "same":
        args.stamp, args.names = args.names[0], args.names[1:]
    {"same": same, "next": onward, "judge": judge}[args.command](args)


if __name__ == "__main__":
    main()
