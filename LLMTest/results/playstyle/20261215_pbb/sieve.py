"""거르는 체의 판정. 선은 설계 docs/2026-12-15-llm-playbook-generation-design.md §6(F1 ~ F3), 세는 법은 §10.2의 8과 §10.5에 있다.

저장된 판 기록만 읽는다. F1의 셈은 RB-e의 도구(rb_report.py)를 그대로 부르고, F2의 지표는 있는 도구의 정의 그대로다.

  cheap  <도장> 이름…                 싼 체: F3(시작된 판이 절반 이상, 시작한 각본의 절반 이상이 끝까지)과 "기준 룰과 수가 한 번도 다르지 않음"
  values <도장> --data <폴더> 이름…    360판의 지표를 미리 센다(오래 걸린다. 두 이름씩 함께)
  line   <도장> --data <폴더>          기준 룰의 씨앗 사이 흔들림에서 F2의 선을 정해 line.json에 적는다. 이미 있으면 다시 정하지 않는다
  main   <도장> --data <폴더> 이름…    본 체: F1 · F2, 그리고 참고로 360판의 F3
사용(LLMTest에서): python results/playstyle/20261215_pbb/sieve.py <명령> …
"""
import argparse
from concurrent.futures import ThreadPoolExecutor
import csv
import json
import math
from pathlib import Path
import statistics
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(HERE.parent / "20261207_rbc"))
sys.stdout.reconfigure(encoding="utf-8")

import rb_report as rb  # noqa: E402

oc, km = rb.oc, rb.km
SIM = Path("results/sim")
ALPHA, TIMEOUT_SHARE, HALF, TIMES, NEEDED = 0.05, 0.10, 0.5, 3.0, 2
NATURAL = (("D1", lambda v: v <= 0.15), ("D2", lambda v: v < 0.10), ("D3", lambda v: v >= 0.75))     # RB-e의 Q2 그대로
METRICS = {"C2": "노출", "D3": "접근", "B5": "교전 뒤 후퇴", "K1": "함께 맞은 공격", "K2": "포병 노출", "first": "첫 공격 라운드", "D2": "제자리"}


# ---------------------------------------------------------------- 싼 체
def battles(folder: Path) -> dict:
    with (folder / "battles.csv").open(encoding="utf-8-sig", newline="") as handle:
        return {(r["stage"], r["player"], int(r["seed"])): r for r in csv.DictReader(handle)}


def moves(folder: Path) -> dict:
    """판 → 적이 둔 수(글자). 이름이 달라도 견줄 수 있게 행동만 본다."""
    found = {}
    for path in (folder / "battles").glob("*.json"):
        stage, _, player, seed = path.stem.split("__")
        actions = json.loads(path.read_text(encoding="utf-8"))["actions"][:-1]
        found[(stage, player, int(seed))] = json.dumps([a for a in actions if a["side"] == "enemy"], ensure_ascii=False)
    return found


def f3(rows) -> dict:
    """시작된 판의 몫과, 시작한 각본 가운데 끝까지 간 몫."""
    plays = [json.loads(r["planner"])["enemy"]["play"] for r in rows]
    started, done = sum(p["started"] for p in plays), sum(p["done"] for p in plays)
    share = sum(p["started"] > 0 for p in plays) / len(plays)
    finish = done / started if started else 0.0
    turns = sum(p["turns"] for p in plays)
    return {"battles": len(plays), "with": sum(p["started"] > 0 for p in plays), "share": share, "started": started, "done": done,
            "finish": finish, "ordered": (turns - sum(p["base"] for p in plays)) / turns,
            "orders": {w: sum(p["orders"][w] for p in plays) for w in plays[0]["orders"]}, "ok": share >= HALF and finish >= HALF}


