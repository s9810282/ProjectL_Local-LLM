"""승패 짝 비교와 묶음 단위 판정. 설계 docs/2026-12-01-first-move-sensitive-measurement-design.md MS1·MS4,
계획 docs/2026-12-02-first-move-sensitive-measurement-plan.md TP-1~TP-4.

사용:
  python -m sim.outcome_compare compare --base <무늬...> --new <무늬...> [--player P] [--md 파일]
  python -m sim.outcome_compare batch <목록 tsv> [--md 파일]

- 무늬는 결과 폴더 이름의 glob이다(`--root` 기준, 기본 results/sim). 예: `20261201T113847Z_al_game_g*`.
  각 폴더의 battles.csv만 읽는다. 한 묶음 안에 적 이름이 둘 이상이거나, 같은 (판, 씨앗, 플레이어)가 두 번이면 거절한다.
- 짝 = 두 묶음 모두에 있는 (판, 씨앗, 플레이어). 나아짐은 적 쪽에서 본다(적 승 > 시간 초과 > 플레이어 승, TP-4).
- 판정(TP-2): (판, 플레이어) 묶음마다 씨앗들의 순(나아짐 − 나빠짐)을 한 값으로 보고, 묶음마다 부호를 함께 뒤집는
  순열 검정 p < 0.05면 "뚜렷". 판을 하나씩 뺄 때 묶음째 p의 가장 큰 값이 0.05 이상이면 "뚜렷(판 하나에 기댐)".
  판 단위 부호 검정(씨앗마다 한 짝)과 판째(판 15개) 순열 p는 참고로 함께 낸다.
- 순열 p는 난수 없이 정확히 센다(TP-1): 값이 정수라서 부호를 뒤집은 합의 분포를 동적 계획으로 셀 수 있다.
- 목록 파일(TSV, TP-3): 한 줄 = 이름, 기준 무늬, 새 무늬, 플레이어 거름(비면 모두). 무늬 여럿은 쉼표로. `#`로 시작하면 건너뛴다.
"""

from __future__ import annotations

import argparse
import csv
import json
import math
import sys
from collections import defaultdict
from pathlib import Path

if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    __package__ = "sim"

RESULTS = Path(__file__).resolve().parents[1] / "results" / "sim"
RANK = {"enemy_win": 2, "timeout": 1, "player_win": 0}
ALPHA = 0.05


# ---------------------------------------------------------------- 읽기
def load(patterns: list[str], root: Path = RESULTS) -> tuple[dict, str]:
    """무늬에 맞는 폴더들의 battles.csv를 합친다. (판, 씨앗, 플레이어) → 줄, 적 이름."""
    folders = sorted({folder for pattern in patterns for folder in root.glob(pattern)
                      if folder.is_dir() and (folder / "battles.csv").exists()})
    if not folders:
        raise ValueError(f"맞는 결과 폴더가 없습니다: {patterns} ({root})")
    rows, enemies = {}, set()
    for folder in folders:
        with (folder / "battles.csv").open(encoding="utf-8-sig") as handle:
            for row in csv.DictReader(handle):
                key = (row["stage"], int(row["seed"]), row["player"])
                if key in rows:
                    raise ValueError(f"같은 판이 두 번: {key} ({folder.name})")
                rows[key] = row
                enemies.add(row["enemy"])
    if len(enemies) != 1:
        raise ValueError(f"한 묶음 안에 적이 {len(enemies)}개입니다: {sorted(enemies)} ({patterns})")
    return rows, enemies.pop()


def player_name(name: str | None) -> str | None:
    if not name:
        return None
    return name if name.startswith("player-") else f"player-{name}"


# ---------------------------------------------------------------- 셈
def pairs(base: dict, new: dict, player: str | None = None) -> list[tuple[tuple, int]]:
    """두 묶음 모두에 있는 판마다 (열쇠, +1 나아짐 / −1 나빠짐 / 0 같음). 나아짐 = 새 쪽이 적에게 낫다."""
    player = player_name(player)
    out = []
    for key in sorted(set(base) & set(new)):
        if player is not None and key[2] != player:
            continue
        before, after = RANK[base[key]["outcome"]], RANK[new[key]["outcome"]]
        out.append((key, (after > before) - (after < before)))
    return out


def sign_p(better: int, worse: int) -> float:
    """양쪽 부호 검정(같음은 뺀다)."""
    n = better + worse
    if n == 0:
        return 1.0
    return min(1.0, 2 * sum(math.comb(n, i) for i in range(min(better, worse) + 1)) / 2 ** n)


