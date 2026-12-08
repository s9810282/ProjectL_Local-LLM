"""룰 AI 다시 짜기(docs/2026-12-06-rule-ai-rebuild-plan.md)의 새 값 K1·K2·K4를 저장된 전투 기록에서 센다.

저장된 기록(run.py --log)을 처음부터 다시 돌려 적이 턴을 넘긴 판마다 사실을 센다. 판단이 아니라 사실 계산이다.
엔진·정책 코드는 바꾸지 않는다. 다시 돌린 사건 기록이 저장된 것과 같은지도 판마다 적는다.

  K1  플레이어의 공격 한 번에 적 유닛 둘 이상이 함께 맞은 비율          multi / attacks
  K2  포병이 "합으로 잡힐 수 있는 칸"에 턴을 마친 비율                   lethal_cannon / ends_cannon
      합으로 잡힐 수 있는 칸 = 이동해서 닿는 상대들의 예상 피해 합이 남은 체력 이상(설계 §2.1의 정의, 유닛별 실제 공격 규칙)
  K2k 포병이 턴을 마친 뒤 이어진 플레이어 턴에 쓰러진 비율               killed_cannon / full_cannon
  K4  병종마다 "상대 범위 공격 하나가 다른 우리 유닛과 함께 덮을 수 있는 칸"에 턴을 마친 비율   shared_<병종> / ends_<병종>
  참고: 병종 수준으로 센 같은 값(lethalc_*, sharedc_*)도 함께 적는다(새 룰이 쓰는 어림, 설계 §2.4).
재는 값은 유닛별 실제 공격 규칙으로 센다(재는 쪽은 엔진의 사실을 다 써도 된다). 새 룰의 점수는 병종 수준만 쓴다.

사용(LLMTest에서):
  python results/playstyle/20261206_rba/rb_metrics.py count <결과 폴더 접두> --out <csv> [--jobs 4]
      접두 = results/sim 아래 폴더 이름의 앞부분(예: 20261202T000516Z_ms_game). 접두_g* 폴더를 모두 읽는다.
  python results/playstyle/20261206_rba/rb_metrics.py compare <기준 csv> <새 csv> [--seeds 0,1]
      판·상대 묶음째로 견준다(같은 씨앗만). 판정 선은 계획 §1 TP-20.
  python results/playstyle/20261206_rba/rb_metrics.py split <csv>
      지표 점검: 한 설정을 씨앗 앞 절반 대 뒤 절반으로 나눠 같은 견줌을 돌린다. 뚜렷한 차이가 나오면 이 검정은 낙관적이다.
"""
import argparse
import csv
import json
from multiprocessing import Pool
from pathlib import Path
import sys

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(Path.cwd()))
sys.path.insert(0, str(HERE.parent / "20261206_rebuild"))
sys.stdout.reconfigure(encoding="utf-8")

import class_probe as cp  # noqa: E402
import risk_probe as rp  # noqa: E402
from sim.assets import Category  # noqa: E402
from sim.main_focus import action_from_json, initial_state, same_log  # noqa: E402
from sim.outcome_compare import sign_p  # noqa: E402
from sim.rules import EndTurn, RuleError, apply  # noqa: E402
from sim.targeting import Side  # noqa: E402

KINDS = {Category.CANNON: "cannon", Category.HEAVY: "heavy", Category.RIDER: "rider", Category.MAIN: "main"}
FIELDS = (["file", "stage", "player", "seed", "enemy", "replay_same", "turn_ends", "attacks", "multi", "multi_cannon"]
          + [f"{name}_{kind}" for kind in KINDS.values()
             for name in ("ends", "lethal", "lethalc", "shared", "sharedc", "full", "killed")])