def cheap(args) -> None:
    base = moves(SIM / f"{args.stamp}_tac_g0")
    out = {}
    print("| 각본 | 시작된 판 | 끝까지 간 각본 | 명령 턴의 몫 | `tac`과 수가 다른 판 | 싼 체 | 떨어진 까닭 |\n|---|---|---|---|---|---|---|")
    for name in args.names:
        folder = SIM / f"{args.stamp}_{name}_g0"
        rows, mine = battles(folder), moves(folder)
        if len(rows) != 45 or set(mine) != set(base):
            raise SystemExit(f"판이 모자랍니다: {name} {len(rows)}")
        found = f3(rows.values())
        found["differ"] = sum(mine[key] != base[key] for key in base)
        why = [text for bad, text in ((found["share"] < HALF, "시작된 판이 절반 아래"),
                                      (found["started"] > 0 and found["finish"] < HALF, "끝까지 간 각본이 절반 아래"),
                                      (found["differ"] == 0, "기준 룰과 한 수도 다르지 않음")) if bad]
        found["pass"] = not why
        out[name] = found
        print(f"| {name} | {found['with']}/45 | {found['done']}/{found['started']}" + (f" ({found['finish']:.0%})" if found["started"] else "")
              + f" | {found['ordered']:.0%} | {found['differ']}/45 | {'지남' if found['pass'] else '떨어짐'} | {', '.join(why)} |")
    passed = [name for name, found in out.items() if found["pass"]]
    print(f"\n지난 것 {len(passed)}/{len(out)}: {' '.join(passed)}")
    (HERE / args.out).write_bytes((json.dumps(out, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))


# ---------------------------------------------------------------- 본 체
def load(args, name):
    run = rb.Run(name, f"{args.stamp}_{name}", args.data, None)
    if len(run.outcome) != 360 or run.same["same"] != 360:
        raise SystemExit(f"360판이 아니거나 다시 돌린 기록이 다릅니다: {name} {len(run.outcome)} {run.same['same']}")
    return run


def value(run, metric: str, seed: int | None = None) -> float | None:
    keep = lambda s: seed is None or s == seed
    if metric == "first":
        found = [int(r["first_enemy_attack_round"]) for (_, s, _), r in run.outcome.items() if keep(s) and int(r["first_enemy_attack_round"]) > 0]
        return statistics.mean(found) if found else None
    if metric in ("K1", "K2"):
        rows = [r for r in run.k if keep(r["seed"])]
        return km.pooled(rows, *(("multi", "attacks") if metric == "K1" else ("lethal_cannon", "ends_cannon")))[0]
    return rb.pooled([r for (_, s, _), r in run.style.items() if keep(s)], metric)


def set_line(args) -> None:
    path = HERE / "line.json"
    if path.exists():
        raise SystemExit("F2의 선은 이미 정했습니다(line.json). 다시 정하지 않습니다")
    tac = load(args, "tac")
    seeds = sorted({key[1] for key in tac.outcome})
    line = {}
    print("| 지표 | 기준 룰 360판 | 씨앗마다(45판씩) | 흔들림(표준편차) | 선(세 배) |\n|---|---|---|---|---|")
    for metric, label in METRICS.items():
        each = [value(tac, metric, seed) for seed in seeds]
        swing = statistics.stdev(each)
        line[metric] = {"tac": value(tac, metric), "each": each, "swing": swing, "line": TIMES * swing}
        print(f"| {metric} {label} | {value(tac, metric):.3f} | {' · '.join(f'{v:.3f}' for v in each)} | {swing:.4f} | {TIMES * swing:.3f} |")
    path.write_bytes((json.dumps({"stamp": args.stamp, "seeds": seeds, "times": TIMES, "needed": NEEDED, "metrics": line},
                                 ensure_ascii=False, indent=1) + "\n").encode("utf-8"))


def judge(run, game, tac, line) -> dict:
    res, versus = oc.compare(game.outcome, run.outcome), oc.compare(tac.outcome, run.outcome)
    weaker = lambda r: r["cluster_p"] < ALPHA and r["cluster_worse"] > r["cluster_better"]
    natural = {name: rb.style_value(run, name) for name, _ in NATURAL}
    failed = (["승패"] if weaker(res) else []) + [name for name, test in NATURAL if natural[name] is None or not test(natural[name])]
    late = sum(r["outcome"] == "timeout" for r in run.outcome.values())
    if late > TIMEOUT_SHARE * len(run.outcome):
        failed.append("시간 초과")
    values = {metric: value(run, metric) for metric in METRICS}
    gaps = {metric: (values[metric] - value(tac, metric)) / line[metric]["swing"] for metric in METRICS}
    differ = [metric for metric, gap in gaps.items() if abs(gap) > TIMES]
    return {"wins": sum(r["outcome"] == "enemy_win" for r in run.outcome.values()), "timeouts": late,
            "vs_game": [res["cluster_better"], res["cluster_worse"], res["cluster_p"]],
            "vs_tac": [versus["cluster_better"], versus["cluster_worse"], versus["cluster_p"]], "weaker_than_tac": weaker(versus),
            "natural": natural, "f1_failed": failed, "f1": not failed, "values": values, "gaps": gaps, "differ": differ, "f2": len(differ) >= NEEDED}


def main_sieve(args) -> None:
    line = json.loads((HERE / "line.json").read_text(encoding="utf-8"))["metrics"]
    game, tac = load(args, "game"), load(args, "tac")
    cheap_found = json.loads((HERE / args.cheap).read_text(encoding="utf-8")) if args.cheap else {}
    out = {}
    count = lambda run: sum(r["outcome"] == "enemy_win" for r in run.outcome.values())
    print(f"복제 적 승 {count(game)}/360, 기준 룰 적 승 {count(tac)}/360\n")
    print("| 각본 | 적 승 | 복제와(나아짐/나빠짐 묶음, p) | D1 · D2 · D3 | 시간 초과 | F1 | F2: 선을 넘은 지표(흔들림의 배수) | F2 | F3(싼 체) | 모두 |\n|---|---|---|---|---|---|---|---|---|---|")
    for label, run in (("(기준 룰)", tac), ("(복제)", game)):                 # 참고 줄
        found = judge(run, game, tac, line)
        natural = " · ".join(rb.fmt(found["natural"][k]) for k in ("D1", "D2", "D3"))
        better, worse, p = found["vs_game"]
        print(f"| {label} | {found['wins']} | {better}/{worse} ({p:.3f}) | {natural} | {found['timeouts']} | "
              f"{'지남' if found['f1'] else '떨어짐: ' + ' · '.join(found['f1_failed'])} | "
              f"{', '.join(f'{m} {found['gaps'][m]:+.1f}' for m in found['differ']) or '없음'} | — | — | — |")
    for name in args.names:
        run = load(args, name)
        found = judge(run, game, tac, line)
        found["f3_main"] = f3(run.outcome.values())
        found["f3"] = cheap_found[name]["pass"] if name in cheap_found else None
        found["all"] = bool(found["f1"] and found["f2"] and found["f3"])
        out[name] = found
        natural = " · ".join(rb.fmt(found["natural"][k]) for k in ("D1", "D2", "D3"))
        better, worse, p = found["vs_game"]
        print(f"| {name} | {found['wins']} | {better}/{worse} ({p:.3f}) | {natural} | {found['timeouts']} | "
              f"{'지남' if found['f1'] else '떨어짐: ' + ' · '.join(found['f1_failed'])} | "
              f"{', '.join(f'{m} {found['gaps'][m]:+.1f}' for m in found['differ']) or '없음'} | {'지남' if found['f2'] else '떨어짐'} | "
              f"{'지남' if found['f3'] else '떨어짐'} | {'**지남**' if found['all'] else '—'} |")
    print(f"\n모두 지난 것 {sum(f['all'] for f in out.values())}/{len(out)}: {' '.join(n for n, f in out.items() if f['all'])}")
    (HERE / args.out).write_bytes((json.dumps(out, ensure_ascii=False, indent=1) + "\n").encode("utf-8"))


def prepare(args) -> None:
    args.data.mkdir(parents=True, exist_ok=True)
    with ThreadPoolExecutor(2) as pool:
        for name, run in zip(args.names, pool.map(lambda n: load(args, n), args.names)):
            print(name, len(run.outcome), flush=True)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("command", choices=("cheap", "values", "line", "main"))
    parser.add_argument("stamp")
    parser.add_argument("names", nargs="*")
    parser.add_argument("--data", type=Path)
    parser.add_argument("--cheap", help="싼 체의 결과 파일(F3을 읽는다)")
    parser.add_argument("--out", default="cheap.json")
    args = parser.parse_args()
    {"cheap": cheap, "values": prepare, "line": set_line, "main": main_sieve}[args.command](args)


if __name__ == "__main__":
    main()
