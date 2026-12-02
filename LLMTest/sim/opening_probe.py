"""첫 수 민감도 탐침. 설계 docs/2026-12-01-first-move-sensitive-measurement-design.md MS3,
계획 docs/2026-12-02-first-move-sensitive-measurement-plan.md TP-12.

플레이어 계획 AI의 1라운드 계획을 깊은 평가 순위 k번째(0 = 지금 고르는 것)로 바꿔 두고, 나머지 턴은 그대로 둔 채
판 결과가 어떻게 바뀌는지 본다. 판정에 쓰지 않는다. 판정이 어느 판에 기댈 때 그 판이 어떤 판인지 읽는 데 쓴다.

사용:
  python -m sim.opening_probe --out <jsonl> [--md <표>] [--enemies base=plan4:g1:l1:i0.25:v1:b1,game=game]
      [--player plan8] [--ranks 4] [--seed 0] [--stages ...] [--workers 4]
      [--check base=<무늬>[,<무늬>] --check game=<무늬>]

- 분류: 순위 0과 결과가 다른 순위가 있으면 "뒤집힘". 그중 결과가 다른 순위에 깊은 값이 순위 0과 같은(TIE_EPSILON) 것이
  있으면 "동점 안", 없으면 "낮은 값".
- `--check`: 순위 0의 결과를 저장된 측정(같은 적·판·씨앗·플레이어)과 대조한다(sim/outcome_compare.py의 읽기).
"""

from __future__ import annotations

import argparse
from collections import defaultdict
import json
from multiprocessing import Pool
from pathlib import Path
import sys

if __package__ in (None, ""):
    sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
    __package__ = "sim"

from .planner import TIE_EPSILON, PlannerPolicy, planner_from_name  # noqa: E402
from .targeting import Side  # noqa: E402

DEFAULT_STAGES = [f"Combat_LD_P{n}" for n in range(20, 35)]
DEFAULT_ENEMIES = "base=plan4:g1:l1:i0.25:v1:b1,game=game"
RANK = {"enemy_win": 2, "timeout": 1, "player_win": 0}
CODE = {"enemy_win": "E", "player_win": "P", "timeout": "T"}


class OpeningProbePlanner(PlannerPolicy):
    """첫 계획의 고르기만 깊은 평가 순위 rank번째로 바꾼 계획 AI. 첫 계획의 후보 값은 `opening`에 남긴다."""

    def __init__(self, base: PlannerPolicy, rank: int):
        if base.config.rerank_count <= 0:
            raise ValueError(f"{base.name}: 탐침은 다시 매김이 켜진 계획 AI만 받습니다(:r0이 아니어야 함)")
        if base.config.seeded_ties:
            raise ValueError(f"{base.name}: 탐침의 순위 0은 지금 규칙이어야 합니다(:c1이 아니어야 함)")
        if rank < 0:
            raise ValueError(f"순위는 0 이상이어야 합니다: {rank}")
        super().__init__(base.side, base.config, base.name)
        self.rank = rank
        self.opening: dict = {}

    def _pick_deep(self, ranked, state):
        if self.stats.plans != 1:
            return super()._pick_deep(ranked, state)
        used = min(self.rank, len(ranked) - 1)
        self.opening = {"candidates": len(ranked), "totals": [item[1]["total"] for item in ranked], "rank_used": used}
        if used != self.rank:
            self.opening["missing"] = True
        return ranked[used]


def classify(outcomes: list[str], totals: list[float], used: list[int]) -> str:
    """순위 차례의 결과·첫 계획 후보 값·실제 쓴 순위로: "" / "동점 안" / "낮은 값"."""
    first = outcomes[0]
    differing = [used[k] for k in range(1, len(outcomes)) if outcomes[k] != first]
    if not differing:
        return ""
    if totals and any(abs(totals[k] - totals[0]) <= TIE_EPSILON for k in differing):
        return "동점 안"
    return "낮은 값"


def run_task(task: tuple) -> dict:
    stage_name, tag, enemy_name, player_name, rank, seed = task
    from .assets import GameAssets
    from .enemy import make_enemy_policy
    from .run import run_battle

    assets = GameAssets()
    player = OpeningProbePlanner(planner_from_name(Side.PLAYER, player_name), rank)
    record, _ = run_battle(assets.stage(stage_name), assets, player, make_enemy_policy(enemy_name), seed)
    row = {"stage": stage_name, "enemy": tag, "rank": rank, "outcome": record.outcome, "rounds": record.rounds}
    row.update(player.opening or {"candidates": 1})
    return row


def summarize(rows: list[dict]) -> dict:
    """(판, 적 태그)마다 순위 차례 결과·후보 값·분류."""
    by = defaultdict(dict)
    for row in rows:
        by[(row["stage"], row["enemy"])][row["rank"]] = row
    out = {}
    for key, ranks in sorted(by.items()):
        ordered = [ranks[k] for k in sorted(ranks)]
        totals = ordered[0].get("totals") or []
        used = [r.get("rank_used", 0) for r in ordered]
        outcomes = [r["outcome"] for r in ordered]
        out[key] = {"outcomes": outcomes, "totals": totals, "candidates": ordered[0].get("candidates"),
                    "missing": any(r.get("missing") for r in ordered), "kind": classify(outcomes, totals, used)}
    return out