def count_battle(path_text):
    path = Path(path_text)
    stage, enemy, player, seed = path.stem.split("__")
    data = json.loads(path.read_text(encoding="utf-8"))
    actions, saved_log = data["actions"][:-1], data["actions"][-1]["log"]
    row = {field: 0 for field in FIELDS}
    row.update(file=path.name, stage=stage, player=player, seed=int(seed), enemy=enemy)
    state = initial_state(data["record"])
    players = {u.uid for u in state.units.values() if u.side is Side.PLAYER}
    pending, mark = None, 0
    try:
        for entry in actions:
            action = action_from_json(entry["action"])
            side = state.turn_side
            state = apply(state, action)
            if not isinstance(action, EndTurn):
                continue
            if side is Side.ENEMY and state.outcome is None:
                pending, mark = snapshot(state), len(state.log)
                row["turn_ends"] += 1
                for found in pending.values():
                    kind = found["kind"]
                    row[f"ends_{kind}"] += 1
                    row[f"lethal_{kind}"] += found["lethal"]
                    row[f"lethalc_{kind}"] += found["lethalc"]
                    row[f"shared_{kind}"] += found["shared"] >= 1
                    row[f"sharedc_{kind}"] += found["sharedc"] >= 1
            elif side is Side.PLAYER and pending is not None:
                if state.outcome is None:       # 플레이어 턴이 끝까지 갔을 때만 "쓰러졌나"를 센다
                    for uid, found in pending.items():
                        row[f"full_{found['kind']}"] += 1
                        row[f"killed_{found['kind']}"] += state.units[uid].hp <= 0
                pending = None
    except RuleError:
        row["replay_same"] = 0
        return row
    row["replay_same"] = int(same_log(state, saved_log))
    turn_side = None
    for entry in state.log:                    # K1은 사건 기록에서 센다(전투가 도중에 끝난 턴의 공격도 센다)
        if entry["type"] == "turn_begin":
            turn_side = entry["side"]
        elif entry["type"] == "attack" and turn_side == "player":
            victims = sum(1 for h in entry["hits"] if h.get("kind", "unit") == "unit" and h["target"] not in players)
            row["attacks"] += 1
            if victims >= 2:
                row["multi"] += 1
                row["multi_cannon"] += state.units[entry["uid"]].defn.category is Category.CANNON
    return row


def snapshot(state):
    """적이 턴을 넘긴 직후 판에서 적 유닛마다: 합으로 잡힐 수 있나, 함께 덮일 수 있는 다른 유닛 수(두 가지 도달로)."""
    exact_tables, exact_sets = rp.reach_tables(state), rp.area_sets(state)
    class_tables, class_sets = cp.class_reach(state)
    rows = {}
    for unit in state.living(Side.ENEMY):
        kind = KINDS.get(unit.defn.category)
        if kind is None:
            continue
        other_cells = [u.cell for u in state.living(Side.ENEMY) if u.uid != unit.uid]
        found = {"kind": kind}
        for tag, tables, sets in (("", exact_tables, exact_sets), ("c", class_tables, class_sets)):
            others = rp.options_of(state, tables, skip_uid=unit.uid)
            total, _, _, reachers = rp.losses(state, tables, others, unit.uid, unit.cell)
            found[f"lethal{tag}"] = int(total >= unit.hp / unit.max_hp - 1e-9 and reachers > 0)
            found[f"shared{tag}"] = rp.shared(sets, unit.cell, other_cells)
        rows[unit.uid] = found
    return rows