def flip_p(values) -> float:
    """정수 값들의 부호를 함께 뒤집는 순열 검정(양쪽)을 정확히: P(|부호를 뒤집은 합| ≥ |관측 합|).
    0인 값은 뒤집어도 같아 뺀다. 값이 없으면 1."""
    values = [int(v) for v in values if v != 0]
    if not values:
        return 1.0
    observed = abs(sum(values))
    counts = {0: 1}
    for value in values:
        step = defaultdict(int)
        for total, count in counts.items():
            step[total + value] += count
            step[total - value] += count
        counts = step
    hits = sum(count for total, count in counts.items() if abs(total) >= observed)
    return hits / 2 ** len(values)


def summarize(found: list[tuple[tuple, int]]) -> dict:
    """짝 목록의 판 단위·묶음째·판째 숫자와 판정."""
    better = sum(d > 0 for _, d in found)
    worse = sum(d < 0 for _, d in found)
    clusters, stages = defaultdict(int), defaultdict(int)
    for key, d in found:
        clusters[(key[0], key[2])] += d
        stages[key[0]] += d
    cluster_p = flip_p(clusters.values())
    loo, loo_stage = None, None
    if len(stages) > 1:
        for stage in sorted(stages):
            p = flip_p(v for c, v in clusters.items() if c[0] != stage)
            if loo is None or p > loo:
                loo, loo_stage = p, stage
    return {"pairs": len(found), "better": better, "worse": worse, "sign_p": sign_p(better, worse),
            "clusters": len(clusters), "cluster_better": sum(v > 0 for v in clusters.values()),
            "cluster_worse": sum(v < 0 for v in clusters.values()), "cluster_p": cluster_p,
            "stage_p": flip_p(stages.values()), "loo_p": loo, "loo_stage": loo_stage,
            "verdict": verdict(cluster_p, loo), "nets": dict(clusters)}


def verdict(cluster_p: float, loo_p: float | None) -> str:
    if cluster_p >= ALPHA:
        return "판정 못함"
    if loo_p is not None and loo_p >= ALPHA:
        return "뚜렷(판 하나에 기댐)"
    return "뚜렷"


def invariant_clusters(rows: dict, keys) -> set:
    """씨앗이 둘 이상인 (판, 플레이어) 묶음 중 모든 씨앗의 결과가 같은 것."""
    outcomes = defaultdict(set)
    seeds = defaultdict(int)
    for key in keys:
        outcomes[(key[0], key[2])].add(rows[key]["outcome"])
        seeds[(key[0], key[2])] += 1
    return {c for c, found in outcomes.items() if len(found) == 1 and seeds[c] > 1}


def enemy_win(rows: dict, keys) -> dict:
    """플레이어별 적 승 수와 판 수."""
    out = defaultdict(lambda: [0, 0])
    for key in keys:
        out[key[2]][0] += rows[key]["outcome"] == "enemy_win"
        out[key[2]][1] += 1
    return dict(out)


def tie_stats(rows: dict, keys) -> dict:
    """플레이어별 계획 AI 동점 통계 합(TP-11). battles.csv의 planner 칸에 ties가 없으면 빈 dict."""
    out = defaultdict(lambda: [0, 0, 0])
    for key in keys:
        text = rows[key].get("planner") or "{}"
        player = json.loads(text).get("player", {})
        if "ties" in player:
            out[key[2]][0] += player.get("plans", 0)
            out[key[2]][1] += player["ties"]
            out[key[2]][2] += player.get("tie_changes", 0)
    return dict(out)


def compare(base: dict, new: dict, player: str | None = None) -> dict:
    found = pairs(base, new, player)
    keys = [key for key, _ in found]
    result = summarize(found)
    base_fixed, new_fixed = invariant_clusters(base, keys), invariant_clusters(new, keys)
    both = base_fixed & new_fixed
    result.update({
        "invariant": (len(base_fixed), len(new_fixed), len(both)),
        "invariant_diffs": (sum(d != 0 for k, d in found if (k[0], k[2]) in both), sum(d != 0 for _, d in found)),
        "enemy_win": (enemy_win(base, keys), enemy_win(new, keys)),
        "ties": (tie_stats(base, keys), tie_stats(new, keys)),
    })
    return result


# ---------------------------------------------------------------- 출력
def short(stage: str) -> str:
    return stage.replace("Combat_LD_", "")


def fmt_p(p: float | None) -> str:
    return "-" if p is None else f"{p:.4f}"