def table(summary: dict, checks: dict | None = None) -> str:
    tags = sorted({tag for _, tag in summary})
    lines = ["| 판 | 적 | 1라운드 후보의 깊은 값(위에서부터) | 순위 0~ 결과 | 분류 | 순위 0 = 저장 측정 |", "|---|---|---|---|---|---|"]
    for (stage, tag), item in summary.items():
        values = ", ".join(f"{v:.1f}" for v in item["totals"][:4]) or f"후보 {item['candidates']}"
        seq = "".join(CODE[o] for o in item["outcomes"]) + (" (모자람)" if item["missing"] else "")
        check = "" if checks is None or (stage, tag) not in checks else ("같음" if checks[(stage, tag)] else "**다름**")
        lines.append(f"| {stage.replace('Combat_LD_', '')} | {tag} | {values} | {seq} | {item['kind']} | {check} |")
    flipped = [k for k, v in summary.items() if v["kind"]]
    kinds = defaultdict(int)
    for key in flipped:
        kinds[summary[key]["kind"]] += 1
    lines += ["", f"- 뒤집힌 조합 {len(flipped)} / {len(summary)}: " + ", ".join(f"{k} {n}" for k, n in sorted(kinds.items())),
              "- E = 적 승, P = 플레이어 승, T = 시간 초과."]
    for tag in tags:
        items = [v for (s, t), v in summary.items() if t == tag]
        wins = sum(o == "enemy_win" for v in items for o in v["outcomes"])
        total = sum(len(v["outcomes"]) for v in items)
        first = sum(v["outcomes"][0] == "enemy_win" for v in items)
        lines.append(f"- `{tag}` 적 승: 순위 0만 {first}/{len(items)}, 모든 순위 {wins}/{total}")
    if len(tags) == 2:
        a, b = tags
        stages = sorted({s for s, _ in summary})
        for label, ranks in (("순위 0만", [0]), ("모든 순위", None)):
            better = worse = 0
            for stage in stages:
                if (stage, a) not in summary or (stage, b) not in summary:
                    continue
                oa, ob = summary[(stage, a)]["outcomes"], summary[(stage, b)]["outcomes"]
                for k in (ranks or range(min(len(oa), len(ob)))):
                    better += RANK[oa[k]] > RANK[ob[k]]
                    worse += RANK[oa[k]] < RANK[ob[k]]
            lines.append(f"- 같은 판·같은 순위에서 `{a}`가 `{b}`보다 적에게 나은 수 대 못한 수({label}): {better} 대 {worse}")
    return "\n".join(lines)


def check_saved(summary: dict, specs: list[str], player_name: str, seed: int, root: Path | None) -> dict:
    """순위 0의 결과가 저장된 측정과 같은가. specs = ["태그=무늬[,무늬]", ...]."""
    from .outcome_compare import RESULTS, load
    out = {}
    for spec in specs:
        tag, _, patterns = spec.partition("=")
        rows, _ = load([p for p in patterns.split(",") if p], root or RESULTS)
        for (stage, t), item in summary.items():
            key = (stage, seed, f"player-{player_name}")
            if t == tag and key in rows:
                out[(stage, t)] = rows[key]["outcome"] == item["outcomes"][0]
    return out


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="첫 수 민감도 탐침")
    parser.add_argument("--out", type=Path, required=True, help="결과 jsonl")
    parser.add_argument("--md", type=Path, default=None, help="표(markdown)")
    parser.add_argument("--enemies", default=DEFAULT_ENEMIES, help="쉼표로 태그=적 이름")
    parser.add_argument("--player", default="plan8")
    parser.add_argument("--ranks", type=int, default=4)
    parser.add_argument("--seed", type=int, default=0)
    parser.add_argument("--stages", nargs="*", default=DEFAULT_STAGES)
    parser.add_argument("--workers", type=int, default=4)
    parser.add_argument("--check", action="append", default=[], help="태그=저장 측정 폴더 무늬(쉼표로 여럿)")
    parser.add_argument("--root", type=Path, default=None)
    args = parser.parse_args(argv)
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    OpeningProbePlanner(planner_from_name(Side.PLAYER, args.player), args.ranks - 1)   # 플레이어 이름을 먼저 확인
    enemies = [part.split("=", 1) for part in args.enemies.split(",")]
    tasks = [(stage, tag, enemy, args.player, rank, args.seed)
             for stage in args.stages for tag, enemy in enemies for rank in range(args.ranks)]
    rows = []
    with args.out.open("w", encoding="utf-8", newline="\n") as handle, Pool(args.workers) as pool:
        for row in pool.imap_unordered(run_task, tasks):
            rows.append(row)
            handle.write(json.dumps(row, ensure_ascii=False) + "\n")
            handle.flush()
            print(row["stage"], row["enemy"], row["rank"], row["outcome"], flush=True)
    summary = summarize(rows)
    checks = check_saved(summary, args.check, args.player, args.seed, args.root) if args.check else None
    text = table(summary, checks)
    print(text)
    if args.md:
        args.md.write_bytes((text + "\n").encode("utf-8"))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