def command_count(args):
    folders = sorted(p for p in Path("results/sim").glob(args.prefix + "_g*") if p.is_dir())
    files = [str(path) for folder in folders for path in sorted((folder / "battles").glob("*.json"))]
    if not files:
        raise SystemExit(f"전투 기록이 없습니다: results/sim/{args.prefix}_g*")
    with Pool(args.jobs) as pool:
        rows = pool.map(count_battle, files, chunksize=4)
    out = Path(args.out)
    if out.exists():
        raise SystemExit(f"이미 있는 파일은 덮어쓰지 않습니다: {out}")
    with out.open("w", encoding="utf-8", newline="\n") as handle:
        writer = csv.DictWriter(handle, fieldnames=FIELDS, lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    same = sum(r["replay_same"] for r in rows)
    print(f"판 {len(rows)} · 다시 돌린 기록이 저장 기록과 같음 {same}/{len(rows)} · {out}")
    print(summary_text(rows))


# ---------------------------------------------------------------- 읽기와 견줌
METRICS = (
    ("K1 함께 맞은 공격", "multi", "attacks"),
    ("K1c 그 가운데 포병의 한 방", "multi_cannon", "attacks"),
    ("K2 포병: 합으로 잡힐 수 있는 칸", "lethal_cannon", "ends_cannon"),
    ("K2c 포병: 같은 값(병종 수준 어림)", "lethalc_cannon", "ends_cannon"),
    ("K2k 포병: 이어진 플레이어 턴에 쓰러짐", "killed_cannon", "full_cannon"),
    ("K4 포병: 함께 덮일 수 있는 칸", "shared_cannon", "ends_cannon"),
    ("K4 중장: 함께 덮일 수 있는 칸", "shared_heavy", "ends_heavy"),
    ("K4 기병: 함께 덮일 수 있는 칸", "shared_rider", "ends_rider"),
    ("K4 메인 직군: 함께 덮일 수 있는 칸", "shared_main", "ends_main"),
    ("참고 기병: 합으로 잡힐 수 있는 칸", "lethal_rider", "ends_rider"),
)


def load(path):
    with Path(path).open(encoding="utf-8", newline="") as handle:
        rows = list(csv.DictReader(handle))
    for row in rows:
        for key, value in row.items():
            if key not in ("file", "stage", "player", "enemy"):
                row[key] = int(value)
    return rows


def pooled(rows, num, den):
    top, bottom = sum(r[num] for r in rows), sum(r[den] for r in rows)
    return (top / bottom if bottom else None), top, bottom


def summary_text(rows):
    lines = ["| 값 | 비율 | 셈 |", "|---|---|---|"]
    for label, num, den in METRICS:
        value, top, bottom = pooled(rows, num, den)
        lines.append(f"| {label} | {'—' if value is None else f'{value:.1%}'} | {top}/{bottom} |")
    return "\n".join(lines)


def clusters(base, new, num, den):
    """판·상대 묶음마다 비율을 견준다. (내려감, 올라감, 같음)."""
    def by_cluster(rows):
        found = {}
        for row in rows:
            found.setdefault((row["stage"], row["player"]), []).append(row)
        return found
    left, right = by_cluster(base), by_cluster(new)
    down = up = same = 0
    for key in sorted(set(left) & set(right)):
        a, _, a_den = pooled(left[key], num, den)
        b, _, b_den = pooled(right[key], num, den)
        if a is None or b is None:
            continue
        if b < a:
            down += 1
        elif b > a:
            up += 1
        else:
            same += 1
    return down, up, same


def compare_text(base, new, title):
    lines = [title, "", "| 값 | 기준 | 새 것 | 새 것 ÷ 기준 | 묶음(내려감/올라감/같음) | p |", "|---|---|---|---|---|---|"]
    for label, num, den in METRICS:
        a, a_top, a_den = pooled(base, num, den)
        b, b_top, b_den = pooled(new, num, den)
        down, up, same = clusters(base, new, num, den)
        ratio = "—" if not a or b is None else f"{b / a:.2f}"
        fmt = lambda v, t, d: "—" if v is None else f"{v:.1%} ({t}/{d})"   # noqa: E731
        lines.append(f"| {label} | {fmt(a, a_top, a_den)} | {fmt(b, b_top, b_den)} | {ratio} | {down}/{up}/{same} | "
                     f"{sign_p(down, up):.3f} |")
    return "\n".join(lines)


def command_compare(args):
    base, new = load(args.base), load(args.new)
    if args.seeds:
        seeds = {int(s) for s in args.seeds.split(",")}
        base, new = [r for r in base if r["seed"] in seeds], [r for r in new if r["seed"] in seeds]
    keys = {(r["stage"], r["player"], r["seed"]) for r in base} & {(r["stage"], r["player"], r["seed"]) for r in new}
    base = [r for r in base if (r["stage"], r["player"], r["seed"]) in keys]
    new = [r for r in new if (r["stage"], r["player"], r["seed"]) in keys]
    print(compare_text(base, new, f"기준 {args.base} 대 새 것 {args.new} — 같은 판·상대·씨앗 {len(keys)}판"))


def command_split(args):
    rows = load(args.csv)
    seeds = sorted({r["seed"] for r in rows})
    half = len(seeds) // 2
    first, second = set(seeds[:half]), set(seeds[half:])
    print(summary_text(rows))
    print()
    print(compare_text([r for r in rows if r["seed"] in first], [r for r in rows if r["seed"] in second],
                       f"지표 점검 — 같은 설정을 씨앗 {sorted(first)} 대 {sorted(second)}로 나눔(차이가 없어야 한다)"))


def main():
    parser = argparse.ArgumentParser()
    sub = parser.add_subparsers(dest="command", required=True)
    count = sub.add_parser("count")
    count.add_argument("prefix")
    count.add_argument("--out", required=True)
    count.add_argument("--jobs", type=int, default=4)
    compare = sub.add_parser("compare")
    compare.add_argument("base")
    compare.add_argument("new")
    compare.add_argument("--seeds")
    split = sub.add_parser("split")
    split.add_argument("csv")
    args = parser.parse_args()
    {"count": command_count, "compare": command_compare, "split": command_split}[args.command](args)


if __name__ == "__main__":
    main()