def report(label: str, base_enemy: str, new_enemy: str, res: dict) -> str:
    lines = [f"## {label}", "",
             f"- 기준 `{base_enemy}` → 새 `{new_enemy}`, 짝 {res['pairs']}개(나아짐 = 새 쪽이 적에게 낫다)",
             f"- **판정: {res['verdict']}** — 묶음 {res['cluster_better']} 대 {res['cluster_worse']}"
             f"(묶음 {res['clusters']}개), 묶음째 p {fmt_p(res['cluster_p'])}, "
             f"판 하나 뺌 최대 p {fmt_p(res['loo_p'])}" + (f"({short(res['loo_stage'])} 뺄 때)" if res["loo_stage"] else ""),
             f"- 참고: 판 단위 {res['better']} 대 {res['worse']}, p {fmt_p(res['sign_p'])} / 판째 p {fmt_p(res['stage_p'])}"]
    base_fixed, new_fixed, both = res["invariant"]
    diffs, total = res["invariant_diffs"]
    lines.append(f"- 씨앗과 무관한 묶음: 기준 {base_fixed}, 새 {new_fixed}, 둘 다 {both} / {res['clusters']}"
                 f" — 둘 다인 묶음이 낸 차이 {diffs} / {total}짝")
    base_win, new_win = res["enemy_win"]
    for player in sorted(set(base_win) | set(new_win)):
        b, n = base_win.get(player, [0, 0]), new_win.get(player, [0, 0])
        lines.append(f"- 적 승 `{player}`: 기준 {b[0]}/{b[1]}, 새 {n[0]}/{n[1]}")
    for side, stats in zip(("기준", "새"), res["ties"]):
        for player, (plans, ties, changes) in sorted(stats.items()):
            lines.append(f"- 동점(`{side}` 쪽 `{player}`): 계획 {plans}개 중 동점 {ties}, 다르게 고름 {changes}")
    moved = sorted(((v, c) for c, v in res["nets"].items() if v), key=lambda t: (-abs(t[0]), t[1]))
    if moved:
        lines.append("- 차이를 낸 묶음(순): " + ", ".join(f"{short(c[0])} {c[1].replace('player-', '')} {v:+d}"
                                                    for v, c in moved))
    return "\n".join(lines)


TABLE_HEADER = ("| 비교 | 판 단위 | 판 단위 p | 묶음 | 묶음째 p | 판째 p | 판 하나 뺌 최대 p | 판정 | 판 단위와 다름 |\n"
                "|---|---|---|---|---|---|---|---|---|")


def table_row(label: str, res: dict) -> str:
    sign_clear = res["sign_p"] < ALPHA
    clear = res["cluster_p"] < ALPHA
    differs = "" if sign_clear == clear else ("판 단위만 뚜렷" if sign_clear else "묶음째만 뚜렷")
    return (f"| {label} | {res['better']} 대 {res['worse']} | {fmt_p(res['sign_p'])} | "
            f"{res['cluster_better']} 대 {res['cluster_worse']} | {fmt_p(res['cluster_p'])} | {fmt_p(res['stage_p'])} | "
            f"{fmt_p(res['loo_p'])} | {res['verdict']} | {differs} |")


def read_list(path: Path) -> list[tuple[str, list[str], list[str], str | None]]:
    """목록 파일(TSV): 이름, 기준 무늬, 새 무늬, 플레이어 거름."""
    items = []
    for number, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        if not line.strip() or line.startswith("#"):
            continue
        cells = line.split("\t")
        if cells[0] == "이름":
            continue
        if len(cells) < 3:
            raise ValueError(f"{path.name} {number}째 줄: 이름·기준 무늬·새 무늬가 있어야 합니다")
        patterns = [[p.strip() for p in cell.split(",") if p.strip()] for cell in cells[1:3]]
        player = cells[3].strip() if len(cells) > 3 and cells[3].strip() else None
        items.append((cells[0], patterns[0], patterns[1], player))
    return items


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="승패 짝 비교와 묶음 단위 판정")
    parser.add_argument("--root", type=Path, default=RESULTS)
    sub = parser.add_subparsers(dest="command", required=True)
    one = sub.add_parser("compare")
    one.add_argument("--base", nargs="+", required=True)
    one.add_argument("--new", nargs="+", required=True)
    one.add_argument("--player", default=None)
    one.add_argument("--label", default="비교")
    one.add_argument("--md", type=Path, default=None)
    many = sub.add_parser("batch")
    many.add_argument("list", type=Path)
    many.add_argument("--md", type=Path, default=None)
    args = parser.parse_args(argv)
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    try:
        if args.command == "compare":
            base, base_enemy = load(args.base, args.root)
            new, new_enemy = load(args.new, args.root)
            text = report(args.label, base_enemy, new_enemy, compare(base, new, args.player))
        else:
            cache: dict[tuple, tuple] = {}

            def get(patterns):
                key = tuple(patterns)
                if key not in cache:
                    cache[key] = load(patterns, args.root)
                return cache[key][0]

            rows = [TABLE_HEADER]
            for label, base_patterns, new_patterns, player in read_list(args.list):
                rows.append(table_row(label, compare(get(base_patterns), get(new_patterns), player)))
            text = "\n".join(rows)
    except ValueError as error:
        raise SystemExit(f"[오류] {error}")
    print(text)
    if args.md:
        args.md.write_bytes((text + "\n").encode("utf-8"))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
